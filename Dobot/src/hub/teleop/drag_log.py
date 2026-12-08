r"""Drag-log (#424): log the arm pose while the operator drags it by hand.

The sweep's `--transit-z` must clear the highest z the arm reaches at the far Reach Edge, which
spot marks miss. `DragLog` reads the pose every `INTERVAL_S` on a background thread, and
`summarize` turns the samples into a table by distance from the base and a suggested
`--transit-z`. A failed or empty read is skipped and counted. No solver is asked per sample.

The logs also build the Workspace Map's Reach Ceiling (ADR-0037)::

    python -m hub.teleop.drag_log --into-map config\workspace_map.json drag-log-*.csv

merges every log given (a pattern is expanded here, as Windows shells do not), keeps the highest
z per `CEILING_BAND_MM` band of distance from the base, and writes it into the map file as
version 2, atomically. The floor and the Reach Edge are untouched; a re-run replaces the ceiling.
"""

import argparse
import csv
import glob
import logging
import math
import sys
import threading
import time
from collections.abc import Callable, Sequence
from dataclasses import dataclass, replace
from datetime import datetime
from pathlib import Path

from hub.teleop.core import Arm
from hub.teleop.workspace_map import (
    MAP_VERSION_CEILING,
    WorkspaceMapError,
    ceiling_band_start,
    load_map_file,
    save_map_file,
)

logger = logging.getLogger("hub.teleop")

INTERVAL_S = 0.1
BAND_MM = 10
THIN_SAMPLES = 5
FAR_EDGE_MM = 400.0
TRANSIT_MARGIN_MM = 20.0


@dataclass(frozen=True)
class Sample:
    """One pose reading, `time_s` after logging began."""

    # The CSV header and `to_row` are kept together: a new column is one edit here.
    HEADER = ("time_s", "x_mm", "y_mm", "z_mm", "r_deg", "distance_mm")

    time_s: float
    x_mm: float
    y_mm: float
    z_mm: float
    r_deg: float

    @property
    def distance_mm(self) -> float:
        """Distance from the base axis in the XY plane."""
        return math.hypot(self.x_mm, self.y_mm)

    def to_row(self) -> list[str]:
        """Return the CSV cells, in `HEADER` order."""
        values = (self.time_s, self.x_mm, self.y_mm, self.z_mm, self.r_deg, self.distance_mm)
        time_cell, *cells = values
        return [f"{time_cell:.3f}", *(f"{value:.2f}" for value in cells)]


