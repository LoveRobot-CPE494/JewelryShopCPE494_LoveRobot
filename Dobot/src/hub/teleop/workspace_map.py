"""Workspace Map contracts (ADR-0034): the map file, the checking interface, and a placeholder.

Three shapes the recorder, the Teleop Bridge and the coverage plot all build against:

* **Map file** (JSON on the Robot PC), version 1::

      {"version": 1, "recorded": "<ISO time of the last change>", "r_deg": 0.0,
       "cell_mm": 5, "margin_mm": 20, "unmeasured_mm": 30,
       "floor": [[x, y, z], ...],   # mm, arm coordinates
       "edge": [[x, y], ...]}       # Reach Edge loop, in trace order

  Version 2 adds the Reach Ceiling (ADR-0037), written by `python -m hub.teleop.drag_log
  --into-map`: ``"ceiling": [[band_start_mm, z_mm], ...]``, band starts multiples of
  `CEILING_BAND_MM` in rising order, at least one. A version 1 file has no ceiling.
  `load_map_file` validates it and raises `WorkspaceMapError` for every bad case;
  `save_map_file` writes a temp file beside the target, then replaces it, so a reader never
  sees half a file. An empty `floor` and `edge` are valid: the recorder starts from empty.
* **`WorkspaceMap`**: `check(x, y, z, r)` returns a reason (one of the `REASON_*` strings) or
  None when the move is allowed; `coverage()` returns a `Coverage` of plain tuples.
* **`MeasuredWorkspaceMap`**: the real map, built from a map file when the Bridge starts (029-02).
  `load_workspace_map` loads, checks there is enough to build on, and builds it.
* **`PlaceholderWorkspaceMap`**: allows everything and covers nothing. For tests only: it has no
  Reach Edge, so the Bridge never uses it. With no map the Bridge uses its estimated clamps.

How the real map is built (ADR-0034):

* The floor points are joined into a Delaunay triangulation seen from above (Bowyer-Watson; no
  SciPy) and sampled every `cell_mm`. A sample outside the triangles takes the height of the
  nearest floor point, except inside the Reach Edge and not near (see below): ADR-0039 fills it.
  The four samples around every floor point, and around points every half
  cell along every triangle side, are raised to at least that height, so a touch or a ridge
  between samples is never lost: the highest of a grid square's four samples is at least the
  triangulated surface anywhere in that square. Each sample is then raised to the highest sample
  within `margin_mm`, so an obstacle grows sideways by the margin; it is never added upwards.
* A sample is near when a floor point lies within `unmeasured_mm`. The grid reaches
  `unmeasured_mm + margin_mm` past the outermost points and past the Reach Edge, so every near
  or filled sample's margin disc lies on it. `coverage().measured` is near and inside the Reach
  Edge.
* Filled floor (ADR-0039): a sample inside the Reach Edge loop that is not near gets a height
  anyway, before the margin raise, so it is treated like a measured one. Inside the triangles it
  is the interpolated height (a hole between floor points). Beyond the outermost points it
  continues the plane of the nearest hull triangle (the one on the nearest hull side), clamped
  between the lowest and highest corner of that triangle, so a steep plane never dives below
  or climbs above the floor points it stands on. `coverage().filled` marks these samples, inside
  the Reach Edge inset; `measured` and `filled` never overlap. A map with no usable triangle
  (fewer than three floor points, or all on a line) fills nothing and refuses unmeasured spots.
* "Inside the Reach Edge", for `check` and `coverage()`, means inside the loop and at least
  `EDGE_INSET_MM` from every side of it (ADR-0037); closer counts as outside Reach Edge.
  `inside_reach_edge` itself is the raw loop: the map planner measures floor up to the edge.
* `check` looks at the (up to four) samples around the pose and takes the safe side: all must
  have a height (near or filled), and the pose must be at or above the highest of them. It
  answers in a fixed order: outside Reach Edge, unmeasured, below Floor Surface, above Reach
  Ceiling, above Z_MAX. Inside the Reach Edge inset every sample has a height, so `unmeasured`
  is rare there: only a map with no usable triangle, or a cell larger than the inset.
* The Reach Ceiling (ADR-0037), when the map has one: a pose's distance from the base picks a
  `CEILING_BAND_MM` band (the angle around the base is ignored), and z may be at most that
  band's ceiling minus `CEILING_MARGIN_MM`. A band with no value takes the lower of its nearest
  measured neighbours; a distance before the first or past the last band has no known ceiling
  and is refused as above Reach Ceiling too. With no ceiling (a version 1 file) only Z_MAX caps z.
* The map has no reach band (ADR-0036): the Reach Edge is the reach limit, and the arm's own
  `InverseSolution()` refuses what it cannot reach. The Bridge adds the estimated band itself,
  as `REASON_OUTSIDE_BAND`, only while that solver check is off.
"""

