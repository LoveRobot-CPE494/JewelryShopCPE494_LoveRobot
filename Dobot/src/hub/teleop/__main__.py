"""Teleop Bridge shell: UDP on 9000 in, MG400 out, Robot Status on 9001 back (ADR-0017, 0024).

    python -m hub.teleop --dry-run          # no arm: log each command instead
    python -m hub.teleop --ip 192.168.1.6   # the real arm (Robot pen)

With a Workspace Map file (ADR-0034) every Teleop move is checked against it, and its Reach Edge
replaces the estimated reach band while the arm's own InverseSolution() checks every move
(ADR-0036). Without a map, or with a bad one, the estimated clamps apply; with the arm's check
off, the reach band applies even with a map. The log says so loudly either way.
"""

import _thread
import argparse
import importlib.util
import json
import logging
import math
import socket
import subprocess
import sys
import threading
import time
from collections.abc import Callable, Sequence
from pathlib import Path

from hub.dashboard import TcpDashboard
from hub.teleop import teach
from hub.teleop.beacon import start_beacon
from hub.teleop.core import (
    CONVEYOR_DO,
    CONVEYOR_MAX_S,
    EXIT_TIME_S,
    MAX_REACH_MM,
    MAX_STREAM_HZ,
    MIN_REACH_MM,
    PACK_TIMEOUT_S,
    PUMP_BLOW_DO,
    PUMP_SUCK_DO,
    STATUS_HZ,
    STATUS_PORT,
    STREAM_HZ,
    UDP_PORT,
    Z_MAX_MM,
    Z_MIN_MM,
    Arm,
    Pose,
    RobotError,
    TeleopCore,
    load_bridge_workspace_map,
    load_presets,
)
from hub.teleop.mg400_arm import MG400Arm
from hub.teleop.pack import (
    DEFAULT_BLOW_WAIT_MS,
    DEFAULT_BOW_SUCK_WAIT_MS,
    DEFAULT_BOW_WAIT_MS,
    DEFAULT_SUCK_WAIT_MS,
    PackError,
    PackSettings,
    check_writable,
)
from hub.teleop.record_map import MapRecorder, run_keys
from hub.teleop.workspace_map import WorkspaceMap, WorkspaceMapError, load_map_file

logger = logging.getLogger("hub.teleop")

DASHBOARD_PORT = 29999
MOTION_PORT = 30003
DEFAULT_PRESETS = Path(__file__).parents[3] / "presets.json"  # Dobot/presets.json
DEFAULT_POINTS = Path(__file__).parents[3] / "points.csv"  # Dobot/points.csv
DEFAULT_WORKSPACE_MAP = Path(__file__).parents[3] / "config" / "workspace_map.json"
# The UDP maximum: a 100-point move_path is ~8 KB of JSON, and on Windows a datagram larger than
# the buffer raises instead of being cut short.
_DATAGRAM_BYTES = 65535


def start_map_plot(
    path: Path,
    *,
    popen: Callable[[list[str]], object] = subprocess.Popen,
    has_matplotlib: Callable[[], bool] = lambda: importlib.util.find_spec("matplotlib") is not None,
) -> None:
    """Open the coverage plot of `path` in its own process, so the Bridge never loads matplotlib."""
    if not has_matplotlib():
        logger.warning("[plot] no coverage plot: matplotlib is missing (pip install -e Dobot[map])")
        return
    popen([sys.executable, "-m", "hub.teleop.map_plot", str(path)])
    logger.info("[plot] coverage plot of %s opened in its own window", path)


def load_workspace_map_or_warn(path: Path) -> WorkspaceMap | None:
    """Build the Workspace Map from `path`, or return None (the clamps) and warn loudly."""
    start_s = time.perf_counter()
    try:
        workspace_map = load_bridge_workspace_map(path)
    except WorkspaceMapError as error:
        logger.warning(
            "[map] !!! NO WORKSPACE MAP: %s. Using the ESTIMATED clamps instead (reach %g-%g mm,"
            " Z %g-%g mm), which know nothing about the table or obstacles.",
            error,
            MIN_REACH_MM,
            MAX_REACH_MM,
            Z_MIN_MM,
            Z_MAX_MM,
        )
        return None
    logger.info("[map] %s: grid built in %.0f ms", path, (time.perf_counter() - start_s) * 1000)
    if not workspace_map.has_ceiling:
        logger.warning(
            "[map] %s has no Reach Ceiling (a version 1 map): only Z_MAX %g mm caps the height."
            " Build one: python -m hub.teleop.drag_log --into-map %s drag-log-*.csv",
            path,
            Z_MAX_MM,
            path,
        )
    return workspace_map


