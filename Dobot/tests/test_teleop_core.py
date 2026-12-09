import json
import logging
import math
import socket
import threading
from collections.abc import Callable, Iterator, Sequence
from itertools import pairwise
from pathlib import Path

import pytest

from hub.teleop.__main__ import DEFAULT_WORKSPACE_MAP, DryRunArm, load_workspace_map_or_warn
from hub.teleop.core import (
    CONVEYOR_DO,
    DEFAULT_ROBOT_POSE,
    FLOOR_CLEARANCE_MM,
    HOME_POSE,
    MAX_REACH_MM,
    MIN_REACH_MM,
    MOVE_PATH_MAX_POINTS,
    MOVE_PATH_SAMPLE_MM,
    PUMP_BLOW_DO,
    PUMP_SUCK_DO,
    R_MAX_DEG,
    R_MIN_DEG,
    REASON_BELOW_CLEARANCE,
    STREAM_PENDING_MAX_S,
    STREAM_QUEUE,
    STREAM_STALE_S,
    Z_MAX_MM,
    Z_MIN_MM,
    ArmRefusedError,
    Preset,
    RobotError,
    TeleopCore,
    load_presets,
)
from hub.teleop.pack import PackSettings
from hub.teleop.workspace_map import (
    REASON_ABOVE_CEILING,
    REASON_ABOVE_Z_MAX,
    REASON_BELOW_FLOOR,
    REASON_DRAG_MODE,
    REASON_OUTSIDE_BAND,
    REASON_OUTSIDE_EDGE,
    MeasuredWorkspaceMap,
    PlaceholderWorkspaceMap,
    save_map_file,
)
from tests import maps
from tests.fakes.mg400 import FakeMG400

PRESETS_FILE = Path(__file__).parents[1] / "presets.json"
EXAMPLES = json.loads(
    (Path(__file__).parents[1] / "contract" / "teleop_examples.json").read_text("utf-8")
)


class Clock:
    def __init__(self) -> None:
        self.now = 0.0

    def __call__(self) -> float:
        return self.now


