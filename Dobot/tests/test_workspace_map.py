import json
import math
import time
from dataclasses import FrozenInstanceError
from pathlib import Path

import numpy as np
import pytest

from hub.teleop.core import MAX_REACH_MM, Z_MAX_MM
from hub.teleop.workspace_map import (
    CEILING_MARGIN_MM,
    EDGE_INSET_MM,
    REASON_ABOVE_CEILING,
    REASON_ABOVE_Z_MAX,
    REASON_BELOW_FLOOR,
    REASON_DRAG_MODE,
    REASON_OUTSIDE_BAND,
    REASON_OUTSIDE_EDGE,
    REASON_UNMEASURED,
    Coverage,
    MapFile,
    MeasuredWorkspaceMap,
    PlaceholderWorkspaceMap,
    WorkspaceMapError,
    _delaunay,
    load_map_file,
    load_workspace_map,
    save_map_file,
)
from tests import maps

GOOD = {
    "version": 1,
    "recorded": "2026-12-04T10:00:00",
    "r_deg": 0.0,
    "cell_mm": 5,
    "margin_mm": 20,
    "unmeasured_mm": 30,
    "floor": [[300, 0, 12.5], [310, 10, 12]],
    "edge": [[225, 0], [0, 225], [-225, 0]],
}


def write(tmp_path: Path, data: object) -> Path:
    path = tmp_path / "map.json"
    path.write_text(data if isinstance(data, str) else json.dumps(data), "utf-8")
    return path


def test_load_reads_a_version_1_file(tmp_path: Path) -> None:
    loaded = load_map_file(write(tmp_path, GOOD))
    assert loaded.version == 1
    assert loaded.recorded == "2026-12-04T10:00:00"
    assert loaded.floor == ((300.0, 0.0, 12.5), (310.0, 10.0, 12.0))
    assert loaded.edge == ((225.0, 0.0), (0.0, 225.0), (-225.0, 0.0))
    sizes = (loaded.cell_mm, loaded.margin_mm, loaded.unmeasured_mm)
    assert sizes == (5.0, 20.0, 30.0) and all(type(s) is float for s in sizes)
    with pytest.raises(FrozenInstanceError):
        loaded.r_deg = 1.0  # type: ignore[misc]


