"""Coverage plot: draws a Workspace Map file and redraws when the file changes (ADR-0034).

    python -m hub.teleop.map_plot FILE              # a window, plus FILE's .png on each redraw
    python -m hub.teleop.map_plot FILE --no-window  # PNG only, for SSH with no display

Needs matplotlib (`pip install -e .[map]`); nothing else in the hub imports it. It runs beside
`--record-map` and only reads the file. Unmeasured cells are grey, as `coverage()` reports
them; numbered X marks are the suggested next floor points (`map_planner`), recomputed on each
redraw.
"""

import argparse
import logging
import time
from collections.abc import Sequence
from pathlib import Path

import numpy as np

try:
    from matplotlib.figure import Figure
except ImportError as error:  # the optional `map` extra
    raise SystemExit("the coverage plot needs matplotlib: pip install -e Dobot[map]") from error

from hub.teleop.core import load_bridge_workspace_map
from hub.teleop.map_planner import plan_points
from hub.teleop.workspace_map import Coverage, WorkspaceMapError, load_map_file

logger = logging.getLogger("hub.teleop.map_plot")

POLL_S = 0.5
_DEFAULT_VIEW = (35.0, -120.0)  # 3D elevation and azimuth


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


def render(path: Path, fig: Figure) -> bool:
    """Draw both views of the map at `path` onto `fig` and save `<path>.png` beside it.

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
    z_low = np.nanmin(surface) if measured.any() else float(floor[:, 2].min())

    ax3d = fig.add_subplot(1, 2, 1, projection="3d")
    grid_x, grid_y = np.meshgrid(xs, ys, indexing="ij")
    ax3d.plot_surface(grid_x, grid_y, surface, cmap="viridis", linewidth=0, alpha=0.9)
    ax3d.scatter(*floor[:-1].T, c="red", s=12, depthshade=False)
    ax3d.scatter(*floor[-1], c="magenta", s=90, marker="*", depthshade=False, label="latest point")
    ax3d.plot(edge[:, 0], edge[:, 1], np.full(len(edge), z_low), color="black", lw=1.5)
    ax3d.scatter([0], [0], [z_low], marker="s", s=80, c="dimgray")
    ax3d.set(xlabel="X (mm)", ylabel="Y (mm)", zlabel="Z (mm)")
    ax3d.set_title("3D Floor Surface (drag to rotate)")
    ax3d.view_init(*view)
    ax3d.legend(loc="upper left", fontsize=8)

    ax2d = fig.add_subplot(1, 2, 2)
    extent = (xs[0], xs[-1], ys[0], ys[-1])
    ax2d.imshow(  # grey under the surface: the cells `coverage()` says are unmeasured
        np.where(measured, np.nan, 1.0).T,
        origin="lower",
        extent=extent,
        cmap="Greys",
        vmin=0,
        vmax=2.5,
        interpolation="nearest",
    )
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
    plt.show(block=False)
    while plt.fignum_exists(pyplot_fig.number):
        if watcher.changed():
            render(args.file, pyplot_fig)
            pyplot_fig.canvas.draw_idle()
        plt.pause(POLL_S)


if __name__ == "__main__":
    main()
