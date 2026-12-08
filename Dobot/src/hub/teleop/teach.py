"""Teach mode (ADR-0041): teach the Points File by hand from the Robot PC's console.

The record-map pattern (`hub.teleop.record_map`): `Teacher` holds the logic and takes no
terminal, each call returns the one-line message the console prints, `handle_key` maps a typed
character to a call, and `run_keys` reads keys with `msvcrt` (Windows) until Q.

It guides the operator through gems 1-12, Bow Spots 1-4, the Drop Point, Bow Standby, the Bow Point
and the Rod Bin ("next: gem 5"). A mark reads the pose like record-map mode (5 readings, kept
only when they spread under 0.5 mm, the mean saved with its R). The file is saved after every
kept mark; teaching a point again keeps its name, `full` and every other row. A mark that the
Workspace Map, the Reach Edge or the Reach Ceiling would refuse is saved with a warning: `pack`'s
whole-file check refuses it later. Below the Floor Surface the warning adds the ADR-0041 hint.
"""

import logging
import math
import time
from collections.abc import Callable
from pathlib import Path

from hub.teleop.core import Arm
from hub.teleop.pack import PackError, Pose, save_taught, taught_poses
from hub.teleop.record_map import read_pose
from hub.teleop.workspace_map import REASON_BELOW_FLOOR

logger = logging.getLogger("hub.teleop")

_GEM_NAMES = (
    "Ruby Round",
    "Ruby Oval",
    "Sapphire Round",
    "Sapphire Oval",
    "Emerald Round",
    "Emerald Oval",
    "Diamond Round",
    "Diamond Oval",
    "Amethyst Round",
    "Amethyst Oval",
    "Topaz Round",
    "Topaz Oval",
)
# Teach key -> (kind, id, default name), in the order the operator is guided through.
POINT_NAMES: dict[str, tuple[str, int | None, str]] = {
    **{f"gem{n}": ("gem", n, name) for n, name in enumerate(_GEM_NAMES, 1)},
    **{f"bow{n}": ("bow", n, f"Bow {n}") for n in range(1, 5)},
    "drop": ("drop", None, "Drop Point"),
    "standby": ("standby", None, "Bow Standby"),
    "bowpoint": ("bowpoint", None, "Bow Point"),
    "bin": ("bin", None, "Rod Bin"),
}

SAME_PLACE_MM = 2.0  # a mark this close to another point draws a warning
HELP = "keys: D drag on/off, Space mark this point, S skip, B back one, Q quit"
FLOOR_HINT = (
    " To fix it, record that area of the Workspace Map again (add a floor point in record-map"
    " mode at the true pick height); until then pack refuses it (ADR-0041)."
)


def _describe(kind: str, point_id: int | None, name: str) -> str:
    return f"{kind} {point_id}" if point_id else name.lower()


def _label(key: str) -> str:
    return _describe(*POINT_NAMES[key])


