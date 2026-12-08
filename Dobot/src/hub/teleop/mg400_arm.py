"""MG400 Arm adapter: the core's `Arm` over the dashboard (29999) and motion (30003) ports.

Ported from the teammate's `teleop/mg400_control.py` with its error handling unchanged.
"""

import logging
import math
import re
import threading
import time
from collections.abc import Callable, Sequence

from hub.dashboard import Dashboard
from hub.teleop.core import (
    DEFAULT_ROBOT_POSE,
    JOINT_LIMITS_DEG,
    MAX_REACH_MM,
    MIN_REACH_MM,
    ArmRefusedError,
    Pose,
    RobotError,
)

logger = logging.getLogger(__name__)

SOLVER_REFUSES = "the arm's solver refuses it: "

MODE_NAMES = {
    1: "INIT",
    2: "BRAKE_OPEN",
    4: "DISABLED",
    5: "ENABLED(idle)",
    6: "BACKDRIVE",
    7: "RUNNING",
    8: "RECORDING",
    9: "ERROR",
    10: "PAUSE",
    11: "JOG",
}
_MODE_DISABLED, _MODE_IDLE, _MODE_RUNNING, _MODE_ERROR, _MODE_PAUSE = 4, 5, 7, 9, 10
_MODE_INIT, _MODE_BRAKE_OPEN = 1, 2
_MODES_DRAG = (6, 8)  # BACKDRIVE and RECORDING: the arm is moved by hand
_MODES_ENABLED = (_MODE_IDLE, _MODE_RUNNING, 11)  # idle, running, jog
_START_GRACE_S = 0.3  # a move that never shows RUNNING counts as done after this
_RECOVER_SETTLE_S = 0.3
_ENABLE_SETTLE_S = 1.0
_BAND_TOLERANCE_MM = 1e-6  # float noise only: the core's clamp lands exactly on the band edge
# move_path (ADR-0038): MovL per point, blended by the dashboard's CP(ratio) continuous-path
# setting, 1-100 % (Dobot TCP-IP-4Axis-Python dobot_api.py: DobotApiDashboard.CP, "Set smooth
# transition ratio", and DobotApiMove.MovL on the motion port). CP(20) and MovL ran on our arm
# on 2026-12-06; how many mm of corner a ratio cuts (ADR-0038 wants ~0.3 mm) is unmeasured.
# 20 still stopped at every 20 mm point at speed 20; 100 ran a straight row almost without
# stopping (robot test 2026-12-06). Sweep rows are straight, so no corner is cut there.
PATH_BLEND_PCT = 100
# After a path, blending goes back to the least the arm takes: it refused CP(0) (-40001).
PATH_NO_BLEND_PCT = 1
# A first point this close to where the arm already is is skipped: a zero-length first MovL made
# the arm all but stop at the next point (robot test 2026-12-06).
_SAME_POSE_MM = 0.5
_SAME_POSE_DEG = 0.5
PATH_S_PER_POINT = 2.0  # a path's wait grows by this per point over the one-move timeout


def is_ok_reply(reply: str) -> bool:
    """True when a dashboard reply starts with error code 0."""
    return reply.split(",", 1)[0].strip() == "0"


def parse_values(reply: str) -> list[float] | None:
    """Return the numbers inside the reply's first {...}, or None when there are none."""
    match = re.search(r"\{([^}]*)\}", reply)
    if not match:
        return None
    try:
        return [float(v) for v in match.group(1).split(",") if v.strip()]
    except ValueError:
        return None


def _check_joints(j1_deg: float, j2_deg: float, j3_deg: float, j4_deg: float) -> None:
    for name, value in zip(("j1", "j2", "j3", "j4"), (j1_deg, j2_deg, j3_deg, j4_deg), strict=True):
        low, high = JOINT_LIMITS_DEG[name]
        if not low <= value <= high:
            raise ArmRefusedError(f"{name} = {value:.1f} deg is outside {low}..{high} deg")


