"""Coverage plot: draws a Workspace Map file and redraws when the file changes (ADR-0034).

    python -m hub.teleop.map_plot FILE              # a window, plus FILE's .png on each redraw
    python -m hub.teleop.map_plot FILE --no-window  # the top view as PNG only, for SSH

The window opens with the top view; the "3D on/off" button or the `3` key adds the 3D Floor
Surface, and the PNG follows. Needs matplotlib (`pip install -e .[map]`); nothing else in the
hub imports it. It runs beside `--record-map` and only reads the file. Grey comes from one
mask: every spot inside the Reach Edge with no floor point within `unmeasured_mm`, also beyond
`coverage()`'s grid; outside the Reach Edge stays plain. Numbered X marks are the suggested
next floor points (`map_planner`), recomputed on each redraw.
"""

import argparse
import logging
import time
from collections.abc import Callable, Sequence
from pathlib import Path

import numpy as np

try:
    from matplotlib.colors import ListedColormap
    from matplotlib.figure import Figure
    from matplotlib.widgets import Button
except ImportError as error:  # the optional `map` extra
    raise SystemExit("the coverage plot needs matplotlib: pip install -e Dobot[map]") from error

from hub.teleop.core import load_bridge_workspace_map
from hub.teleop.map_planner import plan_points
from hub.teleop.workspace_map import (
    Coverage,
    MapFile,
    WorkspaceMapError,
    inside_reach_edge,
    load_map_file,
    within_coverage_radius,
)

logger = logging.getLogger("hub.teleop.map_plot")

POLL_S = 0.5
_DEFAULT_VIEW = (35.0, -120.0)  # 3D elevation and azimuth
_GAP_GREY = "0.7"  # the unmeasured shade
_GAP_CELLS = 150  # the gap image has at most this many cells along its longer side


class Controls:
    """The "3D on/off" button and the `3` key; both flip the 3D view and ask for a redraw."""

    def __init__(self, fig: Figure, redraw: Callable[[], None]) -> None:
        """Listen for the `3` key on `fig`; `redraw` runs after each flip.

        The 3D view is off when the window opens and the choice is kept across redraws.
        """
        self.is_3d_shown = False
        self._fig, self._redraw = fig, redraw
        self._button: Button | None = None
        fig.canvas.mpl_connect("key_press_event", lambda event: self.press_key(event.key))

    def press_key(self, key: str | None) -> None:
        """Toggle 3D on the `3` key."""
        if key == "3":
            self.toggle_3d()

    def toggle_3d(self) -> None:
        """Flip the 3D view and redraw."""
        self.is_3d_shown = not self.is_3d_shown
        self._redraw()

    def add_button(self) -> None:
        """Put the button on the figure; a redraw clears it, so call this after each one."""
        if self._button is not None and self._button.ax in self._fig.axes:
            return
        self._button = Button(self._fig.add_axes((0.01, 0.01, 0.09, 0.05)), "3D on/off")
        self._button.on_clicked(lambda _event: self.toggle_3d())


def unmeasured_gaps(content: MapFile) -> tuple[np.ndarray, np.ndarray, np.ndarray, float]:
    """Return the x and y axes (mm), a mask of the unmeasured spots, and the cell size (mm).

    A spot is unmeasured when it lies inside the Reach Edge with no floor point near; "near" is
    the map's own rule (`unmeasured_mm`). The grid spans the Reach Edge's bounding box, so a gap
    beyond `coverage()`'s grid shows too. The plot only: no check uses this.
    """
    edge = np.array(content.edge)
    floor = np.array(content.floor)[:, :2]
    low_mm, high_mm = edge.min(axis=0), edge.max(axis=0)
    step_mm = max(content.cell_mm, float((high_mm - low_mm).max()) / _GAP_CELLS)
    x_mm = np.arange(low_mm[0], high_mm[0] + step_mm, step_mm)
    y_mm = np.arange(low_mm[1], high_mm[1] + step_mm, step_mm)
    grid_x, grid_y = np.meshgrid(x_mm, y_mm, indexing="ij")
    nearest_mm2 = np.full(grid_x.shape, np.inf)
    for x, y in floor:  # workspace_map's nearest-distance loop is private, so this is its own
        nearest_mm2 = np.minimum(nearest_mm2, (grid_x - x) ** 2 + (grid_y - y) ** 2)
    is_near = within_coverage_radius(np.sqrt(nearest_mm2), content.unmeasured_mm)
    is_gap = inside_reach_edge(content.edge, grid_x, grid_y) & ~is_near
    return x_mm, y_mm, is_gap, step_mm


class FileWatcher:
    """Says whether a file changed (or appeared, or vanished) since the last look."""

    def __init__(self, path: Path) -> None:
        """Watch `path`; the first `changed()` is always True."""
        self._path = path
        self._last: object = object()

    def changed(self) -> bool:
        """Return True when the file's modified time or size differs from the last call."""
        try:
            stat = self._path.stat()
            stamp: tuple[int, int] | None = (stat.st_mtime_ns, stat.st_size)
        except FileNotFoundError:
            stamp = None
        if stamp == self._last:
            return False
        self._last = stamp
        return True


def load_coverage(path: Path) -> Coverage:
    """The map's `coverage()`, built as the Bridge builds it: no reach band (ADR-0036)."""
    return load_bridge_workspace_map(path).coverage()


