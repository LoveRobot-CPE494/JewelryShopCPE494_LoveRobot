import time

import numpy as np

from hub.teleop.map_planner import plan_points
from hub.teleop.workspace_map import MapFile, inside_reach_edge
from tests import maps

# Rows are 1.5 radii apart; the radius is 30 mm less half the diagonal of the 5 mm sample lattice.
ROW_GAP_MM = 1.5 * (30.0 - 5.0 * 2**0.5 / 2)
RECT = ((0.0, 0.0), (200.0, 0.0), (200.0, 150.0), (0.0, 150.0))


def uncovered(content: MapFile, plan: list[tuple[float, float]]) -> int:
    """Count spots of a 1 mm lattice, offset from the planner's, farther than the radius."""
    xs, ys = np.meshgrid(np.arange(0.37, 200, 1.0), np.arange(0.61, 150, 1.0))
    inside = inside_reach_edge(content.edge, xs, ys)
    spots = np.stack([xs[inside], ys[inside]], axis=1)
    have = np.array([p[:2] for p in content.floor] + list(plan)).reshape(-1, 2)
    nearest = np.sqrt(((spots[:, None, :] - have[None, :, :]) ** 2).sum(axis=2)).min(axis=1)
    return int((nearest > content.unmeasured_mm + 1e-9).sum())


def test_plan_plus_existing_points_leave_no_gap() -> None:
    for floor in ([], [(20.0, 20.0, 0.0), (100.0, 70.0, 0.0)], [(190.0, 140.0, 0.0)]):
        content = maps.map_file(floor, edge=RECT)
        plan = plan_points(content)
        assert plan
        assert uncovered(content, plan) == 0


def test_a_grid_point_on_the_rim_of_a_measured_area_still_counts() -> None:
    content = maps.map_file([(100.0, 75.0, 0.0)], edge=RECT)
    assert uncovered(content, plan_points(content)) == 0


def test_every_suggestion_covers_something_unmeasured() -> None:
    content = maps.map_file([(20.0, 20.0, 0.0), (100.0, 70.0, 0.0)], edge=RECT)
    xs, ys = np.meshgrid(np.arange(0.5, 200, 1.0), np.arange(0.5, 150, 1.0))
    spots = np.stack([xs.ravel(), ys.ravel()], axis=1)
    inside = inside_reach_edge(content.edge, xs, ys).ravel()
    floor = np.array([p[:2] for p in content.floor])
    gap = inside & (np.linalg.norm(spots[:, None] - floor[None], axis=2).min(axis=1) > 30.0)
    for x, y in plan_points(content):
        assert (
            np.hypot(spots[gap, 0] - x, spots[gap, 1] - y) <= 33.0
        ).any()  # a few mm of slack: edge samples


def test_fully_measured_map_has_an_empty_plan() -> None:
    full = [(x, y, 0.0) for x in range(0, 201, 20) for y in range(0, 151, 20)]
    assert plan_points(maps.map_file(full, edge=RECT)) == []


def test_no_closed_edge_gives_an_empty_plan() -> None:
    assert plan_points(maps.map_file([(1.0, 1.0, 0.0)], edge=((0.0, 0.0), (9.0, 0.0)))) == []


def test_order_sweeps_rows_back_and_forth() -> None:
    # With floor points and leftover corner points (off the hex rows) in the plan too.
    for floor in ([], [(x, y, 0.0) for x in range(0, 100, 20) for y in range(0, 151, 20)]):
        plan = plan_points(maps.map_file(floor, edge=RECT))
        rows: list[tuple[int, list[float]]] = []
        for x, y in plan:
            band = round(y / ROW_GAP_MM)
            if rows and rows[-1][0] == band:
                rows[-1][1].append(x)
            else:
                rows.append((band, [x]))
        assert [band for band, _ in rows] == sorted({band for band, _ in rows})
        assert len(rows) >= 3
        for index, (_, xs) in enumerate(rows):
            assert xs == sorted(xs, reverse=index % 2 == 1)


def test_planning_a_few_hundred_points_is_fast() -> None:
    rng = np.random.default_rng(1)
    floor = [(float(x), float(y), 0.0) for x, y in rng.uniform(0, 600, (300, 2))]
    edge = ((0.0, 0.0), (600.0, 0.0), (600.0, 600.0), (0.0, 600.0))
    started = time.perf_counter()
    plan_points(maps.map_file(floor, edge=edge))
    assert time.perf_counter() - started < 1.0


def test_dense_half_gets_no_suggestion_deep_inside_it() -> None:
    floor = [(float(x), float(y), 0.0) for x in range(0, 101, 10) for y in range(0, 151, 10)]
    plan = plan_points(maps.map_file(floor, edge=RECT))
    assert plan
    # The measured half reaches x = 130; a suggestion must be within 30 mm of the unmeasured rest.
    assert all(x >= 130.0 - 30.0 - 1e-9 for x, _ in plan)
