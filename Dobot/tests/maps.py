"""Workspace Maps for tests: a table with one box on it, in arm coordinates (mm)."""

from collections.abc import Sequence

from hub.teleop.core import Z_MAX_MM
from hub.teleop.workspace_map import MapFile, MeasuredWorkspaceMap

TABLE_Z = -20.0  # below Z_MIN_MM on purpose: the Floor Surface replaces the estimated Z floor
BOX_TOP = 40.0
BOX = (280.0, 320.0, -20.0, 20.0)  # x_min, x_max, y_min, y_max of the real box
BIG_EDGE = ((0.0, -500.0), (600.0, -500.0), (600.0, 500.0), (0.0, 500.0))


def table(skip: tuple[float, float, float, float] | None = None) -> list[tuple[float, ...]]:
    """Table points every 10 mm over x 220-380, y -100-100, less those strictly inside `skip`."""
    return [
        (float(x), float(y), TABLE_Z)
        for x in range(220, 381, 10)
        for y in range(-100, 101, 10)
        if skip is None or not (skip[0] < x < skip[1] and skip[2] < y < skip[3])
    ]


def box_corners(inset_mm: float = 0.0) -> list[tuple[float, ...]]:
    """The box's four top corners, touched `inset_mm` inside its real edge."""
    x0, x1, y0, y1 = BOX
    return [
        (x + sx * inset_mm, y + sy * inset_mm, BOX_TOP)
        for x, sx in ((x0, 1), (x1, -1))
        for y, sy in ((y0, 1), (y1, -1))
    ]


def map_file(
    floor: Sequence[tuple[float, ...]],
    edge: Sequence[tuple[float, float]] = BIG_EDGE,
    cell_mm: float = 5.0,
    margin_mm: float = 20.0,
    unmeasured_mm: float = 30.0,
    ceiling: Sequence[tuple[float, float]] = (),
) -> MapFile:
    """A map file's content with ADR-0034's starting sizes; a `ceiling` makes it version 2."""
    return MapFile(
        version=2 if ceiling else 1,
        recorded="2026-12-04T10:00:00",
        r_deg=0.0,
        cell_mm=cell_mm,
        margin_mm=margin_mm,
        unmeasured_mm=unmeasured_mm,
        floor=tuple(floor),
        edge=tuple(edge),
        ceiling=tuple(ceiling),
    )


def build(
    floor: Sequence[tuple[float, ...]],
    edge: Sequence[tuple[float, float]] = BIG_EDGE,
    cell_mm: float = 5.0,
    margin_mm: float = 20.0,
    unmeasured_mm: float = 30.0,
    ceiling: Sequence[tuple[float, float]] = (),
) -> MeasuredWorkspaceMap:
    """Build a map with the Bridge's own Z_MAX."""
    content = map_file(floor, edge, cell_mm, margin_mm, unmeasured_mm, ceiling)
    return MeasuredWorkspaceMap(content, z_max_mm=Z_MAX_MM)


def box_floor(inset_mm: float = 0.0) -> list[tuple[float, ...]]:
    """A table with the box on it; the table is touched up to 10 mm from the box's sides."""
    x0, x1, y0, y1 = BOX
    return table(skip=(x0 - 10, x1 + 10, y0 - 10, y1 + 10)) + box_corners(inset_mm)


def box_map(inset_mm: float = 0.0) -> MeasuredWorkspaceMap:
    """The map of `box_floor` inside a Reach Edge bigger than the table."""
    return build(box_floor(inset_mm))
