"""Suggests where to mark the next floor points of a Workspace Map (029-07).

`plan_points` reads the map file alone. The gaps are the spots inside the Reach Edge with no
floor point within `unmeasured_mm` (the map's own rule, `within_coverage_radius`). A hexagonal
grid spaced about `unmeasured_mm * sqrt(3)` covers them; grid points that cover no gap are
dropped and leftover gaps (corners the grid misses) get a point each. The points come back in a
back-and-forth walking order, row by row.

Gaps are sampled on a lattice, so coverage is judged with the radius shrunk by the largest
distance from a real spot to its nearest sample: a sample covered at that radius means every
real spot near it is covered at `unmeasured_mm`.
"""

import math

import numpy as np

from hub.teleop.workspace_map import MapFile, inside_reach_edge, within_coverage_radius

_SAMPLES_PER_RADIUS = 6  # gap spots are sampled this many times per `unmeasured_mm`
_BLOCK = 4096  # spots per distance block, to bound memory


def plan_points(content: MapFile) -> list[tuple[float, float]]:
    """Return the suggested (x, y) points, in walking order; empty when nothing is left to do."""
    if len(content.edge) < 3:
        return []
    step_mm = content.unmeasured_mm / _SAMPLES_PER_RADIUS
    # A real spot is at most half a lattice diagonal from a sample.
    radius_mm = content.unmeasured_mm - step_mm * math.sqrt(2) / 2
    gaps = _gaps(content, step_mm, radius_mm)
    if len(gaps) == 0:
        return []
    edge = np.array(content.edge)
    low, high = edge.min(axis=0), edge.max(axis=0)
    row_gap_mm = 1.5 * radius_mm
    grid = np.array(_hex_grid(low, high, row_gap_mm, math.sqrt(3) * radius_mm))
    # Keep a grid point that can be marked (inside the Reach Edge, measured or not) and covers
    # a gap; points outside the edge cannot be reached, their gaps fall to the leftover step.
    grid = grid[inside_reach_edge(content.edge, grid[:, 0], grid[:, 1])]
    chosen = [
        (float(x), float(y))
        for x, y in grid
        if _is_near(gaps, np.array([[x, y]]), radius_mm).any()
    ]
    if chosen:
        gaps = gaps[~_is_near(gaps, np.array(chosen), radius_mm)]
    while len(gaps):  # corners the grid misses: one point on a gap, which covers its neighbours
        chosen.append((float(gaps[0, 0]), float(gaps[0, 1])))
        gaps = gaps[~_is_near(gaps, gaps[:1], radius_mm)]
    return _sweep(chosen, float(low[1]), row_gap_mm)


def _gaps(content: MapFile, step_mm: float, radius_mm: float) -> np.ndarray:
    # Samples inside the Reach Edge (a lattice, plus points along the edge itself so a real spot
    # at the rim still has a sample close by) that no floor point covers.
    edge = np.array(content.edge)
    low, high = edge.min(axis=0), edge.max(axis=0)
    grid_x, grid_y = np.meshgrid(
        np.arange(low[0], high[0] + step_mm, step_mm), np.arange(low[1], high[1] + step_mm, step_mm)
    )
    inside = inside_reach_edge(content.edge, grid_x, grid_y)
    rim = [
        start + (end - start) * t
        for start, end in zip(edge, np.roll(edge, -1, axis=0), strict=True)
        for t in np.linspace(0, 1, max(2, math.ceil(np.linalg.norm(end - start) / step_mm)))
    ]
    spots = np.concatenate([np.stack([grid_x[inside], grid_y[inside]], axis=1), rim])
    if len(content.floor) == 0:
        return spots
    floor = np.array(content.floor)[:, :2]
    return spots[~_is_near(spots, floor, radius_mm)]


def _hex_grid(
    low: np.ndarray, high: np.ndarray, row_gap_mm: float, col_gap_mm: float
) -> list[tuple[float, float]]:
    points = []
    for index, y in enumerate(np.arange(low[1] - row_gap_mm, high[1] + row_gap_mm, row_gap_mm)):
        shift_mm = col_gap_mm / 2 if index % 2 else 0.0
        for x in np.arange(low[0] - col_gap_mm + shift_mm, high[0] + col_gap_mm, col_gap_mm):
            points.append((float(x), float(y)))
    return points


def _is_near(spots: np.ndarray, points: np.ndarray, radius_mm: float) -> np.ndarray:
    # Per spot, whether the nearest of `points` is within the map's coverage radius.
    near = np.zeros(len(spots), bool)
    for start in range(0, len(spots), _BLOCK):
        block = spots[start : start + _BLOCK, None, :] - points[None, :, :]
        nearest_mm = np.sqrt((block**2).sum(axis=2).min(axis=1))
        near[start : start + _BLOCK] = within_coverage_radius(nearest_mm, radius_mm)
    return near


def _row_band(y_mm: float, y0_mm: float, row_gap_mm: float) -> int:
    return round((y_mm - y0_mm) / row_gap_mm)


def _sweep(
    points: list[tuple[float, float]], y0_mm: float, row_gap_mm: float
) -> list[tuple[float, float]]:
    # Rows from low Y; X direction alternates per row. Leftover points join the nearest row.
    bands = sorted({_row_band(y, y0_mm, row_gap_mm) for _, y in points})
    ordered: list[tuple[float, float]] = []
    for count, band in enumerate(bands):
        row = [p for p in points if _row_band(p[1], y0_mm, row_gap_mm) == band]
        ordered += sorted(row, key=lambda p: p[0], reverse=count % 2 == 1)
    return ordered