class FakeArm:
    def __init__(self, pose: Sequence[float] | Exception | None = None) -> None:
        self.calls: list[tuple[object, ...]] = []
        self.pose = pose
        self.move_error: Exception | None = None
        self.reset_error: Exception | None = None
        self.mode_error: Exception | None = None
        self.mode = "enabled"
        self.error_id = 0
        self.is_reach_checked = True  # the arm's own solver checks every move (ADR-0036)
        self.is_dry_run = False  # True: the core plans from a fallback pose when none is read
        self.reach_refusal: str | None = None
        self.path_error: Exception | None = None
        self.during_path: Callable[[], None] | None = None
        self.output_error: Exception | None = None
        self.mode_reads = 0

    def reset(self) -> None:
        self.calls.append(("reset",))
        if self.reset_error:
            raise self.reset_error

    def get_pose(self) -> Sequence[float] | None:
        if isinstance(self.pose, Exception):
            raise self.pose
        return self.pose

    def set_digital_output(self, index: int, is_on: bool) -> None:
        self.calls.append(("set_digital_output", index, is_on))
        if self.output_error:
            raise self.output_error

    def move_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        self.calls.append(("move_to", x_mm, y_mm, z_mm, r_deg))
        if self.move_error:
            raise self.move_error

    def move_path(self, points: Sequence[Sequence[float]]) -> None:
        self.calls.append(("move_path", tuple(tuple(p) for p in points)))
        if self.during_path:
            self.during_path()
        if self.path_error:
            raise self.path_error

    def stream_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
        self.calls.append(("stream_to", x_mm, y_mm, z_mm, r_deg))
        if self.move_error:
            raise self.move_error

    def end_stream(self) -> None:
        self.calls.append(("end_stream",))

    def move_joints(self, j1_deg: float, j2_deg: float, j3_deg: float, j4_deg: float) -> None:
        self.calls.append(("move_joints", j1_deg, j2_deg, j3_deg, j4_deg))

    def set_speed(self, percent: int) -> None:
        self.calls.append(("set_speed", percent))

    def enable(self) -> None:
        self.calls.append(("enable",))

    def disable(self) -> None:
        self.calls.append(("disable",))

    def clear_error(self) -> None:
        self.calls.append(("clear_error",))

    def get_mode(self) -> str:
        self.mode_reads += 1
        if self.mode_error:
            raise self.mode_error
        return self.mode

    def get_error_id(self) -> int:
        return self.error_id

    def start_drag(self) -> None:
        self.calls.append(("start_drag",))
        self.mode = "drag"

    def stop_drag(self) -> None:
        self.calls.append(("stop_drag",))
        self.mode = "enabled"

    def check_reach(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        return self.reach_refusal

    @property
    def moves(self) -> list[tuple[object, ...]]:
        return [call[1:] for call in self.calls if call[0] == "move_to"]

    @property
    def streamed(self) -> list[tuple[object, ...]]:
        return [call[1:] for call in self.calls if call[0] == "stream_to"]

    @property
    def ends(self) -> list[tuple[float, ...]]:
        """Where each move_path ends: a move_to runs as a Planned Path (ADR-0040)."""
        return [path[-1] for path in self.paths]

    @property
    def paths(self) -> list[tuple[tuple[float, ...], ...]]:
        return [call[1] for call in self.calls if call[0] == "move_path"]

    @property
    def outputs(self) -> list[tuple[object, ...]]:
        return [call[1:] for call in self.calls if call[0] == "set_digital_output"]

    @property
    def calls_without_outputs(self) -> list[tuple[object, ...]]:
        return [call for call in self.calls if call[0] != "set_digital_output"]


@pytest.fixture
def clock() -> Clock:
    return Clock()


@pytest.fixture
def arm() -> FakeArm:
    return FakeArm(pose=(300.0, 0.0, 50.0, 0.0, 0.0, 0.0))


@pytest.fixture
def points_file(tmp_path: Path) -> Path:
    """A copy of a Points File inside the no-map limits: `pack` and `refill` write it.

    These cores run without a Workspace Map, so the shipped file (taught on the real tray, below
    z 0) would be refused; test_pack checks the shipped file against the real map.
    """
    copy = tmp_path / "points.csv"
    copy.write_bytes((Path(__file__).parent / "points_no_map.csv").read_bytes())
    return copy


@pytest.fixture
def core(arm: FakeArm, clock: Clock, points_file: Path) -> TeleopCore:
    return TeleopCore(
        arm, clock, load_presets(PRESETS_FILE), pack_settings=PackSettings(points_file)
    )


def send(core: TeleopCore, **message: object) -> None:
    core.receive(json.dumps(message).encode("utf-8"))


def robot_pose(core: TeleopCore, x: float, y: float, z: float, r: float = 0.0) -> None:
    send(core, type="pose", frame="robot", x=x, y=y, z=z, r=r)
    core.tick()


def approx(values: Sequence[float]) -> object:
    return pytest.approx(tuple(values))


@pytest.mark.parametrize(
    ("x", "y", "expected_x", "expected_y"),
    [
        (500.0, 0.0, MAX_REACH_MM, 0.0),
        (100.0, 0.0, MIN_REACH_MM, 0.0),
        (0.0, 0.0, MIN_REACH_MM, 0.0),
        (300.0, 400.0, MAX_REACH_MM * 0.6, MAX_REACH_MM * 0.8),
    ],
)
def test_reach_is_clamped_to_170_to_420_mm(
    core: TeleopCore, arm: FakeArm, x: float, y: float, expected_x: float, expected_y: float
) -> None:
    robot_pose(core, x, y, 50.0)

    assert arm.moves == [approx((expected_x, expected_y, 50.0, 0.0))]


@pytest.mark.parametrize(("z", "expected_z"), [(-500.0, Z_MIN_MM), (400.0, Z_MAX_MM)])
def test_z_is_clamped_to_z_min_to_150_mm(
    core: TeleopCore, arm: FakeArm, z: float, expected_z: float
) -> None:
    robot_pose(core, 300.0, 0.0, z)

    assert arm.moves[0][2] == expected_z


@pytest.mark.parametrize(("r", "expected_r"), [(200.0, R_MAX_DEG), (-200.0, R_MIN_DEG)])
def test_r_is_clamped(core: TeleopCore, arm: FakeArm, r: float, expected_r: float) -> None:
    robot_pose(core, 300.0, 0.0, 50.0, r)

    assert arm.moves[0][3] == expected_r


def test_move_inside_the_3_mm_deadband_is_not_sent_and_poses_are_smoothed(
    core: TeleopCore, arm: FakeArm
) -> None:
    robot_pose(core, 300.0, 0.0, 50.0)
    robot_pose(core, 305.0, 0.0, 50.0)  # smoothed to 302.5: inside the deadband
    robot_pose(core, 310.0, 0.0, 50.0)  # smoothed to 306.25: 6.25 mm from the last move

    assert arm.moves == [approx((300.0, 0.0, 50.0, 0.0)), approx((306.25, 0.0, 50.0, 0.0))]


def test_r_change_over_2_degrees_is_sent_even_inside_the_xyz_deadband(
    core: TeleopCore, arm: FakeArm
) -> None:
    robot_pose(core, 300.0, 0.0, 50.0, 0.0)
    robot_pose(core, 300.0, 0.0, 50.0, 3.0)  # smoothed to 1.5: inside
    robot_pose(core, 300.0, 0.0, 50.0, 6.0)  # smoothed to 3.75: outside

    assert [move[3] for move in arm.moves] == [0.0, 3.75]


def test_control_loop_sends_at_most_10_moves_per_second(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    class OneSecondError(Exception):
        pass

    x = [250.0]  # stays inside the reach band: poses run 250..340 mm

    def sleep(seconds: float) -> None:
        clock.now += seconds
        if clock.now > 0.95:  # ticks at 0.0 .. 0.9 s: one second
            raise OneSecondError
        for _ in range(5):  # a flood of poses between ticks, each 2 mm further on
            x[0] += 2.0
            send(core, type="pose", frame="robot", x=x[0], y=0.0, z=50.0)

    send(core, type="pose", frame="robot", x=x[0], y=0.0, z=50.0)
    with pytest.raises(OneSecondError):
        core.run(sleep)

    assert len(arm.moves) == 10


def test_pose_older_than_half_a_second_is_ignored(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    send(core, type="pose", frame="robot", x=300.0, y=0.0, z=50.0)
    clock.now = 0.5
    core.tick()

    assert arm.moves == []

    send(core, type="pose", frame="robot", x=300.0, y=0.0, z=50.0)
    clock.now = 0.9
    core.tick()

    assert arm.moves == [approx((300.0, 0.0, 50.0, 0.0))]


def test_engage_takes_the_controller_position_as_the_arm_position(clock: Clock) -> None:
    arm = FakeArm(pose=(250.0, 10.0, 20.0, 5.0, 0.0, 0.0))
    core = TeleopCore(arm, clock)
    send(core, type="engage", x=0.1, y=1.2, z=0.4)
    core.tick()

    # Unity forward +5 cm, right +1 cm, up +2 cm -> MG400 X +50, Y -10, Z +20; R kept.
    send(core, type="pose", frame="headset", x=0.11, y=1.22, z=0.45)
    core.tick()

    assert arm.moves == [approx((300.0, 0.0, 40.0, 5.0))]


@pytest.mark.parametrize("pose", [None, OSError("down"), RobotError("alarm")])
def test_engage_falls_back_to_the_default_pose_when_the_arm_pose_is_unknown(
    clock: Clock, pose: Exception | None
) -> None:
    arm = FakeArm(pose=pose)
    core = TeleopCore(arm, clock)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == [approx(DEFAULT_ROBOT_POSE)]


def test_headset_pose_is_ignored_before_engage(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == []


def test_release_stops_following_and_drops_the_pending_pose(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    send(core, type="release")
    core.tick()
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.4)
    core.tick()

    assert arm.moves == []


def test_stop_resets_the_arm_at_once_and_blocks_poses_and_home_until_engage(
    core: TeleopCore, arm: FakeArm
) -> None:
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    send(core, type="stop")

    assert arm.calls == [("reset",)]  # before any tick

    core.tick()
    robot_pose(core, 300.0, 0.0, 50.0)
    send(core, type="home")
    core.tick()

    assert arm.calls_without_outputs == [("reset",)]

    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == [approx(DEFAULT_ROBOT_POSE)]


def test_engage_queued_before_stop_does_not_undo_it(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="stop")
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == []


def test_stop_still_blocks_motion_when_the_reset_command_fails(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture
) -> None:
    arm.reset_error = OSError("link down")
    send(core, type="stop")
    robot_pose(core, 300.0, 0.0, 50.0)

    assert arm.moves == []
    assert "E-stop" in caplog.text


def test_home_joint_and_speed_commands(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="home")
    send(core, type="joint", j1=10, j2=20, j3=30)
    send(core, type="speed", value=40)
    core.tick()

    assert arm.ends == [HOME_POSE]  # a Planned Path, not a JointMovJ
    assert [c for c in arm.calls_without_outputs if c[0] != "move_path"] == [
        ("move_joints", 10.0, 20.0, 30.0, 0.0),
        ("set_speed", 40),
    ]


def test_home_ends_engage(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="home")
    core.tick()
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == []


def test_calibrate_maps_the_controller_position_to_the_default_pose(
    core: TeleopCore, arm: FakeArm
) -> None:
    send(core, type="calibrate", x=0.5, y=1.5, z=0.5)
    send(core, type="pose", frame="headset", x=0.5, y=1.5, z=0.5, r=12)
    core.tick()

    assert arm.moves == [approx((*DEFAULT_ROBOT_POSE[:3], 12.0))]


def test_unknown_type_is_logged(core: TeleopCore, caplog: pytest.LogCaptureFixture) -> None:
    with caplog.at_level(logging.WARNING):
        send(core, type="dance")
        core.tick()

    assert "dance" in caplog.text


@pytest.mark.parametrize("data", [b"{not json", b"\xff\xfe", b"[1, 2]", b"42"])
def test_malformed_datagram_is_skipped(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture, data: bytes
) -> None:
    core.receive(data)
    core.tick()

    assert arm.calls == []
    assert "skipped" in caplog.text


@pytest.mark.parametrize(
    "message",
    [
        {"type": "pose", "frame": "robot", "x": 300, "y": 0},
        {"type": "pose", "frame": "robot", "x": "far", "y": 0, "z": 0},
        {"type": "pose", "frame": "robot", "x": None, "y": 0, "z": 0},
        {"type": "pose", "frame": "robot", "x": math.nan, "y": 0, "z": 0},
        {"type": "pose", "frame": "robot", "x": math.inf, "y": 0, "z": 0},
        {"type": "engage", "x": 0},
        {"type": "speed", "value": "fast"},
    ],
)
def test_bad_fields_are_skipped(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture, message: dict
) -> None:
    send(core, **message)
    core.tick()

    assert arm.moves == []
    assert "skipped" in caplog.text


def test_robot_error_is_skipped_and_restarts_the_filter(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture
) -> None:
    arm.move_error = RobotError("joint limit")
    robot_pose(core, 300.0, 0.0, 50.0)
    arm.move_error = None
    robot_pose(core, 310.0, 0.0, 50.0)  # unsmoothed: the filter restarted

    assert arm.moves[-1] == approx((310.0, 0.0, 50.0, 0.0))
    assert "joint limit" in caplog.text


def test_connection_error_is_logged_and_the_loop_goes_on(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture
) -> None:
    arm.move_error = OSError("link down")
    robot_pose(core, 300.0, 0.0, 50.0)

    assert "link down" in caplog.text


# --- Robot Panel commands and Robot Status (017-02, ADR-0024) ---


def test_enable_disable_and_clear_error_reach_the_arm(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="enable")
    send(core, type="clear_error")
    send(core, type="disable")
    core.tick()

    assert arm.calls_without_outputs == [("enable",), ("clear_error",), ("disable",)]


def test_disable_blocks_motion_until_enable(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="disable")
    send(core, type="move_to", x=300, y=0, z=50, r=0)
    core.tick()
    robot_pose(core, 300.0, 0.0, 50.0)

    assert arm.ends == []
    assert core.status()["reason"] == "disabled"

    send(core, type="enable")
    send(core, type="move_to", x=300, y=0, z=50, r=0)
    core.tick()

    assert arm.ends == [approx((300.0, 0.0, 50.0, 0.0))]


def test_engage_is_refused_while_disabled_and_does_not_follow_after_enable(
    core: TeleopCore, arm: FakeArm
) -> None:
    send(core, type="disable")
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    assert core.status()["reason"] == "disabled"

    send(core, type="enable")
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == []


def test_jog_moves_one_axis_by_the_step_from_the_arm_pose(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 5.0, 0.0, 0.0))
    core = TeleopCore(arm, clock)
    send(core, type="jog", axis="x", step=10)
    send(core, type="jog", axis="y", step=-50)
    send(core, type="jog", axis="z", step=1)
    core.tick()

    assert arm.moves == []  # each jog is a short Planned Path, never a MovJ (ADR-0040)
    assert arm.ends == [
        approx((310.0, 0.0, 50.0, 5.0)),
        approx((300.0, -50.0, 50.0, 5.0)),
        approx((300.0, 0.0, 51.0, 5.0)),
    ]


def test_a_dry_run_jog_builds_on_the_last_target(core: TeleopCore, arm: FakeArm) -> None:
    arm.pose = None
    arm.is_dry_run = True  # only a dry run plans without a pose (the real arm refuses)
    send(core, type="jog", axis="x", step=10)
    send(core, type="jog", axis="x", step=10)
    core.tick()

    x0 = DEFAULT_ROBOT_POSE[0]
    assert [end[0] for end in arm.ends] == [x0 + 10, x0 + 20]


def test_jog_ends_engage(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="jog", axis="z", step=10)
    core.tick()
    send(core, type="pose", frame="headset", x=0.0, y=1.2, z=0.3)
    core.tick()

    assert len(arm.paths) == 1 and arm.moves == []


@pytest.mark.parametrize(
    ("pose", "message", "expected"),
    [
        ((360.0, 0.0, 50.0, 0.0), {"axis": "x", "step": 50}, (MAX_REACH_MM, 0.0, 50.0, 0.0)),
        ((300.0, 0.0, Z_MIN_MM, 0.0), {"axis": "z", "step": -50}, (300.0, 0.0, Z_MIN_MM, 0.0)),
        ((300.0, 0.0, Z_MAX_MM, 0.0), {"axis": "z", "step": 10}, (300.0, 0.0, Z_MAX_MM, 0.0)),
    ],
)
def test_jog_is_clamped_to_the_safe_workspace(
    clock: Clock, pose: tuple[float, ...], message: dict, expected: tuple[float, ...]
) -> None:
    arm = FakeArm(pose=pose)
    core = TeleopCore(arm, clock)
    send(core, type="jog", **message)
    core.tick()

    assert arm.ends == [approx(expected)]


def test_move_to_goes_to_the_pose_and_is_clamped(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="move_to", x=250, y=10, z=20, r=5)
    send(core, type="move_to", x=600, y=0, z=-500, r=400)
    core.tick()

    assert arm.ends == [
        approx((250.0, 10.0, 20.0, 5.0)),
        approx((MAX_REACH_MM, 0.0, Z_MIN_MM, R_MAX_DEG)),
    ]


@pytest.mark.parametrize(
    "message",
    [
        {"type": "jog", "axis": "r", "step": 10},
        {"type": "jog", "axis": "x", "step": 5},
        {"type": "jog", "axis": "x", "step": "10"},
        {"type": "jog", "axis": "x", "step": True},
        {"type": "jog", "axis": "x"},
        {"type": "jog", "step": 10},
        {"type": "move_to", "x": 300, "y": 0, "z": 50},
        {"type": "move_to", "x": math.nan, "y": 0, "z": 50, "r": 0},
        {"type": "move_to", "x": 300, "y": math.inf, "z": 50, "r": 0},
        {"type": "move_to", "x": "far", "y": 0, "z": 50, "r": 0},
    ],
)
def test_bad_jog_and_move_to_are_refused_and_never_move(
    core: TeleopCore, arm: FakeArm, message: dict
) -> None:
    send(core, **message)
    core.tick()

    assert arm.moves == []
    assert core.status()["result"] == "refused"


def test_unknown_type_is_refused_and_never_moves(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="dance", x=300, y=0, z=50, r=0)
    core.tick()

    assert arm.calls == []
    assert (core.status()["last_command"], core.status()["result"]) == ("dance", "refused")


STOP_BLOCKED = [
    {"type": "pose", "frame": "robot", "x": 300, "y": 0, "z": 50},
    {"type": "jog", "axis": "x", "step": 10},
    {"type": "move_to", "x": 300, "y": 0, "z": 50, "r": 0},
    {"type": "home"},
    {"type": "joint", "j1": 10, "j2": 20, "j3": 30},
    {"type": "calibrate", "x": 0.0, "y": 1.0, "z": 0.3},
    {"type": "move_path", "points": [{"x": 300, "y": 0, "z": 50, "r": 0}]},
]


def _arm_moved(arm: FakeArm) -> bool:
    return any(call[0] in ("move_to", "move_joints", "move_path") for call in arm.calls)


@pytest.mark.parametrize("message", STOP_BLOCKED, ids=lambda m: m["type"])
def test_stop_latch_blocks_every_motion(core: TeleopCore, arm: FakeArm, message: dict) -> None:
    send(core, type="stop")
    core.tick()
    send(core, **message)
    core.tick()
    # calibrate must not quietly start following either
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert not _arm_moved(arm)
    assert core.status()["stop_latched"] is True


@pytest.mark.parametrize("release", ["resume", "engage"])
@pytest.mark.parametrize("message", STOP_BLOCKED, ids=lambda m: m["type"])
def test_resume_or_engage_releases_the_stop_latch(
    core: TeleopCore, arm: FakeArm, release: str, message: dict
) -> None:
    send(core, type="stop")
    send(core, type=release, x=0.0, y=1.0, z=0.3)
    core.tick()
    assert core.status()["stop_latched"] is False

    send(core, **message)
    core.tick()
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)  # calibrate moves on a pose
    core.tick()

    assert _arm_moved(arm)


def test_resume_does_not_engage(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="stop")
    send(core, type="resume")
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert arm.moves == []


def test_refused_command_is_reported_with_its_reason(core: TeleopCore) -> None:
    send(core, type="stop")
    send(core, type="home")
    core.tick()

    status = core.status()
    assert (status["last_command"], status["result"], status["reason"]) == (
        "home",
        "refused",
        "stop latched",
    )


def test_a_solver_refusal_is_reported_as_refused_not_as_a_bad_message(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture
) -> None:
    reason = "the arm's solver refuses it: (-74.5, 395.5, 150.0, 56.5) is unreachable: -1,{}"
    arm.path_error = ArmRefusedError(reason)
    send(core, type="move_to", x=-74.5, y=395.5, z=150, r=56.5)
    with caplog.at_level("WARNING"):
        core.tick()

    status = core.status()
    assert (status["result"], status["reason"]) == ("refused", reason)
    assert "[refused]" in caplog.text
    assert "bad message" not in caplog.text


def test_robot_error_is_reported_as_refused(core: TeleopCore, arm: FakeArm) -> None:
    arm.path_error = RobotError("arm refused MovJ")
    send(core, type="move_to", x=300, y=0, z=50, r=0)
    core.tick()

    status = core.status()
    assert (status["result"], status["reason"]) == ("refused", "arm refused MovJ")


def test_status_carries_mode_pose_suction_and_last_result(clock: Clock) -> None:
    arm = FakeArm(pose=(310.0, 1.0, 50.0, 2.0, 0.0, 0.0))
    core = TeleopCore(arm, clock)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pump", mode="suck")
    core.tick()

    assert core.status() == {
        "type": "status",
        "mode": "enabled",
        "error_id": 0,
        "x": 310.0,
        "y": 1.0,
        "z": 50.0,
        "r": 2.0,
        "suction": True,
        "pump": "suck",
        "stop_latched": False,
        "conveyor_on": False,
        "conveyor_s_left": 0.0,
        "last_command": "pump",
        "result": "done",
        "reason": "",
        "presets": [],
        "running_preset": None,
        "pack": None,
        "order": None,
        "holes": {},
    }


def test_status_reads_the_error_id_only_in_error(core: TeleopCore, arm: FakeArm) -> None:
    arm.error_id = 22
    assert core.status()["error_id"] == 0

    arm.mode = "error"
    assert (core.status()["mode"], core.status()["error_id"]) == ("error", 22)


def test_status_survives_an_unreachable_arm(clock: Clock) -> None:
    arm = FakeArm(pose=OSError("down"))
    arm.mode_error = OSError("down")
    status = TeleopCore(arm, clock).status()

    assert status["mode"] == "unknown"
    assert (status["x"], status["y"], status["z"], status["r"]) == DEFAULT_ROBOT_POSE


def test_status_matches_the_shared_examples(clock: Clock) -> None:
    status = TeleopCore(FakeArm(pose=(300.0, 0.0, 50.0, 0.0)), clock).status()

    for example in EXAMPLES["status"]:
        message = example["message"]
        assert message.keys() == status.keys(), example["name"]
        for key, value in message.items():
            if key not in ("running_preset", "pack", "order"):  # null or an object
                assert type(value) is type(status[key]), (example["name"], key)


def send_engaged_if_pump(core: TeleopCore, message: dict) -> None:
    if message["type"] in ("pump", "grip"):  # the pump works only while Engaged (ADR-0026)
        send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, **message)


@pytest.mark.parametrize("example", EXAMPLES["commands"], ids=lambda e: e["name"])
def test_every_example_command_is_accepted(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture, example: dict
) -> None:
    arm.pose = (300.0, 0.0, 50.0, 0.0)  # a pack checks its first leg from the arm's pose
    with caplog.at_level(logging.WARNING):
        send_engaged_if_pump(core, example["message"])
        core.tick()

    assert "skipped" not in caplog.text
    assert "unknown" not in caplog.text
    if example["message"]["type"] != "pose":
        assert core.status()["result"] == "done"


@pytest.mark.parametrize("example", EXAMPLES["commands"], ids=lambda e: e["name"])
def test_dry_run_accepts_every_example_command(
    clock: Clock, example: dict, points_file: Path
) -> None:
    core = TeleopCore(
        DryRunArm(),
        clock,
        load_presets(PRESETS_FILE),
        pack_settings=PackSettings(points_file),
        dry_run=True,
    )
    send_engaged_if_pump(core, example["message"])
    core.tick()

    if example["message"]["type"] != "pose":
        assert core.status()["result"] == "done"


def test_dry_run_status_follows_enable_and_disable(clock: Clock) -> None:
    core = TeleopCore(DryRunArm(), clock)
    assert core.status()["mode"] == "enabled"

    send(core, type="disable")
    core.tick()
    assert core.status()["mode"] == "disabled"


# --- Preset Actions (ADR-0024) ---


def write_presets(tmp_path: Path, *entries: object) -> Path:
    path = tmp_path / "presets.json"
    path.write_text(json.dumps({"presets": list(entries)}), "utf-8")
    return path


def move(x: float = 300, y: float = 0, z: float = 50, r: float = 0) -> dict:
    return {"type": "move", "x": x, "y": y, "z": z, "r": r}


def by_id(presets: list[Preset]) -> dict[int, Preset]:
    return {p.id: p for p in presets}


class RefusingMap:
    """A fake Workspace Map that refuses one pose and allows the rest."""

    def __init__(self, refused: tuple[float, ...], reason: str = "below Floor Surface") -> None:
        self.refused, self.reason = refused, reason
        self.asked: list[tuple[float, ...]] = []

    def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
        self.asked.append((x_mm, y_mm, z_mm, r_deg))
        return self.reason if (x_mm, y_mm, z_mm, r_deg) == self.refused else None


def test_a_move_step_the_map_refuses_marks_the_preset_invalid_naming_step_and_reason(
    tmp_path: Path,
) -> None:
    path = write_presets(
        tmp_path,
        {"id": 1, "name": "Bad", "steps": [move(), {"type": "wait", "ms": 10}, move(x=320)]},
        {"id": 2, "name": "Good", "steps": [move()]},
    )

    presets = by_id(load_presets(path, RefusingMap((320.0, 0.0, 50.0, 0.0))))

    assert presets[1].steps == ()
    assert presets[1].reason == (
        "step 3: move x=320 y=0 z=50 r=0 refused by the Workspace Map: below Floor Surface"
    )
    assert presets[2].reason == "" and len(presets[2].steps) == 1


def test_a_preset_whose_steps_the_map_allows_stays_valid(tmp_path: Path) -> None:
    path = write_presets(tmp_path, {"id": 1, "name": "Fine", "steps": [move(), {"type": "home"}]})
    workspace_map = RefusingMap((1.0, 1.0, 1.0, 1.0))

    (preset,) = load_presets(path, workspace_map)

    assert preset.reason == "" and len(preset.steps) == 2
    assert workspace_map.asked == [(300.0, 0.0, 50.0, 0.0)]  # only the move step was asked


def test_the_reach_check_still_applies_when_the_map_allows_everything(tmp_path: Path) -> None:
    path = write_presets(tmp_path, {"id": 1, "name": "Far", "steps": [move(x=500)]})

    (preset,) = load_presets(path, PlaceholderWorkspaceMap())

    assert "outside reach" in preset.reason


def test_status_lists_the_map_reason_for_a_refused_preset(tmp_path: Path, clock: Clock) -> None:
    path = write_presets(tmp_path, {"id": 1, "name": "Bad", "steps": [move()]})
    presets = load_presets(path, RefusingMap((300.0, 0.0, 50.0, 0.0), "unmeasured"))

    entry = TeleopCore(FakeArm(), clock, presets).status()["presets"][0]

    assert entry["valid"] is False and "unmeasured" in entry["reason"]


def test_shipped_presets_load_valid_with_the_default_z_min() -> None:
    presets = load_presets(PRESETS_FILE)

    assert [(p.id, p.name, p.reason) for p in presets] == [
        (1, "Square", ""),
        (2, "Suction test", ""),
        (3, "Home", ""),
    ]


@pytest.mark.parametrize(
    "bad_step",
    [
        move(x=500),  # beyond max reach
        move(x=100),  # inside min reach
        move(z=Z_MIN_MM - 1),
        move(z=Z_MAX_MM + 1),
        move(r=R_MAX_DEG + 1),
        {"type": "move", "x": 300, "y": 0, "z": 50},  # no r
        move(x="300"),
        {"type": "suction", "on": 1},
        {"type": "wait", "ms": -5},
        {"type": "fly"},
        "move",
    ],
)
def test_a_bad_step_rejects_the_whole_preset_with_a_reason_and_others_still_load(
    tmp_path: Path, bad_step: object
) -> None:
    path = write_presets(
        tmp_path,
        {"id": 1, "name": "Bad", "steps": [move(), bad_step]},
        {"id": 2, "name": "Good", "steps": [move()]},
    )

    presets = by_id(load_presets(path))

    assert presets[1].reason and presets[1].steps == ()
    assert presets[2].reason == "" and len(presets[2].steps) == 1


@pytest.mark.parametrize(
    "entry",
    [
        {"id": 0, "name": "Zero", "steps": [move()]},
        {"id": 10, "name": "Ten", "steps": [move()]},
        {"id": "1", "name": "Text", "steps": [move()]},
        {"id": True, "name": "Bool", "steps": [move()]},
        "not an object",
    ],
)
def test_a_bad_id_is_skipped_and_others_still_load(tmp_path: Path, entry: object) -> None:
    path = write_presets(tmp_path, entry, {"id": 2, "name": "Good", "steps": [move()]})

    assert [p.id for p in load_presets(path)] == [2]


def test_a_duplicate_id_is_rejected_and_others_still_load(tmp_path: Path) -> None:
    path = write_presets(
        tmp_path,
        {"id": 1, "name": "First", "steps": [move()]},
        {"id": 1, "name": "Second", "steps": [move()]},
        {"id": 2, "name": "Good", "steps": [move()]},
    )

    first, good = load_presets(path)
    assert (first.id, first.name, first.reason) == (1, "First", "duplicate id")
    assert (good.id, good.reason) == (2, "")


@pytest.mark.parametrize(
    "entry", [{"id": 1, "name": "", "steps": [move()]}, {"id": 1, "name": "No steps"}]
)
def test_malformed_preset_is_rejected_with_a_reason(tmp_path: Path, entry: dict) -> None:
    (preset,) = load_presets(write_presets(tmp_path, entry))

    assert preset.reason


def test_a_missing_or_unreadable_file_gives_no_presets_and_logs(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    broken = tmp_path / "broken.json"
    broken.write_text("{not json", "utf-8")

    with caplog.at_level(logging.WARNING):
        assert load_presets(tmp_path / "absent.json") == []
        assert load_presets(broken) == []

    assert caplog.text.count("none loaded") == 2


def steps_of(*steps: dict) -> tuple[tuple[object, ...], ...]:
    parsed = {
        "move": lambda s: ("move", s["x"], s["y"], s["z"], s["r"]),
        "suction": lambda s: ("pump", "suck" if s["on"] else "off"),
        "pump": lambda s: ("pump", s["mode"]),
        "wait": lambda s: ("wait", s["ms"] / 1000),
        "home": lambda s: ("home",),
    }
    return tuple(parsed[s["type"]](s) for s in steps)


def preset_core(arm: FakeArm, clock: Clock, *steps: dict, speed: int = 30) -> TeleopCore:
    return TeleopCore(arm, clock, [Preset(1, "Test", steps_of(*steps))], speed_percent=speed)


def run_preset(core: TeleopCore, preset_id: int = 1) -> None:
    send(core, type="preset", id=preset_id)
    core.tick()


def test_a_preset_runs_its_steps_in_order_one_per_tick(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(
        arm, clock, move(250), {"type": "suction", "on": True}, move(300), {"type": "home"}
    )

    run_preset(core)
    assert core.status()["running_preset"] == {"id": 1, "step": 2, "of": 4}
    for _ in range(3):
        core.tick()

    calls = [("path_to", c[1][-1]) if c[0] == "move_path" else c for c in arm.calls]
    assert [c for c in calls if c[0] != "set_speed"] == [
        ("set_digital_output", PUMP_SUCK_DO, False),  # a Preset starts with the pump off
        ("set_digital_output", PUMP_BLOW_DO, False),
        ("path_to", (250, 0, 50, 0)),
        ("set_digital_output", PUMP_BLOW_DO, False),
        ("set_digital_output", PUMP_SUCK_DO, True),
        ("path_to", (300, 0, 50, 0)),
        ("path_to", HOME_POSE),  # home is a Planned Path to the joints-zero pose
        ("set_digital_output", PUMP_SUCK_DO, False),  # the pump is never left on after a Preset
        ("set_digital_output", PUMP_BLOW_DO, False),
    ]
    status = core.status()
    assert status["running_preset"] is None
    assert (status["last_command"], status["result"]) == ("preset", "done")


def test_a_wait_step_ends_on_the_clock_not_a_sleep(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, {"type": "wait", "ms": 1000}, move())

    run_preset(core)
    clock.now = 0.9
    core.tick()
    assert arm.moves == []
    assert core.status()["running_preset"] == {"id": 1, "step": 1, "of": 2}

    clock.now = 1.0
    core.tick()
    assert arm.ends == [(300, 0, 50, 0)]
    assert core.status()["running_preset"] is None


def test_a_preset_is_refused_unless_the_arm_is_ready(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, move())

    def refused(reason: str) -> None:
        run_preset(core)
        status = core.status()
        assert (status["last_command"], status["result"], status["reason"]) == (
            "preset",
            "refused",
            reason,
        )
        assert status["running_preset"] is None and arm.moves == []

    send(core, type="disable")
    core.tick()
    refused("disabled")
    send(core, type="enable")
    arm.mode = "error"
    refused("arm not enabled (error)")
    arm.mode = "enabled"
    send(core, type="engage", x=0, y=1, z=0.3)
    core.tick()
    refused("teleop engaged")
    send(core, type="stop")
    core.tick()
    refused("stop latched")
    run_preset(core, 7)
    assert core.status()["reason"] == "unknown preset 7"


def test_a_rejected_preset_is_refused(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(arm, clock, [Preset(1, "Far", reason="move x=600 is outside reach")])
    run_preset(core)

    assert core.status()["reason"] == "preset rejected: move x=600 is outside reach"
    assert arm.moves == []


def test_a_second_preset_is_refused_while_one_runs(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, move(), move(310), move(320))
    run_preset(core)
    run_preset(core)

    status = core.status()
    assert (status["result"], status["reason"]) == ("refused", "preset running")
    assert status["running_preset"] == {"id": 1, "step": 3, "of": 3}


@pytest.mark.parametrize("cancel", [{"type": "stop"}, {"type": "engage", "x": 0, "y": 1, "z": 0.3}])
def test_stop_or_engage_cancels_a_running_preset_at_once(
    arm: FakeArm, clock: Clock, cancel: dict
) -> None:
    core = preset_core(arm, clock, move(), move(310), move(320))
    run_preset(core)
    send(core, **cancel)
    for _ in range(3):
        core.tick()

    assert arm.ends == [(300, 0, 50, 0)]
    assert core.status()["running_preset"] is None


def test_stop_cancels_even_before_the_tick_runs(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, move(), move(310))
    run_preset(core)
    core.receive(b'{"type": "stop"}')  # acts at once, on the UDP thread

    assert core.status()["running_preset"] is None
    core.tick()
    assert arm.ends == [(300, 0, 50, 0)]


@pytest.mark.parametrize(("setting", "capped"), [(80, 30), (100, 30), (10, 10)])
def test_preset_moves_run_at_most_30_percent_and_the_setting_comes_back(
    arm: FakeArm, clock: Clock, setting: int, capped: int
) -> None:
    core = preset_core(arm, clock, move(), speed=setting)
    run_preset(core)

    assert arm.calls[0] == ("set_speed", capped)
    core.tick()
    assert arm.calls[-1] == ("set_speed", setting)


def test_a_speed_command_during_a_preset_stays_capped(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, {"type": "wait", "ms": 5000})
    run_preset(core)
    send(core, type="speed", value=90)
    core.tick()
    assert arm.calls[-1] == ("set_speed", 30)

    send(core, type="stop")
    core.tick()
    assert arm.calls[-1] == ("set_speed", 90)


def test_other_motion_is_refused_while_a_preset_runs(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, {"type": "wait", "ms": 5000})
    run_preset(core)
    for message in ({"type": "home"}, {"type": "move_to", "x": 300, "y": 0, "z": 50, "r": 0}):
        send(core, **message)
    robot_pose(core, 300, 0, 50)

    assert arm.paths == [] and not any(c[0] == "move_joints" for c in arm.calls)


def test_an_arm_error_aborts_the_preset_and_is_reported(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, move(), move(310))
    arm.path_error = RobotError("arm refused MovJ")
    run_preset(core)

    status = core.status()
    assert (status["result"], status["reason"]) == ("refused", "arm refused MovJ")
    assert status["running_preset"] is None


def test_dry_run_steps_through_a_preset_without_the_arm(clock: Clock) -> None:
    core = TeleopCore(DryRunArm(), clock, load_presets(PRESETS_FILE))
    run_preset(core, 2)
    assert core.status()["running_preset"] == {"id": 2, "step": 2, "of": 6}
    for _ in range(6):
        clock.now += 5.0
        core.tick()

    assert core.status()["running_preset"] is None
    assert (core.status()["pump"], core.status()["suction"]) == ("off", False)


def test_status_lists_presets_sorted_with_reasons_and_progress(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(
        arm,
        clock,
        [Preset(2, "Far", reason="too far"), Preset(1, "Wait", (("wait", 1.0), ("home",)))],
    )
    run_preset(core)
    status = core.status()
    example = next(e for e in EXAMPLES["status"] if e["name"] == "preset_running")["message"]

    assert status["presets"] == [
        {"id": 1, "name": "Wait", "valid": True, "reason": ""},
        {"id": 2, "name": "Far", "valid": False, "reason": "too far"},
    ]
    assert status["running_preset"] == {"id": 1, "step": 1, "of": 2}
    assert status["running_preset"].keys() == example["running_preset"].keys()
    assert any(not p["valid"] and p["reason"] for p in example["presets"])


# --- Two-mode pump and Engage yaw and scale (019-01, ADR-0026) ---

SUCK, BLOW = PUMP_SUCK_DO, PUMP_BLOW_DO


def engaged_core(arm: FakeArm, clock: Clock, **engage: object) -> TeleopCore:
    core = TeleopCore(arm, clock)
    send(core, type="engage", x=0.0, y=1.0, z=0.3, **engage)
    core.tick()
    return core


def assert_never_both_on(arm: FakeArm) -> None:
    state = {SUCK: False, BLOW: False}
    for index, is_on in arm.outputs:
        state[index] = is_on
        assert not (state[SUCK] and state[BLOW]), arm.outputs


def test_the_default_pump_outputs_are_do9_suck_and_do10_blow() -> None:
    assert (PUMP_SUCK_DO, PUMP_BLOW_DO) == (9, 10)


@pytest.mark.parametrize(
    ("mode", "expected"),
    [
        ("suck", [(BLOW, False), (SUCK, True)]),
        ("blow", [(SUCK, False), (BLOW, True)]),
        ("off", [(SUCK, False), (BLOW, False)]),
    ],
)
def test_pump_turns_the_other_output_off_first_then_the_target_on(
    arm: FakeArm, clock: Clock, mode: str, expected: list
) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode=mode)
    core.tick()

    assert arm.outputs == expected
    assert core.status()["result"] == "done"


def test_pump_switching_never_turns_both_on_and_skips_repeats(arm: FakeArm, clock: Clock) -> None:
    core = engaged_core(arm, clock)
    for mode in ("suck", "suck", "blow", "suck", "off", "off", "blow"):
        send(core, type="pump", mode=mode)
    core.tick()

    assert_never_both_on(arm)
    assert arm.outputs == [
        (BLOW, False), (SUCK, True),
        (SUCK, False), (BLOW, True),
        (BLOW, False), (SUCK, True),
        (SUCK, False), (BLOW, False),
        (SUCK, False), (BLOW, True),
    ]  # fmt: skip


@pytest.mark.parametrize(("value", "mode"), [(1, "suck"), (0, "off")])
def test_grip_behaves_as_pump_suck_or_off(clock: Clock, value: int, mode: str) -> None:
    grip_arm, pump_arm = FakeArm(), FakeArm()
    grip_core, pump_core = engaged_core(grip_arm, clock), engaged_core(pump_arm, clock)
    send(grip_core, type="grip", value=value)
    send(pump_core, type="pump", mode=mode)
    grip_core.tick()
    pump_core.tick()

    assert grip_arm.outputs == pump_arm.outputs != []
    assert grip_core.status()["pump"] == mode


@pytest.mark.parametrize(
    "message", [{"type": "pump", "mode": "blow"}, {"type": "grip", "value": 1}], ids=str
)
def test_pump_while_not_engaged_never_touches_an_output_and_is_refused(
    core: TeleopCore, arm: FakeArm, message: dict
) -> None:
    send(core, **message)
    core.tick()

    status = core.status()
    assert arm.outputs == []
    assert (status["last_command"], status["result"], status["reason"]) == (
        message["type"],
        "refused",
        "not engaged",
    )


def test_pump_after_release_is_refused(arm: FakeArm, clock: Clock) -> None:
    core = engaged_core(arm, clock)
    send(core, type="release")
    core.tick()
    written = list(arm.outputs)
    send(core, type="pump", mode="suck")
    core.tick()

    assert arm.outputs == written
    assert core.status()["reason"] == "not engaged"


@pytest.mark.parametrize("mode", ["", "vent", 1, None])
def test_a_bad_pump_mode_is_refused(arm: FakeArm, clock: Clock, mode: object) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode=mode)
    core.tick()

    assert arm.outputs == []
    assert core.status()["reason"].startswith("bad message")


ENDS_ENGAGE = [
    {"type": "release"},
    {"type": "stop"},
    {"type": "disable"},
    {"type": "home"},
    {"type": "joint", "j1": 10, "j2": 20, "j3": 30},
    {"type": "jog", "axis": "x", "step": 10},
    {"type": "move_to", "x": 300, "y": 0, "z": 50, "r": 0},
]


@pytest.mark.parametrize("pump", ["suck", "blow"])
@pytest.mark.parametrize("end", ENDS_ENGAGE, ids=lambda m: m["type"])
def test_every_end_of_engage_sets_the_pump_off(
    arm: FakeArm, clock: Clock, pump: str, end: dict
) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode=pump)
    core.tick()
    send(core, **end)
    core.tick()

    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]
    assert (core.status()["pump"], core.status()["suction"]) == ("off", False)
    assert_never_both_on(arm)


def test_stop_resets_at_once_and_sets_the_pump_off_on_the_next_tick(
    arm: FakeArm, clock: Clock
) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode="suck")
    core.tick()
    calls_before = len(arm.calls)
    send(core, type="stop")

    assert arm.calls[calls_before:] == [("reset",)]  # no output from the UDP thread
    core.tick()
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]
    assert (BLOW, True) not in arm.outputs  # B never blows