def summarize(samples: list[Sample], failed_reads: int) -> list[str]:
    """Return the summary lines: highest z per band, thin bands, the `--transit-z` suggestion."""
    lines = [f"drag log: {len(samples)} samples, {failed_reads} failed reads skipped"]
    bands: dict[int, list[float]] = {}
    for sample in samples:
        bands.setdefault(int(sample.distance_mm // BAND_MM) * BAND_MM, []).append(sample.z_mm)
    lines.append("band (mm from base) | highest z (mm) | samples")
    for start_mm in sorted(bands):
        band_z_mm = bands[start_mm]
        thin = "  thinly covered" if len(band_z_mm) < THIN_SAMPLES else ""
        top_mm = max(band_z_mm)
        lines.append(f"{start_mm}-{start_mm + BAND_MM} | {top_mm:.1f} | {len(band_z_mm)}{thin}")
    far_tops_mm = [
        max(band_z_mm) for start_mm, band_z_mm in bands.items() if start_mm >= FAR_EDGE_MM
    ]
    if far_tops_mm:
        lines.append(
            f"suggested --transit-z {min(far_tops_mm) - TRANSIT_MARGIN_MM:.1f} "
            f"(lowest band top at or beyond {FAR_EDGE_MM:.0f} mm, minus {TRANSIT_MARGIN_MM:.0f})"
        )
    else:
        lines.append(f"no samples at or beyond {FAR_EDGE_MM:.0f} mm: no --transit-z suggested")
    return lines


class DragLog:
    """Samples the arm pose on a background thread until `stop`."""

    def __init__(
        self,
        arm: Arm,
        *,
        clock: Callable[[], float] = time.monotonic,
        wait: Callable[[float], bool] | None = None,
    ) -> None:
        """`wait(seconds)` returns True when logging should end (default: the stop event)."""
        self._arm = arm
        self._clock = clock
        self._stop = threading.Event()
        self._wait = wait or self._stop.wait
        self._samples: list[Sample] = []
        self._failed_reads = 0
        self._started_s = 0.0
        self._thread: threading.Thread | None = None

    def start(self) -> None:
        """Begin sampling on a background thread: one reading now, then one per interval."""
        self._started_s = self._clock()
        self._thread = threading.Thread(target=self._run, name="drag-log", daemon=True)
        self._thread.start()

    def stop(self) -> tuple[list[Sample], int]:
        """End logging; return (samples, failed reads)."""
        self._stop.set()
        if self._thread:
            self._thread.join()
            self._thread = None
        return self._samples, self._failed_reads

    def _run(self) -> None:
        self.sample()
        while not self._wait(INTERVAL_S):
            self.sample()

    def sample(self) -> None:
        """Read the pose once; a failed or short read is counted, never raised."""
        try:
            pose = self._arm.get_pose()
        except Exception as error:  # noqa: BLE001 - a bad read must not end the log
            logger.warning("[drag-log] pose read failed: %s", error)
            self._failed_reads += 1
            return
        if pose is None or len(pose) < 4:
            self._failed_reads += 1
            return
        x_mm, y_mm, z_mm, r_deg = (float(value) for value in pose[:4])
        self._samples.append(Sample(self._clock() - self._started_s, x_mm, y_mm, z_mm, r_deg))


def write_csv(path: Path, samples: list[Sample]) -> None:
    """Write every sample to `path` with unit-named columns."""
    with path.open("w", newline="", encoding="utf-8") as file:
        writer = csv.writer(file)
        writer.writerow(Sample.HEADER)
        writer.writerows(sample.to_row() for sample in samples)


def read_points(path: Path) -> list[tuple[float, float, float]]:
    """Return the (x, y, z) mm of every row of a drag-log CSV.

    Raises:
        OSError: the file cannot be read.
        ValueError: a row lacks a number in `x_mm`, `y_mm` or `z_mm`.
    """
    with path.open(newline="", encoding="utf-8") as file:
        rows = list(csv.DictReader(file))
    points = []
    for line, row in enumerate(rows, start=2):
        try:
            point = tuple(float(row[name]) for name in ("x_mm", "y_mm", "z_mm"))
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError(f"{path} line {line}: no x_mm, y_mm, z_mm number: {error}") from error
        if not all(map(math.isfinite, point)):
            raise ValueError(f"{path} line {line}: a coordinate is not finite")
        points.append(point)
    return points


def reach_ceiling(points: Sequence[tuple[float, float, float]]) -> tuple[tuple[float, float], ...]:
    """Return the highest z per Reach Ceiling band, as rising (band start mm, z mm) pairs."""
    tops_mm: dict[float, float] = {}
    for x_mm, y_mm, z_mm in points:
        start_mm = ceiling_band_start(math.hypot(x_mm, y_mm))
        tops_mm[start_mm] = max(z_mm, tops_mm.get(start_mm, -math.inf))
    return tuple(sorted(tops_mm.items()))


def _expand_log_patterns(patterns: Sequence[str]) -> list[Path]:
    paths = []
    for pattern in patterns:
        matches = sorted(glob.glob(pattern)) if glob.has_magic(pattern) else [pattern]
        if not matches:
            raise ValueError(f"no drag log matches {pattern}")
        paths.extend(Path(match) for match in matches)
    return paths


def main(argv: Sequence[str] | None = None) -> int:
    """Write the Reach Ceiling of the given drag logs into a map file; return the exit code."""
    parser = argparse.ArgumentParser(
        prog="python -m hub.teleop.drag_log",
        description=__doc__,
        formatter_class=argparse.RawDescriptionHelpFormatter,
    )
    parser.add_argument("--into-map", type=Path, required=True, help="Workspace Map file to update")
    parser.add_argument("logs", nargs="+", help="drag-log CSV files or patterns")
    args = parser.parse_args(argv)
    try:
        content = load_map_file(args.into_map)
        paths = _expand_log_patterns(args.logs)
        points = [point for path in paths for point in read_points(path)]
    except (WorkspaceMapError, OSError, ValueError) as error:
        parser.error(str(error))
    if not points:
        parser.error("the drag logs hold no samples: the map is left as it was")
    ceiling = reach_ceiling(points)
    changed = replace(
        content,
        version=MAP_VERSION_CEILING,
        recorded=datetime.now().astimezone().isoformat(timespec="seconds"),
        ceiling=ceiling,
    )
    try:
        save_map_file(args.into_map, changed)
    except (OSError, ValueError) as error:
        parser.error(f"{args.into_map}: not saved: {error}")
    print(  # noqa: T201 - the console is the interface
        f"Reach Ceiling written to {args.into_map}: {len(ceiling)} bands from "
        f"{ceiling[0][0]:g} to {ceiling[-1][0]:g} mm, {len(points)} samples from {len(paths)} logs"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