ENABLE_WAIT_S = 60.0  # how long start-up waits for a booting arm
ENABLE_RETRY_S = 2.0


def enable_arm(
    arm: MG400Arm,
    speed_percent: int,
    *,
    clock: Callable[[], float] = time.monotonic,
    sleep: Callable[[float], None] = time.sleep,
) -> None:
    """Enable the arm and set its speed; while it answers Initializing, retry up to the limit.

    Any other refusal, or Initializing past the limit, raises RobotError at once.
    """
    deadline = clock() + ENABLE_WAIT_S
    while True:
        try:
            arm.enable()
            break
        except RobotError as error:
            if "Initializing" not in str(error) or clock() >= deadline:
                raise
            logger.warning("waiting for the MG400 to finish initializing")
            sleep(ENABLE_RETRY_S)
    arm.set_speed(speed_percent)


def _log_call(name: str, *args: object) -> None:
    shown = tuple(round(a, 1) if isinstance(a, float) else a for a in args)
    logger.info("  [dry-run] %s%s", name, shown)


class DryRunArm:
    """Logs each Arm call instead of moving; it has no pose, so engage uses the default."""

    def __init__(self) -> None:
        """Start enabled, as the real arm is after start-up."""
        self._mode = "enabled"
        self.is_dry_run = True  # the core plans from a fallback pose: there is no arm to read

    def enable(self) -> None:
        """Log EnableRobot."""
        _log_call("enable")
        self._mode = "enabled"

    def disable(self) -> None:
        """Log DisableRobot."""
        _log_call("disable")
        self._mode = "disabled"

    def clear_error(self) -> None:
        """Log ClearError."""
        _log_call("clear_error")

    def get_mode(self) -> str:
        """Return the mode the last enable or disable left."""
        return self._mode

    def start_drag(self) -> None:
        """Log StartDrag; the mode becomes "drag"."""
        _log_call("start_drag")
        self._mode = "drag"

    def stop_drag(self) -> None:
        """Log StopDrag; the mode goes back to "enabled"."""
        _log_call("stop_drag")
        self._mode = "enabled"

    def get_error_id(self) -> int:
        """Return 0: a dry run has no alarms."""
        return 0

    def reset(self) -> None:
        """Log ResetRobot."""
        _log_call("reset")

    def get_pose(self) -> None:
        """Return None: the pose is unknown."""
        return None

    def set_digital_output(self, index: int, is_on: bool) -> None:
        """Log DO."""
        _log_call("set_digital_output", index, is_on)

    def move_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        """Log MovJ."""
        _log_call("move_to", x_mm, y_mm, z_mm, r_deg)

    def move_path(self, points: Sequence[Pose]) -> None:
        """Log the blended MovL path, one line per point; it is done at once."""
        _log_call("move_path", len(points))
        for index, point in enumerate(points):
            _log_call(f"  point {index}", *point)

    def stream_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        """Log one streamed MovL; it is done at once."""
        _log_call("stream_to", x_mm, y_mm, z_mm, r_deg)

    def end_stream(self) -> None:
        """Log the end of a stream."""
        _log_call("end_stream")

    def move_joints(self, j1_deg: float, j2_deg: float, j3_deg: float, j4_deg: float) -> None:
        """Log JointMovJ."""
        _log_call("move_joints", j1_deg, j2_deg, j3_deg, j4_deg)

    def set_speed(self, percent: int) -> None:
        """Log SpeedFactor."""
        _log_call("set_speed", percent)

    @property
    def is_reach_checked(self) -> bool:
        """Return True, so a dry run previews the map rules (ADR-0036); nothing moves."""
        return True

    def check_reach(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        """Return None: a dry run has no solver to refuse a pose."""
        return None


def shut_down(arm: Arm, conveyor_do: int, suck_do: int, blow_do: int) -> None:
    """Leave the arm safe on exit: drag off, conveyor and pump off, then disable.

    The MG400 refuses DisableRobot in drag mode, so drag stops first (teach and record-map can
    quit with it on). Each step logs its failure and never skips the next.
    """
    try:
        if arm.get_mode() == "drag":
            arm.stop_drag()
    except (OSError, RobotError) as error:
        logger.warning("could not stop drag mode on exit: %s", error)
    try:
        arm.set_digital_output(conveyor_do, False)  # never left running
    except (OSError, RobotError) as error:
        logger.error("could not switch the conveyor off on exit: %s", error)
    try:
        arm.set_digital_output(blow_do, False)  # never left blowing
        arm.set_digital_output(suck_do, False)
        arm.disable()
    except (OSError, RobotError) as error:  # DisableRobot answering -1 raises RobotError
        logger.warning("could not switch the pump off and disable on exit: %s", error)


def _receive_forever(sock: socket.socket, core: TeleopCore, last_sender: list[str]) -> None:
    senders: set[str] = set()
    while True:
        try:
            data, address = sock.recvfrom(_DATAGRAM_BYTES)
        except OSError as error:
            if sock.fileno() == -1:
                return  # the socket was closed: nothing more can arrive
            # One bad datagram must not leave the Bridge deaf to stop and disable.
            logger.warning("[UDP] datagram dropped: %s", error)
            continue
        if address[0] not in senders:
            senders.add(address[0])
            logger.info("[UDP] receiving from %s", address[0])
        last_sender[:] = [address[0]]
        core.receive(data)


def _send_status_forever(core: TeleopCore, last_sender: list[str]) -> None:
    # Its own socket: on Windows an unanswered sendto breaks recvfrom on the same socket.
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    while True:
        time.sleep(1.0 / STATUS_HZ)
        if last_sender:
            try:
                data = json.dumps(core.status()).encode("utf-8")
                sock.sendto(data, (last_sender[0], STATUS_PORT))
            except OSError as error:
                logger.warning("[status] not sent to %s: %s", last_sender[0], error)


def _fixed_yaw(value: str) -> float | None:
    # --fixed-yaw takes degrees, or "point" for where the Controller points at engage; the
    # last one given wins, so "point" undoes the default start-bridge.cmd passes.
    if value.strip().lower() == "point":
        return None
    try:
        yaw_deg = float(value)
    except ValueError:
        raise argparse.ArgumentTypeError(f"not degrees or 'point': {value!r}") from None
    if not math.isfinite(yaw_deg):
        raise argparse.ArgumentTypeError(f"not a finite angle: {value!r}")
    return yaw_deg


def main(argv: Sequence[str] | None = None) -> None:
    """Run the Teleop Bridge until Ctrl+C."""
    parser = argparse.ArgumentParser(
        prog="python -m hub.teleop",
        description=__doc__,
        formatter_class=argparse.RawDescriptionHelpFormatter,
    )
    parser.add_argument("--ip", default="192.168.1.6", help="MG400 address")
    parser.add_argument("--port", type=int, default=UDP_PORT, help="UDP port to listen on")
    parser.add_argument("--speed", type=int, default=30, help="speed factor, 1-100 %%")
    parser.add_argument(
        "--presets", type=Path, default=DEFAULT_PRESETS, help="Preset Actions file (JSON)"
    )
    parser.add_argument(
        "--points", type=Path, default=DEFAULT_POINTS, help="Points File for pack (CSV)"
    )
    parser.add_argument(
        "--suck-wait-ms",
        type=float,
        default=DEFAULT_SUCK_WAIT_MS,
        help="pack sucks this long, then turns the pump off (the vacuum holds the gem)",
    )
    parser.add_argument(
        "--blow-wait-ms",
        type=float,
        default=DEFAULT_BLOW_WAIT_MS,
        help="pack waits this long after blowing",
    )
    parser.add_argument(
        "--bow-suck-wait-ms",
        type=float,
        default=DEFAULT_BOW_SUCK_WAIT_MS,
        help="pack sucks this long at a Bow Spot, then turns the pump off (the vacuum holds)",
    )
    parser.add_argument(
        "--bow-wait-ms",
        type=float,
        default=DEFAULT_BOW_WAIT_MS,
        help="pack waits this long at the Bow Point while the magnet takes the bow",
    )
    parser.add_argument(
        "--workspace-map",
        type=Path,
        default=DEFAULT_WORKSPACE_MAP,
        help="Workspace Map file (JSON); missing or bad: the estimated clamps",
    )
    parser.add_argument("--dry-run", action="store_true", help="no arm: log each command")
    parser.add_argument(
        "--linear-follow",
        action="store_true",
        help="stream headset poses as blended MovL moves, not waited for, during Engage",
    )
    parser.add_argument(
        "--stream-hz",
        type=float,
        default=STREAM_HZ,
        help=f"with --linear-follow, streamed moves per second (over 0, at most {MAX_STREAM_HZ})",
    )
    parser.add_argument(
        "--trace-follow",
        action="store_true",
        help="log pose age, preparation time and arm call time for each follow move",
    )
    parser.add_argument(
        "--fixed-yaw",
        type=_fixed_yaw,
        metavar="DEG",
        help="headset-space turn (deg, clockwise from above from +Z) that is the arm's front,"
        " replacing where the Controller points at engage; 'point' uses the pointing again",
    )
    parser.add_argument("--beacon-ip", help="LAN address to announce (default: auto-picked)")
    parser.add_argument(
        "--suck-do", type=int, default=PUMP_SUCK_DO, help="the pump's suck output (DO number)"
    )
    parser.add_argument(
        "--blow-do", type=int, default=PUMP_BLOW_DO, help="the pump's blow output (DO number)"
    )
    parser.add_argument(
        "--conveyor-do", type=int, default=CONVEYOR_DO, help="the conveyor's output (DO number)"
    )
    parser.add_argument(
        "--conveyor-max-s",
        type=float,
        default=CONVEYOR_MAX_S,
        help="the conveyor goes off this long after the last On (seconds)",
    )
    parser.add_argument(
        "--exit-time-s",
        type=float,
        default=EXIT_TIME_S,
        help="after an Order's pack the conveyor runs this long, under --conveyor-max-s (ADR-0045)",
    )
    parser.add_argument(
        "--pack-timeout-s",
        type=float,
        default=PACK_TIMEOUT_S,
        help="an Order's pack that runs longer is halted and the Order fails (seconds)",
    )
    parser.add_argument(
        "--record-map",
        type=Path,
        metavar="FILE",
        help="record the Workspace Map to FILE from console keys while Teleop runs",
    )
    parser.add_argument(
        "--no-plot",
        action="store_true",
        help="with --record-map, do not open the coverage plot window (e.g. over SSH)",
    )
    parser.add_argument(
        "--teach",
        nargs="?",
        const="",
        metavar="POINT",
        help="teach the Points File (--points) from console keys while Teleop runs; with POINT"
        f" ({', '.join(teach.POINT_NAMES)}) teach only that one again (ADR-0041)",
    )
    args = parser.parse_args(argv)
    if args.teach is not None:
        args.teach = args.teach.lower()
        if args.teach and args.teach not in teach.POINT_NAMES:
            parser.error(f"--teach {args.teach!r}: use one of {', '.join(teach.POINT_NAMES)}")
        if args.record_map:
            parser.error("--teach and --record-map both read the console keys: use one")
    if args.suck_do == args.blow_do:
        parser.error(f"--suck-do and --blow-do must differ, both are {args.suck_do}")
    if args.conveyor_do in (args.suck_do, args.blow_do):
        parser.error(f"--conveyor-do must differ from the pump's outputs, it is {args.conveyor_do}")
    if not args.conveyor_max_s > 0:  # NaN fails too
        parser.error("--conveyor-max-s must be more than 0")
    if not 0 < args.exit_time_s < args.conveyor_max_s:  # NaN fails too
        parser.error(
            "--exit-time-s must be more than 0 and under"
            f" --conveyor-max-s ({args.conveyor_max_s:g})"
        )
    if not args.pack_timeout_s > 0:  # NaN fails too
        parser.error("--pack-timeout-s must be more than 0")
    if not 0 < args.stream_hz <= MAX_STREAM_HZ:  # NaN fails too
        parser.error(f"--stream-hz must be more than 0 and at most {MAX_STREAM_HZ}")
    waits = (args.suck_wait_ms, args.blow_wait_ms, args.bow_suck_wait_ms, args.bow_wait_ms)
    if not all(wait >= 0 for wait in waits):  # NaN fails too
        parser.error("the --suck, --blow and --bow wait settings (-ms) must be 0 or more")
    logging.basicConfig(level=logging.INFO, format="%(message)s")
    if args.record_map and args.record_map.exists():
        try:
            load_map_file(args.record_map)  # fail before the arm is enabled
        except WorkspaceMapError as error:
            parser.error(str(error))

    if args.teach is not None and args.points.exists():
        try:
            check_writable(args.points)  # fail before the arm is enabled
        except PackError as error:
            parser.error(str(error))

    workspace_map = load_workspace_map_or_warn(args.workspace_map)  # before the arm connects
    mg400 = None
    if not args.dry_run:
        mg400 = MG400Arm(TcpDashboard(args.ip, DASHBOARD_PORT), TcpDashboard(args.ip, MOTION_PORT))
        try:
            enable_arm(mg400, args.speed)
        except RobotError as error:
            mg400.close()
            logger.error("the MG400 is not ready, stopping: %s", error)
            raise SystemExit(1) from None
    arm = mg400 or DryRunArm()
    if workspace_map is not None and not arm.is_reach_checked:
        logger.warning(
            "[map] !!! the arm's InverseSolution() check is OFF: the ESTIMATED reach band"
            " (%g-%g mm) still applies with the Workspace Map (ADR-0036)",
            MIN_REACH_MM,
            MAX_REACH_MM,
        )
    core = TeleopCore(
        arm,
        presets=load_presets(args.presets, workspace_map, is_reach_checked=arm.is_reach_checked),
        speed_percent=args.speed,
        suck_do=args.suck_do,
        blow_do=args.blow_do,
        conveyor_do=args.conveyor_do,
        conveyor_max_s=args.conveyor_max_s,
        workspace_map=workspace_map,
        pack_settings=PackSettings(
            args.points,
            args.suck_wait_ms,
            args.blow_wait_ms,
            args.bow_suck_wait_ms,
            args.bow_wait_ms,
        ),
        dry_run=args.dry_run,
        linear_follow=args.linear_follow,
        stream_hz=args.stream_hz,
        trace_follow=args.trace_follow,
        fixed_yaw_deg=args.fixed_yaw,
        exit_time_s=args.exit_time_s,
        pack_timeout_s=args.pack_timeout_s,
    )

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind(("0.0.0.0", args.port))
    logger.info("[UDP] listening on port %d", args.port)
    last_sender: list[str] = []  # the receive thread writes it, the status thread reads it
    threading.Thread(target=_receive_forever, args=(sock, core, last_sender), daemon=True).start()
    threading.Thread(target=_send_status_forever, args=(core, last_sender), daemon=True).start()
    recorder: MapRecorder | None = None
    if args.record_map:  # Q stops the Bridge like Ctrl+C
        recorder = MapRecorder(arm, args.record_map)
        if not args.no_plot:
            start_map_plot(args.record_map)
        threading.Thread(
            target=run_keys, args=(recorder, _thread.interrupt_main), daemon=True
        ).start()
    if args.teach is not None:  # Q, or the last point, stops the Bridge like Ctrl+C
        teacher = teach.Teacher(arm, args.points, core.pack_point_refusal, only=args.teach or None)
        threading.Thread(
            target=teach.run_keys, args=(teacher, _thread.interrupt_main), daemon=True
        ).start()
    stop_beacon = start_beacon(args.port, args.ip, args.beacon_ip)
    try:
        core.run()
    except KeyboardInterrupt:
        logger.info("stopped")
    finally:
        if stop_beacon:
            stop_beacon.set()
        if mg400:
            shut_down(mg400, args.conveyor_do, args.suck_do, args.blow_do)
            mg400.close()
        # After the disable, so a stuck pose read cannot hold it up; Ctrl+C keeps the drag log.
        if recorder:
            summary = recorder.finish_log()
            if summary:
                print(summary)  # noqa: T201 - the console is the interface


if __name__ == "__main__":
    main()
