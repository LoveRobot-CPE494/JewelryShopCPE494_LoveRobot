"""Record-map mode (ADR-0034): mark Workspace Map points from the Robot PC's console.

`MapRecorder` holds the logic and takes no terminal: each call returns the one-line message
the console prints. `handle_key` maps a typed character to a recorder call, and `run_keys`
reads keys with `msvcrt` (Windows, the Robot PC) until Q.

A mark reads the pose `SAMPLES` times, `SAMPLE_GAP_S` apart. It is kept only when the readings
spread less than `MAX_SPREAD_MM` (the largest distance between any two readings); the kept point
is their mean. Every change is saved at once. R is not checked: it follows the arm as it
swings around the base, and the map is of the flange point, which R does not move; the file
keeps the first mark's R for reference. A kept mark the arm's own `InverseSolution()` refuses is
flagged (ADR-0036); one outside the estimated reach band is not.

L logs the pose about 10 times a second while drag mode is on (`hub.teleop.drag_log`, #424):
a second L, D off, or Q stops it, writes `drag-log-<time>.csv` in the working folder, and
prints the highest z per distance band with a suggested `--transit-z`. The map file is untouched.
"""

import itertools
import logging
import math
import time
from collections.abc import Callable
from dataclasses import replace
from datetime import datetime
from pathlib import Path

from hub.teleop.core import Arm
from hub.teleop.drag_log import DragLog, summarize, write_csv
from hub.teleop.map_planner import plan_points
from hub.teleop.workspace_map import (
    MAP_VERSION,
    MapFile,
    load_map_file,
    save_map_file,
)

logger = logging.getLogger("hub.teleop")

SAMPLES = 5
SAMPLE_GAP_S = 0.05
MAX_SPREAD_MM = 0.5
# Starting values from ADR-0034 for a new file.
NEW_CELL_MM = 5.0
NEW_MARGIN_MM = 20.0
NEW_UNMEASURED_MM = 30.0

HELP = (
    "keys: D drag on/off, L log pose (drag only), Space floor point, E edge point, U undo, Q quit"
)


def _now_iso() -> str:
    return datetime.now().astimezone().isoformat(timespec="seconds")


def read_pose(
    arm: Arm, sleep: Callable[[float], None] = time.sleep
) -> tuple[float, float, float, float] | str:
    """Return the mean pose of `SAMPLES` readings, or the reason it was refused (a string)."""
    readings = []
    for index in range(SAMPLES):
        if index:
            sleep(SAMPLE_GAP_S)
        try:
            pose = arm.get_pose()
        except Exception as error:  # noqa: BLE001 - shown to the operator
            logger.warning("[pose] read failed: %s", error)
            return f"rejected: pose read failed: {error}"
        if pose is None or len(pose) < 4:
            return "rejected: the arm gave no pose"
        readings.append(tuple(float(v) for v in pose[:4]))
    spread = max(math.dist(a[:3], b[:3]) for a, b in itertools.combinations(readings, 2))
    if spread >= MAX_SPREAD_MM:
        return f"rejected: hold still (readings spread {spread:.2f} mm)"
    x, y, z, r = (sum(column) / SAMPLES for column in zip(*readings, strict=True))
    return x, y, z, r


