import logging
import subprocess
import sys
from pathlib import Path

import numpy as np
import pytest

pytest.importorskip("matplotlib")

from matplotlib.axes import Axes  # noqa: E402
from matplotlib.figure import Figure  # noqa: E402

from hub.teleop import map_plot  # noqa: E402
from hub.teleop.workspace_map import save_map_file  # noqa: E402
from tests import maps  # noqa: E402

PATCH = ((250.0, -100.0), (350.0, -100.0), (350.0, 100.0), (250.0, 100.0))


def write_map(path: Path, floor: list[tuple[float, ...]] | None = None) -> None:
    save_map_file(path, maps.map_file(floor if floor is not None else maps.box_floor()))


def test_watcher_reports_first_look_then_only_changes(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    write_map(path)
    watcher = map_plot.FileWatcher(path)
    assert watcher.changed() is True
    assert watcher.changed() is False
    write_map(path, maps.table())
    assert watcher.changed() is True
    assert watcher.changed() is False


def test_watcher_sees_a_file_appear_and_disappear(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    watcher = map_plot.FileWatcher(path)
    assert watcher.changed() is True  # first look, file missing
    assert watcher.changed() is False
    write_map(path)
    assert watcher.changed() is True
    path.unlink()
    assert watcher.changed() is True


def test_render_writes_the_png_next_to_the_map(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    fig = Figure()
    assert map_plot.render(path, fig) is True
    png = tmp_path / "rec.png"
    assert png.read_bytes()[:8] == b"\x89PNG\r\n\x1a\n"
    assert len(fig.axes) >= 2  # top view and 3D (plus colorbar)


def test_render_redraws_over_the_old_figure_and_png(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    fig = Figure()
    map_plot.render(path, fig)
    first = (tmp_path / "rec.png").read_bytes()
    write_map(path, maps.table())
    map_plot.render(path, fig)
    assert (tmp_path / "rec.png").read_bytes() != first


def test_unmeasured_cells_come_from_coverage(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    cov = map_plot.load_coverage(path)
    flat = [cell for row in cov.measured for cell in row]
    assert any(flat) and not all(flat)  # the box hole and the far corners are unmeasured


def test_missing_or_short_file_waits_instead_of_crashing(tmp_path: Path) -> None:
    fig = Figure()
    assert map_plot.render(tmp_path / "nope.json", fig) is False
    assert not (tmp_path / "nope.png").exists()
    short = tmp_path / "short.json"
    write_map(short, [(300.0, 0.0, 1.0)])
    assert map_plot.render(short, fig) is False
    assert not (tmp_path / "short.png").exists()
    assert "waiting for a usable map" in fig.get_suptitle()


def test_half_written_file_waits(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    path.write_text('{"version": 1, "flo', "utf-8")
    assert map_plot.render(path, Figure()) is False


def test_the_bridge_does_not_import_matplotlib() -> None:
    code = (
        "import sys, hub.teleop.__main__\n"
        "assert not any(m == 'matplotlib' or m.startswith('matplotlib.') for m in sys.modules)\n"
    )
    result = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True)
    assert result.returncode == 0, result.stderr


def test_record_map_starts_the_plot_in_its_own_process(tmp_path: Path) -> None:
    from hub.teleop.__main__ import start_map_plot

    started: list[list[str]] = []
    path = tmp_path / "map.json"

    start_map_plot(path, popen=started.append, has_matplotlib=lambda: True)

    assert started == [[sys.executable, "-m", "hub.teleop.map_plot", str(path)]]


def test_without_matplotlib_the_bridge_says_how_to_get_the_plot(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    from hub.teleop.__main__ import start_map_plot

    started: list[list[str]] = []
    with caplog.at_level(logging.WARNING):
        start_map_plot(tmp_path / "map.json", popen=started.append, has_matplotlib=lambda: False)

    assert started == []
    assert "pip install -e Dobot[map]" in caplog.text


def test_points_beyond_the_old_reach_band_show_as_allowed(tmp_path: Path) -> None:
    # The plot has no arm: it shows the map rule, the Reach Edge with no band (ADR-0036).
    path = tmp_path / "rec.json"
    far = [(float(x), float(y), maps.TABLE_Z) for x in (390, 400, 410) for y in (-10, 0, 10)]
    write_map(path, maps.table() + far)
    cov = map_plot.load_coverage(path)
    i = cov.x_axis.index(400.0)
    j = cov.y_axis.index(0.0)
    assert cov.measured[i][j] is True
    assert map_plot.load_bridge_workspace_map(path).check(400.0, 0.0, 0.0, 0.0) is None


def test_plot_draws_numbered_suggestions_that_follow_the_file(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    save_map_file(
        path,
        maps.map_file([(280.0, 0.0, 0.0), (300.0, 40.0, 0.0), (300.0, -40.0, 0.0)], edge=PATCH),
    )
    fig = Figure()
    assert map_plot.render(path, fig)
    title = fig.get_suptitle()
    assert "more points" in title and "100 % measured" in title
    marks = [t.get_text() for t in _top_view(fig).texts]
    assert marks and marks[0] == "1"
    full = [(x, y, 0.0) for x in range(240, 361, 15) for y in range(-110, 111, 15)]
    save_map_file(path, maps.map_file(full, edge=PATCH))
    map_plot.render(path, fig)
    assert not _top_view(fig).texts
    assert "nothing left" in fig.get_suptitle()


def _top_view(fig: Figure) -> Axes:
    return next(ax for ax in fig.axes if ax.get_title().startswith("Top view"))


# An edge triangle with a wedge far from the floor points, outside the coverage grid.
WEDGE_EDGE = ((200.0, -200.0), (500.0, -200.0), (200.0, 200.0))
WEDGE_FLOOR = [(x, y, 0.0) for x in (220.0, 240.0, 260.0) for y in (-20.0, 0.0, 20.0)]


def _axes_3d(fig: Figure) -> list[Axes]:
    return [ax for ax in fig.axes if hasattr(ax, "elev")]


def test_3d_is_off_by_default_and_only_the_top_view_is_drawn(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    fig = Figure()
    map_plot.render(path, fig)
    assert not _axes_3d(fig)
    assert _top_view(fig)


def test_the_key_and_the_button_toggle_3d_through_a_real_redraw(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    fig = Figure()
    controls = map_plot.Controls(fig, lambda: map_plot.render(path, fig, controls.is_3d_shown))
    assert controls.is_3d_shown is False
    controls.press_key("x")  # not the 3 key: nothing changes
    assert not fig.axes
    controls.press_key("3")
    assert len(_axes_3d(fig)) == 1 and _top_view(fig)
    map_plot.render(path, fig, controls.is_3d_shown)  # a file change redraws: still 3D
    assert len(_axes_3d(fig)) == 1
    controls.toggle_3d()  # the button
    assert not _axes_3d(fig) and _top_view(fig)


def test_3d_rotation_is_kept_across_redraws(tmp_path: Path) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    fig = Figure()
    map_plot.render(path, fig, is_3d_shown=True)
    _axes_3d(fig)[0].view_init(10.0, 20.0)
    map_plot.render(path, fig, is_3d_shown=True)
    assert (_axes_3d(fig)[0].elev, _axes_3d(fig)[0].azim) == (10.0, 20.0)


def test_no_window_saves_the_top_view_only(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    path = tmp_path / "rec.json"
    write_map(path)
    shown: list[bool] = []
    real_render = map_plot.render

    def spy(path: Path, fig: Figure, is_3d_shown: bool = False) -> bool:
        shown.append(is_3d_shown)
        return real_render(path, fig, is_3d_shown)

    def stop(_seconds: float) -> None:
        raise KeyboardInterrupt  # ends the watch loop after its first pass

    monkeypatch.setattr(map_plot, "render", spy)
    monkeypatch.setattr(map_plot.time, "sleep", stop)
    map_plot.main([str(path), "--no-window"])
    assert shown == [False]
    assert (tmp_path / "rec.png").exists()


def test_a_gap_beyond_the_coverage_grid_is_unmeasured_inside_the_edge_only() -> None:
    content = maps.map_file(WEDGE_FLOOR, edge=WEDGE_EDGE)
    coverage = maps.build(WEDGE_FLOOR, edge=WEDGE_EDGE).coverage()
    assert coverage.x_axis[-1] < 400.0  # the coverage grid stops short of the wedge
    x_mm, y_mm, is_gap, _ = map_plot.unmeasured_gaps(content)

    def at(x: float, y: float) -> bool:
        return bool(is_gap[np.abs(x_mm - x).argmin(), np.abs(y_mm - y).argmin()])

    assert at(400.0, -150.0)  # inside the edge, 150 mm from any floor point, off the grid
    assert not at(240.0, 0.0)  # next to a floor point
    assert not at(400.0, 0.0)  # outside the edge
    assert not at(305.0, 65.0)  # outside the edge, inside the coverage grid


def test_a_flat_reach_edge_does_not_break_the_gap_grid() -> None:
    flat = ((200.0, 0.0), (300.0, 0.0), (400.0, 0.0))
    _, y_mm, is_gap, step_mm = map_plot.unmeasured_gaps(maps.map_file(WEDGE_FLOOR, edge=flat))
    assert len(y_mm) == 1 and step_mm > 0 and not is_gap.any()