import bisect
import itertools
import json
import math
import os
import tempfile
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Protocol

import numpy as np

MAP_VERSION = 1  # no Reach Ceiling: what the recorder starts a new file at
MAP_VERSION_CEILING = 2  # carries a Reach Ceiling
_FLOOR_TOLERANCE_MM = 1e-6  # float noise only: a pose at the Floor Surface height is allowed
_MIN_POINTS = 3
_MAX_SAMPLES = 1_000_000  # a 1 m x 1 m table at 1 mm; finer is a typo, not a map
# ADR-0037: the Reach Edge was recorded at the arm's hard limit; a pose must stay this far
# inside it. A code constant, not a map field: existing map files keep working.
EDGE_INSET_MM = 10.0
# ADR-0037: the Reach Ceiling's bands of distance from the base, and how far below it z stays.
CEILING_BAND_MM = 2.0
CEILING_MARGIN_MM = 5.0

# The refusal reasons, mostly `check`'s. Fixed: the Bridge reports them as they are.
REASON_OUTSIDE_EDGE = "outside Reach Edge"
REASON_OUTSIDE_BAND = "outside reach band"  # the Bridge's, not `check`'s: solver check off
REASON_UNMEASURED = "unmeasured"
REASON_BELOW_FLOOR = "below Floor Surface"
REASON_ABOVE_CEILING = "above Reach Ceiling"
REASON_ABOVE_Z_MAX = "above Z_MAX"
REASON_DRAG_MODE = "drag mode"  # used by the Bridge while the arm is in drag mode (029-01)


_FIELDS = ("version", "recorded", "r_deg", "cell_mm", "margin_mm", "unmeasured_mm", "floor", "edge")


class WorkspaceMapError(Exception):
    """The map file is missing or unusable; the message names the file and the problem."""


@dataclass(frozen=True)
class MapFile:
    """The loaded content of a map file (raw points, no grid); `ceiling` is version 2's."""

    version: int
    recorded: str
    r_deg: float
    cell_mm: float
    margin_mm: float
    unmeasured_mm: float
    floor: tuple[tuple[float, float, float], ...]
    edge: tuple[tuple[float, float], ...]
    ceiling: tuple[tuple[float, float], ...] = ()


def ceiling_band_start(distance_mm: float) -> float:
    """Return the start (mm) of the Reach Ceiling band a distance from the base falls in."""
    return math.floor(distance_mm / CEILING_BAND_MM) * CEILING_BAND_MM


@dataclass(frozen=True)
class Coverage:
    """What the coverage plot draws, as plain tuples.

    `heights[i][j]` is the Floor Surface height (mm) and `measured[i][j]` is whether the cell is
    measured, at (`x_axis[i]`, `y_axis[j]`). `filled[i][j]` is whether the height is filled in
    from the floor points around it (ADR-0039) rather than measured; empty when a map has none.
    `edge` is the Reach Edge loop as (x, y) points.
    """

    x_axis: tuple[float, ...]
    y_axis: tuple[float, ...]
    heights: tuple[tuple[float, ...], ...]
    measured: tuple[tuple[bool, ...], ...]
    edge: tuple[tuple[float, float], ...]
    filled: tuple[tuple[bool, ...], ...] = ()