def test_calibrate_does_not_change_the_pump(arm: FakeArm, clock: Clock) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode="suck")
    send(core, type="calibrate", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert core.status()["pump"] == "suck"


def test_status_reports_the_pump_off_before_any_command(core: TeleopCore) -> None:
    assert (core.status()["pump"], core.status()["suction"]) == ("off", False)


@pytest.mark.parametrize(("mode", "suction"), [("suck", True), ("off", False), ("blow", False)])
def test_status_reports_the_pump_mode_and_suction_only_while_sucking(
    arm: FakeArm, clock: Clock, mode: str, suction: bool
) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode=mode)
    core.tick()

    assert (core.status()["pump"], core.status()["suction"]) == (mode, suction)


def test_the_pump_outputs_come_from_config(clock: Clock) -> None:
    arm = FakeArm()
    core = TeleopCore(arm, clock, suck_do=3, blow_do=4)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pump", mode="suck")
    core.tick()

    assert arm.outputs == [(4, False), (3, True)]


def test_the_same_output_for_suck_and_blow_is_refused(clock: Clock) -> None:
    with pytest.raises(ValueError, match="suck and blow"):
        TeleopCore(FakeArm(), clock, suck_do=9, blow_do=9)


def test_the_bridge_refuses_to_start_with_the_same_output_for_suck_and_blow(
    capsys: pytest.CaptureFixture[str],
) -> None:
    from hub.teleop.__main__ import main

    with pytest.raises(SystemExit):
        main(["--dry-run", "--suck-do", "9", "--blow-do", "9"])
    assert "--suck-do" in capsys.readouterr().err


@pytest.mark.parametrize("stream_hz", [0, -1, 201, float("nan")])
def test_a_stream_rate_outside_its_range_is_refused(clock: Clock, stream_hz: float) -> None:
    with pytest.raises(ValueError, match="stream rate"):
        TeleopCore(FakeArm(), clock, linear_follow=True, stream_hz=stream_hz)


def test_the_bridge_refuses_to_start_with_a_stream_rate_over_the_ceiling(
    capsys: pytest.CaptureFixture[str],
) -> None:
    from hub.teleop.__main__ import main

    with pytest.raises(SystemExit):
        main(["--dry-run", "--stream-hz", "500"])
    assert "--stream-hz" in capsys.readouterr().err


def test_dry_run_logs_every_pump_change(clock: Clock, caplog: pytest.LogCaptureFixture) -> None:
    core = TeleopCore(DryRunArm(), clock)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    with caplog.at_level(logging.INFO):
        for mode in ("suck", "blow", "off"):
            send(core, type="pump", mode=mode)
        core.tick()

    for mode in ("suck", "blow", "off"):
        assert f"[pump] {mode}" in caplog.text
    assert "set_digital_output(10, True)" in caplog.text


# Presets and the pump


def test_preset_pump_steps_load_and_the_old_suction_step_maps_to_the_pump(tmp_path: Path) -> None:
    steps = [
        {"type": "pump", "mode": "suck"},
        {"type": "pump", "mode": "blow"},
        {"type": "pump", "mode": "off"},
        {"type": "suction", "on": True},
        {"type": "suction", "on": False},
    ]
    (preset,) = load_presets(write_presets(tmp_path, {"id": 1, "name": "P", "steps": steps}))

    assert preset.steps == (
        ("pump", "suck"),
        ("pump", "blow"),
        ("pump", "off"),
        ("pump", "suck"),
        ("pump", "off"),
    )


@pytest.mark.parametrize("step", [{"type": "pump", "mode": "vent"}, {"type": "pump"}], ids=str)
def test_a_bad_pump_step_rejects_the_preset(tmp_path: Path, step: dict) -> None:
    (preset,) = load_presets(write_presets(tmp_path, {"id": 1, "name": "P", "steps": [step]}))

    assert preset.reason


def test_the_shipped_suction_test_releases_by_blowing_then_stops() -> None:
    steps = by_id(load_presets(PRESETS_FILE))[2].steps

    assert [s for s in steps if s[0] == "pump"] == [
        ("pump", "suck"),
        ("pump", "blow"),
        ("pump", "off"),
    ]
    blow = steps.index(("pump", "blow"))
    assert steps[blow + 1] == ("wait", 0.5)


def test_presets_run_the_pump_while_not_engaged(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, {"type": "pump", "mode": "suck"}, {"type": "wait", "ms": 5000})
    run_preset(core)
    core.tick()

    assert core.status()["pump"] == "suck"
    assert arm.outputs[-1] == (SUCK, True)


@pytest.mark.parametrize(
    "cancel",
    [{"type": "stop"}, {"type": "engage", "x": 0, "y": 1, "z": 0.3}, {"type": "disable"}],
    ids=lambda m: m["type"],
)
def test_a_cancelled_preset_never_leaves_the_pump_blowing(
    arm: FakeArm, clock: Clock, cancel: dict
) -> None:
    core = preset_core(arm, clock, {"type": "pump", "mode": "blow"}, {"type": "wait", "ms": 5000})
    run_preset(core)
    core.tick()
    assert core.status()["pump"] == "blow"

    send(core, **cancel)
    core.tick()

    assert core.status()["pump"] == "off"
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]


def test_a_preset_that_ends_blowing_leaves_the_pump_off(arm: FakeArm, clock: Clock) -> None:
    core = preset_core(arm, clock, {"type": "pump", "mode": "blow"})
    run_preset(core)
    core.tick()

    assert core.status()["running_preset"] is None
    assert core.status()["pump"] == "off"
    assert_never_both_on(arm)


# Engage yaw and scale


ROBOT_AT = (300.0, 0.0, 50.0, 0.0, 0.0, 0.0)


def follow(core: TeleopCore, dx: float = 0.0, dy: float = 0.0, dz: float = 0.0) -> None:
    send(core, type="pose", frame="headset", x=dx, y=1.0 + dy, z=0.3 + dz)
    core.tick()


@pytest.mark.parametrize(
    ("delta", "expected"),
    [
        ({"dx": 0.05}, (350.0, 0.0, 50.0, 0.0)),  # toward Unity +X: the arm's front
        ({"dz": 0.05}, (300.0, 50.0, 50.0, 0.0)),  # toward Unity +Z: the arm's left
        ({"dy": 0.05}, (300.0, 0.0, 100.0, 0.0)),  # up is never turned
    ],
)
def test_engage_yaw_90_turns_the_mapping(clock: Clock, delta: dict, expected: tuple) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock, yaw=90)
    follow(core, **delta)

    assert arm.moves == [approx(expected)]


def test_engage_without_yaw_maps_forward_to_the_arm_front(clock: Clock) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock)
    follow(core, dz=0.05)

    assert arm.moves == [approx((350.0, 0.0, 50.0, 0.0))]


def test_the_yaw_is_held_until_engage_ends(clock: Clock) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock, yaw=90)
    send(core, type="pose", frame="headset", x=0.05, y=1.0, z=0.3, yaw=0)  # turning does nothing
    core.tick()

    assert arm.moves == [approx((350.0, 0.0, 50.0, 0.0))]


@pytest.mark.parametrize("yaw", [float("nan"), float("inf"), "90", True])
def test_a_bad_yaw_is_refused_and_never_engages(clock: Clock, yaw: object) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock, yaw=yaw)
    follow(core, dz=0.05)

    status = core.status()
    assert arm.moves == []
    assert (status["last_command"], status["result"]) == ("engage", "refused")
    assert status["reason"].startswith("bad message")


@pytest.mark.parametrize(
    ("scale", "factor"),
    [
        (0.5, 0.5),
        (0.25, 0.25),
        (1, 1.0),
        (0.1, 0.1),
        (0.05, 0.05),
        (0.025, 0.025),
        (0.01, 0.025),
        (0, 0.025),
        (-1, 0.025),
        (2.0, 1.0),
        (float("nan"), 1.0),
        (float("inf"), 1.0),
        ("big", 1.0),
        (None, 1.0),
    ],
)
def test_engage_scale_is_clamped_to_a_fortieth_to_one(
    clock: Clock, scale: object, factor: float
) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock, scale=scale)
    follow(core, dz=0.06, dy=0.08)

    assert arm.moves == [approx((300.0 + 60 * factor, 0.0, 50.0 + 80 * factor, 0.0))]


def test_engage_without_scale_is_one_to_one(clock: Clock) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock)
    follow(core, dz=0.04)

    assert arm.moves == [approx((340.0, 0.0, 50.0, 0.0))]


def test_yaw_and_scale_reset_on_the_next_engage(clock: Clock) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock, yaw=90, scale=0.5)
    send(core, type="release")
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    follow(core, dz=0.05)

    assert arm.moves == [approx((350.0, 0.0, 50.0, 0.0))]


def test_a_bad_yaw_on_a_second_engage_ends_the_first(clock: Clock) -> None:
    arm = FakeArm(pose=ROBOT_AT)
    core = engaged_core(arm, clock)
    send(core, type="pump", mode="suck")
    send(core, type="engage", x=0.0, y=1.0, z=0.3, yaw=float("nan"))
    core.tick()
    follow(core, dz=0.05)

    assert arm.moves == []
    assert core.status()["pump"] == "off"


@pytest.mark.parametrize("value", [float("inf"), float("nan"), "1", None])
def test_a_bad_grip_value_is_refused_without_stopping_the_loop(
    arm: FakeArm, clock: Clock, value: object
) -> None:
    core = engaged_core(arm, clock)
    send(core, type="grip", value=value)
    core.tick()
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.3, grip=value)
    core.tick()

    assert arm.outputs == []
    assert core.status()["reason"].startswith("bad message")


def test_disable_ends_engage_even_when_the_disable_command_fails(
    arm: FakeArm, clock: Clock
) -> None:
    core = engaged_core(arm, clock)

    def fail() -> None:
        raise OSError("link down")

    arm.disable = fail  # type: ignore[method-assign]
    send(core, type="disable")
    send(core, type="enable")
    core.tick()
    follow(core, dz=0.05)

    assert arm.moves == []


