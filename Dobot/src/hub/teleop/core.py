"""Teleop Bridge core: messages and the clock in, `Arm` calls out; no sockets, no threads.

The only safety point for Teleop (ADR-0017): every move is clamped and filtered here. With a
Workspace Map (ADR-0034), an Engage, jog, move_to, move_path or Preset target is checked with it
instead of the reach and Z clamps: a refused target is not sent, and its reason goes into Robot
Status. R is clamped either way. A move_path is sent whole or not at all (ADR-0038). A jog,
move_to, home and Preset move run as a checked Planned Path (ADR-0040); a jog target under the
Floor Surface is raised onto it instead of refused.

With a map, the Reach Edge is the reach limit and the arm's own `InverseSolution()`, run before
every MovJ, caps it (ADR-0036). The estimated reach band applies only while the arm reports that
check off (`Arm.is_reach_checked`), and always with no map.
"""

import json
import logging
import math
import time
from collections import deque
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from itertools import accumulate, pairwise
from pathlib import Path
from typing import Any, Protocol

from hub.teleop import pack
from hub.teleop.order import Order, OrderState
from hub.teleop.workspace_map import (
    REASON_ABOVE_Z_MAX,
    REASON_DRAG_MODE,
    REASON_OUTSIDE_BAND,
    MeasuredWorkspaceMap,
    WorkspaceMap,
    load_workspace_map,
)

logger = logging.getLogger(__name__)

UDP_PORT = 9000
STATUS_PORT = 9001  # Robot Status goes back to the last sender on this port (ADR-0024)
STATUS_HZ = 4
CONTROL_HZ = 10  # ticks per second; a tick sends at most one move, the newest pose wins
DEADBAND_MM = 3.0  # smaller moves are not sent (jitter)
R_DEADBAND_DEG = 2.0
SMOOTHING = 0.5  # 0 = no filter, near 1 = smooth but slow to follow
STALE_S = 0.5  # a pose older than this is not followed
# Streamed follow (--linear-follow; Docs/research/mg400-teleop-command-mode.md, mode B): each
# tick queues one blended MovL without waiting, and at most STREAM_QUEUE of them are left
# unreached on the arm, so a lost stream coasts that far at most. None of these is measured on
# the real arm yet.
STREAM_HZ = 25
MAX_STREAM_HZ = 200  # --stream-hz ceiling: the headset sends at most once a frame
STREAM_STALE_S = 0.2  # the stream watchdog: no fresh pose for this long, nothing more is sent
STREAM_QUEUE = 2
STREAM_ARRIVE_MM = 3.0  # a queued target this near the arm counts as reached
STREAM_PENDING_MAX_S = 1.0  # a queued target not seen reached by then is dropped from the count
STREAM_DEADBAND_MM = 1.0
# 1-euro filter (Casiez et al., CHI 2012): cutoff = min + beta * speed (mm/s), on real time.
ONE_EURO_MIN_CUTOFF_HZ = 1.5
ONE_EURO_BETA = 0.02
ONE_EURO_D_CUTOFF_HZ = 1.0
# The two-mode pump (ADR-0026): defaults for the Bridge's --suck-do and --blow-do.
PUMP_SUCK_DO = 9
PUMP_BLOW_DO = 10
# The conveyor motor (ADR-0016, ADR-0027): plain on/off on one MG400 output; only the Bridge
# writes it.
CONVEYOR_DO = 2  # measured on the real wiring 2026-12-08, not DO1 as ADR-0027 first said
CONVEYOR_MAX_S = 30.0  # the conveyor goes off this long after the last accepted On
CONVEYOR_CHECK_S = 1.0  # while on, the arm's mode is read at most this often
# An Order (ADR-0045): after its pack the conveyor runs this long to carry the Gift Bag out
# through the Bag Closer; it must stay under the conveyor's cap. 10 s until measured.
EXIT_TIME_S = 10.0
PACK_TIMEOUT_S = 300.0  # an Order's pack that runs longer is halted and the Order fails
REMEMBERED_ORDER_IDS = 32  # this many recent order_ids keep their first answer
PUMP_MODES = ("suck", "off", "blow")  # off = holding: the Gem Piece stays on by vacuum
JOG_STEPS_MM = (1, 10, 50)
PRESET_MAX_SPEED_PCT = 30  # a Preset never moves faster, whatever the speed setting (ADR-0024)
PACK_MAX_SPEED_PCT = 50  # a pack (gems and bow) never moves faster, whatever the setting (ADR-0041)
PRESET_MAX_WAIT_MS = 60_000
# move_path (ADR-0038): more points is a malformed message. Segments between neighbours are
# checked against the Workspace Map every MOVE_PATH_SAMPLE_MM: the map's protocol does not expose
# its cell size, so this is fixed at half the 5 mm cell of the maps recorded so far.
MOVE_PATH_MAX_POINTS = 100
MOVE_PATH_SAMPLE_MM = 2.5
REASON_BELOW_Z_MIN = "below Z_MIN"
REASON_OUTSIDE_J1 = "outside J1 limit"
# The arm reads back a hair off a limit it was sent to: the start pose's Z and reach band get this
# slack. Targets, points, segments, J1 and the map's other checks get none.
START_TOLERANCE_MM = 1.0
PLANNED_PATH_STEP_MM = 20.0  # a Planned Path (ADR-0040) has a point about this far apart
FLOOR_CLEARANCE_MM = 10.0  # a Planned Path lifts this far over the Floor Surface (ADR-0040)


def _reason_below_clearance(clearance_mm: float) -> str:
    return (
        "too close to a raised Floor Surface to climb over at 45 deg"
        f" (under it + {clearance_mm:g} mm); jog away first"
    )


REASON_BELOW_CLEARANCE = _reason_below_clearance(FLOOR_CLEARANCE_MM)
_HEIGHT_TOLERANCE_MM = 1e-6  # float noise only, in the lift and its clearance check

# Safe workspace. The reach band: the reach limit with no Workspace Map, or while the arm's own
# InverseSolution() check is off (ADR-0036). It is the band probe_reach measured on the real MG400
# on y = 0 (2026-11-27: 215-375 mm at every Z from 0 to 150) less a 10 mm margin.
MIN_REACH_MM = 225.0
MAX_REACH_MM = 365.0
# TODO(#49): calibrate Z_MIN_MM on the real arm so the Suction Cup clears the table.
# Provisional 0 mm until then: a guess on the safe side, not a measured value.
Z_MIN_MM, Z_MAX_MM = 0.0, 150.0
R_MIN_DEG, R_MAX_DEG = -170.0, 170.0


def load_bridge_workspace_map(path: Path) -> MeasuredWorkspaceMap:
    """Build the Workspace Map with the Bridge's Z_MAX and no reach band (also used by the plot)."""
    return load_workspace_map(path, z_max_mm=Z_MAX_MM)


def _is_in_reach_band(x_mm: float, y_mm: float, slack_mm: float = 0.0) -> bool:
    return MIN_REACH_MM - slack_mm <= math.hypot(x_mm, y_mm) <= MAX_REACH_MM + slack_mm


JOINT_LIMITS_DEG = {
    "j1": (-160.0, 160.0),
    "j2": (-25.0, 85.0),
    "j3": (-25.0, 105.0),
    "j4": (-360.0, 360.0),
}

# Controller to arm mapping. Engage carries the scale; never above 1 (it magnifies tremor).
MIN_SCALE, MAX_SCALE = 0.025, 1.0
# The pose the arm reaches at joint angles 0, 0, 0, 0, read from Robot Status on the real MG400
# on 2026-12-08. Home is a Planned Path here, never a JointMovJ (ADR-0040). The map's Reach
# Ceiling and Z_MAX_MM refuse it like any point, never clamped.
HOME_POSE = (284.6, 0.0, 121.2, 0.0)
DEFAULT_ROBOT_POSE = (300.0, 0.0, 50.0, 0.0)  # used when the arm pose cannot be read (dry-run)
_DEFAULT_CONTROLLER_ORIGIN_M = (0.0, 1.0, 0.3)

Pose = tuple[float, float, float, float]


class RobotError(Exception):
    """The arm refused a command or alarmed mid-move; it has been recovered and takes new ones."""