class WorkspaceMap(Protocol):
    """Answers where the Suction Cup tip may go."""

    def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return why the pose is refused (a `REASON_*` string), or None when allowed."""

    def coverage(self) -> Coverage:
        """Return the grid, Floor Surface heights, measured and filled masks, Reach Edge."""

    def floor_height(self, x_mm: float, y_mm: float) -> float | None:
        """Return the Floor Surface height (mm) at the spot, or None when it has none."""


class PlaceholderWorkspaceMap:
    """Allows everything, with no reach band: for tests only, never the Bridge."""

    def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return None: every pose is allowed."""
        return None

    def floor_height(self, x_mm: float, y_mm: float) -> float | None:
        """Return None: there is no Floor Surface, so nothing is lifted over."""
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
    version = data["version"]
    if type(version) is not int or version not in (MAP_VERSION, MAP_VERSION_CEILING):
        raise WorkspaceMapError(
            f"{path}: unknown version {version!r}; this code reads versions {MAP_VERSION} and"
            f" {MAP_VERSION_CEILING}"
        )
    ceiling = _ceiling(path, data) if version == MAP_VERSION_CEILING else ()
    if not isinstance(data["recorded"], str):
        raise WorkspaceMapError(f"{path}: field 'recorded' must be a string")
    for name in ("r_deg", "cell_mm", "margin_mm", "unmeasured_mm"):
        if not _is_number(data[name]):
            raise WorkspaceMapError(f"{path}: field '{name}' must be a finite number")
    for name in ("cell_mm", "margin_mm", "unmeasured_mm"):
        if data[name] <= 0:
            raise WorkspaceMapError(f"{path}: field '{name}' must be positive, not {data[name]}")
    return MapFile(
        version=version,
        recorded=data["recorded"],
        r_deg=float(data["r_deg"]),
        cell_mm=float(data["cell_mm"]),
        margin_mm=float(data["margin_mm"]),
        unmeasured_mm=float(data["unmeasured_mm"]),
        floor=_points(path, "floor", data["floor"], 3),
        edge=_points(path, "edge", data["edge"], 2),
        ceiling=ceiling,
    )


def _ceiling(path: Path, data: dict[str, Any]) -> tuple[tuple[float, float], ...]:
    # Rising band starts, each once, let `_ceiling_at` bisect them.
    if "ceiling" not in data:
        raise WorkspaceMapError(f"{path}: a version {MAP_VERSION_CEILING} map needs a 'ceiling'")
    bands = _points(path, "ceiling", data["ceiling"], 2)
    if not bands:
        raise WorkspaceMapError(f"{path}: field 'ceiling' must hold at least one band")
    starts_mm = [start_mm for start_mm, _ in bands]
    for start_mm in starts_mm:
        if start_mm < 0 or start_mm != ceiling_band_start(start_mm):
            raise WorkspaceMapError(
                f"{path}: 'ceiling' band start {start_mm:g} is not a {CEILING_BAND_MM:g} mm"
                " band start"
            )
    if any(later <= earlier for earlier, later in itertools.pairwise(starts_mm)):
        raise WorkspaceMapError(f"{path}: 'ceiling' band starts must rise, each once")
    return bands  # type: ignore[return-value] - _points checked each is a pair