class MapRecorder:
    """Marks points on the arm and keeps the map file up to date."""

    def __init__(
        self,
        arm: Arm,
        path: Path,
        *,
        sleep: Callable[[float], None] = time.sleep,
        now: Callable[[], str] = _now_iso,
        make_log: Callable[[], DragLog] | None = None,
        log_dir: Path = Path(),
        log_stamp: Callable[[], str] = lambda: datetime.now().strftime("%Y%m%d-%H%M%S"),
    ) -> None:
        """Load `path` if it exists (a bad file raises `WorkspaceMapError`); else start empty."""
        self._arm = arm
        self._path = path
        self._make_log = make_log or (lambda: DragLog(arm))
        self._log_dir = log_dir
        self._log_stamp = log_stamp
        self._log: DragLog | None = None
        self._sleep = sleep
        self._now = now
        self._map: MapFile | None = load_map_file(path) if path.exists() else None
        # Marks in the order they were added, so undo removes the latest of either kind.
        # Points loaded from the file have no known order: floor first, then edge.
        self._order: list[str] = []
        if self._map:
            self._order = ["floor"] * len(self._map.floor) + ["edge"] * len(self._map.edge)

    @property
    def counts(self) -> tuple[int, int]:
        """Return (floor points, edge points)."""
        return (len(self._map.floor), len(self._map.edge)) if self._map else (0, 0)

    def toggle_drag(self) -> str:
        """Start drag mode, or stop it when the arm is already in it."""
        try:
            if self._arm.get_mode() == "drag":
                self._arm.stop_drag()
                # Logging runs only in drag mode, so it ends with it.
                return "\n".join(filter(None, ["drag off", self.finish_log()]))
            self._arm.start_drag()
            return "drag on: move the arm by hand"
        except Exception as error:  # noqa: BLE001 - any arm failure is shown, never fatal here
            logger.warning("[record] drag toggle failed: %s", error)
            return f"drag toggle failed: {error}"

    def toggle_log(self) -> str:
        """Start logging the pose (drag mode only), or stop, write the file, and summarize."""
        if self._log:
            return self.finish_log()
        try:
            is_dragging = self._arm.get_mode() == "drag"
        except Exception as error:  # noqa: BLE001 - shown to the operator
            logger.warning("[record] mode read failed: %s", error)
            return f"log not started: mode read failed: {error}"
        if not is_dragging:
            return "log not started: turn drag on first (D)"
        self._log = self._make_log()
        self._log.start()
        return "logging the pose: drag the arm, press L again to stop"

    def finish_log(self) -> str:
        """Stop a running log, write its CSV, and return the summary; "" when none runs."""
        if not self._log:
            return ""
        samples, failed_reads = self._log.stop()
        self._log = None
        path = self._log_dir / f"drag-log-{self._log_stamp()}.csv"
        try:
            write_csv(path, samples)
            saved = f"saved {path}"
        except OSError as error:
            logger.warning("[record] drag log not written: %s", error)
            saved = f"drag log NOT written: {error}"
        return "\n".join([saved, *summarize(samples, failed_reads)])

    def mark_floor(self) -> str:
        """Mark a floor point (X, Y, Z) at the tip."""
        return self._mark("floor")

    def mark_edge(self) -> str:
        """Mark a Reach Edge point (X, Y) at the tip."""
        return self._mark("edge")

    def undo(self) -> str:
        """Remove the most recently added point and save."""
        if not self._order or not self._map:
            return "nothing to undo"
        kind = self._order[-1]
        if kind == "floor":
            changed = replace(self._map, floor=self._map.floor[:-1])
        else:
            changed = replace(self._map, edge=self._map.edge[:-1])
        failure = self._save(changed)
        if failure:
            return failure
        self._order.pop()
        return f"undid last {kind} point; {self._summary()}"

    def _read(self) -> tuple[float, float, float, float] | str:
        return read_pose(self._arm, self._sleep)

    def _mark(self, kind: str) -> str:
        pose = self._read()
        if isinstance(pose, str):
            return pose
        x, y, z, r = pose
        current = self._map
        if current is None:
            current = MapFile(
                MAP_VERSION, self._now(), r, NEW_CELL_MM, NEW_MARGIN_MM, NEW_UNMEASURED_MM, (), ()
            )
        if kind == "floor":
            changed = replace(current, floor=(*current.floor, (x, y, z)))
        else:
            changed = replace(current, edge=(*current.edge, (x, y)))
        failure = self._save(changed)
        if failure:
            return failure
        self._order.append(kind)
        note = self._solver_refusal_note(kind, pose)
        message = f"{kind} point at x={x:.1f} y={y:.1f} z={z:.1f}{note}; {self._summary()}"
        return message + (self._next_hint(x, y) if kind == "floor" else "")

    def _next_hint(self, x: float, y: float) -> str:
        # The suggested point nearest the mark; the plan is recomputed per mark (about 0.2 s).
        plan = plan_points(self._map) if self._map else []
        if not plan:
            return ""
        nx, ny = min(plan, key=lambda point: math.hypot(point[0] - x, point[1] - y))
        return f" | next: x={nx:.1f} y={ny:.1f} ({len(plan)} left)"

    def _solver_refusal_note(self, kind: str, pose: tuple[float, float, float, float]) -> str:
        # A note when the arm's own solver refuses the kept mark or could not be asked
        # (ADR-0036), else "".
        if not self._arm.is_reach_checked:
            return " [solver not asked: InverseSolution check off]"
        try:
            why = self._arm.check_reach(*pose)
        except Exception as error:  # noqa: BLE001 - shown to the operator; the mark is kept
            logger.warning("[record] could not ask the arm's solver: %s", error)
            return f" [solver not asked: {error}]"
        if not self._arm.is_reach_checked:  # this very question found the firmware lacks it
            return " [solver not asked: this firmware has no InverseSolution()]"
        if not why:
            return ""
        logger.warning("[record] the arm's solver refuses the %s point: %s", kind, why)
        return f" [the arm's solver refuses it: {why}]"

    def _save(self, changed: MapFile) -> str | None:
        """Save `changed` and keep it; on failure keep the old map and return the message."""
        changed = replace(changed, recorded=self._now())
        try:
            save_map_file(self._path, changed)
        except (OSError, ValueError) as error:
            logger.warning("[record] save failed: %s", error)
            return f"not saved: {error}; the file still has {self._summary()}"
        self._map = changed
        return None

    def _summary(self) -> str:
        floor, edge = self.counts
        return f"{floor} floor, {edge} edge points saved"


def handle_key(recorder: MapRecorder, char: str) -> str | None:
    """Map one typed character to a recorder call; return its message, or None for no action."""
    actions = {
        "d": recorder.toggle_drag,
        " ": recorder.mark_floor,
        "e": recorder.mark_edge,
        "u": recorder.undo,
        "l": recorder.toggle_log,
    }
    action = actions.get(char.lower())
    return action() if action else None


def run_keys(recorder: MapRecorder, stop: Callable[[], None]) -> None:
    """Read console keys until Q, print each message, then call `stop`. Windows only."""
    import msvcrt  # noqa: PLC0415 - Windows-only

    print(HELP)  # noqa: T201 - the console is the interface
    while True:
        char = msvcrt.getwch()
        if char.lower() == "q":
            summary = recorder.finish_log()
            if summary:
                print(summary)  # noqa: T201
            stop()
            return
        message = handle_key(recorder, char)
        if message:
            print(message)  # noqa: T201
