"""Workspace Map contracts (ADR-0034): the map file, the checking interface, and a placeholder.

Three shapes the recorder, the Teleop Bridge and the coverage plot all build against:

* **Map file** (JSON on the Robot PC), version 1::

      {"version": 1, "recorded": "<ISO time of the last change>", "r_deg": 0.0,
       "cell_mm": 5, "margin_mm": 20, "unmeasured_mm": 30,
       "floor": [[x, y, z], ...],   # mm, arm coordinates
       "edge": [[x, y], ...]}       # Reach Edge loop, in trace order

  `load_map_file` validates it and raises `WorkspaceMapError` for every bad case;
  `save_map_file` writes a temp file beside the target, then replaces it, so a reader never
  sees half a file. An empty `floor` and `edge` are valid: the recorder starts from empty.
* **`WorkspaceMap`**: `check(x, y, z, r)` returns a reason (one of the `REASON_*` strings) or
  None when the move is allowed; `coverage()` returns a `Coverage` of plain tuples.
* **`PlaceholderWorkspaceMap`**: allows everything and covers nothing, until a real map replaces
  it (029-02). With no map the Bridge behaves as before.
"""

import json
import math
import os
import tempfile
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Protocol

MAP_VERSION = 1

# The reason strings `check` may return. Fixed: the Bridge reports them as they are.
REASON_OUTSIDE_EDGE = "outside Reach Edge"
REASON_OUTSIDE_BAND = "outside reach band"
REASON_UNMEASURED = "unmeasured"
REASON_BELOW_FLOOR = "below Floor Surface"
REASON_ABOVE_Z_MAX = "above Z_MAX"
REASON_DRAG_MODE = "drag mode"  # used by the Bridge while the arm is in drag mode (029-01)


_FIELDS = ("version", "recorded", "r_deg", "cell_mm", "margin_mm", "unmeasured_mm", "floor", "edge")


class WorkspaceMapError(Exception):
    """The map file is missing or unusable; the message names the file and the problem."""


@dataclass(frozen=True)
class MapFile:
    """The loaded content of a version-1 map file (raw points, no grid)."""

    version: int
    recorded: str
    r_deg: float
    cell_mm: float
    margin_mm: float
    unmeasured_mm: float
    floor: tuple[tuple[float, float, float], ...]
    edge: tuple[tuple[float, float], ...]


@dataclass(frozen=True)
class Coverage:
    """What the coverage plot draws, as plain tuples.

    `heights[i][j]` is the Floor Surface height (mm) and `measured[i][j]` is whether the cell is
    measured, at (`x_axis[i]`, `y_axis[j]`). `edge` is the Reach Edge loop as (x, y) points.
    """

    x_axis: tuple[float, ...]
    y_axis: tuple[float, ...]
    heights: tuple[tuple[float, ...], ...]
    measured: tuple[tuple[bool, ...], ...]
    edge: tuple[tuple[float, float], ...]


class WorkspaceMap(Protocol):
    """Answers where the Suction Cup tip may go."""

    def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return why the pose is refused (a `REASON_*` string), or None when allowed."""

    def coverage(self) -> Coverage:
        """Return the grid, Floor Surface heights, measured mask and Reach Edge."""


class PlaceholderWorkspaceMap:
    """Allows everything; replaced by the real map in 029-02."""

    def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return None: every pose is allowed."""
        return None

    def coverage(self) -> Coverage:
        """Return an empty Coverage."""
        return Coverage((), (), (), (), ())


def _is_number(value: Any) -> bool:
    # bool is an int subclass and is not a number here; json reads NaN and Infinity, refuse them
    return type(value) in (int, float) and math.isfinite(value)


def _points(path: Path, name: str, value: Any, size: int) -> tuple[tuple[float, ...], ...]:
    if not isinstance(value, list):
        raise WorkspaceMapError(f"{path}: field '{name}' must be a list")
    points = []
    for item in value:
        if not isinstance(item, list) or len(item) != size or not all(map(_is_number, item)):
            raise WorkspaceMapError(
                f"{path}: every '{name}' item must be {size} finite numbers: {item!r}"
            )
        points.append(tuple(float(v) for v in item))
    return tuple(points)


def load_map_file(path: Path) -> MapFile:
    """Read and validate a version-1 map file; raise `WorkspaceMapError` if it is unusable."""
    try:
        text = path.read_text("utf-8")
    except FileNotFoundError:
        raise WorkspaceMapError(f"{path}: map file not found") from None
    except (OSError, UnicodeDecodeError) as error:
        raise WorkspaceMapError(f"{path}: cannot read the map file: {error}") from error
    try:
        data = json.loads(text)
    except json.JSONDecodeError as error:
        raise WorkspaceMapError(f"{path}: not valid JSON: {error}") from error
    if not isinstance(data, dict):
        raise WorkspaceMapError(f"{path}: the top level must be a JSON object")
    missing = [name for name in _FIELDS if name not in data]
    if missing:
        raise WorkspaceMapError(f"{path}: missing field(s): {', '.join(missing)}")
    if data["version"] != MAP_VERSION or type(data["version"]) is not int:
        raise WorkspaceMapError(
            f"{path}: unknown version {data['version']!r}; this code reads version {MAP_VERSION}"
        )
    if not isinstance(data["recorded"], str):
        raise WorkspaceMapError(f"{path}: field 'recorded' must be a string")
    for name in ("r_deg", "cell_mm", "margin_mm", "unmeasured_mm"):
        if not _is_number(data[name]):
            raise WorkspaceMapError(f"{path}: field '{name}' must be a finite number")
    for name in ("cell_mm", "margin_mm", "unmeasured_mm"):
        if data[name] <= 0:
            raise WorkspaceMapError(f"{path}: field '{name}' must be positive, not {data[name]}")
    return MapFile(
        version=MAP_VERSION,
        recorded=data["recorded"],
        r_deg=float(data["r_deg"]),
        cell_mm=float(data["cell_mm"]),
        margin_mm=float(data["margin_mm"]),
        unmeasured_mm=float(data["unmeasured_mm"]),
        floor=_points(path, "floor", data["floor"], 3),
        edge=_points(path, "edge", data["edge"], 2),
    )


def save_map_file(path: Path, content: MapFile) -> None:
    """Write the map atomically: a temp file in the same folder, then `os.replace`."""
    data = {
        "version": content.version,
        "recorded": content.recorded,
        "r_deg": content.r_deg,
        "cell_mm": content.cell_mm,
        "margin_mm": content.margin_mm,
        "unmeasured_mm": content.unmeasured_mm,
        "floor": [list(p) for p in content.floor],
        "edge": [list(p) for p in content.edge],
    }
    descriptor, temp_name = tempfile.mkstemp(dir=path.parent, prefix=path.name, suffix=".tmp")
    try:
        with os.fdopen(descriptor, "w", encoding="utf-8") as temp:
            json.dump(data, temp, indent=2, allow_nan=False)  # ValueError: the loader refuses it
        os.replace(temp_name, path)
    except BaseException:
        Path(temp_name).unlink(missing_ok=True)
        raise