def save_map_file(path: Path, content: MapFile) -> None:
    """Write the map atomically: a temp file in the same folder, then `os.replace`.

    Raises:
        ValueError: a number is not finite, or the ceiling does not match the version (only a
            version 2 map has one, and it must), so the file would not load back.
    """
    if (content.version == MAP_VERSION_CEILING) != bool(content.ceiling):
        raise ValueError(
            f"a version {content.version} map with {len(content.ceiling)} ceiling bands: only"
            f" version {MAP_VERSION_CEILING} has a ceiling, and it needs one"
        )
    data: dict[str, Any] = {
        "version": content.version,
        "recorded": content.recorded,
        "r_deg": content.r_deg,
        "cell_mm": content.cell_mm,
        "margin_mm": content.margin_mm,
        "unmeasured_mm": content.unmeasured_mm,
        "floor": [list(p) for p in content.floor],
        "edge": [list(p) for p in content.edge],
    }
    if content.ceiling:
        data["ceiling"] = [list(band) for band in content.ceiling]
    descriptor, temp_name = tempfile.mkstemp(dir=path.parent, prefix=path.name, suffix=".tmp")
    try:
        with os.fdopen(descriptor, "w", encoding="utf-8") as temp:
            json.dump(data, temp, indent=2, allow_nan=False)  # ValueError: the loader refuses it
        os.replace(temp_name, path)
    except BaseException:
        Path(temp_name).unlink(missing_ok=True)
        raise


def load_workspace_map(path: Path, *, z_max_mm: float) -> "MeasuredWorkspaceMap":
    """Load the map file and build the map; raise `WorkspaceMapError` if it bounds no space.

    A map needs at least 3 floor points and 3 Reach Edge points, so a file the recorder has only
    just started is treated like no map, not as a map that refuses every move.
    """
    content = load_map_file(path)
    if len(content.floor) < _MIN_POINTS or len(content.edge) < _MIN_POINTS:
        raise WorkspaceMapError(
            f"{path}: needs at least {_MIN_POINTS} floor and {_MIN_POINTS} Reach Edge points, "
            f"has {len(content.floor)} and {len(content.edge)}"
        )
    return MeasuredWorkspaceMap(content, z_max_mm=z_max_mm)