class Arm(Protocol):
    """What the core drives: the MG400 adapter, a dry-run printer, or a test fake."""

    def reset(self) -> None:
        """Stop all motion at once (ResetRobot)."""

    def get_pose(self) -> Sequence[float] | None:
        """Return X, Y, Z (mm), R (deg) and more, or None when unknown."""

    def set_digital_output(self, index: int, is_on: bool) -> None:
        """Switch one digital output."""

    def move_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        """Move to a pose (MovJ) and return when it is done."""

    def move_path(self, points: Sequence[Pose]) -> None:
        """Move through every pose as one blended linear move; return at the last.

        Raises:
            ArmRefusedError: the arm's own check refused a pose ("point <index>: <reason>");
                nothing was sent.
        """

    def stream_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        """Queue one MovL blended into the last one and return at once (a streamed follow).

        Raises:
            ArmRefusedError: the arm's own check refused the pose; nothing was sent.
        """

    def end_stream(self) -> None:
        """Wait for the streamed moves still queued, then blend as little as possible again."""

    def move_joints(self, j1_deg: float, j2_deg: float, j3_deg: float, j4_deg: float) -> None:
        """Move to joint angles (JointMovJ) and return when it is done."""

    def set_speed(self, percent: int) -> None:
        """Set the speed factor, 1-100 %."""

    def enable(self) -> None:
        """Clear errors and enable the motors."""

    def disable(self) -> None:
        """Disable the motors."""

    def clear_error(self) -> None:
        """Clear the arm's alarm."""

    def get_mode(self) -> str:
        """Return "enabled", "disabled", "drag", "error" or "unknown"."""

    def start_drag(self) -> None:
        """Enter drag mode (StartDrag): the arm is moved by hand; mode becomes "drag"."""

    def stop_drag(self) -> None:
        """Leave drag mode (StopDrag)."""

    def get_error_id(self) -> int:
        """Return the arm's error id, 0 when none."""

    @property
    def is_reach_checked(self) -> bool:
        """True while the arm's own solver checks every move; False (the band applies) if unsure."""

    def check_reach(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return why the arm's own solver refuses the pose, or None (also while it is off)."""


@dataclass(frozen=True)
class Preset:
    """One Preset Action; `reason` is non-empty when the load check rejected it (ADR-0024).

    A step is ("move", x, y, z, r), ("pump", mode), ("wait", seconds) or ("home",); a pack also
    has ("line", x, y, z, r), ("path", points), ("empty", kind, id) and the progress markers
    ("gem", n), ("bow",) and ("rod",) (`pack.build_steps`).
    """

    id: int
    name: str
    steps: tuple[tuple[Any, ...], ...] = ()
    reason: str = ""


@dataclass
class _Running:
    preset: Preset
    index: int = 0  # the step being run
    kind: str = "preset"  # "pack": a Preset made from a Points File, with `of` gems
    of: int = 0
    until: float | None = None  # clock time a wait step ends


def _speed_cap(kind: str) -> int:
    return PACK_MAX_SPEED_PCT if kind == "pack" else PRESET_MAX_SPEED_PCT


class RefusedError(Exception):
    """The core or the arm's own check refused it; nothing was sent."""


class ArmRefusedError(RefusedError):
    """The arm's own pre-send check (its solver, joint limits, reach band) refused a move."""


def clamp_workspace(x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> Pose:
    """Clamp a target into the safe workspace, so the arm stops at the edge instead."""
    reach_mm = math.hypot(x_mm, y_mm)
    if reach_mm < 1e-6:
        x_mm, reach_mm = MIN_REACH_MM, MIN_REACH_MM
    target_mm = min(max(reach_mm, MIN_REACH_MM), MAX_REACH_MM)
    if target_mm != reach_mm:
        x_mm, y_mm = x_mm * target_mm / reach_mm, y_mm * target_mm / reach_mm
    return x_mm, y_mm, min(max(z_mm, Z_MIN_MM), Z_MAX_MM), _clamp_r(r_deg)


def _clamp_r(r_deg: float) -> float:
    return min(max(r_deg, R_MIN_DEG), R_MAX_DEG)


def _check_finite(*values: float) -> None:
    if not all(math.isfinite(v) for v in values):
        raise ValueError("non-finite coordinate")  # NaN slips through min/max clamps


def _safe_target(x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> Pose:
    _check_finite(x_mm, y_mm, z_mm, r_deg)
    return clamp_workspace(x_mm, y_mm, z_mm, r_deg)


def _number(value: Any) -> float:
    if type(value) not in (int, float) or not math.isfinite(value):
        raise ValueError(f"not a finite number: {value!r}")
    return float(value)


def _path_points(points: object) -> list[Pose]:
    if not isinstance(points, list) or not 1 <= len(points) <= MOVE_PATH_MAX_POINTS:
        raise ValueError(f"points must be a list of 1-{MOVE_PATH_MAX_POINTS} poses")
    if not all(isinstance(pt, dict) for pt in points):
        raise ValueError("each point must be an object with x, y, z and r")
    return [
        (_number(pt.get("x")), _number(pt.get("y")), _number(pt.get("z")), _number(pt.get("r")))
        for pt in points
    ]


def _pack_progress(run: "_Running") -> dict[str, Any]:
    # Robot Status `pack`: the last progress marker the run has passed (gem n of m, bow, rod).
    passed = [step[0] for step in run.preset.steps[: run.index + 1]]
    if pack.ROD_MARKER in passed:
        return {"phase": pack.ROD_MARKER}
    if pack.BOW_MARKER in passed:
        return {"phase": pack.BOW_MARKER}
    return {"phase": pack.GEM_MARKER, "n": passed.count(pack.GEM_MARKER), "of": run.of}


def _format_position_mm(pose: Pose) -> str:
    return f"({pose[0]:.0f}, {pose[1]:.0f}, {pose[2]:.0f})"


def _turns_rad(start: Pose, target: Pose) -> list[float]:
    # The short way round the base first, then the long way: the short way may cross J1's limit
    # behind the base (or meet an obstacle) where the long way round the front passes.
    short_rad = (math.atan2(target[1], target[0]) - math.atan2(start[1], start[0]) + math.pi) % (
        math.tau
    ) - math.pi
    if abs(short_rad) < 1e-9:
        return [short_rad]  # no turn: the long way would be a full circle
    return [short_rad, short_rad - math.copysign(math.tau, short_rad)]


def _around_base(start: Pose, target: Pose, turn_rad: float, fraction: float) -> Pose:
    # Angle around the base and distance from it change together; z changes linearly, and so
    # does r, in value and never wrapped (it matches the joint's range).
    (x0_mm, y0_mm, z0_mm, r0_deg), (x1_mm, y1_mm, z1_mm, r1_deg) = start, target
    rho0_mm, rho1_mm = math.hypot(x0_mm, y0_mm), math.hypot(x1_mm, y1_mm)
    rho_mm = rho0_mm + (rho1_mm - rho0_mm) * fraction
    theta_rad = math.atan2(y0_mm, x0_mm) + turn_rad * fraction
    return (
        rho_mm * math.cos(theta_rad),
        rho_mm * math.sin(theta_rad),
        z0_mm + (z1_mm - z0_mm) * fraction,
        r0_deg + (r1_deg - r0_deg) * fraction,
    )


def _planned_path(start: Pose, target: Pose, turn_rad: float) -> list[Pose]:
    """Points from `start` (excluded) to `target` (exact) that turn around the base (ADR-0040)."""
    rho0_mm, rho1_mm = math.hypot(*start[:2]), math.hypot(*target[:2])
    length_mm = math.hypot(
        (rho0_mm + rho1_mm) / 2 * turn_rad, rho1_mm - rho0_mm, target[2] - start[2]
    )
    # More points than a move_path may carry: widen the step instead.
    steps = min(max(1, math.ceil(length_mm / PLANNED_PATH_STEP_MM)), MOVE_PATH_MAX_POINTS)
    points = [_around_base(start, target, turn_rad, step / steps) for step in range(1, steps)]
    return [*points, target]


def _along_mm(path: Sequence[Pose]) -> list[float]:
    return [0.0, *accumulate(math.dist(a[:2], b[:2]) for a, b in pairwise(path))]


def _lifted_path(
    start: Pose,
    target: Pose,
    turn_rad: float,
    floor_at: Callable[[float, float], float | None],
    clearance_mm: float = FLOOR_CLEARANCE_MM,
) -> list[Pose]:
    # `_planned_path`, lifted wherever the Floor Surface + `clearance_mm` is above it
    # (ADR-0040). The lift rises and falls on 45 deg ramps (1 mm up per mm along the floor) and
    # never moves either end: out of a low start, or into a low target, it ramps at 45 deg from
    # that end, so it may run under the clearance there. With nothing above it the path is
    # unchanged.
    path = _planned_path(start, target, turn_rad)
    rho0_mm, rho1_mm = math.hypot(*start[:2]), math.hypot(*target[:2])
    # Samples at most MOVE_PATH_SAMPLE_MM apart on the floor, so no block is stepped over.
    widest_mm = math.hypot(max(rho0_mm, rho1_mm) * turn_rad, rho1_mm - rho0_mm)
    count = max(1, math.ceil(widest_mm / MOVE_PATH_SAMPLE_MM))
    line = [_around_base(start, target, turn_rad, i / count) for i in range(count)] + [target]
    along_mm = _along_mm(line)
    need_mm = [
        -math.inf if (floor_mm := floor_at(x, y)) is None else floor_mm + clearance_mm
        for x, y, *_ in line
    ]
    # The 45 deg ramps: each need also holds, 1 mm lower per mm away, on both sides of it.
    for i in range(1, len(need_mm)):
        need_mm[i] = max(need_mm[i], need_mm[i - 1] - (along_mm[i] - along_mm[i - 1]))
    for i in reversed(range(len(need_mm) - 1)):
        need_mm[i] = max(need_mm[i], need_mm[i + 1] - (along_mm[i + 1] - along_mm[i]))
    end_mm = along_mm[-1]
    lift_mm = [
        min(need, start[2] + at_mm, target[2] + end_mm - at_mm)  # the ramps from both ends
        for need, at_mm in zip(need_mm, along_mm, strict=True)
    ]
    if all(lift <= point[2] for lift, point in zip(lift_mm, line, strict=True)):
        return path
    profile = [(x, y, max(z, lift), r) for (x, y, z, r), lift in zip(line, lift_mm, strict=True)]
    return _fewest_corners(profile, window=math.ceil(count / len(path)))


def _fewest_corners(profile: list[Pose], window: int) -> list[Pose]:
    # The fewest profile samples (the first is the start, left out) whose straight lines never
    # pass under the profile, at most `window` samples apart so the path still curves round the
    # base like `_planned_path`. The last sample is the target, exact.
    kept: list[Pose] = []
    from_index, last_index = 0, len(profile) - 1
    while from_index < last_index:
        to_index = min(from_index + window, last_index)
        while to_index > from_index + 1 and not _chord_clears_profile(
            profile, from_index, to_index
        ):
            to_index -= 1
        kept.append(profile[to_index])
        from_index = to_index
    return kept


def _chord_clears_profile(profile: list[Pose], start: int, end: int) -> bool:
    z0_mm, z1_mm = profile[start][2], profile[end][2]
    return all(
        z0_mm + (z1_mm - z0_mm) * (i - start) / (end - start)
        >= profile[i][2] - _HEIGHT_TOLERANCE_MM
        for i in range(start + 1, end)
    )


def _pump_mode(mode: Any) -> str:
    if mode not in PUMP_MODES:
        raise ValueError(f"pump mode must be one of {PUMP_MODES}, got {mode!r}")
    return mode


def _on_off_mode(value: Any) -> str:
    # The old one-output grip: 1 sucks, 0 holds.
    return "suck" if value else "off"


def _engage_scale(value: Any) -> float:
    # A garbled scale falls back to 1:1 rather than refusing the engage.
    if type(value) not in (int, float) or not math.isfinite(value):
        return MAX_SCALE
    return min(max(float(value), MIN_SCALE), MAX_SCALE)


def _parse_step(
    step: Any,
    workspace_map: WorkspaceMap | None = None,
    number: int = 0,
    *,
    is_reach_checked: bool = False,
) -> tuple[Any, ...]:
    kind = step.get("type") if isinstance(step, dict) else None
    if kind == "move":
        x, y, z, r = (_number(step.get(axis)) for axis in "xyzr")
        has_band = workspace_map is None or not is_reach_checked  # ADR-0036
        if has_band and not _is_in_reach_band(x, y):
            raise ValueError(
                f"move x={x:g} y={y:g} is outside reach {MIN_REACH_MM:g}-{MAX_REACH_MM:g} mm"
            )
        if not Z_MIN_MM <= z <= Z_MAX_MM:
            raise ValueError(f"move z={z:g} is outside {Z_MIN_MM:g} to {Z_MAX_MM:g} mm")
        if not R_MIN_DEG <= r <= R_MAX_DEG:
            raise ValueError(f"move r={r:g} is outside {R_MIN_DEG:g} to {R_MAX_DEG:g} deg")
        if workspace_map is not None and (why := workspace_map.check(x, y, z, r)):
            raise ValueError(
                f"step {number}: move x={x:g} y={y:g} z={z:g} r={r:g} "
                f"refused by the Workspace Map: {why}"
            )
        return ("move", x, y, z, r)
    if kind == "pump":
        return ("pump", _pump_mode(step.get("mode")))
    if kind == "suction":  # the old one-output step
        if not isinstance(step.get("on"), bool):
            raise ValueError("suction needs on: true or false")
        return ("pump", _on_off_mode(step["on"]))
    if kind == "wait":
        ms = _number(step.get("ms"))
        if not 0 <= ms <= PRESET_MAX_WAIT_MS:
            raise ValueError(f"wait ms must be 0-{PRESET_MAX_WAIT_MS}")
        return ("wait", ms / 1000)
    if kind == "home":
        return ("home",)
    raise ValueError(f"unknown step: {step!r}")


def load_presets(
    path: Path, workspace_map: WorkspaceMap | None = None, *, is_reach_checked: bool = False
) -> list[Preset]:
    """Read the Presets file; a bad Preset is kept with a reason, never clamped or run.

    With a `workspace_map`, each move step must also pass `workspace_map.check`, and the Z and R
    checks stay. The reach band check stays too unless `is_reach_checked` (the arm's own solver
    checks every move, `Arm.is_reach_checked`): then the Reach Edge replaces it (ADR-0036).

    A missing or unreadable file gives an empty list and a logged reason. A repeated id rejects
    that id. An entry whose id is not 1-9 is only logged: it has no button to grey out.
    """
    try:
        entries = json.loads(path.read_text("utf-8"))["presets"]
        if not isinstance(entries, list):
            raise TypeError("presets must be a list")
    except (OSError, ValueError, KeyError, TypeError) as error:
        logger.warning("[presets] none loaded from %s: %r", path, error)
        return []
    presets: dict[int, Preset] = {}
    for entry in entries:
        preset_id = entry.get("id") if isinstance(entry, dict) else None
        if type(preset_id) is not int or not 1 <= preset_id <= 9:
            logger.warning("[presets] skipped entry with bad id (1-9): %r", preset_id)
            continue
        if preset_id in presets:
            # Which of the two was meant is unknown, so neither runs.
            logger.warning("[presets] %d rejected: duplicate id", preset_id)
            presets[preset_id] = Preset(preset_id, presets[preset_id].name, reason="duplicate id")
            continue
        name, steps = entry.get("name"), entry.get("steps")
        try:
            if not isinstance(name, str) or not name:
                raise ValueError("name must be a non-empty string")
            if not isinstance(steps, list) or not steps:
                raise ValueError("steps must be a non-empty list")
            parsed = tuple(
                _parse_step(s, workspace_map, n, is_reach_checked=is_reach_checked)
                for n, s in enumerate(steps, 1)
            )
            presets[preset_id] = Preset(preset_id, name, parsed)
        except ValueError as error:
            logger.warning("[presets] %d rejected: %s", preset_id, error)
            shown = name if isinstance(name, str) else ""
            presets[preset_id] = Preset(preset_id, shown, reason=str(error))
    return sorted(presets.values(), key=lambda p: p.id)


def _smoothing_alpha(cutoff_hz: float, dt_s: float) -> float:
    tau_s = 1.0 / (2 * math.pi * cutoff_hz)
    return 1.0 / (1.0 + tau_s / dt_s)


class _OneEuroFilter:
    """A 1-euro low-pass per axis on real time: steady when the hand is still, quick when not."""

    def __init__(self) -> None:
        self._value: Pose | None = None
        self._speed: tuple[float, ...] = (0.0, 0.0, 0.0, 0.0)
        self._time_s = 0.0

    def reset(self) -> None:
        self._value = None

    def filter(self, value: Pose, time_s: float) -> Pose:
        previous = self._value
        dt_s = time_s - self._time_s
        if previous is None or dt_s <= 0:
            if previous is None:
                self._value, self._speed, self._time_s = value, (0.0, 0.0, 0.0, 0.0), time_s
            return self._value  # the same sample twice: nothing new to filter
        speed_alpha = _smoothing_alpha(ONE_EURO_D_CUTOFF_HZ, dt_s)
        speed = tuple(
            s + speed_alpha * ((v - p) / dt_s - s)
            for v, p, s in zip(value, previous, self._speed, strict=True)
        )
        filtered = tuple(
            p + _smoothing_alpha(ONE_EURO_MIN_CUTOFF_HZ + ONE_EURO_BETA * abs(s), dt_s) * (v - p)
            for v, p, s in zip(value, previous, speed, strict=True)
        )
        self._value, self._speed, self._time_s = filtered, speed, time_s
        return filtered


class TeleopCore:
    """Turns Teleop messages into safe arm moves."""

    def __init__(
        self,
        arm: Arm,
        clock: Callable[[], float] = time.monotonic,
        presets: Sequence[Preset] = (),
        speed_percent: int = PRESET_MAX_SPEED_PCT,
        suck_do: int = PUMP_SUCK_DO,
        blow_do: int = PUMP_BLOW_DO,
        conveyor_do: int = CONVEYOR_DO,
        conveyor_max_s: float = CONVEYOR_MAX_S,
        workspace_map: WorkspaceMap | None = None,
        pack_settings: pack.PackSettings | None = None,
        dry_run: bool = False,
        linear_follow: bool = False,
        stream_hz: float = STREAM_HZ,
        trace_follow: bool = False,
        fixed_yaw_deg: float | None = None,
        exit_time_s: float = EXIT_TIME_S,
        pack_timeout_s: float = PACK_TIMEOUT_S,
    ) -> None:
        """Drive `arm`; `clock` gives the current time in seconds.

        `speed_percent` is the arm's current speed setting, so a Preset can cap it and restore it.
        `suck_do` and `blow_do` are the pump's digital outputs; they must differ.
        `conveyor_do` is the conveyor's output; it must differ from the pump's. The conveyor goes
        off `conveyor_max_s` seconds after the last accepted On.
        `workspace_map`, when given, replaces the reach and Z clamps for every move, Presets
        included; the reach band still refuses while `arm.is_reach_checked` is False.
        `pack_settings` names the CSV Points File `pack` reads and the waits (ADR-0041).
        A dry run never writes the file, and may pack from an unknown arm pose.
        Linear follow streams headset poses as blended MovL moves that are not waited for, at
        most STREAM_QUEUE ahead of the arm, ticking `stream_hz` (more than 0, at most MAX_STREAM_HZ)
        times a second.
        Follow tracing logs host-side timing for each motion call.
        `fixed_yaw_deg`, when given, replaces the yaw an engage carries: the arm's front is then
        that turn of headset space (clockwise from above from its +Z), wherever the Controller
        pointed.
        `exit_time_s` is how long an Order runs the conveyor after its pack (ADR-0045); it must be
        more than 0 and under `conveyor_max_s`. An Order's pack that runs past `pack_timeout_s`
        (more than 0) is halted and the Order fails.
        """
        if not 0 < exit_time_s < conveyor_max_s:  # NaN fails too
            raise ValueError(
                f"the exit time must be more than 0 and under the conveyor's {conveyor_max_s:g} s"
                f" cap, got {exit_time_s:g} s"
            )
        if not 0 < stream_hz <= MAX_STREAM_HZ:  # NaN fails too
            raise ValueError(
                f"the stream rate must be more than 0 and at most {MAX_STREAM_HZ} Hz,"
                f" got {stream_hz:g}"
            )
        if not pack_timeout_s > 0:  # NaN fails too
            raise ValueError(f"the pack timeout must be more than 0, got {pack_timeout_s:g} s")
        if suck_do == blow_do:
            raise ValueError(f"the pump's suck and blow outputs must differ, both are DO{suck_do}")
        if conveyor_do in (suck_do, blow_do):
            raise ValueError(f"the conveyor output must differ from the pump's, DO{conveyor_do}")
        self._arm = arm
        self._clock = clock
        self._workspace_map = workspace_map
        self._presets = {p.id: p for p in presets}
        self._speed = speed_percent
        self._pack = pack_settings
        self._is_dry_run = dry_run
        self._linear_follow = linear_follow
        self._stream_hz = stream_hz
        self._trace_follow = trace_follow
        self._fixed_yaw_deg = fixed_yaw_deg
        self._running: _Running | None = None  # one Preset at a time
        self._is_speed_capped = False
        # receive() runs on the shell's UDP thread, tick() on its control loop: deque appends
        # and pops and one reference assignment are atomic, so no lock is needed.
        self._events: deque[dict[str, Any]] = deque()
        self._latest_pose: tuple[dict[str, Any], float] | None = None
        self._follow_generation = 0  # release/stop invalidates a pose being planned
        self._is_streaming = False  # streamed MovL moves were queued since Engage
        self._stream_pending: deque[tuple[Pose, float]] = deque()  # queued target, sent at
        self._one_euro = _OneEuroFilter()
        self._is_engaged = False  # headset poses are followed only after engage
        self._is_stopped = False  # after stop nothing moves until resume or the next engage
        self._is_disabled = False  # after disable nothing moves until enable
        self._last_result = ("", "", "")  # last command, "done" / "refused", reason
        self._last_sent: Pose | None = None
        self._filtered: Pose | None = None
        self._suck_do, self._blow_do = suck_do, blow_do
        self._pump: str | None = None  # None until the first command writes both outputs
        self._conveyor_do, self._conveyor_max_s = conveyor_do, conveyor_max_s
        self._conveyor_off_at_s: float | None = None  # None = off; set when an On is accepted
        self._conveyor_next_check_s = 0.0
        self._controller_origin_m = _DEFAULT_CONTROLLER_ORIGIN_M
        self._yaw_rad = 0.0  # taken at Engage, held until it ends
        self._scale = MAX_SCALE
        self._robot_origin_mm = DEFAULT_ROBOT_POSE[:3]
        self._origin_r_deg = DEFAULT_ROBOT_POSE[3]
        self._exit_time_s, self._pack_timeout_s = exit_time_s, pack_timeout_s
        self._order: Order | None = None  # the latest Order; a busy decline never replaces it
        self._order_ids: deque[str] = deque(maxlen=REMEMBERED_ORDER_IDS)  # answered, never again
        self._holes_reason = ""  # why the Points File gave no holes, logged once per change

    def receive(self, data: bytes) -> None:
        """Take one UDP datagram: `stop` acts at once, a pose replaces the last, others queue."""
        try:
            message = json.loads(data.decode("utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError):
            logger.warning("[UDP] malformed message skipped: %r", data[:60])
            return
        if not isinstance(message, dict):
            logger.warning("[UDP] non-object message skipped: %r", data[:60])
            return
        kind = message.get("type")
        if kind in ("release", "stop"):
            self._follow_generation += 1
            self._latest_pose = None
        if kind == "stop":
            self._emergency_stop()  # at once: it must cut in while a move is running
        if kind == "pose":
            self._latest_pose = (message, self._clock())
        else:
            # stop is queued too, so an engage queued before it cannot undo it.
            self._events.append(message)

    def tick(self) -> None:
        """Run the queued events, then follow the newest pose if it is fresh."""
        generation = self._follow_generation
        while self._events:
            event = self._events.popleft()
            if event.get("type") == "order" and event.get("order_id") in self._order_ids:
                continue  # its first answer stands and nothing changes (ADR-0045)
            reason = self._safe(self._handle_event, event)
            self._last_result = (
                str(event.get("type", "")),
                "refused" if reason is not None else "done",
                reason or "",
            )
        pose = self._latest_pose
        is_stream = (
            self._linear_follow and pose is not None and pose[0].get("frame", "robot") == "headset"
        )
        if pose and self._clock() - pose[1] < (STREAM_STALE_S if is_stream else STALE_S):
            follow = self._stream_follow if is_stream else self._follow
            reason = self._safe(lambda message: follow(message, pose[1], generation), pose[0])
            if reason and (is_stream or reason == REASON_DRAG_MODE):
                self._last_result = ("pose", "refused", reason)
        run = self._running
        name = run.kind if run else "preset"
        reason = self._safe(self._step_preset, {"type": "preset"})
        if reason is not None:
            self._last_result = (name, "refused", reason)
            self._safe(lambda _: self._end_preset(), {"type": "pump"})
            if run is not None and self._is_order_run(run):
                self._conveyor_off_and_fail_order(reason)
        self._watch_order()
        self._watch_conveyor()
        if self._is_speed_capped and self._running is None:  # a stop cancels from the UDP thread
            self._is_speed_capped = False
            self._safe(lambda _: self._arm.set_speed(self._speed), {"type": "speed"})

    def status(self) -> dict[str, Any]:
        """Return Robot Status as a JSON-ready dict; never raises when the arm is unreachable."""
        try:
            mode = self._arm.get_mode()
            error_id = self._arm.get_error_id() if mode == "error" else 0
        except (OSError, RobotError):
            mode, error_id = "unknown", 0
        x, y, z, r = self._current_robot_pose()
        command, result, reason = self._last_result
        running = self._running
        preset_run = running if running and running.kind == "preset" else None
        pack_run = running if running and running.kind == "pack" else None
        return {
            "type": "status",
            "mode": mode,
            "error_id": int(error_id),
            "x": float(x),
            "y": float(y),
            "z": float(z),
            "r": float(r),
            # TODO(#239): drop "suction" once the Unity HUD reads "pump".
            "suction": self._pump == "suck",
            "pump": self._pump or "off",
            "stop_latched": self._is_stopped,
            "conveyor_on": self._conveyor_off_at_s is not None,
            "conveyor_s_left": self._conveyor_s_left(),
            "last_command": command,
            "result": result,
            "reason": reason,
            "presets": [
                {"id": p.id, "name": p.name, "valid": not p.reason, "reason": p.reason}
                for _, p in sorted(self._presets.items())
            ],
            "running_preset": preset_run
            and {
                "id": preset_run.preset.id,
                "step": preset_run.index + 1,
                "of": len(preset_run.preset.steps),
            },
            "pack": pack_run and _pack_progress(pack_run),
            "order": self._order and self._order.status(),
            "holes": self._holes(),
        }

    def _holes(self) -> dict[str, bool]:
        if self._pack is None:
            return {}
        # The lock also keeps a write's file swap from failing while this read has it open.
        with pack.POINTS_FILE_LOCK:
            try:
                points = pack.load_points(self._pack.points_file)
                reason = ""
            except pack.PackError as error:
                points, reason = [], str(error)
            is_new, self._holes_reason = reason != self._holes_reason, reason
        if is_new and reason:
            logger.warning("[holes] none reported: %s", reason)
        return {str(point.id): point.full for point in points if point.kind == "gem"}

    def run(self, sleep: Callable[[float], None] = time.sleep) -> None:
        """Tick CONTROL_HZ (streamed: the stream rate) times a second, forever: the rate limit."""
        period_s = 1.0 / (self._stream_hz if self._linear_follow else CONTROL_HZ)
        while True:
            start = self._clock()
            self.tick()
            sleep(max(0.0, period_s - (self._clock() - start)))

    def _emergency_stop(self) -> None:
        self._halt()
        logger.warning("[STOP] emergency stop; resume or press Grip again to drive")
        try:
            self._arm.reset()
        except OSError as error:
            logger.error("[STOP] stop command failed: %s; use the real E-stop!", error)

    def _halt(self) -> None:
        self._is_stopped = True
        self._is_engaged = False
        self._running = None  # a Preset stops at once; tick() restores the speed

    def _current_robot_pose(self) -> Pose:
        try:
            pose = self._arm.get_pose()
        except (OSError, RobotError):
            pose = None
        if pose and len(pose) >= 4:
            return (pose[0], pose[1], pose[2], pose[3])
        return self._last_sent or DEFAULT_ROBOT_POSE

    def _set_pump(self, mode: str) -> None:
        # The other output goes off first, so suck and blow are never on together.
        if mode == self._pump:
            return
        logger.info("[pump] %s", mode)
        self._pump = None  # unknown until both writes land
        if mode == "suck":
            self._arm.set_digital_output(self._blow_do, False)
            self._arm.set_digital_output(self._suck_do, True)
        elif mode == "blow":
            self._arm.set_digital_output(self._suck_do, False)
            self._arm.set_digital_output(self._blow_do, True)
        else:
            self._arm.set_digital_output(self._suck_do, False)
            self._arm.set_digital_output(self._blow_do, False)
        self._pump = mode

    def _conveyor_s_left(self) -> float:
        if self._conveyor_off_at_s is None:
            return 0.0
        return max(0.0, self._conveyor_off_at_s - self._clock())

    def _conveyor_on(self) -> None:
        if self._arm.get_mode() == "error":
            raise RefusedError("arm in error")
        logger.info("[conveyor] on")
        self._arm.set_digital_output(self._conveyor_do, True)
        now = self._clock()
        self._conveyor_off_at_s = now + self._conveyor_max_s
        self._conveyor_next_check_s = now + CONVEYOR_CHECK_S

    def _conveyor_off(self) -> None:
        # Due now first: a failed write leaves it reported on, and the next tick's watch retries.
        if self._conveyor_off_at_s is not None:
            self._conveyor_off_at_s = min(self._conveyor_off_at_s, self._clock())
        logger.info("[conveyor] off")
        self._arm.set_digital_output(self._conveyor_do, False)
        self._conveyor_off_at_s = None

    def _force_conveyor_off(self) -> None:
        # For stop, disable and the watch: a failed write never blocks the rest of them.
        try:
            self._conveyor_off()
        except (OSError, RobotError) as error:
            logger.error("[conveyor] could not switch off: %s; use the real E-stop!", error)

    def _watch_conveyor(self) -> None:
        # The arm's mode is also watched all through an Order, packing included.
        off_at = self._conveyor_off_at_s
        if off_at is None and self._active_order is None:
            return
        now = self._clock()
        if off_at is not None and now >= off_at:
            logger.warning("[conveyor] time cap reached or an off is due, off")
            self._force_conveyor_off()
        elif now >= self._conveyor_next_check_s:
            self._conveyor_next_check_s = now + CONVEYOR_CHECK_S
            try:
                is_error = self._arm.get_mode() == "error"
            except (OSError, RobotError) as error:
                logger.warning("[conveyor] could not read the arm mode: %s", error)
                return
            if is_error:
                logger.warning("[conveyor] arm in error, off")
                order = self._active_order
                if order is not None and self._running is order.run:
                    self._halt_order_pack("arm in error")
                else:
                    self._conveyor_off_and_fail_order("arm in error")

    def _take_order(self, event: dict[str, Any]) -> None:
        # ADR-0045: accepted only when its pack starts at once, with every hole named and one
        # Bow; otherwise declined with the reason. The id is remembered only with its answer.
        order_id = event.get("order_id")
        if not isinstance(order_id, str) or not order_id:
            raise ValueError("order_id must be a non-empty string")
        if self._active_order is not None:
            # Not shown: the running Order stays in Robot Status; this one's Quest times out.
            self._order_ids.append(order_id)
            self._check_no_order()
        try:
            gems = event.get("gems")
            if not isinstance(gems, list) or not gems or not all(type(gem) is int for gem in gems):
                raise ValueError("gems must be a non-empty list of Tray Hole ids")
            self._start_pack({"gems": gems})  # no `bow`: an Order always gets one Bow
        except (RefusedError, ValueError, RobotError, OSError) as error:
            self._set_order(Order.declined(order_id, str(error)))
            self._order_ids.append(order_id)
            raise
        self._set_order(
            Order.packing(order_id, self._running, self._clock() + self._pack_timeout_s)
        )
        self._order_ids.append(order_id)

    def _set_order(self, order: Order) -> None:
        self._order = order
        reason = f": {order.reason}" if order.reason else ""
        logger.info("[order] %s %s%s", order.id, order.state, reason)

    @property
    def _active_order(self) -> Order | None:
        order = self._order
        return order if order is not None and order.is_active else None

    def _is_order_run(self, run: _Running) -> bool:
        return self._order is not None and self._order.run is run

    def _check_no_order(self) -> None:
        # While an Order packs or closes, the arm and the conveyor are its alone.
        if (order := self._active_order) is not None:
            raise RefusedError(f"busy: order {order.id!r} is running")

    def _conveyor_off_and_fail_order(self, reason: str) -> None:
        # Nothing resumes after a failed Order (ADR-0045), so the conveyor never runs on alone.
        self._force_conveyor_off()
        if (order := self._active_order) is not None:
            self._set_order(order.failed(reason))

    def _watch_order(self) -> None:
        order = self._active_order
        if order is None:
            return
        now = self._clock()
        if order.state is OrderState.CLOSING:
            if now >= order.deadline_s:
                self._force_conveyor_off()
                self._set_order(order.done())
            return
        run = order.run
        if self._running is run:
            if now >= order.deadline_s:
                logger.error("[order] pack timed out after %g s", self._pack_timeout_s)
                self._halt_order_pack("pack timed out")
            return
        if self._is_stopped or run.index < len(run.preset.steps):
            self._conveyor_off_and_fail_order("stopped" if self._is_stopped else "pack cancelled")
            return
        try:
            self._conveyor_on()
        except (RefusedError, RobotError, OSError) as error:
            self._conveyor_off_and_fail_order(f"conveyor: {error}")
            return
        self._set_order(order.closing(now + self._exit_time_s))

    def _halt_order_pack(self, reason: str) -> None:
        # Halted like a stop (motion reset) and a failed run (pump off); Stop is not latched.
        logger.error("[order] halting the pack: %s", reason)
        self._running = None
        try:
            self._arm.reset()
        except (OSError, RobotError) as error:
            logger.error("[order] halt failed: %s; use the real E-stop!", error)
        self._safe(lambda _: self._end_preset(), {"type": "pump"})
        self._conveyor_off_and_fail_order(reason)

    def _end_preset(self) -> None:
        # A Preset that ends, fails or is cancelled never leaves the pump on; a stop does this on
        # its queued tick, since the UDP thread cancels without touching the outputs.
        self._running = None
        self._set_pump("off")

    def _end_engage(self) -> None:
        # Whenever Engage ends the pump holds (ADR-0026); nothing ever blows on its own.
        self._is_engaged = False
        self._set_pump("off")
        self._end_stream()

    def _end_stream(self) -> None:
        # The streamed moves still queued run out first, so no later move starts from an
        # unknown point; then the arm stops blending.
        if self._is_streaming:
            self._is_streaming = False
            self._stream_pending.clear()
            self._arm.end_stream()

    def _restart_motion(self) -> None:
        self._last_sent = self._filtered = None
        self._stream_pending.clear()
        self._one_euro.reset()

    def _check_not_dragging(self) -> None:
        # Asked right before every move goes to the arm: a move sent during a drag would wait 30 s
        # and then ResetRobot. Never a cached mode.
        if self._arm.get_mode() == "drag":
            raise RefusedError(REASON_DRAG_MODE)

    def _check_can_move(self) -> None:
        if self._is_stopped:
            raise RefusedError("stop latched")
        if self._is_disabled:
            raise RefusedError("disabled")
        self._check_not_running()

    def _check_not_running(self) -> None:
        self._check_no_order()
        if self._running:
            raise RefusedError(f"{self._running.kind} running")

    def _start_preset(self, preset_id: Any) -> None:
        preset = self._presets.get(preset_id) if type(preset_id) is int else None
        if preset is None:
            raise RefusedError(f"unknown preset {preset_id!r}")
        if preset.reason:
            raise RefusedError(f"preset rejected: {preset.reason}")
        self._check_can_start()
        self._start_run(preset)

    def _check_can_start(self) -> None:
        # The run conditions of a Preset and of a pack (ADR-0041).
        self._check_not_running()
        if self._is_stopped:
            raise RefusedError("stop latched")
        if self._is_engaged:
            raise RefusedError("teleop engaged")
        if self._is_disabled:
            raise RefusedError("disabled")
        mode = self._arm.get_mode()
        if mode != "enabled":
            raise RefusedError(f"arm not enabled ({mode})")

    def _start_run(self, preset: Preset, kind: str = "preset", of: int = 0) -> None:
        self._restart_motion()
        self._is_speed_capped = True  # set first: tick() restores the setting if the cap fails
        self._arm.set_speed(min(self._speed, _speed_cap(kind)))  # a failure means no run
        self._set_pump("off")  # the run's own steps may turn it on
        self._running = _Running(preset, kind=kind, of=of)
        logger.info("[%s] %d %s started", kind, preset.id, preset.name)

    def pack_point_refusal(self, target: Pose) -> str | None:
        """Return why `pack` refuses this point (teach mode warns with it), or None.

        A pack point is refused, never clamped (ADR-0041): with no map the reach band, Z and R
        limits refuse it; with a map the map does, as for a move_to.
        """
        _check_finite(*target)
        if not R_MIN_DEG <= target[3] <= R_MAX_DEG:  # with a map too: a move clamps R
            return f"r={target[3]:g} is outside {R_MIN_DEG:g} to {R_MAX_DEG:g} deg"
        if self._workspace_map is None:
            if not Z_MIN_MM <= target[2] <= Z_MAX_MM:
                return f"z={target[2]:g} is outside {Z_MIN_MM:g} to {Z_MAX_MM:g} mm"
            if not _is_in_reach_band(*target[:2]):
                return REASON_OUTSIDE_BAND
        return self._map_refusal(target)

    def _pack_start_pose(self) -> Pose:
        # The first leg is checked from where the arm really is; a dry run has no pose.
        try:
            pose = self._arm.get_pose()
        except (OSError, RobotError):
            pose = None
        if pose and len(pose) >= 4:
            return (pose[0], pose[1], pose[2], pose[3])
        if self._is_dry_run:
            return self._current_robot_pose()
        raise RefusedError("pose unreadable")

    def _start_pack(self, event: dict[str, Any]) -> None:
        wanted, bow = event.get("gems"), event.get("bow", True)
        if (
            not isinstance(wanted, list)
            or not wanted
            or not all(type(g) is int or (isinstance(g, str) and g) for g in wanted)
        ):
            raise ValueError("gems must be a list of Tray Hole ids or names")
        # `bow`: true (the lowest full Bow Spot), false (none), or one spot's id or name.
        is_spot = type(bow) is int or (isinstance(bow, str) and bow != "")
        if type(bow) is not bool and not is_spot:
            raise ValueError("bow must be true, false, or a Bow Spot id or name")
        self._check_can_start()
        settings = self._pack
        if settings is None:
            raise RefusedError("no points file")
        try:
            points = pack.load_points(settings.points_file)
            pack.check_geometry(points, self._pack_solver_refusal, self._segment_refusal)
            gems = pack.pick_gems(points, wanted)
            bow_spot = pack.pick_bow(points, bow if is_spot else None) if bow else None
            if not self._is_dry_run:
                pack.check_writable(settings.points_file)  # before any motion
            start = self._pack_start_pose()
            # Every leg planned and checked now, before any motion; Home is planned when reached.
            steps = pack.build_steps(
                points,
                gems,
                settings,
                start,
                self._pack_leg,
                self._pack_line_refusal,
                self._pack_solver_refusal,
                empty_clearance_mm=FLOOR_CLEARANCE_MM,
                bow=bow_spot,
            )
        except pack.PackError as error:
            raise RefusedError(str(error)) from None
        self._start_run(Preset(0, "pack", steps), kind="pack", of=len(gems))

    def _pack_solver_refusal(self, target: Pose) -> str | None:
        # A pack point: `pack_point_refusal`, then the arm's own solver (None while it is off).
        return self.pack_point_refusal(target) or self._arm.check_reach(*target)

    def _pack_leg(self, start: Pose, target: Pose, clearance_mm: float) -> list[Pose]:
        # One pack leg as a checked Planned Path keeping `clearance_mm` over the Floor Surface.
        # Every point is also asked of the arm's solver.
        try:
            points = self._plan_from(start, target, clearance_mm)
        except RefusedError as error:
            raise pack.PackError(str(error)) from None
        for index, point in enumerate(points):
            if reason := self._arm.check_reach(*point):
                raise pack.PackError(f"point {index} {_format_position_mm(point)}: {reason}")
        return points

    def _pack_line_refusal(self, start: Pose, end: Pose, clearance_mm: float | None) -> str | None:
        # A straight pack MovL (a climb, a descent, the push-out, the pull-in): both ends and the
        # line between, as pack points and a leg, and nowhere under the Floor Surface plus
        # `clearance_mm` (None: the gem's own vertical in its hole, which ends on the floor).
        reason = (
            self._pack_solver_refusal(start)
            or self._pack_solver_refusal(end)
            or self._segment_refusal(start, end)
        )
        if reason or clearance_mm is None:
            return reason
        samples = max(1, math.ceil(math.dist(start[:3], end[:3]) / MOVE_PATH_SAMPLE_MM))
        for sample in range(samples + 1):
            x, y, z, _ = (
                from_value + (to_value - from_value) * sample / samples
                for from_value, to_value in zip(start, end, strict=True)
            )
            if self._is_under_clearance(x, y, z, clearance_mm):
                position = _format_position_mm((x, y, z, 0.0))
                return f"{position} is under the Floor Surface + {clearance_mm:g} mm"
        return None

    def _mark_empty(self, kind: str, spot_id: int) -> None:
        # Written before the lift: a miss cannot be sensed, so the file must never say "full" for
        # a hole the arm has left. If the write fails nothing lifts: the run ends, the pump goes
        # off and the gem falls back into its own hole.
        self._write_full(False, (kind, spot_id))

    def _refill(self) -> None:
        self._check_not_running()
        if self._pack is None:
            raise RefusedError("no points file")
        self._write_full(True)

    def _write_full(self, full: bool, only: tuple[str, int] | None = None) -> None:
        if self._pack is None:
            raise RefusedError("no points file")
        if self._is_dry_run:
            return  # a dry run never marks the real file
        try:
            pack.write_full(self._pack.points_file, full, only)
        except pack.PackError as error:
            raise RefusedError(str(error)) from None

    def _step_preset(self, _: dict[str, Any]) -> None:
        # One step per tick; a wait ends on the clock, never a sleep.
        run = self._running
        if run is None:
            return
        if run.until is not None:
            if self._clock() < run.until:
                return
            run.until, run.index = None, run.index + 1
        if run.index >= len(run.preset.steps):
            self._end_preset()
            return
        step = run.preset.steps[run.index]
        if self._is_stopped:  # a stop may land from the UDP thread between ticks
            return
        if step[0] in ("move", "line", "path", "home"):
            self._check_not_dragging()  # tick() ends the Preset on this refusal
        if step[0] == "move":
            self._arm.move_path(self._plan(self._bounded(*step[1:])))
        elif step[0] == "line":  # a pack leg: a straight MovL, so the checked line is the path
            self._arm.move_path([self._checked_target(*step[1:])])
        elif step[0] == "path":  # a pack leg: the Planned Path checked when the pack started
            self._arm.move_path(list(step[1]))
        elif step[0] == "pump":
            self._set_pump(step[1])
        elif step[0] == "empty":
            self._mark_empty(step[1], step[2])
        elif step[0] in pack.PROGRESS_MARKERS:
            pass  # a pack's progress marker
        elif step[0] == "wait":
            run.until = self._clock() + step[1]
            return
        else:  # home
            self._arm.move_path(self._plan(self._bounded(*HOME_POSE)))
        run.index += 1
        if run.index >= len(run.preset.steps):
            self._end_preset()

    def _bounded(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> Pose:
        # No map: today's reach and Z clamps. With a map only R is clamped here, and
        # `_map_refusal` refuses (never clamps) the rest.
        if self._workspace_map is None:
            return _safe_target(x_mm, y_mm, z_mm, r_deg)
        _check_finite(x_mm, y_mm, z_mm, r_deg)
        return x_mm, y_mm, z_mm, _clamp_r(r_deg)

    def _map_refusal(self, target: Pose, slack_mm: float = 0.0) -> str | None:
        # Why the Workspace Map refuses the target; None with no map (the clamps hold it). The
        # reach band still refuses while the arm's solver check is off (ADR-0036); asked on every
        # target, since the adapter can turn that check off mid-session.
        if self._workspace_map is None:
            return None
        if not self._arm.is_reach_checked and not _is_in_reach_band(*target[:2], slack_mm):
            return REASON_OUTSIDE_BAND
        return self._workspace_map.check(*target)

    def _checked_target(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> Pose:
        # One move's target, clamped with no map, else refused (RefusedError) when the map does.
        target = self._bounded(x_mm, y_mm, z_mm, r_deg)
        reason = self._map_refusal(target)
        if reason:
            raise RefusedError(reason)
        return target

    def _move_planned(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        # ADR-0040: a Planned Path from where the arm is to the target, checked whole (the start,
        # every point, then the line between neighbours), then sent as one blended MovL path.
        self._check_can_move()
        target = self._bounded(x_mm, y_mm, z_mm, r_deg)
        points = self._plan(target)
        self._check_not_dragging()
        self._end_engage()
        self._filtered = None
        self._last_sent = target
        self._arm.move_path(points)

    def _plan(self, target: Pose) -> list[Pose]:
        # The checked Planned Path to the target (RefusedError when none works), also for a Preset
        # step, which is not a move_to and so skips `_check_can_move`.
        return self._plan_from(self._planning_start(), target)

    def _plan_from(
        self, start: Pose, target: Pose, clearance_mm: float = FLOOR_CLEARANCE_MM
    ) -> list[Pose]:
        # The checked Planned Path from `start`, keeping `clearance_mm` over the Floor Surface.
        if reason := self._point_refusal(start, is_start=True):
            raise RefusedError(f"start {_format_position_mm(start)}: {reason}; jog out first")
        first_reason: str | None = None
        for turn_rad in _turns_rad(start, target):
            points = self._path_over_map(start, target, turn_rad, clearance_mm)
            reason = self._path_refusal(start, points) or self._clearance_refusal(
                start, points, clearance_mm
            )
            if reason is None:
                break
            first_reason = first_reason or reason
        else:
            raise RefusedError(first_reason)
        return points

    def _path_over_map(
        self, start: Pose, target: Pose, turn_rad: float, clearance_mm: float
    ) -> list[Pose]:
        if self._workspace_map is None:
            return _planned_path(start, target, turn_rad)
        return _lifted_path(start, target, turn_rad, self._workspace_map.floor_height, clearance_mm)

    def _is_under_clearance(
        self, x_mm: float, y_mm: float, z_mm: float, clearance_mm: float
    ) -> bool:
        # Below the Floor Surface + `clearance_mm`; never with no map or where it has no floor.
        if self._workspace_map is None:
            return False
        floor_mm = self._workspace_map.floor_height(x_mm, y_mm)
        return floor_mm is not None and z_mm < floor_mm + clearance_mm - _HEIGHT_TOLERANCE_MM

    def _clearance_refusal(
        self, start: Pose, points: list[Pose], clearance_mm: float
    ) -> str | None:
        # No point under the Floor Surface + clearance, except on the climb out of a start, or
        # the descent into a target, that is itself under it (ADR-0040): the points from that end
        # on or over its 45 deg ramp. A lift too close to a clear end to rise over the Floor
        # Surface + clearance at 45 deg ends up here, when the map's own check lets it pass.
        if self._workspace_map is None:
            return None
        path = [start, *points]
        low_flags = [self._is_under_clearance(x, y, z, clearance_mm) for x, y, z, _ in path]
        along_mm = _along_mm(path)
        climb_end_index, descent_start_index = 0, len(path)
        while (
            low_flags[0]
            and climb_end_index < descent_start_index
            and path[climb_end_index][2]
            >= start[2] + along_mm[climb_end_index] - _HEIGHT_TOLERANCE_MM
        ):
            climb_end_index += 1
        end_mm = along_mm[-1]
        while (
            low_flags[-1]
            and descent_start_index > climb_end_index
            and path[descent_start_index - 1][2]
            >= path[-1][2] + end_mm - along_mm[descent_start_index - 1] - _HEIGHT_TOLERANCE_MM
        ):
            descent_start_index -= 1
        for index in range(climb_end_index, descent_start_index):
            if low_flags[index]:  # path index 0 is the start, never refused here
                point = path[index]
                reason = _reason_below_clearance(clearance_mm)
                return f"point {index - 1} {_format_position_mm(point)}: {reason}"
        return None

    def _planning_start(self) -> Pose:
        # Where the arm is. An unreadable pose means an unchecked first leg: refused, except in a
        # dry run, which has no arm and uses the fallback pose.
        try:
            pose = self._arm.get_pose()
        except (OSError, RobotError):
            pose = None
        if pose and len(pose) >= 4:
            return (pose[0], pose[1], pose[2], pose[3])
        if getattr(self._arm, "is_dry_run", False):
            return self._current_robot_pose()
        raise RefusedError("pose unreadable: the path cannot start from an unknown pose")

    def _point_refusal(self, point: Pose, *, is_start: bool = False) -> str | None:
        # A Planned Path point: the map's checks, or with no map the reach band and the Z range.
        # J1 is checked for points the arm will go to, not for where it already stands.
        slack_mm = START_TOLERANCE_MM if is_start else 0.0
        if self._workspace_map is not None:
            reason = self._map_refusal(point, slack_mm)
        elif not _is_in_reach_band(*point[:2], slack_mm):
            reason = REASON_OUTSIDE_BAND
        elif point[2] < Z_MIN_MM - slack_mm:
            reason = REASON_BELOW_Z_MIN
        elif point[2] > Z_MAX_MM + slack_mm:
            reason = REASON_ABOVE_Z_MAX
        else:
            reason = None
        if reason or is_start:
            return reason
        j1_min_deg, j1_max_deg = JOINT_LIMITS_DEG["j1"]
        if not j1_min_deg <= math.degrees(math.atan2(point[1], point[0])) <= j1_max_deg:
            return REASON_OUTSIDE_J1
        return None

    def _path_refusal(self, start: Pose, points: list[Pose]) -> str | None:
        # Every point first, then the lines between neighbours (a point is named as itself).
        # A lift over a rough Floor Surface can need more points than one path may carry.
        if len(points) > MOVE_PATH_MAX_POINTS:
            return f"{len(points)} points, over the {MOVE_PATH_MAX_POINTS} a path may carry"
        for index, point in enumerate(points):
            if reason := self._point_refusal(point):
                return f"point {index} {_format_position_mm(point)}: {reason}"
        for index, (leg_start, leg_end) in enumerate(pairwise([start, *points])):
            if reason := self._segment_refusal(leg_start, leg_end):
                # Numbered as in move_path: segment 0 runs from point 0 to point 1.
                name = "first leg" if index == 0 else f"segment {index - 1}"
                ends = f"{_format_position_mm(leg_start)} to {_format_position_mm(leg_end)}"
                return f"{name} {ends}: {reason}"
        return None

    def _segment_refusal(self, start: Pose, end: Pose) -> str | None:
        # MovL runs the straight line, so it is checked too, ends excluded (the points were).
        # With no map the points were clamped into the reach band, but a line between two of
        # them can still cut inside its inner circle.
        steps = math.ceil(math.dist(start[:3], end[:3]) / MOVE_PATH_SAMPLE_MM)
        for step in range(1, steps):
            fraction = step / steps
            x, y, z, r = (s + (e - s) * fraction for s, e in zip(start, end, strict=True))
            if self._workspace_map is None:
                if not _is_in_reach_band(x, y):
                    return REASON_OUTSIDE_BAND
            elif reason := self._map_refusal((x, y, z, r)):
                return reason
        return None

    def _move_path(self, points: list[Pose]) -> None:
        # ADR-0038: every point, then the line between neighbours, passes the checks a move_to
        # target passes before anything is sent. Points go first, so a refused point is named as
        # itself, not as the segment leading into it. The arm then checks every point with its
        # own solver before it moves.
        self._check_can_move()
        targets = [self._bounded(*p) for p in points]
        for index, target in enumerate(targets):
            if reason := self._map_refusal(target):
                raise RefusedError(f"point {index}: {reason}")
        for index, (start, end) in enumerate(pairwise(targets)):
            if reason := self._segment_refusal(start, end):
                raise RefusedError(f"segment {index}: {reason}")
        self._check_not_dragging()
        self._end_engage()
        self._filtered = None
        self._last_sent = targets[-1]  # `_current_robot_pose` falls back to it, as on a move_to
        self._arm.move_path(targets)

    def _start_following(
        self, event: dict[str, Any], robot_origin_mm: tuple[float, float, float]
    ) -> None:
        # The Controller position right now is the arm position right now (ADR-0017). Its yaw
        # (the Controller's forward on the floor, clockwise from above) and the scale are held
        # until Engage ends (ADR-0026).
        try:
            controller_m = (float(event["x"]), float(event["y"]), float(event["z"]))
            yaw_deg = (
                self._fixed_yaw_deg
                if self._fixed_yaw_deg is not None
                else _number(event.get("yaw", 0.0))
            )
        except (KeyError, ValueError, TypeError):
            self._end_engage()  # a bad engage never goes on following the last one
            raise
        self._controller_origin_m = controller_m
        self._yaw_rad = math.radians(yaw_deg)
        self._scale = _engage_scale(event.get("scale"))
        self._robot_origin_mm = robot_origin_mm
        self._is_engaged, self._is_stopped = True, False
        self._restart_motion()

    def _handle_event(self, event: dict[str, Any]) -> None:
        kind = event.get("type")
        if kind == "engage":
            self._check_no_order()
            if self._running:
                self._end_preset()  # engage cancels a Preset
            if self._is_disabled:
                raise RefusedError("disabled")  # engage releases Stop, never Disable
            pose = self._current_robot_pose()
            self._start_following(event, pose[:3])
            self._origin_r_deg = pose[3]
            logger.info(
                "[engage] following the Controller from %s, yaw %.0f deg (%s)",
                self._robot_origin_mm,
                math.degrees(self._yaw_rad),
                "fixed" if self._fixed_yaw_deg is not None else "pointed",
            )
        elif kind == "release":
            if self._is_engaged:
                logger.info("[release] stopped following")
            self._end_engage()
        elif kind == "calibrate":
            self._check_can_move()
            self._start_following(event, DEFAULT_ROBOT_POSE[:3])
            logger.info("[calibrate] Controller origin = %s", self._controller_origin_m)
        elif kind == "stop":
            self._halt()  # the arm was reset in receive(); outputs stay on this thread
            self._conveyor_off_and_fail_order("stopped")
            self._set_pump("off")
            self._end_stream()  # the reset emptied the queue: this only stops the blending
        elif kind in ("pump", "grip"):
            if kind == "pump":
                mode = _pump_mode(event.get("mode"))
            else:
                mode = _on_off_mode(_number(event["value"]))
            if not self._is_engaged:
                raise RefusedError("not engaged")
            self._set_pump(mode)
        elif kind == "conveyor":
            is_on = event.get("on")
            if type(is_on) is not bool:
                raise ValueError(f"conveyor on must be true or false, got {is_on!r}")
            self._check_no_order()
            if is_on:
                self._conveyor_on()
            else:
                self._conveyor_off()
        elif kind == "home":
            self._move_planned(*HOME_POSE)
            self._restart_motion()
        elif kind == "joint":
            # An expert command: JointMovJ sweeps an arc nothing checks (ADR-0040).
            logger.warning("[joint] UNCHECKED: JointMovJ's path is not planned or checked")
            self._check_can_move()
            self._check_not_dragging()
            self._end_engage()
            self._arm.move_joints(
                float(event["j1"]),
                float(event["j2"]),
                float(event["j3"]),
                float(event.get("j4", 0)),
            )
            self._restart_motion()
        elif kind == "speed":
            self._speed = int(event["value"])
            self._arm.set_speed(
                min(self._speed, _speed_cap(self._running.kind)) if self._running else self._speed
            )
        elif kind == "resume":
            self._is_stopped = False
            logger.info("[resume] stop released")
        elif kind == "enable":
            self._arm.enable()
            self._is_disabled = False
        elif kind == "disable":
            self._is_disabled, self._is_engaged = True, False
            self._running = None
            try:
                self._arm.disable()  # first: a failed output write never blocks it
            finally:
                self._conveyor_off_and_fail_order("disabled")
                self._set_pump("off")  # and the pump holds even when disable fails
        elif kind == "clear_error":
            self._arm.clear_error()
        elif kind == "jog":
            self._jog(event["axis"], event["step"])
        elif kind == "preset":
            self._start_preset(event.get("id"))
        elif kind == "move_to":
            self._move_planned(
                float(event["x"]), float(event["y"]), float(event["z"]), float(event["r"])
            )
        elif kind == "pack":
            self._start_pack(event)
        elif kind == "refill":
            self._refill()
        elif kind == "order":
            self._take_order(event)
        elif kind == "move_path":
            self._move_path(_path_points(event.get("points")))
        else:
            raise ValueError(f"unknown type: {kind}")

    def _jog(self, axis: Any, step_mm: Any) -> None:
        if axis not in ("x", "y", "z"):
            raise ValueError(f"jog axis must be x, y or z, got {axis!r}")
        if type(step_mm) not in (int, float) or abs(step_mm) not in JOG_STEPS_MM:
            raise ValueError(f"jog step must be +/- {JOG_STEPS_MM} mm, got {step_mm!r}")
        # ADR-0040: a short Planned Path. A target under the Floor Surface is raised onto it, so
        # a jog down stops on the table and a jog sideways slides along it or onto a block.
        x_mm, y_mm, z_mm, r_deg = self._current_robot_pose()
        x_mm, y_mm, z_mm, r_deg = self._bounded(
            x_mm + (step_mm if axis == "x" else 0),
            y_mm + (step_mm if axis == "y" else 0),
            z_mm + (step_mm if axis == "z" else 0),
            r_deg,
        )
        self._move_planned(*self._raise_to_floor((x_mm, y_mm, z_mm, r_deg)))

    def _raise_to_floor(self, target: Pose) -> Pose:
        if self._workspace_map is not None:
            x, y, z, r = target
            floor_mm = self._workspace_map.floor_height(x, y)
            if floor_mm is not None and z < floor_mm:
                return x, y, floor_mm, r
        return target

    def _map_controller_to_robot(
        self, x_m: float, y_m: float, z_m: float
    ) -> tuple[float, float, float]:
        # Unity: X right, Y up, Z forward (m) -> MG400: X forward, Y left, Z up (mm), relative
        # to where engage happened. The floor-plane move is turned by -yaw, so a move the way the
        # Controller pointed at Engage goes to the arm's front; up is never turned.
        origin_m = self._controller_origin_m
        mm_per_m = 1000 * self._scale
        dx_mm, up_mm, dz_mm = (
            (v - o) * mm_per_m for v, o in zip((x_m, y_m, z_m), origin_m, strict=True)
        )
        cos_yaw, sin_yaw = math.cos(self._yaw_rad), math.sin(self._yaw_rad)
        forward_mm = dz_mm * cos_yaw + dx_mm * sin_yaw
        left_mm = dz_mm * sin_yaw - dx_mm * cos_yaw
        x0_mm, y0_mm, z0_mm = self._robot_origin_mm
        return x0_mm + forward_mm, y0_mm + left_mm, z0_mm + up_mm

    def _follow(self, message: dict[str, Any], received_at: float, generation: int) -> None:
        if self._is_stopped or self._is_disabled or self._running:
            return
        if self._active_order is not None:
            return  # a closing Order holds the arm still
        started_at = self._clock()
        if message.get("frame", "robot") == "headset":
            if not self._is_engaged:
                return  # Grip not held: the Deadman
            x, y, z = self._map_controller_to_robot(
                float(message["x"]), float(message["y"]), float(message["z"])
            )
            r = float(message.get("r", self._origin_r_deg))  # R stays where it was
        else:
            x, y, z = float(message["x"]), float(message["y"]), float(message["z"])
            r = float(message.get("r", 0))
        target = self._bounded(x, y, z, r)

        previous = self._filtered
        filtered = (
            target
            if previous is None
            else tuple(
                SMOOTHING * p + (1 - SMOOTHING) * t for p, t in zip(previous, target, strict=True)
            )
        )
        # The map checks the filtered pose, the one that would be sent. A refused one is
        # skipped, and the filter stays where it was, so it never drifts toward it.
        reason = self._map_refusal(filtered)
        if reason:
            if self._last_result != ("pose", "refused", reason):
                logger.warning("[refused] pose: %s", reason)
            self._last_result = ("pose", "refused", reason)
        else:
            last = self._last_sent
            if (
                last is None
                or math.dist(filtered[:3], last[:3]) > DEADBAND_MM
                or abs(filtered[3] - last[3]) > R_DEADBAND_DEG
            ):
                try:
                    self._check_not_dragging()
                except RefusedError:
                    # The arm was moved by hand, so the Engage mapping no longer matches it: end
                    # Engage (a new one reads the pose) rather than jump back when the drag ends.
                    self._end_engage()
                    self._restart_motion()
                    raise
                if generation != self._follow_generation or self._clock() - received_at >= STALE_S:
                    return
                self._last_sent = filtered  # set first: a target that errors is not resent
                self._send_follow_move(filtered, received_at, started_at)
            self._filtered = filtered
            if self._last_result[:2] == ("pose", "refused"):
                self._last_result = ("pose", "done", "")

        if "grip" in message and self._is_engaged and generation == self._follow_generation:
            self._set_pump(_on_off_mode(_number(message["grip"])))

    def _send_follow_move(
        self, target: Pose, received_at: float, started_at: float, *, is_stream: bool = False
    ) -> None:
        motion_at = self._clock()
        try:
            if is_stream:
                self._arm.stream_to(*target)
            else:
                self._arm.move_to(*target)
        finally:
            if self._trace_follow:
                logger.info(
                    "[follow] mode=%s pose_age_ms=%.1f prepare_ms=%.1f arm_call_ms=%.1f%s",
                    "MovL-stream" if is_stream else "MovJ",
                    1000 * (started_at - received_at),
                    1000 * (motion_at - started_at),
                    1000 * (self._clock() - motion_at),
                    f" queued={len(self._stream_pending)}" if is_stream else "",
                )

    def _stream_follow(self, message: dict[str, Any], received_at: float, generation: int) -> None:
        # Mode B of Docs/research/mg400-teleop-command-mode.md: the newest headset pose, mapped
        # and 1-euro filtered, goes out as one blended MovL that is not waited for, while the arm
        # has fewer than STREAM_QUEUE targets left to reach. The map checks the target and the
        # straight line to it from the last one sent, the line the MovL runs.
        if self._is_stopped or self._is_disabled or self._running or not self._is_engaged:
            return  # not Engaged: the Deadman
        if self._active_order is not None:
            return  # a closing Order holds the arm still
        started_at = self._clock()
        if "grip" in message and generation == self._follow_generation:  # only while Engaged
            self._set_pump(_on_off_mode(_number(message["grip"])))
        x, y, z = self._map_controller_to_robot(
            float(message["x"]), float(message["y"]), float(message["z"])
        )
        r = float(message.get("r", self._origin_r_deg))  # R stays where it was
        target = self._raise_to_floor(self._bounded(x, y, z, r))
        filtered = self._raise_to_floor(self._one_euro.filter(target, received_at))
        last = self._last_sent or self._current_robot_pose()  # first: where the arm is
        if (
            math.dist(filtered[:3], last[:3]) <= STREAM_DEADBAND_MM
            and abs(filtered[3] - last[3]) <= R_DEADBAND_DEG
        ):
            return
        if self._stream_queue_depth() >= STREAM_QUEUE:
            return  # the arm is still behind: the next tick sends a newer pose
        reason = self._map_refusal(filtered) or self._segment_refusal(last, filtered)
        if reason:
            raise RefusedError(reason)  # skipped; a later pose may be allowed again
        try:
            self._check_not_dragging()
        except RefusedError:
            self._end_engage()  # the Engage mapping no longer matches a hand-moved arm
            self._restart_motion()
            raise
        if generation != self._follow_generation or self._clock() - received_at >= STREAM_STALE_S:
            return
        self._is_streaming = True
        self._last_sent = filtered  # set first: a target that errors is not resent
        self._stream_pending.append((filtered, self._clock()))
        self._send_follow_move(filtered, received_at, started_at, is_stream=True)
        if self._last_result[:2] == ("pose", "refused"):
            self._last_result = ("pose", "done", "")

    def _stream_queue_depth(self) -> int:
        # How many streamed targets the arm has not reached yet. The 4-axis feedback has no
        # command id, so this compares them with the arm's pose: the oldest is reached when the
        # arm is near it, or nearer the next one than the oldest is. One never seen reached is
        # dropped after STREAM_PENDING_MAX_S, and with no pose to read (a dry run) none waits.
        pending = self._stream_pending
        now = self._clock()
        while pending and now - pending[0][1] > STREAM_PENDING_MAX_S:
            pending.popleft()
        if not pending:
            return 0
        pose = self._arm.get_pose()
        if not pose or len(pose) < 3:
            if getattr(self._arm, "is_dry_run", False):
                pending.clear()
            return len(pending)
        while pending:
            oldest = pending[0][0]
            following = pending[1][0] if len(pending) > 1 else None
            if math.dist(pose[:3], oldest[:3]) <= STREAM_ARRIVE_MM or (
                following is not None
                and math.dist(pose[:3], following[:3]) <= math.dist(oldest[:3], following[:3])
            ):
                pending.popleft()
            else:
                break
        return len(pending)

    def _safe(
        self, handler: Callable[[dict[str, Any]], None], message: dict[str, Any]
    ) -> str | None:
        # Returns None when done, else why it was refused.
        try:
            handler(message)
        except RefusedError as error:
            logger.warning("[refused] %s: %s", message.get("type"), error)
            return str(error)
        except (KeyError, ValueError, TypeError) as error:
            logger.warning("[!] bad message skipped: %s (%r)", message, error)
            return f"bad message: {error}"
        except RobotError as error:
            logger.warning("[arm error] %s; skipped, waiting for the next value", error)
            self._filtered = None
            self._stream_pending.clear()  # a recovery empties the arm's queue
            return str(error)
        except OSError as error:
            logger.warning("[link] %s; retrying next tick", error)
            return f"link: {error}"
        return None