@pytest.mark.parametrize(
    "pump", [{"type": "pump", "mode": "suck"}, {"type": "grip", "value": 1}], ids=str
)
def test_a_suck_right_after_engage_cancels_a_preset_is_kept(
    arm: FakeArm, clock: Clock, pump: dict
) -> None:
    core = preset_core(arm, clock, {"type": "pump", "mode": "blow"}, {"type": "wait", "ms": 5000})
    run_preset(core)
    core.tick()
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, **pump)
    core.tick()
    core.tick()

    assert core.status()["pump"] == "suck"
    assert_never_both_on(arm)


def test_disable_sets_the_pump_off_even_when_the_disable_command_fails(
    arm: FakeArm, clock: Clock
) -> None:
    core = engaged_core(arm, clock)
    send(core, type="pump", mode="suck")
    core.tick()

    def fail() -> None:
        raise OSError("link down")

    arm.disable = fail  # type: ignore[method-assign]
    send(core, type="disable")
    core.tick()

    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]
    assert core.status()["pump"] == "off"
    assert core.status()["result"] == "refused"


def test_fake_and_dry_run_arms_drag_and_back() -> None:
    for arm in (FakeArm(), DryRunArm()):
        arm.start_drag()
        assert arm.get_mode() == "drag"
        arm.stop_drag()
        assert arm.get_mode() == "enabled"


def test_core_takes_an_optional_workspace_map_without_changing_behaviour() -> None:

    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = TeleopCore(arm, workspace_map=PlaceholderWorkspaceMap())
    core.receive(b'{"type": "move_to", "x": 300, "y": 0, "z": 50, "r": 0}')
    core.tick()
    assert arm.ends == [(300.0, 0.0, 50.0, 0.0)]


# The real Workspace Map (029-02): with one, a refused target is not sent; without, the clamps.


def map_core(arm: FakeArm, clock: Clock) -> TeleopCore:
    return TeleopCore(arm, clock, workspace_map=maps.box_map())


def result_of(core: TeleopCore) -> tuple[str, str, str]:
    status = core.status()
    return status["last_command"], status["result"], status["reason"]


def assert_refused(core: TeleopCore, command: str, reason: str) -> None:
    """A Planned Path refusal names where along the path, then the map's reason."""
    last_command, result, why = result_of(core)
    assert (last_command, result) == (command, "refused")
    assert why.endswith(reason) and "point " in why


def test_with_a_map_a_refused_move_to_is_not_sent_and_reports_the_reason(
    arm: FakeArm, clock: Clock
) -> None:
    core = map_core(arm, clock)
    send(core, type="move_to", x=300, y=0, z=maps.TABLE_Z, r=0)  # inside the box
    core.tick()
    assert arm.paths == []
    assert_refused(core, "move_to", REASON_BELOW_FLOOR)

    arm.is_reach_checked = False  # old firmware: the band applies with the map, as before
    send(core, type="move_to", x=500, y=0, z=50, r=0)  # clamped without a map
    core.tick()
    assert arm.paths == []
    assert_refused(core, "move_to", REASON_OUTSIDE_BAND)


def test_with_a_map_an_allowed_move_to_is_sent_unchanged_below_z_min(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 70.0, 0.0, 0.0))  # clear of the box
    core = map_core(arm, clock)
    send(core, type="move_to", x=300, y=80, z=maps.TABLE_Z, r=0)
    core.tick()
    assert maps.TABLE_Z < Z_MIN_MM  # the Floor Surface replaces the estimated Z floor
    assert arm.ends == [(300.0, 80.0, maps.TABLE_Z, 0.0)]
    assert result_of(core) == ("move_to", "done", "")


def test_with_a_map_r_is_still_clamped(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 70.0, 0.0, 0.0))  # clear of the box
    core = map_core(arm, clock)
    send(core, type="move_to", x=300, y=80, z=0, r=200)
    core.tick()
    assert arm.ends == [(300.0, 80.0, 0.0, R_MAX_DEG)]


def test_with_a_map_a_jog_onto_a_block_too_tall_to_climb_is_not_sent(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 70.0, maps.TABLE_Z, 0.0))  # 60 mm under the box top, 50 mm away
    core = map_core(arm, clock)
    send(core, type="jog", axis="y", step=-50)
    core.tick()
    assert arm.calls_without_outputs == []
    assert_refused(core, "jog", REASON_BELOW_FLOOR)


def engage_beside_the_box(clock: Clock) -> tuple[FakeArm, TeleopCore]:
    arm = FakeArm(pose=(300.0, 70.0, maps.TABLE_Z, 0.0))
    core = map_core(arm, clock)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    return arm, core


def send_headset_pose(core: TeleopCore, right_m: float, **extra: object) -> None:
    # Unity right is the arm's -Y: +0.07 m moves the tip from y = 70 to y = 0, into the box.
    send(core, type="pose", frame="headset", x=right_m, y=1.0, z=0.3, **extra)
    core.tick()


def stream_core(clock: Clock) -> tuple[FakeArm, TeleopCore]:
    arm = FakeArm(pose=(300.0, 70.0, 50.0, 0.0))
    core = TeleopCore(arm, clock, linear_follow=True)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    return arm, core


def stream_pose(core: TeleopCore, clock: Clock, right_m: float, **extra: object) -> None:
    clock.now += 0.04
    send(core, type="pose", frame="headset", x=right_m, y=1.0, z=0.3, **extra)
    core.tick()


def test_linear_follow_streams_movl_without_a_blocking_move(clock: Clock) -> None:
    arm, core = stream_core(clock)
    stream_pose(core, clock, -0.02)

    assert arm.moves == [] and arm.paths == []
    assert arm.streamed == [approx((300.0, 90.0, 50.0, 0.0))]

    stream_pose(core, clock, -0.04)  # the 1-euro filter is on its way toward y = 110
    assert 90.0 < arm.streamed[-1][1] < 110.0  # type: ignore[operator]


def test_linear_follow_keeps_at_most_the_queue_depth_ahead_of_the_arm(clock: Clock) -> None:
    arm, core = stream_core(clock)
    for step in range(1, 6):  # the arm (its pose) never moves
        stream_pose(core, clock, -0.01 * step)
    assert len(arm.streamed) == STREAM_QUEUE

    arm.pose = (*arm.streamed[-1][:3], 0.0)  # the arm reached the last target
    stream_pose(core, clock, -0.06)
    assert len(arm.streamed) == STREAM_QUEUE + 1


def test_linear_follow_drops_a_target_never_seen_reached(clock: Clock) -> None:
    arm, core = stream_core(clock)
    for step in range(1, 4):
        stream_pose(core, clock, -0.01 * step)
    assert len(arm.streamed) == STREAM_QUEUE

    clock.now += STREAM_PENDING_MAX_S
    stream_pose(core, clock, -0.05)
    assert len(arm.streamed) == STREAM_QUEUE + 1


def test_linear_follow_sends_nothing_from_a_pose_older_than_the_stream_watchdog(
    clock: Clock,
) -> None:
    arm, core = stream_core(clock)
    send(core, type="pose", frame="headset", x=-0.02, y=1.0, z=0.3)
    clock.now += STREAM_STALE_S
    core.tick()

    assert arm.streamed == []


@pytest.mark.parametrize("event", ["release", "stop"])
def test_linear_follow_ends_the_stream_when_engage_ends(clock: Clock, event: str) -> None:
    arm, core = stream_core(clock)
    stream_pose(core, clock, -0.02)
    send(core, type=event)
    core.tick()
    stream_pose(core, clock, -0.04)

    assert arm.calls_without_outputs.count(("end_stream",)) == 1
    assert len(arm.streamed) == 1


def test_linear_follow_refuses_a_target_the_map_refuses(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 70.0, maps.TABLE_Z, 0.0))
    core = TeleopCore(arm, clock, workspace_map=maps.box_map(), linear_follow=True)
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    for _ in range(20):  # the filter settles on y = 0, inside the box
        stream_pose(core, clock, 0.07)

    assert result_of(core)[:2] == ("pose", "refused")
    assert all(y > 25.0 for _, y, _, _ in arm.streamed)


@pytest.mark.parametrize(
    ("fixed_yaw", "expected"),
    [
        (None, (350.0, 0.0)),  # the Controller pointed +X, so moving +X is the arm's front
        (0.0, (300.0, -50.0)),  # headset +Z is the front: moving +X is the arm's right
        (180.0, (300.0, 50.0)),
    ],
)
def test_a_fixed_yaw_replaces_where_the_controller_points(
    clock: Clock, fixed_yaw: float | None, expected: tuple[float, float]
) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = TeleopCore(arm, clock, fixed_yaw_deg=fixed_yaw)
    send(core, type="engage", x=0.0, y=1.0, z=0.3, yaw=90.0, scale=1.0)
    core.tick()
    send(core, type="pose", frame="headset", x=0.05, y=1.0, z=0.3)  # 0.05 m to headset +X
    core.tick()

    assert arm.moves[0][:2] == pytest.approx(expected, abs=1e-6)


def test_linear_follow_holds_a_still_hand_without_sending(clock: Clock) -> None:
    arm, core = stream_core(clock)
    for _ in range(10):
        stream_pose(core, clock, 0.0)

    assert arm.streamed == []