class MeasuredWorkspaceMap:
    """The Workspace Map: Floor Surface grid and Reach Edge; the arm's solver caps each move."""

    def __init__(self, content: MapFile, *, z_max_mm: float) -> None:
        """Build the grid from the map file's raw points; Z_MAX is the Bridge's.

        Raises:
            WorkspaceMapError: the cell size would make an unreasonably large grid.
        """
        self._z_max_mm = z_max_mm
        self._cell_mm = content.cell_mm
        self._edge = content.edge
        self._ceiling_starts_mm = [start_mm for start_mm, _ in content.ceiling]
        self._ceiling_tops_mm = [z_mm for _, z_mm in content.ceiling]
        floor = _highest_per_xy(content.floor)
        if len(floor) == 0:
            self._x_axis = self._y_axis = np.empty(0)
            self._heights_mm = np.empty((0, 0))
            self._is_near = self._is_filled = np.empty((0, 0), bool)
            return
        pad_mm = content.unmeasured_mm + content.margin_mm
        corners = np.concatenate([floor[:, :2], np.array(content.edge, float).reshape(-1, 2)])
        low, high = corners.min(axis=0) - pad_mm, corners.max(axis=0) + pad_mm
        counts = np.ceil((high - low) / content.cell_mm).astype(int) + 1
        if counts.prod() > _MAX_SAMPLES:
            raise WorkspaceMapError(
                f"a {content.cell_mm:g} mm cell makes a {counts[0]} x {counts[1]} grid,"
                f" over {_MAX_SAMPLES} samples"
            )
        self._x_axis = low[0] + content.cell_mm * np.arange(counts[0])
        self._y_axis = low[1] + content.cell_mm * np.arange(counts[1])
        surface_mm, distance_mm, is_filled = _sample_surface(
            floor, self._x_axis, self._y_axis, content.cell_mm, content.unmeasured_mm, self._edge
        )
        self._heights_mm = _raise_by_margin(surface_mm, content.margin_mm / content.cell_mm)
        self._is_near = within_coverage_radius(distance_mm, content.unmeasured_mm)
        self._is_filled = is_filled & ~self._is_near

    def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return why the pose is refused (a `REASON_*` string), or None when allowed."""
        if not _inset_inside_reach_edge(self._edge, np.array(x_mm), np.array(y_mm)):
            return REASON_OUTSIDE_EDGE  # NaN lands here too: every comparison with it is False
        floor_mm = self.floor_height(x_mm, y_mm)
        if floor_mm is None:
            return REASON_UNMEASURED
        if not z_mm >= floor_mm - _FLOOR_TOLERANCE_MM:
            return REASON_BELOW_FLOOR
        if self.has_ceiling:
            ceiling_mm = self._ceiling_at(math.hypot(x_mm, y_mm))
            if ceiling_mm is None or not z_mm <= ceiling_mm - CEILING_MARGIN_MM:
                return REASON_ABOVE_CEILING
        if not z_mm <= self._z_max_mm:
            return REASON_ABOVE_Z_MAX
        return None

    @property
    def has_ceiling(self) -> bool:
        """Whether the map carries a Reach Ceiling (a version 2 file)."""
        return bool(self._ceiling_starts_mm)

    def _ceiling_at(self, distance_mm: float) -> float | None:
        # An empty band takes the lower measured neighbour (the safe side); None outside them.
        starts_mm, tops_mm = self._ceiling_starts_mm, self._ceiling_tops_mm
        start_mm = ceiling_band_start(distance_mm)
        if not starts_mm[0] <= start_mm <= starts_mm[-1]:
            return None
        index = bisect.bisect_left(starts_mm, start_mm)
        if starts_mm[index] == start_mm:
            return tops_mm[index]
        return min(tops_mm[index - 1], tops_mm[index])

    def floor_height(self, x_mm: float, y_mm: float) -> float | None:
        """Return the Floor Surface height (mm) at the spot, or None when it has none.

        A spot has one when every sample around it is measured (near) or filled (ADR-0039).
        """
        around = self._samples_around(x_mm, y_mm)
        if around is None or not (self._is_near | self._is_filled)[around].all():
            return None
        return float(self._heights_mm[around].max())

    def coverage(self) -> Coverage:
        """Return the grid, Floor Surface heights, measured and filled masks, Reach Edge."""
        grid_x, grid_y = np.meshgrid(self._x_axis, self._y_axis, indexing="ij")
        is_inside = _inset_inside_reach_edge(self._edge, grid_x, grid_y)
        measured = self._is_near & is_inside
        filled = self._is_filled & is_inside
        return Coverage(
            x_axis=tuple(self._x_axis.tolist()),
            y_axis=tuple(self._y_axis.tolist()),
            heights=tuple(tuple(row) for row in self._heights_mm.tolist()),
            measured=tuple(tuple(row) for row in measured.tolist()),
            edge=self._edge,
            filled=tuple(tuple(row) for row in filled.tolist()),
        )

    def _samples_around(self, x_mm: float, y_mm: float) -> tuple[slice, slice] | None:
        # The samples at the corners of the grid square the pose is in (one, two or four).
        spans = []
        for value, axis in ((x_mm, self._x_axis), (y_mm, self._y_axis)):
            if len(axis) == 0:
                return None
            index = (value - axis[0]) / self._cell_mm
            first, last = math.floor(index), math.ceil(index)
            if first < 0 or last >= len(axis):
                return None
            spans.append(slice(first, last + 1))
        return spans[0], spans[1]


# One triangle of the Floor Surface: three (x, y, z) corners, mm.
Triangle = tuple[tuple[float, float, float], tuple[float, float, float], tuple[float, float, float]]


def floor_triangles(content: MapFile) -> list[Triangle]:
    """Return the triangles the Floor Surface is built from, as three (x, y, z) corners each."""
    floor = _highest_per_xy(content.floor)
    return [
        tuple((float(x), float(y), float(z)) for x, y, z in floor[list(corners)])  # type: ignore[misc]
        for corners in _delaunay(floor[:, :2])
    ]


def _highest_per_xy(floor: tuple[tuple[float, float, float], ...]) -> np.ndarray:
    # A spot touched twice keeps its higher reading; the triangulation needs distinct x, y.
    highest: dict[tuple[float, float], float] = {}
    for x, y, z in floor:
        key = (round(x, 3), round(y, 3))
        highest[key] = max(z, highest.get(key, -math.inf))
    return np.array([(x, y, z) for (x, y), z in highest.items()], float).reshape(-1, 3)


def _circumcircle(
    a: tuple[float, float], b: tuple[float, float], c: tuple[float, float]
) -> tuple[float, float, float]:
    # Centre x, y and squared radius. A flat triangle gets an infinite circle, so the next
    # point always replaces it.
    (ax, ay), (bx, by), (cx, cy) = a, b, c
    divisor = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by))
    if abs(divisor) < 1e-12:
        return 0.0, 0.0, math.inf
    a2, b2, c2 = ax * ax + ay * ay, bx * bx + by * by, cx * cx + cy * cy
    ux = (a2 * (by - cy) + b2 * (cy - ay) + c2 * (ay - by)) / divisor
    uy = (a2 * (cx - bx) + b2 * (ax - cx) + c2 * (bx - ax)) / divisor
    return ux, uy, (ax - ux) ** 2 + (ay - uy) ** 2


def _delaunay(points: np.ndarray) -> list[tuple[int, int, int]]:
    # The Delaunay triangles of distinct (x, y) points, as index triples (Bowyer-Watson).
    count = len(points)
    if count < 3:
        return []
    centre = (points.min(axis=0) + points.max(axis=0)) / 2
    shifted = points - centre  # near the origin: smaller numbers, less rounding
    size_mm = max(float(np.ptp(shifted, axis=0).max()), 1.0) * 100
    vertices = [(float(x), float(y)) for x, y in shifted]
    vertices += [(-2 * size_mm, -size_mm), (2 * size_mm, -size_mm), (0.0, 2 * size_mm)]
    first = (count, count + 1, count + 2)  # the super-triangle holds every point
    triangles = {first: _circumcircle(*(vertices[i] for i in first))}
    for index in range(count):
        px, py = vertices[index]
        bad = [
            corners
            for corners, (ux, uy, radius2) in triangles.items()
            if (px - ux) ** 2 + (py - uy) ** 2 < radius2
        ]
        sides = Counter(tuple(sorted(side)) for a, b, c in bad for side in ((a, b), (b, c), (c, a)))
        for corners in bad:
            del triangles[corners]
        for (a, b), uses in sides.items():
            if uses == 1:  # the hole's outline
                corners = (a, b, index)
                triangles[corners] = _circumcircle(*(vertices[i] for i in corners))
    return [corners for corners in triangles if max(corners) < count]


def _sample_surface(
    floor: np.ndarray,
    x_axis: np.ndarray,
    y_axis: np.ndarray,
    cell_mm: float,
    unmeasured_mm: float,
    loop: tuple[tuple[float, float], ...],
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    # Floor Surface heights (mm) at the samples, each sample's distance (mm) to the nearest floor
    # point, and which samples are filled (inside the Reach Edge loop, no floor point within
    # `unmeasured_mm`, and given a height). Inside the triangles the height is interpolated;
    # outside, a filled sample continues the nearest hull triangle's plane and the rest take the
    # nearest point's height.
    grid_x, grid_y = np.meshgrid(x_axis, y_axis, indexing="ij")
    surface_mm = np.full(grid_x.shape, np.nan)
    triangles = _delaunay(floor[:, :2])
    for corners in triangles:
        (x1, y1, z1), (x2, y2, z2), (x3, y3, z3) = floor[list(corners)]
        determinant = (y2 - y3) * (x1 - x3) + (x3 - x2) * (y1 - y3)
        if abs(determinant) < 1e-9:
            continue  # a flat sliver covers no area
        i0 = np.searchsorted(x_axis, min(x1, x2, x3), side="left")
        i1 = np.searchsorted(x_axis, max(x1, x2, x3), side="right")
        j0 = np.searchsorted(y_axis, min(y1, y2, y3), side="left")
        j1 = np.searchsorted(y_axis, max(y1, y2, y3), side="right")
        px, py = grid_x[i0:i1, j0:j1], grid_y[i0:i1, j0:j1]
        w1 = ((y2 - y3) * (px - x3) + (x3 - x2) * (py - y3)) / determinant
        w2 = ((y3 - y1) * (px - x3) + (x1 - x3) * (py - y3)) / determinant
        w3 = 1 - w1 - w2
        is_inside = (w1 >= -1e-9) & (w2 >= -1e-9) & (w3 >= -1e-9)
        block = surface_mm[i0:i1, j0:j1]
        # fmax: where triangles share an edge the higher (equal up to rounding) value stays
        block[is_inside] = np.fmax(block[is_inside], (w1 * z1 + w2 * z2 + w3 * z3)[is_inside])
    nearest_mm2 = np.full(grid_x.shape, np.inf)
    nearest_z_mm = np.zeros(grid_x.shape)
    for x, y, z in floor:
        distance_mm2 = (grid_x - x) ** 2 + (grid_y - y) ** 2
        is_closer = distance_mm2 < nearest_mm2
        nearest_mm2[is_closer], nearest_z_mm[is_closer] = distance_mm2[is_closer], z
    distance_mm = np.sqrt(nearest_mm2)
    # Filled: inside the loop and not near. Samples the triangles cover are already interpolated.
    is_filled = inside_reach_edge(loop, grid_x, grid_y) & ~within_coverage_radius(
        distance_mm, unmeasured_mm
    )
    is_uncovered = np.isnan(surface_mm) & is_filled
    if is_uncovered.any():
        extended_mm = _extend_hull_plane(
            floor, triangles, grid_x[is_uncovered], grid_y[is_uncovered]
        )
        surface_mm[is_uncovered] = extended_mm
        is_filled[is_uncovered] = ~np.isnan(extended_mm)
    surface_mm = np.where(np.isnan(surface_mm), nearest_z_mm, surface_mm)
    _raise_squares(surface_mm, x_axis, y_axis, cell_mm, _peaks(floor, triangles, cell_mm))
    return surface_mm, distance_mm, is_filled


def _extend_hull_plane(
    floor: np.ndarray, triangles: list[tuple[int, int, int]], x: np.ndarray, y: np.ndarray
) -> np.ndarray:
    # Heights at points beyond the triangles (ADR-0039): the plane of the triangle on the nearest
    # hull side, clamped between that triangle's lowest and highest corner. NaN where there is
    # no triangle with area to continue.
    side_use_counts = Counter(
        tuple(sorted(side)) for a, b, c in triangles for side in ((a, b), (b, c), (c, a))
    )
    best_distance_mm = np.full(x.shape, np.inf)
    heights_mm = np.full(x.shape, np.nan)
    for corners in triangles:
        (x1, y1, z1), (x2, y2, z2), (x3, y3, z3) = floor[list(corners)]
        determinant = (y2 - y3) * (x1 - x3) + (x3 - x2) * (y1 - y3)
        if abs(determinant) < 1e-9:
            continue  # a flat sliver has no plane
        w1 = ((y2 - y3) * (x - x3) + (x3 - x2) * (y - y3)) / determinant
        w2 = ((y3 - y1) * (x - x3) + (x1 - x3) * (y - y3)) / determinant
        plane_mm = np.clip(w1 * z1 + w2 * z2 + (1 - w1 - w2) * z3, min(z1, z2, z3), max(z1, z2, z3))
        for first, second in itertools.combinations(corners, 2):
            if side_use_counts[(min(first, second), max(first, second))] != 1:
                continue  # an inner side: not on the hull
            (ax, ay), (bx, by) = floor[first, :2], floor[second, :2]
            dx, dy = bx - ax, by - ay
            along_fraction = np.clip(
                ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0.0, 1.0
            )
            distance_mm = np.hypot(x - ax - along_fraction * dx, y - ay - along_fraction * dy)
            is_nearer = distance_mm < best_distance_mm
            best_distance_mm[is_nearer], heights_mm[is_nearer] = (
                distance_mm[is_nearer],
                plane_mm[is_nearer],
            )
    return heights_mm


def _peaks(floor: np.ndarray, triangles: list[tuple[int, int, int]], cell_mm: float) -> np.ndarray:
    # Where the triangulated surface can peak between samples: every floor point, and points at
    # most half a cell apart along every triangle side (the surface is linear in between).
    sides = {tuple(sorted(side)) for a, b, c in triangles for side in ((a, b), (b, c), (c, a))}
    marks = [floor]
    for a, b in sides:
        length_mm = math.dist(floor[a, :2], floor[b, :2])
        steps = np.linspace(0.0, 1.0, math.ceil(2 * length_mm / cell_mm) + 1)[:, None]
        marks.append(floor[a] + steps * (floor[b] - floor[a]))
    return np.concatenate(marks)


def _raise_squares(
    surface_mm: np.ndarray,
    x_axis: np.ndarray,
    y_axis: np.ndarray,
    cell_mm: float,
    marks: np.ndarray,
) -> None:
    # Raise the four samples around each mark to at least its height, so the highest of a grid
    # square's four samples is never below the surface anywhere in that square.
    i = np.clip(np.floor((marks[:, 0] - x_axis[0]) / cell_mm).astype(int), 0, len(x_axis) - 2)
    j = np.clip(np.floor((marks[:, 1] - y_axis[0]) / cell_mm).astype(int), 0, len(y_axis) - 2)
    for di in (0, 1):
        for dj in (0, 1):
            np.maximum.at(surface_mm, (i + di, j + dj), marks[:, 2])


def _raise_by_margin(heights_mm: np.ndarray, radius_cells: float) -> np.ndarray:
    # Each sample takes the highest sample within the disc (a max filter).
    reach_cells = math.floor(radius_cells)
    rows, columns = heights_mm.shape
    padded = np.pad(heights_mm, reach_cells, constant_values=-np.inf)
    raised = heights_mm.copy()
    for di in range(-reach_cells, reach_cells + 1):
        for dj in range(-reach_cells, reach_cells + 1):
            if di * di + dj * dj <= radius_cells * radius_cells + 1e-9:
                shifted = padded[
                    reach_cells + di : reach_cells + di + rows,
                    reach_cells + dj : reach_cells + dj + columns,
                ]
                np.maximum(raised, shifted, out=raised)
    return raised


def within_coverage_radius(distance_mm: np.ndarray, radius_mm: float) -> np.ndarray:
    """The map's measured rule: a spot is covered when a floor point lies within `radius_mm`."""
    return distance_mm <= radius_mm