def test_round_trip(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    original = load_map_file(write(tmp_path, GOOD))
    save_map_file(path, original)
    assert load_map_file(path) == original
    assert [p.name for p in tmp_path.iterdir()] == ["map.json"]  # no temp file left


def test_empty_floor_and_edge_are_valid(tmp_path: Path) -> None:
    empty = {**GOOD, "floor": [], "edge": []}
    loaded = load_map_file(write(tmp_path, empty))
    assert loaded.floor == () and loaded.edge == ()


def test_save_replaces_an_existing_file(tmp_path: Path) -> None:
    path = write(tmp_path, GOOD)
    save_map_file(path, MapFile(1, "2027-01-01T00:00:00", 0.0, 5, 20, 30, (), ()))
    assert load_map_file(path).recorded == "2027-01-01T00:00:00"


def test_save_failure_keeps_old_file_and_removes_temp(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    path = write(tmp_path, GOOD)
    before = path.read_text("utf-8")

    def boom(*_: object) -> None:
        raise OSError("disk full")

    monkeypatch.setattr("hub.teleop.workspace_map.os.replace", boom)
    with pytest.raises(OSError, match="disk full"):
        save_map_file(path, load_map_file(path))
    assert path.read_text("utf-8") == before
    assert [p.name for p in tmp_path.iterdir()] == ["map.json"]


def test_missing_file(tmp_path: Path) -> None:
    with pytest.raises(WorkspaceMapError, match=r"nope\.json.*not found"):
        load_map_file(tmp_path / "nope.json")


def test_bad_json(tmp_path: Path) -> None:
    with pytest.raises(WorkspaceMapError, match=r"map\.json.*not valid JSON"):
        load_map_file(write(tmp_path, "{oops"))


def test_top_level_not_an_object(tmp_path: Path) -> None:
    with pytest.raises(WorkspaceMapError, match="JSON object"):
        load_map_file(write(tmp_path, [1, 2]))


@pytest.mark.parametrize(
    "field",
    ["version", "recorded", "r_deg", "cell_mm", "margin_mm", "unmeasured_mm", "floor", "edge"],
)
def test_missing_field(tmp_path: Path, field: str) -> None:
    data = {k: v for k, v in GOOD.items() if k != field}
    with pytest.raises(WorkspaceMapError, match=f"missing field.*{field}"):
        load_map_file(write(tmp_path, data))


@pytest.mark.parametrize(
    ("field", "value"),
    [
        ("recorded", 5),
        ("r_deg", "0"),
        ("r_deg", True),
        ("cell_mm", True),
        ("margin_mm", None),
        ("unmeasured_mm", "30"),
        ("floor", "x"),
        ("floor", [[1, 2]]),
        ("floor", [[1, 2, "3"]]),
        ("floor", [[1, 2, True]]),
        ("edge", [[1, 2, 3]]),
        ("edge", [[1, "2"]]),
        ("edge", {"a": 1}),
    ],
)
def test_wrong_type(tmp_path: Path, field: str, value: object) -> None:
    with pytest.raises(WorkspaceMapError, match=field):
        load_map_file(write(tmp_path, {**GOOD, field: value}))


@pytest.mark.parametrize(
    ("field", "value"),
    [
        ("r_deg", "NaN"),
        ("cell_mm", "Infinity"),
        ("floor", "[[1, 2, NaN]]"),
        ("edge", "[[-Infinity, 2]]"),
    ],
)
def test_non_finite_number(tmp_path: Path, field: str, value: str) -> None:
    text = json.dumps({**GOOD, field: "@"}).replace('"@"', value)
    with pytest.raises(WorkspaceMapError, match=field):
        load_map_file(write(tmp_path, text))


@pytest.mark.parametrize("field", ["cell_mm", "margin_mm", "unmeasured_mm"])
@pytest.mark.parametrize("value", [0, -5])
def test_sizes_must_be_positive(tmp_path: Path, field: str, value: int) -> None:
    with pytest.raises(WorkspaceMapError, match=f"{field}.*positive"):
        load_map_file(write(tmp_path, {**GOOD, field: value}))


def test_not_utf8(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    path.write_bytes(b"\xff\xfe{")
    with pytest.raises(WorkspaceMapError, match=r"map\.json.*cannot read"):
        load_map_file(path)


def test_save_refuses_a_non_finite_number(tmp_path: Path) -> None:
    bad = MapFile(1, "2027-01-01T00:00:00", float("nan"), 5.0, 20.0, 30.0, (), ())
    with pytest.raises(ValueError):
        save_map_file(tmp_path / "map.json", bad)
    assert list(tmp_path.iterdir()) == []


@pytest.mark.parametrize("version", [3, 0, "1", True])
def test_unknown_version(tmp_path: Path, version: object) -> None:
    with pytest.raises(WorkspaceMapError, match="version"):
        load_map_file(write(tmp_path, {**GOOD, "version": version}))


GOOD_V2 = {**GOOD, "version": 2, "ceiling": [[188, 41.5], [190, 60], [196, 188]]}


def test_a_version_1_file_has_no_ceiling(tmp_path: Path) -> None:
    assert load_map_file(write(tmp_path, GOOD)).ceiling == ()


def test_a_version_2_file_round_trips_with_its_ceiling(tmp_path: Path) -> None:
    loaded = load_map_file(write(tmp_path, GOOD_V2))
    assert loaded.version == 2
    assert loaded.ceiling == ((188.0, 41.5), (190.0, 60.0), (196.0, 188.0))
    path = tmp_path / "again.json"
    save_map_file(path, loaded)
    assert load_map_file(path) == loaded
    assert json.loads(path.read_text("utf-8"))["ceiling"] == GOOD_V2["ceiling"]


@pytest.mark.parametrize(
    "ceiling",
    [
        None,  # missing
        [],
        "x",
        [[188, 41.5, 3]],
        [[188, True]],
        [[189, 41.5]],  # not a band start
        [[-2, 41.5]],
        [[190, 41.5], [188, 60]],  # out of order
        [[188, 41.5], [188, 60]],  # twice
    ],
)
def test_a_bad_ceiling_is_refused(tmp_path: Path, ceiling: object) -> None:
    data = {**GOOD_V2, "ceiling": ceiling}
    if ceiling is None:
        del data["ceiling"]
    with pytest.raises(WorkspaceMapError, match="ceiling"):
        load_map_file(write(tmp_path, data))


def test_save_refuses_a_ceiling_its_version_cannot_hold(tmp_path: Path) -> None:
    version_1_with_ceiling = MapFile(1, "T", 0.0, 5, 20, 30, (), (), ((188.0, 41.5),))
    version_2_without = MapFile(2, "T", 0.0, 5, 20, 30, (), ())
    for bad in (version_1_with_ceiling, version_2_without):
        with pytest.raises(ValueError, match="ceiling"):
            save_map_file(tmp_path / "map.json", bad)
    assert list(tmp_path.iterdir()) == []


# Rising near the base, falling far out, an empty band between 242 and 300, none past 360.
CEILING = ((240.0, 0.0), (242.0, 30.0), (300.0, 40.0), (304.0, 20.0), (360.0, 0.0))


def ceiling_map() -> MeasuredWorkspaceMap:
    return maps.build(maps.table(), ceiling=CEILING)


@pytest.mark.parametrize(
    ("x", "highest_z"),
    [
        (240.5, 0.0 - CEILING_MARGIN_MM),  # near-base side
        (243.0, 30.0 - CEILING_MARGIN_MM),
        (301.9, 40.0 - CEILING_MARGIN_MM),
        (361.0, 0.0 - CEILING_MARGIN_MM),  # far side
    ],
)
def test_the_ceiling_minus_its_margin_is_the_highest_z(x: float, highest_z: float) -> None:
    assert ceiling_map().check(x, 0.0, highest_z, 0.0) is None
    assert ceiling_map().check(x, 0.0, highest_z + 0.1, 0.0) == REASON_ABOVE_CEILING


@pytest.mark.parametrize(("x", "lower_mm"), [(270.0, 30.0), (303.0, 20.0)])
def test_an_empty_band_takes_the_lower_neighbour(x: float, lower_mm: float) -> None:
    assert ceiling_map().check(x, 0.0, lower_mm - CEILING_MARGIN_MM, 0.0) is None
    assert ceiling_map().check(x, 0.0, lower_mm - CEILING_MARGIN_MM + 0.1, 0.0) == (
        REASON_ABOVE_CEILING
    )


@pytest.mark.parametrize("x", [239.9, 362.0, 375.0])
def test_a_distance_outside_the_measured_bands_is_refused(x: float) -> None:
    assert ceiling_map().check(x, 0.0, maps.TABLE_Z, 0.0) == REASON_ABOVE_CEILING


def test_the_angle_around_the_base_is_ignored() -> None:
    x, y = 290.0, math.sqrt(301.0**2 - 290.0**2)  # 301 mm from the base, like (301, 0)
    assert ceiling_map().check(x, y, 35.0, 0.0) is None
    assert ceiling_map().check(x, y, 35.1, 0.0) == REASON_ABOVE_CEILING


def test_the_ceiling_comes_after_the_floor_in_the_refusal_order() -> None:
    assert ceiling_map().check(375.0, 0.0, maps.TABLE_Z - 1, 0.0) == REASON_BELOW_FLOOR
    assert ceiling_map().check(300.0, 0.0, Z_MAX_MM + 1, 0.0) == REASON_ABOVE_CEILING


def test_with_no_ceiling_only_z_max_caps_the_height() -> None:
    flat = maps.build(maps.table())
    assert not flat.has_ceiling and ceiling_map().has_ceiling
    assert flat.check(375.0, 0.0, Z_MAX_MM, 0.0) is None


def test_placeholder_allows_everything_and_covers_nothing() -> None:
    placeholder = PlaceholderWorkspaceMap()
    assert placeholder.check(0.0, 0.0, -999.0, 0.0) is None
    assert placeholder.check(1e6, 1e6, 1e6, 500.0) is None
    assert placeholder.coverage() == Coverage((), (), (), (), ())


def test_reason_strings_are_fixed() -> None:
    assert REASON_OUTSIDE_EDGE == "outside Reach Edge"
    assert REASON_OUTSIDE_BAND == "outside reach band"
    assert REASON_UNMEASURED == "unmeasured"
    assert REASON_BELOW_FLOOR == "below Floor Surface"
    assert REASON_ABOVE_Z_MAX == "above Z_MAX"
    assert REASON_DRAG_MODE == "drag mode"


# The real map (029-02): Floor Surface and Reach Edge; no reach band (ADR-0036).

SMALL_EDGE = ((250.0, -50.0), (350.0, -50.0), (350.0, 50.0), (250.0, 50.0))


def test_flat_table_allows_exactly_table_height_and_refuses_below() -> None:
    flat = maps.build(maps.table())
    assert flat.check(300.0, 0.0, maps.TABLE_Z, 0.0) is None
    assert flat.check(300.0, 0.0, maps.TABLE_Z - 1, 0.0) == REASON_BELOW_FLOOR


def test_box_refuses_just_below_its_top_and_allows_its_top() -> None:
    box = maps.box_map()
    assert box.check(300.0, 0.0, maps.BOX_TOP - 1, 0.0) == REASON_BELOW_FLOOR
    assert box.check(300.0, 0.0, maps.BOX_TOP, 0.0) is None


@pytest.mark.parametrize(("x", "y"), [(280.0, 0.0), (270.0, 0.0), (260.0, 0.0), (300.0, 40.0)])
def test_box_refuses_table_height_up_to_20_mm_beside_it(x: float, y: float) -> None:
    assert maps.box_map().check(x, y, maps.TABLE_Z, 0.0) == REASON_BELOW_FLOOR


@pytest.mark.parametrize(("x", "y"), [(235.0, 0.0), (300.0, 65.0), (365.0, 0.0)])
def test_box_allows_table_height_clear_of_its_margin(x: float, y: float) -> None:
    assert maps.box_map().check(x, y, maps.TABLE_Z, 0.0) is None


@pytest.mark.parametrize(("x", "y"), [(280.0, 0.0), (260.0, 0.0), (300.0, 40.0), (340.0, 0.0)])
def test_a_touch_a_little_inside_the_box_edge_still_refuses_the_edge_and_margin(
    x: float, y: float
) -> None:
    box = maps.box_map(inset_mm=3.0)
    assert box.check(x, y, maps.TABLE_Z, 0.0) == REASON_BELOW_FLOOR
    assert box.check(280.0, 0.0, maps.BOX_TOP - 5, 0.0) == REASON_BELOW_FLOOR


def test_a_cell_more_than_30_mm_from_any_floor_point_is_filled_not_refused() -> None:
    # ADR-0039: inside the Reach Edge such a cell takes the surface continued from the table.
    flat = maps.build(maps.table())  # y reaches 100
    for y_mm in (125.0, 140.0, 250.0):  # 25 mm away (measured), 40 mm and 150 mm away (filled)
        assert flat.check(300.0, y_mm, maps.TABLE_Z, 0.0) is None
        assert flat.check(300.0, y_mm, maps.TABLE_Z - 1, 0.0) == REASON_BELOW_FLOOR
    assert flat.check(100.0, 250.0, maps.TABLE_Z, 0.0) is None  # off the old grid, in the edge
    assert flat.check(100.0, 600.0, maps.TABLE_Z, 0.0) == REASON_OUTSIDE_EDGE  # past the edge


def test_a_map_with_no_triangle_to_continue_still_refuses_far_cells_as_unmeasured() -> None:
    line = maps.build([(260.0, 0.0, -20.0), (300.0, 0.0, -20.0), (340.0, 0.0, -20.0)])
    assert line.check(300.0, 10.0, -20.0, 0.0) is None  # near a floor point
    assert line.check(300.0, 100.0, -20.0, 0.0) == REASON_UNMEASURED
    assert not any(cell for row in line.coverage().filled for cell in row)


def test_a_hole_inside_the_floor_points_is_interpolated() -> None:
    # A plane z = 0.1 x over x 220-380; no points in x 260-340, wider than 30 mm each side.
    plane = [(x, y, 0.1 * x) for x, y, _ in maps.table() if not 260 < x < 340]
    sloped = maps.build(plane, margin_mm=5.0)
    cover = sloped.coverage()
    i, j = cover.x_axis.index(300.0), cover.y_axis.index(0.0)
    assert cover.filled[i][j] and not cover.measured[i][j]
    assert cover.heights[i][j] == pytest.approx(30.0, abs=1.0)  # raised at most 0.5 by margin
    assert sloped.check(300.0, 0.0, 32.0, 0.0) is None
    assert sloped.check(300.0, 0.0, 28.0, 0.0) == REASON_BELOW_FLOOR


WEDGE_EDGE = ((220.0, -80.0), (480.0, -80.0), (480.0, 80.0), (220.0, 80.0))  # 100 mm past x 380


def test_a_wedge_beyond_the_outermost_points_continues_the_surface() -> None:
    flat = maps.build(maps.table(), edge=WEDGE_EDGE)
    cover = flat.coverage()
    i, j = cover.x_axis.index(450.0), cover.y_axis.index(0.0)
    assert cover.filled[i][j] and not cover.measured[i][j]  # 70 mm past the last point
    assert flat.check(450.0, 0.0, maps.TABLE_Z, 0.0) is None
    assert flat.check(450.0, 0.0, maps.TABLE_Z - 1, 0.0) == REASON_BELOW_FLOOR
    assert flat.check(495.0, 0.0, maps.TABLE_Z, 0.0) == REASON_OUTSIDE_EDGE  # edge unchanged


@pytest.mark.parametrize(
    ("slope", "far_z"),
    [(0.5, -10.0), (-0.5, -90.0)],  # the height at x 380, the outermost points
)
def test_a_steep_slope_is_clamped_to_the_triangle_it_continues(slope: float, far_z: float) -> None:
    # The plane would reach +35 (or -135) at x 470; the fill stays at the hull triangle's corner.
    steep = [(x, y, far_z + slope * (x - 380.0)) for x, y, _ in maps.table()]
    sloped = maps.build(steep, edge=WEDGE_EDGE)
    assert sloped.floor_height(470.0, 0.0) == pytest.approx(far_z, abs=1e-6)
    assert sloped.check(470.0, 0.0, far_z, 0.0) is None
    assert sloped.check(470.0, 0.0, far_z - 1.0, 0.0) == REASON_BELOW_FLOOR


def test_the_map_has_no_reach_band_the_reach_edge_is_the_limit() -> None:
    # ADR-0036: the Bridge applies the band itself only when the arm's solver check is off.
    flat = maps.build(maps.table() + [(400.0, 0.0, maps.TABLE_Z)])
    assert flat.check(400.0, 0.0, 0.0, 0.0) is None
    assert MAX_REACH_MM < 400.0


def test_a_pose_outside_the_reach_edge_is_refused() -> None:
    small = maps.build(maps.table(), edge=SMALL_EDGE)
    assert small.check(300.0, 0.0, 0.0, 0.0) is None
    assert small.check(360.0, 0.0, 0.0, 0.0) == REASON_OUTSIDE_EDGE
    assert small.check(300.0, 60.0, 0.0, 0.0) == REASON_OUTSIDE_EDGE


@pytest.mark.parametrize(
    ("x", "y"),
    [
        (341.0, 0.0),  # far side, 9 mm in
        (259.0, 0.0),  # near-base side, 9 mm in: an inset, not a shrink toward the base
        (300.0, 45.0),  # a side across the base's direction
        (349.9, 49.9),  # a corner
    ],
)
def test_a_pose_inside_the_loop_but_within_10_mm_of_the_reach_edge_is_refused(
    x: float, y: float
) -> None:
    # ADR-0037: the edge was recorded at the arm's hard limit; keep EDGE_INSET_MM inside it.
    assert EDGE_INSET_MM == 10.0  # the 9 mm / 10 mm poses here assume this value
    small = maps.build(maps.table(), edge=SMALL_EDGE)
    assert small.check(x, y, 0.0, 0.0) == REASON_OUTSIDE_EDGE


@pytest.mark.parametrize(("x", "y"), [(340.0, 0.0), (260.0, 0.0), (300.0, 40.0), (340.0, 40.0)])
def test_a_pose_exactly_10_mm_inside_the_reach_edge_is_allowed(x: float, y: float) -> None:
    small = maps.build(maps.table(), edge=SMALL_EDGE)
    assert small.check(x, y, 0.0, 0.0) is None


def test_coverage_greys_out_cells_within_10_mm_of_the_reach_edge() -> None:
    cover = maps.build(maps.table(), edge=SMALL_EDGE).coverage()
    j = cover.y_axis.index(0.0)
    assert cover.measured[cover.x_axis.index(340.0)][j]
    assert not cover.measured[cover.x_axis.index(345.0)][j]
    assert cover.measured[cover.x_axis.index(260.0)][j]
    assert not cover.measured[cover.x_axis.index(255.0)][j]


def test_above_z_max_is_refused() -> None:
    flat = maps.build(maps.table())
    assert flat.check(300.0, 0.0, Z_MAX_MM, 0.0) is None
    assert flat.check(300.0, 0.0, Z_MAX_MM + 0.1, 0.0) == REASON_ABOVE_Z_MAX


def test_reasons_come_in_a_fixed_order() -> None:
    below = maps.TABLE_Z - 1
    small = maps.build(maps.table(), edge=SMALL_EDGE)
    assert small.check(360.0, 0.0, below, 0.0) == REASON_OUTSIDE_EDGE
    line = maps.build([(260.0, 0.0, -20.0), (300.0, 0.0, -20.0), (340.0, 0.0, -20.0)])
    assert line.check(300.0, 140.0, below, 0.0) == REASON_UNMEASURED  # nothing to fill it from
    assert line.check(300.0, 0.0, below, 0.0) == REASON_BELOW_FLOOR


def test_non_finite_pose_is_refused() -> None:
    flat = maps.build(maps.table())
    for pose in ((math.nan, 0.0, 0.0), (300.0, math.nan, 0.0), (300.0, 0.0, math.nan)):
        assert flat.check(*pose, 0.0) is not None


def test_empty_map_refuses_everything_and_covers_nothing() -> None:
    empty = maps.build([], edge=())
    assert empty.check(300.0, 0.0, 0.0, 0.0) == REASON_OUTSIDE_EDGE
    assert maps.build([]).check(300.0, 0.0, 0.0, 0.0) == REASON_UNMEASURED
    assert empty.coverage() == Coverage((), (), (), (), ())


def test_coverage_gives_heights_and_measured_mask_as_plain_tuples() -> None:
    cover = maps.box_map().coverage()
    assert cover.edge == maps.BIG_EDGE
    assert len(cover.heights) == len(cover.measured) == len(cover.x_axis)
    assert all(len(row) == len(cover.y_axis) for row in cover.heights + cover.measured)
    assert type(cover.x_axis[0]) is float and type(cover.heights[0][0]) is float
    assert type(cover.measured[0][0]) is bool
    i, j = cover.x_axis.index(300.0), cover.y_axis.index(0.0)
    assert cover.heights[i][j] == maps.BOX_TOP and cover.measured[i][j]
    i, j = cover.x_axis.index(230.0), cover.y_axis.index(80.0)
    assert cover.heights[i][j] == pytest.approx(maps.TABLE_Z) and cover.measured[i][j]
    assert not cover.measured[0][0]  # the grid corner is beyond 30 mm of any point


def test_coverage_greys_out_cells_outside_the_reach_edge() -> None:
    cover = maps.build(maps.table(), edge=SMALL_EDGE).coverage()
    i = cover.x_axis.index(300.0)
    assert cover.measured[i][cover.y_axis.index(0.0)]
    assert not cover.measured[i][cover.y_axis.index(80.0)]


def test_triangulation_tiles_the_hull_without_gaps_or_overlaps() -> None:
    # A regular grid is the hard case: every square's four corners share one circle.
    grid = np.array([(x, y) for x in range(0, 100, 10) for y in range(0, 60, 10)], float)
    triangles = _delaunay(grid)

    def area_of(a: int, b: int, c: int) -> float:
        (ux, uy), (vx, vy) = grid[b] - grid[a], grid[c] - grid[a]
        return abs(ux * vy - uy * vx) / 2

    area = sum(area_of(*corners) for corners in triangles)
    assert area == pytest.approx(90.0 * 50.0)
    assert len(triangles) == 2 * len(grid) - 2 - 28  # 28 points lie on the hull


def test_triangulation_of_scattered_points_is_delaunay() -> None:
    points = np.random.default_rng(7).uniform(0, 300, size=(150, 2))
    triangles = _delaunay(points)
    assert len(triangles) > len(points)
    for a, b, c in triangles:
        (ax, ay), (bx, by), (cx, cy) = points[a], points[b], points[c]
        d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by))
        a2, b2, c2 = ax**2 + ay**2, bx**2 + by**2, cx**2 + cy**2
        ux = (a2 * (by - cy) + b2 * (cy - ay) + c2 * (ay - by)) / d
        uy = (a2 * (cx - bx) + b2 * (ax - cx) + c2 * (bx - ax)) / d
        radius = math.hypot(ax - ux, ay - uy)
        assert (np.hypot(points[:, 0] - ux, points[:, 1] - uy) > radius - 1e-6).all()


def test_building_the_grid_for_300_points_takes_well_under_a_second() -> None:
    rng = np.random.default_rng(1)
    points = rng.uniform((0, -400, -30), (400, 400, 60), size=(300, 3))
    floor = [(float(x), float(y), float(z)) for x, y, z in points]
    start = time.perf_counter()
    maps.build(floor)
    elapsed_s = time.perf_counter() - start
    assert elapsed_s < 0.5, f"built in {elapsed_s:.3f} s"


def test_load_workspace_map_builds_from_the_file(tmp_path: Path) -> None:
    data = {**GOOD, "floor": maps.table(), "edge": maps.BIG_EDGE}
    workspace_map = load_workspace_map(
        write(tmp_path, data),
        z_max_mm=Z_MAX_MM,
    )
    assert workspace_map.check(300.0, 0.0, maps.TABLE_Z, 0.0) is None


@pytest.mark.parametrize(
    ("floor", "edge"), [([], [[0, 0], [1, 0], [0, 1]]), ([[1, 2, 3]] * 3, [[0, 0], [1, 0]])]
)
def test_load_workspace_map_refuses_too_few_points(tmp_path: Path, floor: list, edge: list) -> None:
    with pytest.raises(WorkspaceMapError, match="at least 3"):
        load_workspace_map(
            write(tmp_path, {**GOOD, "floor": floor, "edge": edge}),
            z_max_mm=Z_MAX_MM,
        )


def test_a_touch_between_grid_samples_still_counts_at_its_full_height() -> None:
    touched = maps.build(maps.table() + [(302.5, 2.5, 40.0)])
    assert touched.check(302.5, 2.5, 39.0, 0.0) == REASON_BELOW_FLOOR
    assert touched.check(302.5, 17.5, 30.0, 0.0) == REASON_BELOW_FLOOR  # 15 mm beside
    assert touched.check(302.5, 22.5, 39.0, 0.0) == REASON_BELOW_FLOOR  # 20 mm beside
    coarse = maps.build(maps.table() + [(300.0, 0.0, 40.0)], cell_mm=7.0)
    assert coarse.check(317.0, 0.0, 35.0, 0.0) == REASON_BELOW_FLOOR


def test_a_ridge_between_touched_points_and_grid_samples_still_counts() -> None:
    # A roof: its ridge runs along y = 17.5, between the y = 15 and 20 mm sample rows, and
    # slopes down to both sides, so no sample sits on it.
    roof = [(280.0, 17.5, 40.0), (320.0, 17.5, 40.0), (300.0, 60.0, -20.0), (300.0, -25.0, -20.0)]
    ridge = maps.build(roof, margin_mm=0.0)
    assert ridge.check(300.0, 17.5, 39.0, 0.0) == REASON_BELOW_FLOOR
    assert ridge.check(300.0, 17.5, 40.0, 0.0) is None


def test_a_cell_size_that_makes_a_huge_grid_is_a_bad_map() -> None:
    with pytest.raises(WorkspaceMapError, match="grid"):
        maps.build(maps.table(), cell_mm=0.01)


def test_repeated_and_collinear_points_still_build() -> None:
    repeated = maps.build([(300.0, 0.0, -20.0), (300.0, 0.0, -10.0), (300.0, 0.0, -20.0)])
    assert repeated.check(300.0, 0.0, -10.0, 0.0) is None  # a spot touched twice keeps the higher
    assert repeated.check(300.0, 0.0, -11.0, 0.0) == REASON_BELOW_FLOOR
    line = maps.build([(260.0, 0.0, -20.0), (300.0, 0.0, -20.0), (340.0, 0.0, -20.0)])
    assert line.check(300.0, 10.0, -20.0, 0.0) is None


def test_floor_height_is_the_height_check_uses_and_none_when_unmeasured() -> None:
    workspace_map = maps.box_map()
    assert workspace_map.floor_height(300.0, 0.0) == maps.BOX_TOP
    assert workspace_map.floor_height(5000.0, 0.0) is None