def test_follow_trace_reports_pose_age_and_time_in_arm_call(
    clock: Clock, caplog: pytest.LogCaptureFixture
) -> None:
    class SlowArm(FakeArm):
        def move_to(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> None:
            super().move_to(x_mm, y_mm, z_mm, r_deg)
            clock.now += 0.125

    core = TeleopCore(SlowArm(), clock, trace_follow=True)
    send(core, type="pose", frame="robot", x=300.0, y=0.0, z=50.0)
    clock.now = 0.025
    with caplog.at_level(logging.INFO):
        core.tick()

    assert "mode=MovJ pose_age_ms=25.0 prepare_ms=0.0 arm_call_ms=125.0" in caplog.text


def test_with_a_map_a_refused_engage_target_is_not_sent_and_reports_the_reason(
    clock: Clock,
) -> None:
    arm, core = engage_beside_the_box(clock)
    send_headset_pose(core, 0.04)  # y = 30: 10 mm beside the box at table height
    assert arm.moves == []
    assert result_of(core) == ("pose", "refused", REASON_BELOW_FLOOR)

    send_headset_pose(core, 0.0)  # back to y = 70: allowed, sent unchanged
    assert arm.moves == [(300.0, 70.0, maps.TABLE_Z, 0.0)]
    assert result_of(core) == ("pose", "done", "")


def test_with_a_map_the_filter_does_not_drift_toward_a_refused_target(clock: Clock) -> None:
    arm, core = engage_beside_the_box(clock)
    send_headset_pose(core, 0.0)  # sent: y = 70
    send_headset_pose(core, 0.07)  # filtered y = 35, inside the box's margin: refused, filter kept
    send_headset_pose(core, -0.02)  # target y = 90: filtered from 70, not from 35
    assert arm.moves == [
        approx((300.0, 70.0, maps.TABLE_Z, 0.0)),
        approx((300.0, 80.0, maps.TABLE_Z, 0.0)),
    ]


def test_with_a_map_the_pump_still_follows_a_refused_pose(clock: Clock) -> None:
    arm, core = engage_beside_the_box(clock)
    send_headset_pose(core, 0.07, grip=1)
    assert arm.moves == []
    assert arm.outputs[-1] == (PUMP_SUCK_DO, True)


def test_with_no_map_file_or_a_bad_one_the_clamps_apply_and_a_warning_is_logged(
    tmp_path: Path, arm: FakeArm, clock: Clock, caplog: pytest.LogCaptureFixture
) -> None:
    bad = tmp_path / "bad.json"
    bad.write_text("{not json", "utf-8")
    for path in (tmp_path / "missing.json", bad):
        caplog.clear()
        with caplog.at_level(logging.WARNING):
            workspace_map = load_workspace_map_or_warn(path)
        assert workspace_map is None
        assert "NO WORKSPACE MAP" in caplog.text and str(path) in caplog.text

    core = TeleopCore(arm, clock, workspace_map=workspace_map)
    send(core, type="move_to", x=500, y=0, z=-500, r=0)
    core.tick()
    assert arm.ends == [(MAX_REACH_MM, 0.0, Z_MIN_MM, 0.0)]


def test_a_good_map_file_is_built_and_its_build_time_logged(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    path = tmp_path / "workspace_map.json"
    save_map_file(path, maps.map_file(maps.box_floor()))
    with caplog.at_level(logging.INFO):
        workspace_map = load_workspace_map_or_warn(path)
    assert workspace_map is not None
    assert workspace_map.check(300.0, 0.0, maps.TABLE_Z, 0.0) == REASON_BELOW_FLOOR
    assert "built in" in caplog.text


def test_a_map_without_a_reach_ceiling_loads_with_a_warning(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    path = tmp_path / "workspace_map.json"
    save_map_file(path, maps.map_file(maps.table()))  # version 1
    with caplog.at_level(logging.WARNING):
        assert load_workspace_map_or_warn(path) is not None
    assert "no Reach Ceiling" in caplog.text
    caplog.clear()
    save_map_file(path, maps.map_file(maps.table(), ceiling=((300.0, 100.0),)))
    with caplog.at_level(logging.WARNING):
        workspace_map = load_workspace_map_or_warn(path)
    assert workspace_map is not None and "Reach Ceiling" not in caplog.text
    assert workspace_map.check(300.0, 0.0, 95.1, 0.0) == REASON_ABOVE_CEILING  # Bridge gets it


def test_the_default_map_file_is_dobot_config_workspace_map_json() -> None:
    assert DEFAULT_WORKSPACE_MAP == Path(__file__).parents[1] / "config" / "workspace_map.json"


def refused_for_drag(core: TeleopCore) -> None:
    status = core.status()
    assert (status["result"], status["reason"]) == ("refused", REASON_DRAG_MODE)


@pytest.mark.parametrize(
    "message",
    [
        {"type": "move_to", "x": 300, "y": 0, "z": 50, "r": 0},
        {"type": "jog", "axis": "x", "step": 10},
        {"type": "home"},
        {"type": "joint", "j1": 10, "j2": 20, "j3": 30},
    ],
)
def test_no_command_move_reaches_the_arm_in_drag_mode(
    core: TeleopCore, arm: FakeArm, message: dict
) -> None:
    arm.start_drag()

    send(core, **message)
    core.tick()

    assert not any(c[0] in ("move_to", "move_joints") for c in arm.calls)
    refused_for_drag(core)


def test_the_follow_path_sends_nothing_in_drag_mode_and_ends_engage(
    core: TeleopCore, arm: FakeArm
) -> None:
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    arm.start_drag()

    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.5, r=0)
    core.tick()
    arm.stop_drag()
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.6, r=0)
    core.tick()

    assert arm.moves == []  # no jump back to the old Engage mapping after the drag
    refused_for_drag(core)


def test_a_robot_frame_pose_sends_nothing_in_drag_mode(core: TeleopCore, arm: FakeArm) -> None:
    arm.start_drag()

    robot_pose(core, 300, 0, 50)

    assert arm.moves == []
    refused_for_drag(core)


def test_moves_are_sent_again_once_the_mode_leaves_drag(core: TeleopCore, arm: FakeArm) -> None:
    arm.start_drag()
    send(core, type="move_to", x=300, y=0, z=50, r=0)
    core.tick()
    arm.stop_drag()
    send(core, type="move_to", x=310, y=0, z=50, r=0)
    core.tick()
    send(core, type="home")
    core.tick()

    assert arm.ends == [(310.0, 0.0, 50.0, 0.0), HOME_POSE]

    assert core.status()["result"] == "done"


@pytest.mark.parametrize("step", [move(), {"type": "home"}])
def test_a_preset_step_in_drag_mode_sends_nothing_and_ends_the_preset(
    arm: FakeArm, clock: Clock, step: dict
) -> None:
    core = preset_core(arm, clock, {"type": "wait", "ms": 100}, step, move(310))
    run_preset(core)
    arm.start_drag()
    clock.now = 1.0
    core.tick()
    core.tick()

    assert not any(c[0] in ("move_to", "move_path", "move_joints") for c in arm.calls)
    status = core.status()
    assert status["running_preset"] is None
    assert (status["last_command"], status["result"], status["reason"]) == (
        "preset",
        "refused",
        REASON_DRAG_MODE,
    )


def test_stop_still_resets_the_arm_in_drag_mode(core: TeleopCore, arm: FakeArm) -> None:
    arm.start_drag()

    send(core, type="stop")
    core.tick()

    assert ("reset",) in arm.calls
    assert core.status()["stop_latched"] is True


def test_the_bridge_checks_presets_against_the_map_it_loaded(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    import hub.teleop.__main__ as shell

    loaded_map = PlaceholderWorkspaceMap()
    given: list[object] = []

    class StartedError(Exception):
        pass

    def fake_load_presets(
        path: Path, workspace_map: object = None, *, is_reach_checked: bool = False
    ) -> list[Preset]:
        given.extend((workspace_map, is_reach_checked))
        return []

    def stop_before_the_loop(*_: object, **__: object) -> None:
        raise StartedError

    monkeypatch.setattr(shell, "load_workspace_map_or_warn", lambda path: loaded_map)
    monkeypatch.setattr(shell, "load_presets", fake_load_presets)
    monkeypatch.setattr(shell, "TeleopCore", stop_before_the_loop)
    with pytest.raises(StartedError):
        shell.main(["--dry-run"])

    assert given == [loaded_map, True]  # the dry-run arm reports the solver check on


# ADR-0036: with a map, the Reach Edge replaces the reach band while the arm's solver checks.

FAR_X = 400.0  # beyond MAX_REACH_MM, on the measured table (it reaches x = 380)
EDGE_SHORT_OF_FAR = ((0.0, -500.0), (390.0, -500.0), (390.0, 500.0), (0.0, 500.0))


def far_core(arm: FakeArm, clock: Clock, edge: tuple = maps.BIG_EDGE) -> TeleopCore:
    return TeleopCore(arm, clock, workspace_map=maps.build(maps.table(), edge=edge))


def test_with_a_map_a_target_beyond_the_band_inside_the_reach_edge_is_sent(
    arm: FakeArm, clock: Clock
) -> None:
    assert FAR_X > MAX_REACH_MM
    core = far_core(arm, clock)
    send(core, type="move_to", x=FAR_X, y=0, z=0, r=0)
    core.tick()
    assert arm.ends == [(FAR_X, 0.0, 0.0, 0.0)]
    assert result_of(core) == ("move_to", "done", "")


def test_with_a_map_the_same_target_outside_the_reach_edge_is_refused(
    arm: FakeArm, clock: Clock
) -> None:
    core = far_core(arm, clock, edge=EDGE_SHORT_OF_FAR)
    send(core, type="move_to", x=FAR_X, y=0, z=0, r=0)
    core.tick()
    assert arm.paths == []
    assert_refused(core, "move_to", REASON_OUTSIDE_EDGE)


def test_with_a_map_a_jog_and_an_engage_go_beyond_the_band(clock: Clock) -> None:
    arm = FakeArm(pose=(360.0, 0.0, 0.0, 0.0))
    core = far_core(arm, clock)
    send(core, type="jog", axis="x", step=10)
    core.tick()
    assert arm.ends == [(370.0, 0.0, 0.0, 0.0)]

    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()
    send(core, type="pose", frame="headset", x=0.0, y=1.0, z=0.34)  # 40 mm forward
    core.tick()
    assert arm.moves[-1] == approx((FAR_X, 0.0, 0.0, 0.0))


def test_with_the_solver_check_off_the_band_refuses_with_a_map_as_before(
    arm: FakeArm, clock: Clock
) -> None:
    arm.is_reach_checked = False
    core = far_core(arm, clock)
    send(core, type="move_to", x=FAR_X, y=0, z=0, r=0)
    core.tick()
    assert arm.paths == []
    assert_refused(core, "move_to", REASON_OUTSIDE_BAND)


def test_with_no_map_the_band_clamps_even_with_the_solver_check_on(
    arm: FakeArm, clock: Clock
) -> None:
    core = TeleopCore(arm, clock)
    send(core, type="move_to", x=FAR_X, y=0, z=0, r=0)
    core.tick()
    assert arm.ends == [(MAX_REACH_MM, 0.0, 0.0, 0.0)]


def test_once_the_solver_check_turns_off_mid_session_the_band_applies(
    arm: FakeArm, clock: Clock
) -> None:
    core = far_core(arm, clock)
    send(core, type="move_to", x=FAR_X, y=0, z=0, r=0)
    core.tick()
    arm.is_reach_checked = False
    send(core, type="move_to", x=FAR_X, y=10, z=0, r=0)
    core.tick()
    assert arm.ends == [(FAR_X, 0.0, 0.0, 0.0)]
    assert_refused(core, "move_to", REASON_OUTSIDE_BAND)


def test_with_a_map_and_the_solver_check_a_far_preset_loads_valid(tmp_path: Path) -> None:
    path = write_presets(tmp_path, {"id": 1, "name": "Far", "steps": [move(x=FAR_X, z=0)]})
    workspace_map = maps.build(maps.table())

    (checked,) = load_presets(path, workspace_map, is_reach_checked=True)
    (unchecked,) = load_presets(path, workspace_map, is_reach_checked=False)
    (no_map,) = load_presets(path, is_reach_checked=True)

    assert checked.reason == "" and checked.steps == (("move", FAR_X, 0.0, 0.0, 0.0),)
    assert "outside reach" in unchecked.reason
    assert "outside reach" in no_map.reason


def test_with_a_map_a_far_preset_step_outside_the_reach_edge_is_rejected(tmp_path: Path) -> None:
    path = write_presets(tmp_path, {"id": 1, "name": "Far", "steps": [move(x=FAR_X, z=0)]})
    workspace_map = maps.build(maps.table(), edge=EDGE_SHORT_OF_FAR)

    (preset,) = load_presets(path, workspace_map, is_reach_checked=True)

    assert REASON_OUTSIDE_EDGE in preset.reason


def far_preset_core(arm: FakeArm, clock: Clock) -> TeleopCore:
    steps = steps_of(move(x=FAR_X, z=0), move(x=FAR_X, y=10, z=0))
    return TeleopCore(arm, clock, [Preset(1, "Far", steps)], workspace_map=maps.build(maps.table()))


def test_with_a_map_a_far_preset_step_runs_unclamped(arm: FakeArm, clock: Clock) -> None:
    core = far_preset_core(arm, clock)
    run_preset(core)
    core.tick()
    assert arm.ends == [(FAR_X, 0.0, 0.0, 0.0), (FAR_X, 10.0, 0.0, 0.0)]


def test_a_far_preset_step_is_refused_once_the_solver_check_turns_off(
    arm: FakeArm, clock: Clock
) -> None:
    core = far_preset_core(arm, clock)
    run_preset(core)
    arm.is_reach_checked = False
    core.tick()
    assert arm.ends == [(FAR_X, 0.0, 0.0, 0.0)]
    status = core.status()
    assert status["result"] == "refused"
    assert status["reason"].endswith(REASON_OUTSIDE_BAND)  # named as a point of the path
    assert status["running_preset"] is None


def test_the_dry_run_arm_reports_the_solver_check_on() -> None:
    arm = DryRunArm()
    assert arm.is_reach_checked is True
    assert arm.check_reach(FAR_X, 0.0, 0.0, 0.0) is None


INITIALIZING_REPLY = "-1,{},  Dobot robot is Initializing;"


@pytest.fixture
def booting_arm(
    monkeypatch: pytest.MonkeyPatch, fake_mg400: FakeMG400
) -> Iterator[tuple[FakeMG400, list[str]]]:
    """The shell pointed at fake arm ports, with a fast retry and a TeleopCore that records."""
    import hub.teleop.__main__ as shell

    fake_motion = FakeMG400()
    built: list[str] = []

    def stop_before_the_loop(*_: object, **__: object) -> None:
        built.append("TeleopCore")  # past this the Bridge binds UDP
        raise RuntimeError("started")

    monkeypatch.setattr(shell, "load_workspace_map_or_warn", lambda path: None)
    monkeypatch.setattr(shell, "load_presets", lambda path, workspace_map=None, **_: [])
    monkeypatch.setattr(shell, "TeleopCore", stop_before_the_loop)
    monkeypatch.setattr(shell, "DASHBOARD_PORT", fake_mg400.port)
    monkeypatch.setattr(shell, "MOTION_PORT", fake_motion.port)
    monkeypatch.setattr(shell, "ENABLE_RETRY_S", 0.01)
    monkeypatch.setattr(shell, "ENABLE_WAIT_S", 0.1)
    yield fake_mg400, built
    fake_motion.close()


def test_the_bridge_waits_while_the_arm_initializes_then_starts(
    booting_arm: tuple[FakeMG400, list[str]], caplog: pytest.LogCaptureFixture
) -> None:
    import hub.teleop.__main__ as shell

    fake_mg400, built = booting_arm
    fake_mg400.script("EnableRobot", INITIALIZING_REPLY, INITIALIZING_REPLY, "0,{},EnableRobot();")
    with caplog.at_level(logging.INFO), pytest.raises(RuntimeError, match="started"):
        shell.main(["--ip", fake_mg400.host])

    assert built == ["TeleopCore"]
    assert fake_mg400.received.count("EnableRobot()") == 3
    assert fake_mg400.received.count("ClearError()") == 3
    assert "SpeedFactor(30)" in fake_mg400.received
    assert "waiting for the MG400 to finish initializing" in caplog.text


def test_the_bridge_stops_when_the_arm_stays_initializing(
    booting_arm: tuple[FakeMG400, list[str]], caplog: pytest.LogCaptureFixture
) -> None:
    import hub.teleop.__main__ as shell

    fake_mg400, built = booting_arm
    fake_mg400.script("EnableRobot", INITIALIZING_REPLY)
    with caplog.at_level(logging.INFO), pytest.raises(SystemExit) as stopped:
        shell.main(["--ip", fake_mg400.host])

    assert stopped.value.code == 1
    assert built == []  # never reached the UDP socket
    assert "SpeedFactor(30)" not in fake_mg400.received
    assert [r.getMessage() for r in caplog.records if r.levelno == logging.ERROR] == [
        f"the MG400 is not ready, stopping: arm refused EnableRobot(): {INITIALIZING_REPLY}"
    ]


def test_the_bridge_stops_at_once_on_another_refusal(
    booting_arm: tuple[FakeMG400, list[str]],
) -> None:
    import hub.teleop.__main__ as shell

    fake_mg400, built = booting_arm
    fake_mg400.script("EnableRobot", "-1,{},  something else;")
    with pytest.raises(SystemExit):
        shell.main(["--ip", fake_mg400.host])

    assert fake_mg400.received.count("EnableRobot()") == 1
    assert built == []


# move_path (ADR-0038): a checked list of points run as one blended move, or nothing at all.

ROW_Y = 80.0  # on the box map's table, clear of the box: every point and segment is allowed
ROW = [(x, ROW_Y, maps.TABLE_Z, 0.0) for x in (260.0, 280.0, 300.0, 320.0, 340.0)]


def send_path(core: TeleopCore, points: Sequence[Sequence[float]]) -> None:
    send(core, type="move_path", points=[dict(zip("xyzr", p, strict=True)) for p in points])
    core.tick()


def test_move_path_sends_every_point_as_one_path_and_reports_done(
    arm: FakeArm, clock: Clock
) -> None:
    core = map_core(arm, clock)
    send_path(core, ROW)

    assert arm.paths == [tuple(ROW)]
    assert arm.moves == []
    assert result_of(core) == ("move_path", "done", "")


def test_move_path_ends_engage_and_a_jog_builds_on_its_last_point(
    core: TeleopCore, arm: FakeArm
) -> None:
    arm.pose = None  # a jog builds on the last point only when the pose is unknown: a dry run
    arm.is_dry_run = True
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    send(core, type="pump", mode="suck")
    core.tick()
    send_path(core, [(260.0, 0.0, 50.0, 0.0), (280.0, 0.0, 50.0, 0.0)])
    send(core, type="jog", axis="x", step=10)
    core.tick()

    assert core.status()["pump"] == "off"
    assert arm.ends[-1] == approx((290.0, 0.0, 50.0, 0.0))


@pytest.mark.parametrize("index", [0, 2, 4], ids=["first", "middle", "last"])
def test_a_point_the_map_refuses_sends_nothing_and_names_its_index(
    arm: FakeArm, clock: Clock, index: int
) -> None:
    core = map_core(arm, clock)
    points = list(ROW)
    points[index] = (300.0, 0.0, maps.TABLE_Z, 0.0)  # inside the box
    send_path(core, points)

    assert arm.calls == []
    assert result_of(core) == ("move_path", "refused", f"point {index}: {REASON_BELOW_FLOOR}")


def test_a_segment_crossing_the_box_sends_nothing_and_names_its_start(
    arm: FakeArm, clock: Clock
) -> None:
    core = map_core(arm, clock)
    start, end = (300.0, -70.0, maps.TABLE_Z, 0.0), (300.0, 70.0, maps.TABLE_Z, 0.0)
    assert maps.box_map().check(*start) is None
    assert maps.box_map().check(*end) is None  # both ends allowed, the line between is not
    send_path(core, [(260.0, -70.0, maps.TABLE_Z, 0.0), start, end])

    assert arm.calls == []
    assert result_of(core) == ("move_path", "refused", f"segment 1: {REASON_BELOW_FLOOR}")


def test_a_segment_is_checked_at_most_segment_step_apart(arm: FakeArm, clock: Clock) -> None:
    checked: list[tuple[float, ...]] = []

    class Recording(PlaceholderWorkspaceMap):
        def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
            checked.append((x_mm, y_mm, z_mm, r_deg))
            return None

    core = TeleopCore(arm, clock, workspace_map=Recording())
    send_path(core, [(260.0, 0.0, 50.0, 0.0), (300.0, 0.0, 10.0, 20.0)])

    xs = sorted(p[0] for p in checked)
    assert xs[0] == 260.0 and xs[-1] == 300.0
    assert max(b - a for a, b in pairwise(xs)) <= MOVE_PATH_SAMPLE_MM
    assert arm.paths == [((260.0, 0.0, 50.0, 0.0), (300.0, 0.0, 10.0, 20.0))]


@pytest.mark.parametrize("index", [0, 1, 2], ids=["first", "middle", "last"])
def test_a_solver_refusal_is_reported_as_refused_with_its_index(
    arm: FakeArm, clock: Clock, index: int
) -> None:
    reason = f"point {index}: the arm's solver refuses it: unreachable"
    arm.path_error = ArmRefusedError(reason)
    core = map_core(arm, clock)
    send_path(core, ROW[:3])

    assert result_of(core) == ("move_path", "refused", reason)


def test_without_a_map_path_points_are_clamped_like_move_to(core: TeleopCore, arm: FakeArm) -> None:
    send_path(core, [(300.0, 0.0, 50.0, 0.0), (600.0, 0.0, -500.0, 400.0)])

    assert arm.paths == [((300.0, 0.0, 50.0, 0.0), (MAX_REACH_MM, 0.0, Z_MIN_MM, R_MAX_DEG))]


def test_without_a_map_a_segment_inside_the_reach_band_is_refused(
    core: TeleopCore, arm: FakeArm
) -> None:
    # Both ends are in the band, but the straight line between them passes near the base.
    send_path(core, [(100.0, -250.0, 50.0, 0.0), (100.0, 250.0, 50.0, 0.0)])

    assert arm.calls == []
    assert result_of(core) == ("move_path", "refused", f"segment 0: {REASON_OUTSIDE_BAND}")


def _points(count: int) -> list[dict]:
    return [{"x": 300.0, "y": 0.0, "z": 50.0, "r": 0.0}] * count


@pytest.mark.parametrize(
    "points",
    [
        [],
        _points(MOVE_PATH_MAX_POINTS + 1),
        "far",
        None,
        [{"x": 300, "y": 0, "z": 50}],
        [{"x": 300, "y": 0, "z": 50, "r": 0}, {"x": math.nan, "y": 0, "z": 50, "r": 0}],
        [{"x": 300, "y": math.inf, "z": 50, "r": 0}],
        [{"x": "far", "y": 0, "z": 50, "r": 0}],
        [{"x": True, "y": 0, "z": 50, "r": 0}],
        [[300, 0, 50, 0]],
    ],
    ids=["empty", "too_many", "string", "null", "missing_r", "nan", "inf", "text", "bool", "list"],
)
def test_a_malformed_move_path_is_refused_and_never_moves(
    core: TeleopCore, arm: FakeArm, points: object
) -> None:
    send(core, type="move_path", points=points)
    core.tick()

    assert arm.calls == []
    command, result, reason = result_of(core)
    assert (command, result) == ("move_path", "refused")
    assert reason.startswith("bad message")


def test_a_move_path_without_points_is_refused(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="move_path")
    core.tick()

    assert arm.calls == []
    assert result_of(core)[:2] == ("move_path", "refused")


def test_a_path_of_the_most_points_is_accepted(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="move_path", points=_points(MOVE_PATH_MAX_POINTS))
    core.tick()

    assert len(arm.paths[0]) == MOVE_PATH_MAX_POINTS


def test_move_path_is_refused_in_drag_mode_and_while_a_preset_runs(
    core: TeleopCore, arm: FakeArm
) -> None:
    arm.mode = "drag"
    send_path(core, ROW[:2])
    assert result_of(core) == ("move_path", "refused", REASON_DRAG_MODE)

    arm.mode = "enabled"
    send(core, type="preset", id=1)
    send_path(core, ROW[:2])
    assert arm.ends == [(250.0, -25.0, 50.0, 0.0)]  # only the Preset's own first step
    assert result_of(core)[:2] == ("move_path", "refused")


def test_stop_during_a_path_resets_the_arm_and_latches(core: TeleopCore, arm: FakeArm) -> None:
    arm.during_path = lambda: send(core, type="stop")  # the UDP thread, mid-path
    send_path(core, [(300.0, 0.0, 50.0, 0.0), (320.0, 0.0, 50.0, 0.0)])

    assert ("reset",) in arm.calls
    assert core.status()["stop_latched"] is True
    core.tick()  # the queued stop
    assert core.status()["last_command"] == "stop"


def test_dry_run_logs_a_path_and_reports_done(
    clock: Clock, caplog: pytest.LogCaptureFixture
) -> None:
    core = TeleopCore(DryRunArm(), clock, workspace_map=maps.box_map())
    with caplog.at_level(logging.INFO):
        send_path(core, ROW)

    assert result_of(core) == ("move_path", "done", "")
    assert "move_path" in caplog.text


# A move_to is a Planned Path around the base (030-01, ADR-0040).

WIDE_EDGE = ((-600.0, -600.0), (600.0, -600.0), (600.0, 600.0), (-600.0, 600.0))
POLE = (192.0, 297.0)  # on the arc from the far left to the front
POLE_TOP = -30.0


def pole_map(has_pole: bool = True) -> MeasuredWorkspaceMap:
    """A table at -80 over the left-to-front sweep; a pole's top at -30 (the 2026-12-06 pole)."""
    floor: list[tuple[float, ...]] = [
        (float(x), float(y), -80.0)
        for x in range(-260, 361, 20)
        for y in range(-80, 421, 20)
        if not has_pole or math.dist((x, y), POLE) > 25
    ]
    if has_pole:
        floor += [(POLE[0] + dx, POLE[1] + dy, POLE_TOP) for dx in (-8, 8) for dy in (-8, 8)]
    return maps.build(floor, edge=WIDE_EDGE)


def planned(arm: FakeArm, core: TeleopCore, **target: float) -> list[tuple[float, ...]]:
    send(core, type="move_to", **target)
    core.tick()
    assert len(arm.paths) == 1 and arm.moves == []
    return list(arm.paths[0])


def test_a_short_move_to_is_one_path_that_ends_at_the_target_and_is_nearly_straight(
    clock: Clock,
) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    path = planned(arm, TeleopCore(arm, clock), x=300, y=40, z=50, r=0)

    assert path[-1] == (300.0, 40.0, 50.0, 0.0)
    assert all(abs(x - 300.0) < 1.0 for x, *_ in path)


def test_a_far_move_to_curves_around_the_base_inside_the_reach_edge(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, -40.0, 100.0, 0.0))
    workspace_map = pole_map(has_pole=False)
    core = TeleopCore(arm, clock, workspace_map=workspace_map)
    path = planned(arm, core, x=-150, y=280, z=100, r=0)

    assert path[-1] == (-150.0, 280.0, 100.0, 0.0)
    assert len(path) > 10
    # The straight line passes 141 mm from the base; the path never comes closer than its ends.
    assert min(math.hypot(x, y) for x, y, *_ in path) > 300.0
    assert all(workspace_map.check(*point) is None for point in path)  # the Reach Edge inset too
    assert result_of(core) == ("move_to", "done", "")


def test_the_move_that_hit_the_pole_lifts_over_it(clock: Clock) -> None:
    start = (-214.0, 344.0, -80.0, 0.0)  # on the table: the climb out may be under the clearance
    arm = FakeArm(pose=start)
    workspace_map = pole_map()
    path = planned(
        arm, TeleopCore(arm, clock, workspace_map=workspace_map), x=300, y=-40, z=-19, r=0
    )

    assert path[-1] == (300.0, -40.0, -19.0, 0.0)
    near_pole = [z for x, y, z, _ in path if math.dist((x, y), POLE) < 10]
    assert near_pole and min(near_pole) >= POLE_TOP + FLOOR_CLEARANCE_MM
    assert_over_the_floor(workspace_map, start, path)


CEILING_MAP = maps.build(
    maps.table(), ceiling=((240.0, 0.0), (242.0, 30.0), (300.0, 40.0), (304.0, 20.0), (360.0, 0.0))
)


@pytest.mark.parametrize(
    ("workspace_map", "start", "end", "reason"),
    [
        (CEILING_MAP, (300.0, 0.0, 10.0, 0.0), (300.0, 0.0, 40.0, 0.0), REASON_ABOVE_CEILING),
        (maps.box_map(), (300.0, 80.0, 100.0, 0.0), (300.0, 80.0, 200.0, 0.0), REASON_ABOVE_Z_MAX),
        (maps.box_map(), (300.0, 80.0, 0.0, 0.0), (700.0, 80.0, 0.0, 0.0), REASON_OUTSIDE_EDGE),
    ],
    ids=["ceiling", "z_max", "reach_edge"],
)
def test_a_path_over_the_ceiling_margin_or_z_max_or_the_edge_is_refused(
    clock: Clock,
    workspace_map: MeasuredWorkspaceMap,
    start: tuple[float, ...],
    end: tuple[float, ...],
    reason: str,
) -> None:
    arm = FakeArm(pose=start)
    core = TeleopCore(arm, clock, workspace_map=workspace_map)
    send(core, type="move_to", x=end[0], y=end[1], z=end[2], r=end[3])
    core.tick()
    assert arm.calls_without_outputs == []
    assert_refused(core, "move_to", reason)


def test_with_no_map_a_far_move_to_curves_inside_the_reach_band(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, -40.0, 50.0, 0.0))
    path = planned(arm, TeleopCore(arm, clock), x=-150, y=280, z=50, r=0)

    assert path[-1] == (-150.0, 280.0, 50.0, 0.0)
    assert all(MIN_REACH_MM <= math.hypot(x, y) <= MAX_REACH_MM for x, y, *_ in path)