class Teacher:
    """Teaches points one at a time and keeps the Points File up to date."""

    def __init__(
        self,
        arm: Arm,
        path: Path,
        refusal: Callable[[Pose], str | None],
        *,
        only: str | None = None,
        sleep: Callable[[float], None] = time.sleep,
    ) -> None:
        """Teach every point in order, or just `only` (a key of POINT_NAMES) when given.

        `refusal` is the Bridge's check of one pose (None when it passes); it only warns.
        """
        self._arm = arm
        self._path = path
        self._refusal = refusal
        self._sleep = sleep
        self._keys = [only] if only else list(POINT_NAMES)
        self._index = 0
        self._saved = 0
        self.is_done = False

    def prompt(self) -> str:
        """Return "next: gem 5" for the point the next mark teaches."""
        return f"next: {_label(self._keys[self._index])}"

    def toggle_drag(self) -> str:
        """Start drag mode, or stop it when the arm is already in it."""
        try:
            if self._arm.get_mode() == "drag":
                self._arm.stop_drag()
                return "drag off"
            self._arm.start_drag()
            return "drag on: move the arm by hand"
        except Exception as error:  # noqa: BLE001 - any arm failure is shown, never fatal here
            logger.warning("[teach] drag toggle failed: %s", error)
            return f"drag toggle failed: {error}"

    def mark(self) -> str:
        """Read the pose and save it as the current point; stay on the point when it fails."""
        pose = read_pose(self._arm, self._sleep)
        if isinstance(pose, str):
            return pose
        key = self._keys[self._index]
        kind, point_id, name = POINT_NAMES[key]
        try:
            twin = self._twin(kind, point_id, pose)  # before the save, which replaces our own row
        except PackError as error:
            logger.warning("[teach] could not compare with the other points: %s", error)
            twin = ""
        try:
            save_taught(self._path, kind, point_id, name, pose)
        except PackError as error:
            logger.warning("[teach] save failed: %s", error)
            return f"not saved: {error}"
        self._saved += 1
        x, y, z, r = pose
        message = f"{_label(key)} saved at x={x:.1f} y={y:.1f} z={z:.1f} r={r:.1f}"
        message += self._warning(key, pose) + twin
        return f"{message}; {self._advance()}"

    def skip(self) -> str:
        """Leave the current point as it is and move on."""
        label = _label(self._keys[self._index])
        return f"skipped {label}; {self._advance()}"

    def back(self) -> str:
        """Go back one point."""
        if not self._index:
            return f"already at the first point; {self.prompt()}"
        self._index -= 1
        return f"back; {self.prompt()}"

    def quit(self) -> str:
        """End teaching."""
        self.is_done = True
        return f"quit; {self._saved} points saved to {self._path}"

    def _advance(self) -> str:
        if self._index + 1 >= len(self._keys):
            self.is_done = True
            return f"all points taught; {self._saved} saved to {self._path}"
        self._index += 1
        return self.prompt()

    def _twin(self, kind: str, point_id: int | None, pose: Pose) -> str:
        # A warning when another point in the file is within SAME_PLACE_MM (x, y, z): the arm
        # probably did not move between two marks. Our own old row is not compared.
        for other_kind, other_id, name, other in taught_poses(self._path):
            if (other_kind, other_id) == (kind, point_id):
                continue
            gap = math.dist(pose[:3], other[:3])
            if gap <= SAME_PLACE_MM:
                label = _describe(other_kind, other_id, name)
                logger.warning("[teach] same place as %s (%.1f mm away)", label, gap)
                return f" [WARNING: same place as {label} ({gap:.1f} mm away); did the arm move?]"
        return ""

    def _warning(self, key: str, pose: Pose) -> str:
        # The Bridge's own check; a mark is saved either way, `pack` refuses it later.
        try:
            why = self._refusal(pose)
        except Exception as error:  # noqa: BLE001 - shown to the operator; the mark is kept
            logger.warning("[teach] could not check %s: %s", key, error)
            return f" [could not check it: {error}]"
        if not why:
            return ""
        logger.warning("[teach] %s is refused by the Bridge's check: %s", _label(key), why)
        hint = FLOOR_HINT if why == REASON_BELOW_FLOOR else ""
        return f" [WARNING: {why}; pack will refuse this point.{hint}]"


def handle_key(teacher: Teacher, char: str) -> str | None:
    """Map one typed character to a teacher call; return its message, or None for no action."""
    actions = {
        "d": teacher.toggle_drag,
        " ": teacher.mark,
        "s": teacher.skip,
        "b": teacher.back,
        "q": teacher.quit,
    }
    action = actions.get(char.lower())
    return action() if action else None


def run_keys(teacher: Teacher, stop: Callable[[], None]) -> None:
    """Read console keys until Q or the last point, print each message, then call `stop`."""
    import msvcrt  # noqa: PLC0415 - Windows-only

    print(HELP)  # noqa: T201 - the console is the interface
    print(teacher.prompt())  # noqa: T201
    while not teacher.is_done:
        message = handle_key(teacher, msvcrt.getwch())
        if message:
            print(message)  # noqa: T201
    stop()