def render(path: Path, fig: Figure, is_3d_shown: bool = False) -> bool:
    """Draw the map at `path` onto `fig` and save `<path>.png` beside it.

    The top view fills the figure; `is_3d_shown` adds the 3D Floor Surface on its left. The PNG
    shows what the figure shows (the window adds its button after this, so it is not in the PNG).

    Returns False, leaving the last drawing and PNG in place with a message in the title, when
    the file is missing, half written, or has too few points: the next change tries again.
    """
    try:
        content = load_map_file(path)
        coverage = load_coverage(path)
    except WorkspaceMapError as error:
        fig.suptitle(f"waiting for a usable map: {error}", color="tab:red", fontsize=9)
        return False
    view = _DEFAULT_VIEW
    for old in fig.axes:
        if hasattr(old, "elev"):  # keep the user's 3D rotation
            view = (old.elev, old.azim)
    fig.clf()
    xs, ys = np.array(coverage.x_axis), np.array(coverage.y_axis)
    measured = np.array(coverage.measured, dtype=bool)
    surface = np.where(measured, np.array(coverage.heights, dtype=float), np.nan)
    floor = np.array(content.floor)
    edge = np.array(coverage.edge + coverage.edge[:1])

    if is_3d_shown:
        z_low = np.nanmin(surface) if measured.any() else float(floor[:, 2].min())
        ax3d = fig.add_subplot(1, 2, 1, projection="3d")
        grid_x, grid_y = np.meshgrid(xs, ys, indexing="ij")
        ax3d.plot_surface(grid_x, grid_y, surface, cmap="viridis", linewidth=0, alpha=0.9)
        ax3d.scatter(*floor[:-1].T, c="red", s=12, depthshade=False)
        ax3d.scatter(
            *floor[-1], c="magenta", s=90, marker="*", depthshade=False, label="latest point"
        )
        ax3d.plot(edge[:, 0], edge[:, 1], np.full(len(edge), z_low), color="black", lw=1.5)
        ax3d.scatter([0], [0], [z_low], marker="s", s=80, c="dimgray")
        ax3d.set(xlabel="X (mm)", ylabel="Y (mm)", zlabel="Z (mm)")
        ax3d.set_title("3D Floor Surface (drag to rotate)")
        ax3d.view_init(*view)
        ax3d.legend(loc="upper left", fontsize=8)

    ax2d = fig.add_subplot(1, 2, 2) if is_3d_shown else fig.add_subplot(1, 1, 1)
    gap_x_mm, gap_y_mm, is_gap, gap_step_mm = unmeasured_gaps(content)
    half_mm = gap_step_mm / 2
    ax2d.imshow(  # grey: every spot inside the Reach Edge with no floor point near
        np.where(is_gap, 1.0, np.nan).T,
        origin="lower",
        extent=(
            gap_x_mm[0] - half_mm,
            gap_x_mm[-1] + half_mm,
            gap_y_mm[0] - half_mm,
            gap_y_mm[-1] + half_mm,
        ),
        cmap=ListedColormap([_GAP_GREY]),
        interpolation="nearest",
    )
    extent = (xs[0], xs[-1], ys[0], ys[-1])
    image = ax2d.imshow(
        surface.T, origin="lower", extent=extent, cmap="viridis", interpolation="nearest"
    )
    ax2d.plot(edge[:, 0], edge[:, 1], color="black", lw=1.2)
    ax2d.scatter(floor[:-1, 0], floor[:-1, 1], c="red", s=10)
    ax2d.scatter(floor[-1, 0], floor[-1, 1], c="magenta", s=120, marker="*")
    ax2d.plot(0, 0, "s", color="dimgray", ms=9)
    plan = plan_points(content)
    for number, (x, y) in enumerate(plan, start=1):
        ax2d.plot(x, y, "x", color="white", ms=7, mew=2)
        ax2d.annotate(str(number), (x, y), color="white", fontsize=7, xytext=(3, 3),
                      textcoords="offset points")
    ax2d.set_xlim(min(xs[0], gap_x_mm[0]), max(xs[-1], gap_x_mm[-1]))
    ax2d.set_ylim(min(ys[0], gap_y_mm[0]), max(ys[-1], gap_y_mm[-1]))
    ax2d.set_aspect("equal")
    ax2d.set_title("Top view: grey = unmeasured")
    fig.colorbar(image, ax=ax2d, label="Floor Surface Z (mm)")
    to_go = f"{len(plan)} more points → 100 % measured" if plan else "nothing left to mark"
    fig.suptitle(
        f"{path.name}: {len(content.floor)} floor, {len(content.edge)} edge points"
        f" (recorded {content.recorded}); {to_go}"
    )
    fig.savefig(path.with_suffix(".png"), dpi=100, bbox_inches="tight")
    return True


def main(argv: Sequence[str] | None = None) -> None:
    """Watch the map file and redraw on every change until the window closes or Ctrl+C."""
    parser = argparse.ArgumentParser(description="Plot a Workspace Map file as it is recorded.")
    parser.add_argument("file", type=Path, help="the map file (the PNG is saved beside it)")
    parser.add_argument("--no-window", action="store_true", help="PNG only, for SSH")
    args = parser.parse_args(argv)
    logging.basicConfig(level=logging.INFO, format="%(message)s")
    watcher = FileWatcher(args.file)
    if args.no_window:
        fig = Figure(figsize=(15, 7))
        try:
            while True:
                if watcher.changed() and render(args.file, fig):
                    logger.info("[plot] saved %s", args.file.with_suffix(".png"))
                time.sleep(POLL_S)
        except KeyboardInterrupt:
            return
    import matplotlib.pyplot as plt  # pyplot picks a backend; --no-window skips it

    pyplot_fig = plt.figure(figsize=(15, 7))

    def redraw() -> None:
        if render(args.file, pyplot_fig, controls.is_3d_shown):
            controls.add_button()
        pyplot_fig.canvas.draw_idle()

    controls = Controls(pyplot_fig, redraw)
    plt.show(block=False)
    while plt.fignum_exists(pyplot_fig.number):
        if watcher.changed():
            redraw()
        plt.pause(POLL_S)


if __name__ == "__main__":
    main()