class MG400Arm:
    """Drives the MG400; moves wait by polling RobotMode() and recover from alarms."""

    def __init__(
        self,
        dashboard: Dashboard,
        motion: Dashboard,
        *,
        move_timeout_s: float = 30.0,
        poll_s: float = 0.05,
        clock: Callable[[], float] = time.monotonic,
        sleep: Callable[[float], None] = time.sleep,
    ) -> None:
        """Connect both ports; `clock` and `sleep` are injectable so tests never wait."""
        self._dashboard = dashboard
        self._motion = motion
        self._move_timeout_s = move_timeout_s
        self._poll_s = poll_s
        self._clock = clock
        self._sleep = sleep
        # The shell's UDP thread sends stop (ResetRobot) while the control loop waits on a
        # move, so each port is used by one thread at a time.
        self._dashboard_lock = threading.RLock()
        self._motion_lock = threading.RLock()
        self._is_inverse_solution_check_on = True  # switches itself off when the firmware lacks it
        self._is_inverse_solution_confirmed = False  # by the probe in enable()
        self._is_sending_path = False  # move_path is queueing its MovL commands
        self._is_path_reset = False  # a reset landed while it was: send no more
        self._is_streaming = False  # CP is set for streamed MovL moves
        dashboard.connect()
        motion.connect()
        logger.info("[OK] connected to the MG400")

    def reset(self) -> None:
        """Stop all motion at once (ResetRobot), a path still being sent included."""
        self._send_dashboard("ResetRobot()")
        if self._is_sending_path:
            # move_path sends no MovL once this flag is set under the motion lock; a second
            # ResetRobot stops the one that went out between the first and the flag.
            with self._motion_lock:
                self._is_path_reset = True
            self._send_dashboard("ResetRobot()")

    def get_pose(self) -> list[float] | None:
        """Return X, Y, Z, R and the rest of GetPose(); empty or None when the reply has none."""
        # Quiet: Robot Status reads the pose 4 times a second.
        return parse_values(self._send_dashboard("GetPose()", is_verbose=False))

    def set_digital_output(self, index: int, is_on: bool) -> None:
        """Switch one digital output."""
        self._send_dashboard(f"DO({index},{1 if is_on else 0})")

    def move_to(
        self, x_mm: float, y_mm: float, z_mm: float, r_deg: float, *, is_blocking: bool = True
    ) -> None:
        """Check the joints with InverseSolution(), MovJ, and by default wait until done."""
        self._check_inverse_solution(x_mm, y_mm, z_mm, r_deg)
        self._run_move(f"MovJ({x_mm:.2f},{y_mm:.2f},{z_mm:.2f},{r_deg:.2f})", is_blocking)

    def move_path(self, points: Sequence[Pose]) -> None:
        """Solve every pose first, then MovL through all of them blended by CP; wait for the last.

        Raises:
            ArmRefusedError: InverseSolution() refused a pose, "point <index>: <reason>"; nothing
                was sent.
            RobotError: the arm refused a command, alarmed, lost the link or was reset mid-path;
                it was stopped.
        """
        for index, point in enumerate(points):
            try:
                self._check_inverse_solution(*point)
            except ArmRefusedError as error:
                raise ArmRefusedError(f"point {index}: {error}") from error
        if self._robot_mode() in (_MODE_ERROR, _MODE_PAUSE, _MODE_DISABLED):
            self._recover()
        points = self._skip_start_under_arm(points)
        if not points:
            return  # the only point is where the arm already is
        self._send_checked(f"CP({PATH_BLEND_PCT})")
        self._is_path_reset = False
        self._is_sending_path = True
        try:
            for x_mm, y_mm, z_mm, r_deg in points:
                self._send_path_point(f"MovL({x_mm:.2f},{y_mm:.2f},{z_mm:.2f},{r_deg:.2f})")
            self._is_sending_path = False
            self._wait_done(self._move_timeout_s + len(points) * PATH_S_PER_POINT)
        finally:
            self._is_sending_path = False
            self._restore_no_blending()

    def stream_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        """Check the joints, queue one MovL blended by CP into the last, and return at once.

        Raises:
            ArmRefusedError: InverseSolution() refused the pose; nothing was sent.
            RobotError: the arm refused the MovL; it was stopped and recovered.
        """
        self._check_inverse_solution(x_mm, y_mm, z_mm, r_deg)
        if not self._is_streaming:
            if self._robot_mode() in (_MODE_ERROR, _MODE_PAUSE, _MODE_DISABLED):
                self._recover()
            self._send_checked(f"CP({PATH_BLEND_PCT})")
            self._is_path_reset = False
            self._is_streaming = True
        self._send_path_point(f"MovL({x_mm:.2f},{y_mm:.2f},{z_mm:.2f},{r_deg:.2f})")

    def end_stream(self) -> None:
        """Wait for the streamed MovL moves still queued, then blend as little as possible."""
        self._is_streaming = False
        try:
            self._wait_done()
        finally:
            self._restore_no_blending()

    def move_joints(
        self,
        j1_deg: float,
        j2_deg: float,
        j3_deg: float,
        j4_deg: float,
        *,
        is_blocking: bool = True,
    ) -> None:
        """Check the joint limits, JointMovJ, and by default wait until done."""
        _check_joints(j1_deg, j2_deg, j3_deg, j4_deg)
        self._run_move(
            f"JointMovJ({j1_deg:.2f},{j2_deg:.2f},{j3_deg:.2f},{j4_deg:.2f})", is_blocking
        )

    def set_speed(self, percent: int) -> None:
        """Set the speed factor, clamped to 1-100 %."""
        self._send_checked(f"SpeedFactor({int(max(1, min(100, percent)))})")

    def enable(self) -> None:
        """Clear errors, enable the motors (RobotError if refused), then probe InverseSolution()."""
        self._send_dashboard("ClearError()")
        self._send_checked("EnableRobot()")
        self._sleep(_ENABLE_SETTLE_S)
        self._probe_inverse_solution()

    @property
    def is_reach_checked(self) -> bool:
        """True while InverseSolution() checks every move: probed by enable(), not since off."""
        return self._is_inverse_solution_confirmed and self._is_inverse_solution_check_on

    def check_reach(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return why InverseSolution() refuses the pose, or None (also while the check is off)."""
        if not self._is_inverse_solution_check_on:
            return None
        return self._solver_refusal(x_mm, y_mm, z_mm, r_deg)

    def disable(self) -> None:
        """Disable the motors."""
        self._send_dashboard("DisableRobot()")

    def clear_error(self) -> None:
        """Clear the alarm; no Continue(), so nothing left in the queue starts moving."""
        self._send_dashboard("ClearError()")

    def start_drag(self) -> None:
        """Enter drag mode (StartDrag): the arm is moved by hand. Refused under an alarm."""
        self._send_checked("StartDrag()")

    def stop_drag(self) -> None:
        """Leave drag mode (StopDrag)."""
        self._send_checked("StopDrag()")

    def _send_checked(self, command: str) -> None:
        reply = self._send_dashboard(command)
        if not is_ok_reply(reply):
            raise RobotError(f"arm refused {command}: {reply}")

    def get_mode(self) -> str:
        """Return "enabled", "disabled", "drag", "error" or "unknown" from RobotMode()."""
        mode = self._robot_mode()
        if mode in _MODES_DRAG:
            return "drag"
        if mode in (_MODE_ERROR, _MODE_PAUSE):
            return "error"
        if mode in (_MODE_INIT, _MODE_BRAKE_OPEN, _MODE_DISABLED):  # motors not on
            return "disabled"
        return "enabled" if mode in _MODES_ENABLED else "unknown"

    def get_error_id(self) -> int:
        """Return the first id in GetErrorID(), 0 when there is none."""
        match = re.search(r"\{(.*)\}", self._send_dashboard("GetErrorID()", is_verbose=False))
        ids = re.findall(r"\d+", match.group(1)) if match else []
        return int(ids[0]) if ids else 0

    def close(self) -> None:
        """Close both ports."""
        self._dashboard.close()
        self._motion.close()
        logger.info("[OK] connection closed")

    def _send(
        self, port: Dashboard, lock: threading.RLock, command: str, *, is_verbose: bool
    ) -> str:
        with lock:
            try:
                return self._exchange(port, command, is_verbose)
            except OSError as error:  # timeouts and dropped links included
                logger.warning("  [!] %s: %s; reconnecting and retrying once", command, error)
                port.connect()
                return self._exchange(port, command, is_verbose)

    @staticmethod
    def _exchange(port: Dashboard, command: str, is_verbose: bool) -> str:
        reply = port.send(command)
        if not reply:
            raise ConnectionError("the arm closed the connection")
        logger.log(
            logging.INFO if is_verbose else logging.DEBUG, "  >> %-45s << %s", command, reply
        )
        return reply

    def _send_dashboard(self, command: str, *, is_verbose: bool = True) -> str:
        return self._send(self._dashboard, self._dashboard_lock, command, is_verbose=is_verbose)

    def _robot_mode(self) -> int | None:
        values = parse_values(self._send_dashboard("RobotMode()", is_verbose=False))
        return int(values[0]) if values else None

    def _recover(self) -> None:
        logger.warning("  [recover] error: %s", self._send_dashboard("GetErrorID()"))
        self._send_dashboard("ClearError()")
        self._send_dashboard("Continue()")  # after a collision; older firmware may lack it
        self._sleep(_RECOVER_SETTLE_S)
        if self._robot_mode() == _MODE_DISABLED:
            self._send_dashboard("EnableRobot()")
            self._sleep(_ENABLE_SETTLE_S)
        with self._motion_lock:
            self._motion.connect()  # clears the motion port's queue and stuck state
        self._is_streaming = False  # the next streamed move sets CP again
        logger.warning("  [recover] done, RobotMode = %s", MODE_NAMES.get(self._robot_mode(), "?"))

    def _wait_done(self, timeout_s: float | None = None) -> None:
        # Polls RobotMode() instead of Sync(): Sync() never answers once the arm alarms.
        timeout_s = self._move_timeout_s if timeout_s is None else timeout_s
        start = self._clock()
        has_run = False
        while True:
            mode = self._robot_mode()
            if mode in (_MODE_ERROR, _MODE_PAUSE):
                self._recover()
                raise RobotError(f"arm went {MODE_NAMES[mode]} during the move (hit or limit)")
            if mode == _MODE_RUNNING:
                has_run = True
            elif mode == _MODE_IDLE and (has_run or self._clock() - start > _START_GRACE_S):
                return
            elif mode == _MODE_DISABLED:
                self._recover()
                raise RobotError("motors were disabled during the move")
            if self._clock() - start > timeout_s:
                self._send_dashboard("ResetRobot()")
                raise RobotError(f"move took longer than {timeout_s} s")
            self._sleep(self._poll_s)

    def _run_move(self, command: str, is_blocking: bool) -> None:
        # An alarm left from the last move would make this one do nothing.
        if self._robot_mode() in (_MODE_ERROR, _MODE_PAUSE, _MODE_DISABLED):
            self._recover()
        reply = self._send(self._motion, self._motion_lock, command, is_verbose=True)
        if not is_ok_reply(reply):
            self._recover()
            raise RobotError(f"arm refused {command}: {reply}")
        if is_blocking:
            self._wait_done()

    def _send_path_point(self, command: str) -> None:
        # No reconnect-and-retry as _send does: a reconnect clears the points already queued,
        # and the arm would then run a straight line from where it is that was never checked.
        with self._motion_lock:
            if self._is_path_reset:
                raise RobotError("the path was stopped by a reset")
            try:
                reply = self._exchange(self._motion, command, is_verbose=True)
            except OSError as error:
                reply = f"link lost: {error}"
        if not is_ok_reply(reply):
            self.reset()  # the points already queued must not run on their own
            self._recover()
            raise RobotError(f"arm refused {command}: {reply}")

    def _skip_start_under_arm(self, points: Sequence[Pose]) -> Sequence[Pose]:
        # The skipped point was checked like the rest; leaving it out moves nothing.
        pose = self.get_pose()
        if not pose or len(pose) < 4:
            return points
        x_mm, y_mm, z_mm, r_deg = points[0]
        is_same = (
            math.dist(pose[:3], (x_mm, y_mm, z_mm)) <= _SAME_POSE_MM
            and abs(pose[3] - r_deg) <= _SAME_POSE_DEG
        )
        return points[1:] if is_same else points

    def _restore_no_blending(self) -> None:
        # Every other move waits for the arm anyway, but blend as little as possible after a path.
        self._is_streaming = False  # a later streamed move sets CP again
        command = f"CP({PATH_NO_BLEND_PCT})"
        try:
            reply = self._send_dashboard(command)
        except OSError as error:
            logger.warning(
                "  [!] %s failed: %s; the arm may still blend queued moves", command, error
            )
            return
        if not is_ok_reply(reply):
            logger.warning(
                "  [!] %s refused: %s; the arm may still blend queued moves", command, reply
            )

    def _ask_inverse_solution(
        self, x_mm: float, y_mm: float, z_mm: float, r_deg: float
    ) -> tuple[str, list[float] | None]:
        # The reply, and its joint angles when the arm solved the pose. A firmware without the
        # command turns the check off for good.
        reply = self._send_dashboard(
            f"InverseSolution({x_mm},{y_mm},{z_mm},{r_deg},0,0)", is_verbose=False
        )
        joints = parse_values(reply)
        if is_ok_reply(reply) and joints and len(joints) >= 4:
            return reply, joints
        if "not" in reply.lower() or "unknown" in reply.lower() or not reply:
            logger.warning(
                "  [!] this firmware has no InverseSolution(); check off, the reach band applies"
            )
            self._is_inverse_solution_check_on = False
        return reply, None

    def _probe_inverse_solution(self) -> None:
        # ADR-0036: the Reach Edge replaces the reach band only while InverseSolution() checks
        # every move, so ask once now, at the pose the arm is at, rather than on the first move.
        # Anything unclear counts as off: the band applies.
        self._is_inverse_solution_confirmed = False
        try:
            pose = self.get_pose()
            x, y, z, r = pose[:4] if pose and len(pose) >= 4 else DEFAULT_ROBOT_POSE
            reply, joints = self._ask_inverse_solution(x, y, z, r)
        except OSError as error:
            logger.warning("  [!] InverseSolution() probe failed: %s; reach band applies", error)
            return
        if joints:
            self._is_inverse_solution_confirmed = True
        elif self._is_inverse_solution_check_on:
            logger.warning("  [!] unclear InverseSolution() probe: %s; reach band applies", reply)

    def _solver_refusal(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        # Why the arm's solver refuses the pose; None when it solves it within the joint limits,
        # or when this very question finds the firmware has no InverseSolution().
        reply, joints = self._ask_inverse_solution(x_mm, y_mm, z_mm, r_deg)
        if joints:
            try:
                _check_joints(*joints[:4])
            except ArmRefusedError as error:
                return str(error)
            return None
        if self._is_inverse_solution_check_on:
            return f"({x_mm}, {y_mm}, {z_mm}, {r_deg}) is unreachable: {reply}"
        return None

    def _check_inverse_solution(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        # Ask the arm for the joint angles first, so a joint-limit alarm never happens.
        # Invariant (the flag can flip on another thread at any line): return only after this
        # call got joint angles for this pose; otherwise refuse, or hold the reach band.
        if self._is_inverse_solution_check_on:
            # The Bridge may have let this target past the reach band because the check was on:
            # if the check turns off now, this move goes nowhere.
            was_reach_checked = self.is_reach_checked
            reason = self._solver_refusal(x_mm, y_mm, z_mm, r_deg)
            if reason:
                raise ArmRefusedError(f"{SOLVER_REFUSES}{reason}")
            if self._is_inverse_solution_check_on:
                return
            if was_reach_checked:
                raise ArmRefusedError(
                    f"{SOLVER_REFUSES}({x_mm}, {y_mm}, {z_mm}, {r_deg}) not checked:"
                    " InverseSolution() turned off"
                )
        # The check is off: the reach band is the cap here, whatever the Bridge read before (the
        # recorder thread can turn the check off between its decision and this move; ADR-0036).
        if (
            not MIN_REACH_MM - _BAND_TOLERANCE_MM
            <= math.hypot(x_mm, y_mm)
            <= (MAX_REACH_MM + _BAND_TOLERANCE_MM)
        ):
            raise ArmRefusedError(
                f"({x_mm}, {y_mm}) is outside the reach band {MIN_REACH_MM:g}-{MAX_REACH_MM:g} mm"
                " and the InverseSolution() check is off"
            )