def test_stop_during_a_planned_path_resets_the_arm_and_latches(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = TeleopCore(arm, clock)
    arm.during_path = lambda: send(core, type="stop")
    send(core, type="move_to", x=300, y=60, z=50, r=0)
    core.tick()

    assert ("reset",) in arm.calls
    assert core.status()["stop_latched"] is True


def test_dry_run_logs_a_planned_paths_points(
    clock: Clock, caplog: pytest.LogCaptureFixture
) -> None:
    core = TeleopCore(DryRunArm(), clock)
    with caplog.at_level(logging.INFO):
        send(core, type="move_to", x=250, y=10, z=20, r=5)
        core.tick()

    assert result_of(core) == ("move_to", "done", "")
    assert "move_path" in caplog.text and "point 0" in caplog.text


# move_to edge cases: an unreadable or refused start, J1, the point cap, stop mid-path.


def refused_move_to(arm: FakeArm, core: TeleopCore, **target: float) -> str:
    """Send a move_to, expect it refused with nothing sent; return the reason."""
    send(core, type="move_to", **target)
    core.tick()
    assert arm.calls_without_outputs == []
    command, result, reason = result_of(core)
    assert (command, result) == ("move_to", "refused")
    return reason


@pytest.mark.parametrize("pose", [None, OSError("link down"), RobotError("no feedback")])
def test_a_move_to_is_refused_when_the_arms_pose_cannot_be_read(clock: Clock, pose: object) -> None:
    arm = FakeArm(pose=pose)  # type: ignore[arg-type]
    reason = refused_move_to(arm, TeleopCore(arm, clock), x=300, y=40, z=50, r=0)
    assert "pose unreadable" in reason


def test_a_start_pose_the_map_refuses_is_named_and_refused(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 80.0, -90.0, 0.0))  # below the table
    core = TeleopCore(arm, clock, workspace_map=maps.box_map())
    reason = refused_move_to(arm, core, x=300, y=90, z=-20, r=0)
    assert reason.startswith("start (300, 80, -90)") and REASON_BELOW_FLOOR in reason
    assert "jog out first" in reason


@pytest.mark.parametrize(
    ("start_z", "expected"),
    [(Z_MIN_MM - 5.0, "below Z_MIN"), (Z_MAX_MM + 5.0, REASON_ABOVE_Z_MAX)],
)
def test_with_no_map_a_start_outside_the_z_range_is_refused(
    clock: Clock, start_z: float, expected: str
) -> None:
    arm = FakeArm(pose=(300.0, 0.0, start_z, 0.0))
    reason = refused_move_to(arm, TeleopCore(arm, clock), x=300, y=40, z=50, r=0)
    assert reason.startswith("start") and expected in reason


def test_a_move_behind_the_base_goes_the_long_way_round_the_front(clock: Clock) -> None:
    # -150 deg to 150 deg: the short way crosses 180 deg, beyond J1's +-160; the long way passes.
    arm = FakeArm(pose=(-260.0, -150.0, 50.0, 0.0))
    core = TeleopCore(arm, clock)
    path = planned(arm, core, x=-260, y=150, z=50, r=0)
    angles_deg = [math.degrees(math.atan2(y, x)) for x, y, *_ in path]
    assert all(abs(angle) <= 160.0 for angle in angles_deg)
    assert min(abs(angle) for angle in angles_deg) < 10.0  # it passed the front of the base
    assert result_of(core) == ("move_to", "done", "")