def _inset_inside_reach_edge(
    loop: tuple[tuple[float, float], ...], x: np.ndarray, y: np.ndarray
) -> np.ndarray:
    # Inside the loop and at least EDGE_INSET_MM from every side (a true inset, not a shrink
    # toward the base). NaN is outside the loop, so it stays refused.
    inside = inside_reach_edge(loop, x, y)
    for (x1, y1), (x2, y2) in zip(loop, loop[1:] + loop[:1], strict=True):
        dx, dy = x2 - x1, y2 - y1
        length2 = dx * dx + dy * dy
        along = np.clip(((x - x1) * dx + (y - y1) * dy) / length2, 0.0, 1.0) if length2 else 0.0
        inside &= np.hypot(x - x1 - along * dx, y - y1 - along * dy) >= EDGE_INSET_MM
    return inside


def inside_reach_edge(
    loop: tuple[tuple[float, float], ...], x: np.ndarray, y: np.ndarray
) -> np.ndarray:
    """Whether each (x, y) lies inside the Reach Edge loop (even-odd ray casting)."""
    # A loop of fewer than 3 points holds nothing.
    inside = np.zeros(np.shape(x), bool)
    if len(loop) < _MIN_POINTS:
        return inside
    for (x1, y1), (x2, y2) in zip(loop, loop[1:] + loop[:1], strict=True):
        if y1 == y2:
            continue  # a level side never crosses a level ray
        crosses = (y1 > y) != (y2 > y)
        inside ^= crosses & (x < x1 + (y - y1) * (x2 - x1) / (y2 - y1))
    return inside