def test_a_target_past_the_j1_limit_is_refused_both_ways_round(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    reason = refused_move_to(arm, TeleopCore(arm, clock), x=-296, y=52, z=50, r=0)  # 170 deg
    assert "J1" in reason and reason.startswith("point ")


@pytest.mark.parametrize("sign", [1, -1])
def test_exactly_opposite_ends_go_the_way_that_passes(clock: Clock, sign: int) -> None:
    # 20 deg to -160 deg (and the mirror): one way crosses J1's limit, the other does not.
    a, b = math.radians(20 * sign), math.radians(-160 * sign)
    arm = FakeArm(pose=(300 * math.cos(a), 300 * math.sin(a), 50.0, 0.0))
    core = TeleopCore(arm, clock)
    path = planned(arm, core, x=300 * math.cos(b), y=300 * math.sin(b), z=50, r=0)
    assert all(abs(math.degrees(math.atan2(y, x))) <= 160.0 for x, y, *_ in path)
    assert result_of(core) == ("move_to", "done", "")


def test_a_planned_path_never_has_more_points_than_a_move_path_may(
    clock: Clock, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.setattr("hub.teleop.core.PLANNED_PATH_STEP_MM", 0.5)
    arm = FakeArm(pose=(300.0, -40.0, 50.0, 0.0))
    path = planned(arm, TeleopCore(arm, clock), x=-150, y=280, z=50, r=0)
    assert len(path) <= MOVE_PATH_MAX_POINTS
    assert path[-1] == (-150.0, 280.0, 50.0, 0.0)


@pytest.mark.parametrize("workspace_map", [None, maps.box_map()])
def test_a_start_near_the_base_axis_is_refused(clock: Clock, workspace_map: object) -> None:
    arm = FakeArm(pose=(2.0, 1.0, 50.0, 0.0))
    core = TeleopCore(arm, clock, workspace_map=workspace_map)  # type: ignore[arg-type]
    assert refused_move_to(arm, core, x=300, y=0, z=50, r=0).startswith("start")


def test_a_target_near_the_base_axis_is_refused_by_the_map(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = TeleopCore(arm, clock, workspace_map=maps.box_map())
    assert REASON_OUTSIDE_EDGE in refused_move_to(arm, core, x=5, y=0, z=50, r=0)


def test_after_a_stop_mid_path_nothing_more_is_sent(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = TeleopCore(arm, clock)
    arm.during_path = lambda: send(core, type="stop")
    send(core, type="move_to", x=300, y=60, z=50, r=0)
    core.tick()
    sent = len(arm.calls)
    for _ in range(3):
        core.tick()
    assert len(arm.paths) == 1 and arm.calls[sent:] == []


@pytest.mark.parametrize(
    "start",
    [(300.0, 0.0, Z_MIN_MM - 0.5, 0.0), (MAX_REACH_MM + 0.5, 0.0, 50.0, 0.0)],
    ids=["z_just_below_z_min", "reach_just_past_the_band"],
)
def test_a_start_a_hair_outside_a_clamp_limit_still_moves(
    clock: Clock, start: tuple[float, ...]
) -> None:
    # The arm reads back a hair off the limit it was sent to; a target is never given that slack.
    arm = FakeArm(pose=start)
    path = planned(arm, TeleopCore(arm, clock), x=300, y=40, z=50, r=0)
    assert path[-1] == (300.0, 40.0, 50.0, 0.0)


def test_a_start_two_mm_below_z_min_is_still_refused(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 0.0, Z_MIN_MM - 2.0, 0.0))
    assert refused_move_to(arm, TeleopCore(arm, clock), x=300, y=40, z=50, r=0).startswith("start")


# A move_to lifts over the Floor Surface + 10 mm on 45 degree ramps (030-02, ADR-0040).

SLOPE_TOLERANCE = 1.01  # a chord between two points on the arc is a hair shorter than the arc


def assert_over_the_floor(
    workspace_map: MeasuredWorkspaceMap, start: Sequence[float], path: Sequence[Sequence[float]]
) -> None:
    """Every leg rises or falls at most 45 deg; every point clears the Floor Surface by 10 mm,
    except the climb out of a start, and the descent into a target, that is itself lower."""
    for (x0, y0, z0, _), (x1, y1, z1, _) in pairwise([start, *path]):
        assert abs(z1 - z0) <= math.hypot(x1 - x0, y1 - y0) * SLOPE_TOLERANCE

    def is_low(point: Sequence[float]) -> bool:
        floor_mm = workspace_map.floor_height(point[0], point[1])
        return floor_mm is not None and point[2] < floor_mm + FLOOR_CLEARANCE_MM - 1e-6

    low = [is_low(point) for point in [start, *path]]
    first = low.index(False)  # the climb out of a low start (none when the start is clear)
    last = len(low) - low[::-1].index(False)  # the descent into a low target
    assert not any(low[first:last])


def block_map(top_mm: float, ceiling: Sequence[tuple[float, float]] = ()) -> MeasuredWorkspaceMap:
    """The box map with the box's top at `top_mm`, and an optional Reach Ceiling."""
    floor = [(x, y, top_mm if z == maps.BOX_TOP else z) for x, y, z in maps.box_floor()]
    return maps.build(floor, ceiling=ceiling)


def test_a_move_to_across_a_raised_block_rises_over_it_and_ends_at_the_target(
    clock: Clock,
) -> None:
    start = (300.0, -80.0, 30.0, 0.0)
    arm = FakeArm(pose=start)
    workspace_map = maps.box_map()
    path = planned(arm, TeleopCore(arm, clock, workspace_map=workspace_map), x=300, y=80, z=30, r=0)

    assert path[-1] == (300.0, 80.0, 30.0, 0.0)
    over_box = [z for x, y, z, _ in path if abs(y) <= 20]
    assert over_box and min(over_box) >= maps.BOX_TOP + FLOOR_CLEARANCE_MM - 1e-6
    assert max(z for *_, z, _ in path) <= maps.BOX_TOP + FLOOR_CLEARANCE_MM + 1e-6  # no higher
    assert_over_the_floor(workspace_map, start, path)


def test_a_low_start_and_target_climb_out_and_come_down_at_45_degrees(clock: Clock) -> None:
    start = (300.0, -90.0, maps.TABLE_Z, 0.0)  # on the table, under its clearance
    arm = FakeArm(pose=start)
    workspace_map = block_map(0.0)
    core = TeleopCore(arm, clock, workspace_map=workspace_map)
    path = planned(arm, core, x=300, y=90, z=maps.TABLE_Z, r=0)

    assert path[-1] == (300.0, 90.0, maps.TABLE_Z, 0.0)
    assert min(z for x, y, z, _ in path if abs(y) <= 20) >= FLOOR_CLEARANCE_MM - 1e-6
    assert_over_the_floor(workspace_map, start, path)
    assert result_of(core) == ("move_to", "done", "")


def test_a_clear_move_to_with_a_map_is_the_path_it_was_without_one(clock: Clock) -> None:
    start, target = (300.0, -80.0, 60.0, 0.0), {"x": 300, "y": 80, "z": 60, "r": 0}
    lifted_arm, plain_arm = FakeArm(pose=start), FakeArm(pose=start)
    lifted = planned(
        lifted_arm, TeleopCore(lifted_arm, clock, workspace_map=maps.box_map()), **target
    )
    assert lifted == planned(plain_arm, TeleopCore(plain_arm, clock), **target)


@pytest.mark.parametrize(
    ("workspace_map", "z_mm", "reason"),
    [
        (
            block_map(maps.BOX_TOP, ceiling=((200.0, 40.0), (400.0, 40.0))),
            30.0,
            REASON_ABOVE_CEILING,
        ),
        (block_map(Z_MAX_MM - 5.0), 140.0, REASON_ABOVE_Z_MAX),
    ],
    ids=["reach_ceiling", "z_max"],
)
def test_a_lift_that_would_pass_the_ceiling_or_z_max_is_refused_and_says_where(
    clock: Clock, workspace_map: MeasuredWorkspaceMap, z_mm: float, reason: str
) -> None:
    arm = FakeArm(pose=(300.0, -80.0, z_mm, 0.0))
    core = TeleopCore(arm, clock, workspace_map=workspace_map)
    why = refused_move_to(arm, core, x=300, y=80, z=z_mm, r=0)
    assert why.startswith("point ") and why.endswith(reason)


def jogged(arm: FakeArm, core: TeleopCore, axis: str, step: int) -> list[tuple[float, ...]]:
    """Send a jog, expect one Planned Path and no MovJ (ADR-0040); return its points."""
    send(core, type="jog", axis=axis, step=step)
    core.tick()
    assert len(arm.paths) == 1 and arm.moves == []
    assert result_of(core) == ("jog", "done", "")
    return list(arm.paths[0])


def test_a_jog_down_past_the_floor_surface_stops_on_it(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, 70.0, -10.0, 0.0))  # beside the box, 10 mm over the table
    path = jogged(arm, TeleopCore(arm, clock, workspace_map=maps.box_map()), "z", -50)

    assert path[-1] == approx((300.0, 70.0, maps.TABLE_Z, 0.0))  # not 60 mm down: raised
    assert all(point[:2] == approx((300.0, 70.0)) for point in path)  # straight down


def test_a_sideways_jog_on_the_table_onto_a_raised_block_ends_on_its_top(clock: Clock) -> None:
    start = (300.0, 70.0, maps.TABLE_Z, 0.0)  # on the table, 50 mm beside a 10 mm block
    arm = FakeArm(pose=start)
    workspace_map = block_map(maps.TABLE_Z + 10.0)
    path = jogged(arm, TeleopCore(arm, clock, workspace_map=workspace_map), "y", -50)

    # Raised to the block's Floor Surface, after a hop over its edge on 45 deg ramps.
    assert path[-1] == approx((300.0, 20.0, maps.TABLE_Z + 10.0, 0.0))
    assert_over_the_floor(workspace_map, start, path)


@pytest.mark.parametrize(
    ("workspace_map", "start", "axis", "step", "reason"),
    [
        (CEILING_MAP, (300.0, 0.0, 30.0, 0.0), "z", 10, REASON_ABOVE_CEILING),
        (maps.box_map(), (300.0, 80.0, Z_MAX_MM, 0.0), "z", 10, REASON_ABOVE_Z_MAX),
        (  # 5 mm inside the Reach Edge at x = 390: within its 10 mm inset
            maps.build(maps.table(), edge=EDGE_SHORT_OF_FAR),
            (375.0, 0.0, 0.0, 0.0),
            "x",
            10,
            REASON_OUTSIDE_EDGE,
        ),
    ],
    ids=["ceiling", "z_max", "reach_edge_inset"],
)
def test_a_jog_the_map_refuses_is_refused_and_sends_nothing(
    clock: Clock,
    workspace_map: MeasuredWorkspaceMap,
    start: tuple[float, ...],
    axis: str,
    step: int,
    reason: str,
) -> None:
    arm = FakeArm(pose=start)
    core = TeleopCore(arm, clock, workspace_map=workspace_map)
    send(core, type="jog", axis=axis, step=step)
    core.tick()

    assert arm.calls_without_outputs == []
    assert_refused(core, "jog", reason)


@pytest.mark.parametrize("pose", [None, OSError("link down")])
def test_a_jog_is_refused_when_the_arms_pose_cannot_be_read(clock: Clock, pose: object) -> None:
    arm = FakeArm(pose=pose)  # type: ignore[arg-type]
    core = TeleopCore(arm, clock)
    send(core, type="jog", axis="x", step=10)
    core.tick()

    assert arm.calls_without_outputs == []
    assert result_of(core)[:2] == ("jog", "refused")
    assert "pose unreadable" in result_of(core)[2]


class ToothedFloor(PlaceholderWorkspaceMap):
    """A table at 0 with a block from y = -100; before it, every other 5 mm cell is a tooth whose
    top is 5 mm under the 45 deg climb from (300, -160, 0): the climb clears the cells between
    by 10 mm, but not the teeth."""

    def floor_height(self, x_mm: float, y_mm: float) -> float | None:
        if y_mm >= -100:
            return 60.0
        return y_mm + 155.0 if math.floor(y_mm / 5) % 2 else 0.0


def test_a_low_starts_climb_over_uneven_floor_is_exempt_all_the_way_up(clock: Clock) -> None:
    # The climb crosses cells it happens to clear by 10 mm and cells it does not: all of it is
    # the climb out of the low start.
    arm = FakeArm(pose=(300.0, -160.0, 0.0, 0.0))
    path = planned(
        arm, TeleopCore(arm, clock, workspace_map=ToothedFloor()), x=300, y=-40, z=70, r=0
    )
    assert path[-1] == (300.0, -40.0, 70.0, 0.0)


def test_a_clear_start_too_close_to_climb_over_a_block_at_45_degrees_is_refused(
    clock: Clock,
) -> None:
    # The start is above its own clearance, so the climb gets no exemption: a 45 deg ramp from it
    # clears the block's top, but not by 10 mm, before the block.
    arm = FakeArm(pose=(300.0, -60.0, 28.0, 0.0))
    core = TeleopCore(arm, clock, workspace_map=maps.box_map())
    reason = refused_move_to(arm, core, x=300, y=80, z=30, r=0)
    assert reason.startswith("point ") and reason.endswith(REASON_BELOW_CLEARANCE)
    assert "too close to a raised Floor Surface to climb over at 45 deg" in reason
    assert reason.endswith("jog away first")


def test_with_no_map_a_move_to_across_where_a_block_would_be_is_not_lifted(clock: Clock) -> None:
    arm = FakeArm(pose=(300.0, -80.0, 30.0, 0.0))  # the box map's block lies between the ends
    path = planned(arm, TeleopCore(arm, clock), x=300, y=80, z=30, r=0)
    assert path[-1] == (300.0, 80.0, 30.0, 0.0)
    assert all(z == 30.0 for *_, z, _ in path)  # the plain path: z straight from start to target


def test_a_lift_needing_more_points_than_a_path_may_carry_is_refused(
    clock: Clock, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The ramp corners over the box come on top of the points of the path it lifts.
    monkeypatch.setattr("hub.teleop.core.MOVE_PATH_MAX_POINTS", 8)
    arm = FakeArm(pose=(300.0, -80.0, 30.0, 0.0))
    reason = refused_move_to(
        arm, TeleopCore(arm, clock, workspace_map=maps.box_map()), x=300, y=80, z=30, r=0
    )
    assert reason.endswith("over the 8 a path may carry")


def test_a_lifted_path_never_has_more_points_than_a_move_path_may(
    clock: Clock, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.setattr("hub.teleop.core.PLANNED_PATH_STEP_MM", 0.5)
    start = (300.0, -80.0, 30.0, 0.0)
    arm = FakeArm(pose=start)
    path = planned(
        arm, TeleopCore(arm, clock, workspace_map=maps.box_map()), x=300, y=80, z=30, r=0
    )
    assert len(path) <= MOVE_PATH_MAX_POINTS
    assert max(z for *_, z, _ in path) >= maps.BOX_TOP + FLOOR_CLEARANCE_MM - 1e-6


def test_joint_logs_a_loud_warning_that_its_path_is_not_checked(
    core: TeleopCore, arm: FakeArm, caplog: pytest.LogCaptureFixture
) -> None:
    send(core, type="joint", j1=10, j2=20, j3=30)
    core.tick()

    assert ("move_joints", 10.0, 20.0, 30.0, 0.0) in arm.calls
    assert any(r.levelno == logging.WARNING and "UNCHECKED" in r.message for r in caplog.records)


def test_home_goes_over_the_map_and_ends_exactly_at_the_joints_zero_pose(
    arm: FakeArm, clock: Clock
) -> None:
    core = TeleopCore(arm, clock, [], workspace_map=maps.box_map())
    send(core, type="home")
    core.tick()

    assert arm.ends == [HOME_POSE]
    assert core.status()["result"] == "done"
    assert not any(c[0] == "move_joints" for c in arm.calls)


def test_home_is_refused_with_the_reason_when_the_map_does_not_hold_it(
    arm: FakeArm, clock: Clock
) -> None:
    edge = ((400.0, -50.0), (500.0, -50.0), (500.0, 50.0), (400.0, 50.0))
    arm.pose = (450.0, 0.0, 50.0, 0.0, 0.0, 0.0)
    core = TeleopCore(arm, clock, [], workspace_map=maps.build(maps.table(), edge=edge))
    send(core, type="home")
    core.tick()

    assert arm.paths == []
    status = core.status()
    assert (status["last_command"], status["result"]) == ("home", "refused")
    assert status["reason"]


def test_a_preset_step_with_no_path_ends_the_preset_with_the_pump_off(
    arm: FakeArm, clock: Clock
) -> None:
    steps = steps_of({"type": "pump", "mode": "suck"}, move(300, 0, -10), move(310))
    core = TeleopCore(arm, clock, [Preset(1, "Dive", steps)], workspace_map=maps.box_map())
    run_preset(core)
    core.tick()

    status = core.status()
    assert (status["result"], status["running_preset"]) == ("refused", None)
    assert arm.paths == []
    assert arm.outputs[-2:] == [(PUMP_SUCK_DO, False), (PUMP_BLOW_DO, False)]


def test_a_preset_home_step_is_a_planned_path_that_keeps_the_pump(
    arm: FakeArm, clock: Clock
) -> None:
    core = preset_core(arm, clock, {"type": "pump", "mode": "suck"}, {"type": "home"}, move(310))
    run_preset(core)
    core.tick()

    assert arm.ends == [HOME_POSE]
    assert (PUMP_SUCK_DO, False) not in arm.outputs[2:]  # a path step never lets go of the gem


# The Bridge's UDP receive loop: a full move_path fits, and a bad datagram never deafens it.


class _Inbox:
    """Stands in for TeleopCore: keeps every datagram it is given."""

    def __init__(self) -> None:
        self.received: list[bytes] = []
        self.arrived = threading.Event()

    def receive(self, data: bytes) -> None:
        self.received.append(data)
        self.arrived.set()


def test_the_bridge_receives_a_full_100_point_move_path() -> None:
    import hub.teleop.__main__ as shell

    points = [
        {"x": -131.44123456789, "y": 210.8912345678, "z": -142.5012345678, "r": 101.97}
    ] * MOVE_PATH_MAX_POINTS
    message = json.dumps({"type": "move_path", "points": points}).encode("utf-8")
    assert len(message) > 4096  # the old buffer, which a sweep stretch overflowed
    inbox = _Inbox()
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as listener:
        listener.bind(("127.0.0.1", 0))
        thread = threading.Thread(
            target=shell._receive_forever, args=(listener, inbox, []), daemon=True
        )
        thread.start()
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sender:
            sender.sendto(message, listener.getsockname())
        assert inbox.arrived.wait(5.0)

    assert inbox.received == [message]


class _FlakySocket:
    """recvfrom raises once, then gives one datagram, then reports itself closed."""

    def __init__(self) -> None:
        self._replies: list[object] = [
            OSError(10040, "datagram larger than the buffer"),
            (b'{"type":"stop"}', ("127.0.0.1", 5000)),
        ]
        self._closed = False

    def recvfrom(self, _size: int) -> tuple[bytes, tuple[str, int]]:
        if not self._replies:
            self._closed = True
            raise OSError(10038, "not a socket")
        reply = self._replies.pop(0)
        if isinstance(reply, OSError):
            raise reply
        return reply  # type: ignore[return-value]

    def fileno(self) -> int:
        return -1 if self._closed else 3


def test_a_datagram_error_is_logged_and_the_bridge_keeps_listening(
    caplog: pytest.LogCaptureFixture,
) -> None:
    import hub.teleop.__main__ as shell

    inbox = _Inbox()
    last_sender: list[str] = []
    with caplog.at_level(logging.WARNING):
        shell._receive_forever(_FlakySocket(), inbox, last_sender)  # type: ignore[arg-type]

    assert inbox.received == [b'{"type":"stop"}']  # the stop after the bad datagram still lands
    assert last_sender == ["127.0.0.1"]
    assert "[UDP] datagram dropped" in caplog.text


# --- Conveyor (DO2): on and off, with the Bridge's own safety ---


def conveyor_writes(arm: FakeArm, index: int = CONVEYOR_DO) -> list[bool]:
    return [is_on for i, is_on in arm.outputs if i == index]


def conveyor(core: TeleopCore, is_on: object) -> None:
    send(core, type="conveyor", on=is_on)
    core.tick()


def test_conveyor_on_and_off_write_the_output_and_set_the_result(
    core: TeleopCore, arm: FakeArm
) -> None:
    conveyor(core, True)

    assert conveyor_writes(arm) == [True]
    status = core.status()
    assert (status["last_command"], status["result"]) == ("conveyor", "done")
    assert status["conveyor_on"] is True

    conveyor(core, False)

    assert conveyor_writes(arm) == [True, False]
    assert core.status()["conveyor_on"] is False
    assert core.status()["result"] == "done"


def test_conveyor_on_must_be_a_boolean(core: TeleopCore, arm: FakeArm) -> None:
    conveyor(core, 1)

    assert conveyor_writes(arm) == []
    assert core.status()["result"] == "refused"


def test_conveyor_on_is_refused_in_error(core: TeleopCore, arm: FakeArm) -> None:
    arm.mode = "error"
    conveyor(core, True)

    assert conveyor_writes(arm) == []
    status = core.status()
    assert (status["result"], status["reason"]) == ("refused", "arm in error")
    assert status["conveyor_on"] is False


def test_conveyor_off_is_allowed_in_error(core: TeleopCore, arm: FakeArm) -> None:
    conveyor(core, True)
    arm.mode = "error"
    conveyor(core, False)

    assert conveyor_writes(arm) == [True, False]
    assert core.status()["result"] == "done"


@pytest.mark.parametrize("setup", ["disabled", "stopped", "engaged", "preset", "pack"])
def test_conveyor_on_is_allowed_in_every_other_state(
    core: TeleopCore, arm: FakeArm, setup: str
) -> None:
    arm.pose = (300.0, 0.0, 50.0, 0.0)
    if setup == "disabled":
        send(core, type="disable")
    elif setup == "stopped":
        send(core, type="stop")
    elif setup == "engaged":
        send(core, type="engage", x=0.0, y=1.0, z=0.3)
    elif setup == "preset":
        send(core, type="preset", id=1)
    else:
        send(core, type="pack", gems=[1], bow=False)
    core.tick()
    if setup in ("preset", "pack"):
        assert core.status()["running_preset" if setup == "preset" else "pack"]

    conveyor(core, True)

    assert core.status()["conveyor_on"] is True
    assert core.status()["last_command"] == "conveyor"
    assert core.status()["result"] == "done"


@pytest.mark.parametrize("kind", ["stop", "disable"])
def test_stop_and_disable_switch_the_conveyor_off(
    core: TeleopCore, arm: FakeArm, kind: str
) -> None:
    conveyor(core, True)
    send(core, type=kind)
    core.tick()

    assert conveyor_writes(arm)[-1] is False
    assert core.status()["conveyor_on"] is False
    assert core.status()["conveyor_s_left"] == 0


def test_stop_writes_the_output_on_the_tick_not_in_receive(core: TeleopCore, arm: FakeArm) -> None:
    conveyor(core, True)
    send(core, type="stop")

    assert conveyor_writes(arm) == [True]  # receive() only resets the arm
    core.tick()
    assert conveyor_writes(arm) == [True, False]


def test_disable_switches_the_conveyor_off_even_when_the_arm_disable_fails(
    core: TeleopCore, arm: FakeArm, monkeypatch: pytest.MonkeyPatch
) -> None:
    conveyor(core, True)
    monkeypatch.setattr(arm, "disable", lambda: (_ for _ in ()).throw(RobotError("no")))
    send(core, type="disable")
    core.tick()

    assert conveyor_writes(arm)[-1] is False
    assert core.status()["conveyor_on"] is False


@pytest.mark.parametrize("kind", ["stop", "disable"])
def test_a_failed_conveyor_off_does_not_block_the_pump_off(
    core: TeleopCore, arm: FakeArm, kind: str, caplog: pytest.LogCaptureFixture
) -> None:
    conveyor(core, True)
    arm.output_error = OSError("link down")
    with caplog.at_level(logging.ERROR):
        send(core, type=kind)
        core.tick()

    assert ("set_digital_output", PUMP_SUCK_DO, False) in arm.calls
    assert "conveyor" in caplog.text
    assert core.status()["conveyor_on"] is True  # unknown: still reported on

    arm.output_error = None
    core.tick()
    assert conveyor_writes(arm)[-1] is False  # retried on the next tick, not at the cap
    assert core.status()["conveyor_on"] is False


def test_resume_never_switches_the_conveyor_back_on(core: TeleopCore, arm: FakeArm) -> None:
    conveyor(core, True)
    send(core, type="stop")
    send(core, type="resume")
    core.tick()

    assert conveyor_writes(arm) == [True, False]
    assert core.status()["conveyor_on"] is False


def test_conveyor_goes_off_when_the_arm_errors(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    conveyor(core, True)
    arm.mode = "error"
    clock.now = 1.0
    core.tick()

    assert conveyor_writes(arm) == [True, False]
    assert core.status()["conveyor_on"] is False


def test_the_error_check_reads_the_mode_at_most_once_a_second_and_only_while_on(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    core.tick()
    assert arm.mode_reads == 0  # off: no reads

    conveyor(core, True)
    reads = arm.mode_reads  # on's own check
    for now in (0.1, 0.5, 0.99):
        clock.now = now
        core.tick()
    assert arm.mode_reads == reads

    clock.now = 1.0
    core.tick()
    assert arm.mode_reads == reads + 1
    clock.now = 1.5
    core.tick()
    assert arm.mode_reads == reads + 1
    clock.now = 2.0
    core.tick()
    assert arm.mode_reads == reads + 2


def test_a_mode_read_that_fails_leaves_the_conveyor_on_and_retries(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    conveyor(core, True)
    arm.mode_error = OSError("link down")
    clock.now = 1.0
    core.tick()
    assert core.status()["conveyor_on"] is True

    arm.mode_error = None
    arm.mode = "error"
    clock.now = 2.0
    core.tick()
    assert core.status()["conveyor_on"] is False


def test_conveyor_goes_off_at_the_cap_on_the_injected_clock(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(arm, clock, conveyor_max_s=5.0, exit_time_s=1.0)
    clock.now = 100.0
    conveyor(core, True)
    clock.now = 104.9
    core.tick()
    assert core.status()["conveyor_on"] is True
    assert core.status()["conveyor_s_left"] == pytest.approx(0.1)

    clock.now = 105.0
    core.tick()

    assert conveyor_writes(arm) == [True, False]
    assert core.status()["conveyor_on"] is False
    assert core.status()["conveyor_s_left"] == 0


def test_a_second_on_restarts_the_cap(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(arm, clock, conveyor_max_s=5.0, exit_time_s=1.0)
    conveyor(core, True)
    clock.now = 4.0
    conveyor(core, True)
    clock.now = 8.0
    core.tick()
    assert core.status()["conveyor_on"] is True

    clock.now = 9.0
    core.tick()
    assert core.status()["conveyor_on"] is False


def test_the_cap_defaults_to_30_seconds(core: TeleopCore, clock: Clock) -> None:
    conveyor(core, True)

    assert core.status()["conveyor_s_left"] == 30


def test_a_failed_explicit_off_is_retried_on_the_next_tick(core: TeleopCore, arm: FakeArm) -> None:
    conveyor(core, True)
    arm.output_error = OSError("link down")
    conveyor(core, False)
    assert core.status()["conveyor_on"] is True

    arm.output_error = None
    core.tick()
    assert conveyor_writes(arm)[-1] is False
    assert core.status()["conveyor_on"] is False


def test_a_failed_cap_off_is_retried_on_the_next_tick(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(arm, clock, conveyor_max_s=5.0, exit_time_s=1.0)
    conveyor(core, True)
    arm.output_error = OSError("link down")
    clock.now = 5.0
    core.tick()
    assert core.status()["conveyor_on"] is True

    arm.output_error = None
    core.tick()
    assert core.status()["conveyor_on"] is False


def test_conveyor_do_is_configurable_and_must_differ_from_the_pump(
    arm: FakeArm, clock: Clock
) -> None:
    core = TeleopCore(arm, clock, conveyor_do=3)
    conveyor(core, True)
    assert conveyor_writes(arm, 3) == [True]

    with pytest.raises(ValueError, match="DO"):
        TeleopCore(arm, clock, conveyor_do=PUMP_SUCK_DO)
    with pytest.raises(ValueError, match="DO"):
        TeleopCore(arm, clock, conveyor_do=PUMP_BLOW_DO)


def test_dry_run_reports_the_conveyor_and_logs_the_write(
    clock: Clock, capsys: pytest.CaptureFixture[str], caplog: pytest.LogCaptureFixture
) -> None:
    core = TeleopCore(DryRunArm(), clock, dry_run=True)
    with caplog.at_level(logging.INFO):
        conveyor(core, True)

    assert core.status()["conveyor_on"] is True
    assert "set_digital_output" in caplog.text + capsys.readouterr().out


# --- Orders (ADR-0045): the Bridge accepts an Order and runs the Packing Sequence ---


def order(core: TeleopCore, order_id: object = "A1", gems: object = (3, 7)) -> None:
    gems = list(gems) if isinstance(gems, tuple) else gems
    send(core, type="order", order_id=order_id, gems=gems)
    core.tick()


def run_for(core: TeleopCore, clock: Clock, ticks: int, step_s: float = 1.0) -> None:
    for _ in range(ticks):
        clock.now += step_s
        core.tick()


def run_until(core: TeleopCore, clock: Clock, state: str, step_s: float = 0.5) -> None:
    for _ in range(1000):
        current = core.status()["order"]
        if current and current["state"] == state:
            return
        clock.now += step_s
        core.tick()
    raise AssertionError(f"the order never reached {state}: {core.status()['order']}")


def test_an_order_packs_its_holes_and_the_bow_then_runs_the_conveyor_for_the_exit_time(
    core: TeleopCore, arm: FakeArm, clock: Clock, points_file: Path
) -> None:
    order(core, "A1", (3, 7))

    status = core.status()
    assert status["order"] == {"id": "A1", "state": "packing", "reason": ""}
    assert (status["last_command"], status["result"]) == ("order", "done")
    assert status["pack"] == {"phase": "gem", "n": 1, "of": 2}
    assert conveyor_writes(arm) == []

    run_until(core, clock, "closing", step_s=0.1)
    assert conveyor_writes(arm) == [True]  # on only once the pack has gone home
    assert arm.ends[-1] == HOME_POSE
    assert [line.split(",")[-1] for line in points_file.read_text().splitlines()[3:15:4]] == [
        "0",  # gem 3
        "0",  # gem 7
        "1",  # gem 11, not ordered
    ]
    assert "bow,1,Bow 1,250,-75,0,0,0" in points_file.read_text()  # the Bow was packed too
    closing_at = clock.now
    clock.now = closing_at + 9.9
    core.tick()
    assert core.status()["order"]["state"] == "closing"
    assert core.status()["conveyor_on"] is True

    clock.now = closing_at + 10.0
    core.tick()

    status = core.status()
    assert status["order"] == {"id": "A1", "state": "done", "reason": ""}
    assert conveyor_writes(arm) == [True, False]
    assert status["conveyor_on"] is False


def test_the_exit_time_is_a_setting(arm: FakeArm, clock: Clock, points_file: Path) -> None:
    core = TeleopCore(arm, clock, pack_settings=PackSettings(points_file), exit_time_s=3.0)
    order(core)
    run_until(core, clock, "closing", step_s=0.1)
    closing_at = clock.now

    clock.now = closing_at + 3.0
    core.tick()

    assert core.status()["order"]["state"] == "done"


@pytest.mark.parametrize("exit_time_s", [0.0, -1.0, 30.0, 31.0, math.nan])
def test_an_exit_time_not_under_the_conveyor_cap_is_refused(
    arm: FakeArm, clock: Clock, exit_time_s: float
) -> None:
    with pytest.raises(ValueError, match="exit time"):
        TeleopCore(arm, clock, exit_time_s=exit_time_s)
    with pytest.raises(ValueError, match="exit time"):
        TeleopCore(arm, clock, conveyor_max_s=5.0, exit_time_s=5.0)


@pytest.mark.parametrize(
    "flags",
    [
        ["--exit-time-s", "30"],
        ["--exit-time-s", "0"],
        ["--exit-time-s", "nan"],
        ["--conveyor-max-s", "8", "--exit-time-s", "8"],
    ],
)
def test_the_bridge_refuses_an_exit_time_not_under_the_conveyor_cap_at_startup(
    flags: list[str], capsys: pytest.CaptureFixture[str]
) -> None:
    from hub.teleop.__main__ import main

    with pytest.raises(SystemExit):
        main(["--dry-run", *flags])
    assert "--exit-time-s" in capsys.readouterr().err


def declined(core: TeleopCore, arm: FakeArm, reason: str, order_id: str = "A1") -> None:
    status = core.status()
    assert (status["order"]["id"], status["order"]["state"]) == (order_id, "declined")
    assert reason in status["order"]["reason"] and status["order"]["reason"] in status["reason"]
    assert (status["last_command"], status["result"]) == ("order", "refused")
    assert arm.paths == [] and conveyor_writes(arm) == []
    assert status["pack"] is None


def set_full(points_file: Path, name: str, full: str) -> None:
    lines = points_file.read_text().splitlines()
    lines = [line[:-1] + full if f",{name}," in line else line for line in lines]
    points_file.write_text("\n".join(lines) + "\n")


@pytest.mark.parametrize(
    ("setup", "reason"),
    [
        ("engaged", "teleop engaged"),
        ("stopped", "stop latched"),
        ("disabled", "disabled"),
        ("arm_error", "arm not enabled (error)"),
        ("arm_disabled", "arm not enabled (disabled)"),
        ("empty_hole", "gem 3 (row 4) is empty"),
        ("unknown_hole", "unknown gem 99"),
        ("solver", "unreachable"),
        ("no_bow", "no full bow spot is left"),
    ],
)
def test_an_order_is_declined_with_the_reason_and_nothing_moves(
    core: TeleopCore, arm: FakeArm, points_file: Path, setup: str, reason: str
) -> None:
    gems = (3, 7)
    if setup == "engaged":
        send(core, type="engage", x=0.0, y=1.0, z=0.3)
    elif setup in ("stopped", "disabled"):
        send(core, type="stop" if setup == "stopped" else "disable")
    elif setup.startswith("arm_"):
        arm.mode = setup.removeprefix("arm_")
    elif setup == "empty_hole":
        set_full(points_file, "Sapphire Round", "0")
    elif setup == "unknown_hole":
        gems = (3, 99)
    elif setup == "solver":
        arm.reach_refusal = "unreachable"
    else:
        for name in ("Bow 1", "Bow 2", "Bow 3"):
            set_full(points_file, name, "0")
    core.tick()
    arm.calls.clear()

    order(core, "A1", gems)

    declined(core, arm, reason)


def test_an_order_while_a_preset_runs_is_declined_and_the_preset_goes_on(
    core: TeleopCore, arm: FakeArm
) -> None:
    send(core, type="preset", id=1)
    core.tick()
    paths = len(arm.paths)

    order(core)

    assert core.status()["order"] == {
        "id": "A1", "state": "declined", "reason": "preset running"
    }  # fmt: skip
    assert len(arm.paths) == paths + 1  # the Preset's own next step only
    assert core.status()["running_preset"] is not None


def test_an_order_with_no_points_file_is_declined(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(arm, clock)

    order(core)

    declined(core, arm, "no points file")


@pytest.mark.parametrize(
    "gems", [[], ["Ruby Round"], [3, "Diamond Round"], [True], [3.0], None, "3", [3, 3]]
)
def test_an_order_with_bad_gems_is_declined(core: TeleopCore, arm: FakeArm, gems: object) -> None:
    order(core, "A1", gems)

    declined(core, arm, "gem")


@pytest.mark.parametrize("order_id", [None, "", 7, ["A1"]])
def test_an_order_with_no_usable_order_id_is_a_bad_message_and_changes_no_order(
    core: TeleopCore, arm: FakeArm, order_id: object
) -> None:
    order(core, order_id)

    status = core.status()
    assert status["order"] is None
    assert (status["last_command"], status["result"]) == ("order", "refused")
    assert "order_id" in status["reason"]
    assert arm.paths == []


def test_an_order_without_an_order_id_is_a_bad_message(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="order", gems=[3])
    core.tick()

    assert core.status()["order"] is None
    assert "order_id" in core.status()["reason"]
    assert arm.paths == []


def test_an_order_while_one_packs_or_closes_is_declined_busy_and_the_first_goes_on(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    paths = len(arm.paths)

    order(core, "B2", (7,))
    status = core.status()
    assert status["order"] == {"id": "A1", "state": "packing", "reason": ""}  # still shown
    assert (status["last_command"], status["result"]) == ("order", "refused")
    assert status["reason"] == "busy: order 'A1' is running"
    assert len(arm.paths) == paths + 1  # A1's own next step only

    run_until(core, clock, "closing", step_s=0.1)
    order(core, "C3", (7,))
    assert core.status()["order"]["state"] == "closing"
    assert "busy" in core.status()["reason"]
    assert core.status()["conveyor_on"] is True

    order(core, "B2", (7,))  # remembered with its busy answer: nothing changes
    assert core.status()["order"]["state"] == "closing"

    run_until(core, clock, "done", step_s=0.5)
    assert core.status()["order"]["id"] == "A1"


def test_a_repeated_order_id_changes_nothing_and_never_packs_twice(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    run_until(core, clock, "done", step_s=0.5)
    paths, outputs, status = len(arm.paths), len(arm.outputs), core.status()

    order(core, "A1", (7,))
    run_for(core, clock, 20)

    assert len(arm.paths) == paths and len(arm.outputs) == outputs
    assert core.status() == status


def test_a_repeat_does_not_even_change_the_order_shown(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    order(core, "B2", (7,))  # declined: busy
    status = core.status()

    order(core, "A1", (3,))

    assert core.status()["order"] == status["order"]
    assert core.status()["last_command"] == status["last_command"]
    assert core.status()["reason"] == status["reason"]


def test_a_repeated_declined_order_stays_declined_even_when_it_could_now_pack(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    send(core, type="stop")
    order(core, "A1")
    send(core, type="resume")
    core.tick()

    order(core, "A1")

    assert core.status()["order"] == {"id": "A1", "state": "declined", "reason": "stop latched"}
    assert arm.paths == []


def test_the_bridge_remembers_the_last_32_order_ids(core: TeleopCore, arm: FakeArm) -> None:
    send(core, type="stop")
    for number in range(33):
        order(core, f"O{number}")
    send(core, type="resume")
    core.tick()

    order(core, "O1")  # still remembered: nothing
    assert core.status()["order"]["id"] == "O32"
    order(core, "O0")  # forgotten: answered afresh

    assert core.status()["order"] == {"id": "O0", "state": "packing", "reason": ""}


@pytest.mark.parametrize("when", ["packing", "closing"])
def test_stop_fails_the_order_with_the_conveyor_off_and_nothing_resumes(
    core: TeleopCore, arm: FakeArm, clock: Clock, when: str
) -> None:
    order(core, "A1", (3,))
    if when == "closing":
        run_until(core, clock, "closing", step_s=0.1)

    send(core, type="stop")
    core.tick()

    status = core.status()
    assert status["order"] == {"id": "A1", "state": "failed", "reason": "stopped"}
    assert conveyor_writes(arm)[-1:] == [False]
    assert status["conveyor_on"] is False and status["pack"] is None
    paths, writes = len(arm.paths), conveyor_writes(arm)

    send(core, type="resume")
    run_for(core, clock, 60)

    assert len(arm.paths) == paths and conveyor_writes(arm) == writes
    assert core.status()["order"]["state"] == "failed"


def test_an_arm_error_while_packing_fails_the_order_with_its_reason(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    arm.path_error = RobotError("alarm 22")

    core.tick()

    status = core.status()
    assert status["order"] == {"id": "A1", "state": "failed", "reason": "alarm 22"}
    assert status["pack"] is None and status["pump"] == "off"
    arm.path_error = None
    run_for(core, clock, 60)
    assert True not in conveyor_writes(arm)  # the conveyor never comes on


def test_an_arm_error_while_closing_fails_the_order_with_the_conveyor_off(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    run_until(core, clock, "closing", step_s=0.1)
    arm.mode = "error"

    clock.now += 1.0
    core.tick()

    assert core.status()["order"] == {"id": "A1", "state": "failed", "reason": "arm in error"}
    assert conveyor_writes(arm) == [True, False]


def test_a_pack_that_cannot_mark_a_hole_empty_fails_the_order_with_its_reason(
    core: TeleopCore, arm: FakeArm, clock: Clock, points_file: Path
) -> None:
    order(core, "A1", (3,))
    points_file.unlink()
    points_file.mkdir()  # the file can no longer be read or written

    run_until(core, clock, "failed", step_s=0.1)

    assert core.status()["order"]["reason"].startswith(f"points file {points_file} unreadable")
    assert core.status()["conveyor_on"] is False and True not in conveyor_writes(arm)


def test_disable_while_packing_fails_the_order(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))

    send(core, type="disable")
    core.tick()

    assert core.status()["order"] == {"id": "A1", "state": "failed", "reason": "disabled"}


def test_the_order_example_is_accepted_and_carries_one_bow(core: TeleopCore) -> None:
    example = next(e["message"] for e in EXAMPLES["commands"] if e["name"] == "order")
    assert "bow" not in example

    send(core, **example)
    core.tick()

    assert core.status()["order"]["state"] == "packing"


# --- Robot Status `holes` (ADR-0045): which Tray Holes are full ---


def test_status_reports_every_gem_row_as_a_hole(core: TeleopCore, points_file: Path) -> None:
    set_full(points_file, "Diamond Round", "0")

    holes = core.status()["holes"]

    assert holes == {str(n): n != 7 for n in range(1, 13)}


def test_holes_follow_a_pack_and_a_refill(core: TeleopCore, clock: Clock) -> None:
    order(core, "A1", (3,))
    run_until(core, clock, "done")
    assert core.status()["holes"]["3"] is False
    assert core.status()["holes"]["4"] is True

    send(core, type="refill")
    core.tick()

    assert all(core.status()["holes"].values())


def test_holes_are_empty_with_no_points_file(arm: FakeArm, clock: Clock) -> None:
    assert TeleopCore(arm, clock).status()["holes"] == {}


def test_an_unreadable_points_file_reports_no_holes_logs_once_and_runs_on(
    core: TeleopCore, arm: FakeArm, points_file: Path, caplog: pytest.LogCaptureFixture
) -> None:
    points_file.unlink()
    with caplog.at_level(logging.WARNING):
        for _ in range(3):
            assert core.status()["holes"] == {}
    assert caplog.text.count("[holes]") == 1

    conveyor(core, True)
    assert core.status()["conveyor_on"] is True


@pytest.mark.parametrize(
    "message",
    [
        {"type": "pack", "gems": [7], "bow": False},
        {"type": "preset", "id": 1},
        {"type": "move_path", "points": [{"x": 300.0, "y": 0.0, "z": 50.0, "r": 0.0}]},
        {"type": "move_to", "x": 300.0, "y": 0.0, "z": 50.0, "r": 0.0},
        {"type": "jog", "axis": "x", "step": 10},
        {"type": "joint", "j1": 10.0, "j2": 20.0, "j3": 30.0, "j4": 0.0},
        {"type": "home"},
        {"type": "engage", "x": 0.0, "y": 1.0, "z": 0.3},
        {"type": "calibrate", "x": 0.0, "y": 1.0, "z": 0.3},
        {"type": "refill"},
        {"type": "conveyor", "on": True},
        {"type": "conveyor", "on": False},
    ],
    ids=lambda m: f"{m['type']}{m.get('on', '')}",
)
@pytest.mark.parametrize("state", ["packing", "closing"])
def test_while_an_order_runs_every_arm_command_is_refused_busy_and_the_order_goes_on(
    core: TeleopCore, arm: FakeArm, clock: Clock, points_file: Path, state: str, message: dict
) -> None:
    order(core, "A1", (3,))
    if state == "closing":
        run_until(core, clock, "closing", step_s=0.1)
    calls, text = len(arm.calls), points_file.read_text()

    send(core, **message)
    core.tick()

    status = core.status()
    assert (status["last_command"], status["result"]) == (message["type"], "refused")
    assert status["reason"] == "busy: order 'A1' is running"
    assert status["order"]["state"] == state
    assert status["running_preset"] is None
    if state == "closing":
        assert arm.calls[calls:] == [] and status["conveyor_on"] is True
        assert points_file.read_text() == text
    run_until(core, clock, "done", step_s=0.5)


def test_an_engage_while_packing_is_refused_and_the_order_carries_on(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    send(core, type="engage", x=0.0, y=1.0, z=0.3)
    core.tick()

    assert core.status()["reason"] == "busy: order 'A1' is running"
    run_until(core, clock, "done", step_s=0.5)
    assert arm.ends[-1] == HOME_POSE


def test_a_robot_pose_while_closing_moves_nothing(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    run_until(core, clock, "closing", step_s=0.1)
    calls = len(arm.calls)

    robot_pose(core, 300.0, 20.0, 50.0)

    assert arm.calls[calls:] == []


def test_stop_disable_speed_and_clear_error_stay_allowed_during_an_order(
    core: TeleopCore, arm: FakeArm
) -> None:
    order(core, "A1", (3,))
    for message in ({"type": "speed", "value": 20}, {"type": "clear_error"}):
        send(core, **message)
        core.tick()
        assert core.status()["result"] == "done"

    send(core, type="disable")
    core.tick()

    assert core.status()["result"] == "done"
    assert core.status()["order"]["state"] == "failed"


def test_an_unexpected_error_leaves_the_order_id_unanswered_and_free(
    core: TeleopCore, arm: FakeArm
) -> None:
    arm.mode_error = RuntimeError("unexpected")
    with pytest.raises(RuntimeError):
        order(core, "A1", (3,))
    arm.mode_error = None
    assert core.status()["order"] is None

    order(core, "A1", (3,))  # not a repeat: it never had an answer

    assert core.status()["order"] == {"id": "A1", "state": "packing", "reason": ""}


def test_a_pack_that_runs_past_the_pack_timeout_halts_and_fails_the_order(
    arm: FakeArm, clock: Clock, points_file: Path
) -> None:
    core = TeleopCore(arm, clock, pack_settings=PackSettings(points_file), pack_timeout_s=60.0)
    order(core, "A1", (3,))
    clock.now = 59.9
    core.tick()
    assert core.status()["order"]["state"] == "packing"

    clock.now = 60.0
    core.tick()

    status = core.status()
    assert status["order"] == {"id": "A1", "state": "failed", "reason": "pack timed out"}
    assert ("reset",) in arm.calls
    assert status["pack"] is None and status["pump"] == "off" and status["conveyor_on"] is False
    calls = len(arm.calls_without_outputs)
    run_for(core, clock, 30, step_s=10.0)
    assert arm.calls_without_outputs[calls:] == []  # nothing resumes
    assert True not in conveyor_writes(arm)


def test_the_pack_timeout_defaults_to_300_seconds(core: TeleopCore, clock: Clock) -> None:
    order(core, "A1", (3,))
    clock.now = 299.0
    core.tick()
    assert core.status()["order"]["state"] != "failed"


@pytest.mark.parametrize("pack_timeout_s", [0.0, -1.0, math.nan])
def test_a_pack_timeout_not_above_0_is_refused(
    arm: FakeArm, clock: Clock, pack_timeout_s: float
) -> None:
    with pytest.raises(ValueError, match="pack timeout"):
        TeleopCore(arm, clock, pack_timeout_s=pack_timeout_s)


@pytest.mark.parametrize("value", ["0", "-5", "nan"])
def test_the_bridge_refuses_a_pack_timeout_not_above_0_at_startup(
    value: str, capsys: pytest.CaptureFixture[str]
) -> None:
    from hub.teleop.__main__ import main

    with pytest.raises(SystemExit):
        main(["--dry-run", "--pack-timeout-s", value])
    assert "--pack-timeout-s" in capsys.readouterr().err


def test_an_arm_error_mid_pack_halts_the_pack_and_fails_the_order(
    core: TeleopCore, arm: FakeArm, clock: Clock
) -> None:
    order(core, "A1", (3,))
    arm.mode = "error"  # the arm alarms, but no move has failed yet

    run_for(core, clock, 1)

    status = core.status()
    assert status["order"] == {"id": "A1", "state": "failed", "reason": "arm in error"}
    assert ("reset",) in arm.calls
    assert status["pack"] is None and status["pump"] == "off"
    calls = len(arm.calls_without_outputs)
    arm.mode = "enabled"
    run_for(core, clock, 60)
    assert arm.calls_without_outputs[calls:] == []  # nothing resumes
    assert True not in conveyor_writes(arm)


def test_the_holes_read_and_a_points_file_write_never_overlap(
    core: TeleopCore, points_file: Path
) -> None:
    from hub.teleop.pack import POINTS_FILE_LOCK

    results: list[object] = []
    with POINTS_FILE_LOCK:  # held as a pack's write would hold it
        reader = threading.Thread(target=lambda: results.append(core.status()["holes"]))
        writer = threading.Thread(target=lambda: (send(core, type="refill"), core.tick()))
        reader.start()
        writer.start()
        reader.join(0.2)
        writer.join(0.2)
        assert reader.is_alive() and writer.is_alive()  # both wait for the lock
    reader.join(5)
    writer.join(5)

    assert results and all(results[0].values())
    assert core.status()["result"] == "done"
