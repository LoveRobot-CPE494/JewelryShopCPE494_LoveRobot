import logging
from collections.abc import Iterator

import pytest

from hub.dashboard import TcpDashboard
from hub.teleop.core import ArmRefusedError, RobotError, clamp_workspace
from hub.teleop.mg400_arm import MODE_NAMES, PATH_BLEND_PCT, PATH_S_PER_POINT, MG400Arm
from tests.fakes.mg400 import FakeMG400

IDLE, RUNNING, DISABLED, ERROR = (f"0,{{{mode}}},RobotMode();" for mode in (5, 7, 4, 9))
INVERSE_OK = "0,{10,20,30,0},InverseSolution();"


class FakeTime:
    def __init__(self) -> None:
        self.now = 0.0
        self.sleeps: list[float] = []

    def clock(self) -> float:
        return self.now

    def sleep(self, seconds: float) -> None:
        self.sleeps.append(seconds)
        self.now += seconds


@pytest.fixture
def fake_motion() -> Iterator[FakeMG400]:
    fake = FakeMG400()
    yield fake
    fake.close()


@pytest.fixture
def fake_time() -> FakeTime:
    return FakeTime()


@pytest.fixture
def arm(fake_mg400: FakeMG400, fake_motion: FakeMG400, fake_time: FakeTime) -> Iterator[MG400Arm]:
    fake_mg400.script("RobotMode", IDLE)
    fake_mg400.script("InverseSolution", INVERSE_OK)
    arm = MG400Arm(
        TcpDashboard(fake_mg400.host, fake_mg400.port),
        TcpDashboard(fake_motion.host, fake_motion.port),
        clock=fake_time.clock,
        sleep=fake_time.sleep,
    )
    yield arm
    arm.close()


def test_move_to_checks_ik_sends_movj_and_waits_by_polling_robot_mode(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("RobotMode", IDLE, RUNNING, RUNNING, IDLE)

    arm.move_to(300, 0, 50, 0)

    assert fake_motion.received == ["MovJ(300.00,0.00,50.00,0.00)"]
    assert fake_mg400.received == [
        "InverseSolution(300,0,50,0,0,0)",
        "RobotMode()",  # pre-move check
        "RobotMode()",
        "RobotMode()",
        "RobotMode()",
    ]
    assert "Sync()" not in fake_motion.received


@pytest.mark.parametrize(("mode", "enables"), [(ERROR, 0), (DISABLED, 1)])
def test_alarm_during_a_move_recovers_and_raises(
    arm: MG400Arm,
    fake_mg400: FakeMG400,
    fake_motion: FakeMG400,
    mode: str,
    enables: int,
) -> None:
    fake_mg400.script("RobotMode", IDLE, mode, mode, IDLE)

    with pytest.raises(RobotError):
        arm.move_to(300, 0, 50, 0)

    assert {"GetErrorID()", "ClearError()", "Continue()"} <= set(fake_mg400.received)
    assert fake_mg400.received.count("EnableRobot()") == enables
    arm.move_joints(0, 0, 0, 0, is_blocking=False)  # served on the new connection
    assert fake_motion.connection_count == 2  # motion port reconnected


def test_move_that_never_finishes_is_reset_after_the_timeout(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_time: FakeTime
) -> None:
    fake_mg400.script("RobotMode", IDLE, RUNNING)

    with pytest.raises(RobotError, match="30"):
        arm.move_to(300, 0, 50, 0)

    assert fake_mg400.received[-1] == "ResetRobot()"
    assert 30.0 < fake_time.now < 31.0


def test_arm_already_in_error_is_recovered_before_the_move(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("RobotMode", ERROR, IDLE)

    arm.move_to(300, 0, 50, 0)

    assert "ClearError()" in fake_mg400.received
    assert fake_motion.received[-1] == "MovJ(300.00,0.00,50.00,0.00)"


def test_refused_move_recovers_and_raises(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_motion.script("MovJ", "-1,{},MovJ();")

    with pytest.raises(RobotError, match="refused"):
        arm.move_to(300, 0, 50, 0)

    assert "ClearError()" in fake_mg400.received


def test_inverse_solution_joint_limit_stops_the_move_before_it_is_sent(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("InverseSolution", "0,{10,100,30,0},InverseSolution();")  # j2 > 85

    with pytest.raises(ArmRefusedError, match="the arm's solver refuses it: j2"):
        arm.move_to(300, 0, 50, 0)

    assert fake_motion.received == []


def test_unreachable_point_stops_the_move(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("InverseSolution", "-1,{},InverseSolution();")

    with pytest.raises(ArmRefusedError, match="the arm's solver refuses it: .*unreachable"):
        arm.move_to(300, 0, 50, 0)

    assert fake_motion.received == []


def test_inverse_solution_check_switches_itself_off_when_the_firmware_lacks_it(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("InverseSolution", "-1,{},command not supported;")

    arm.move_to(300, 0, 50, 0)
    arm.move_to(310, 0, 50, 0)

    assert fake_mg400.received.count("InverseSolution(300,0,50,0,0,0)") == 1
    assert len(fake_motion.received) == 2


def test_move_joints_outside_the_joint_limits_is_refused(
    arm: MG400Arm, fake_motion: FakeMG400
) -> None:
    with pytest.raises(ArmRefusedError, match="j1"):
        arm.move_joints(170, 0, 0, 0)

    assert fake_motion.received == []


def test_move_joints_sends_joint_movj(arm: MG400Arm, fake_motion: FakeMG400) -> None:
    arm.move_joints(10, 20, 30, 0)

    assert fake_motion.received == ["JointMovJ(10.00,20.00,30.00,0.00)"]


@pytest.mark.parametrize(("percent", "sent"), [(150, 100), (0, 1), (40, 40)])
def test_speed_factor_is_clamped_to_1_to_100(
    arm: MG400Arm, fake_mg400: FakeMG400, percent: int, sent: int
) -> None:
    arm.set_speed(percent)

    assert fake_mg400.received[-1] == f"SpeedFactor({sent})"


def test_digital_output_enable_disable_and_reset(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_time: FakeTime
) -> None:
    arm.set_digital_output(1, True)
    arm.set_digital_output(1, False)
    arm.enable()
    arm.disable()
    arm.reset()

    assert fake_mg400.received == [
        "DO(1,1)",
        "DO(1,0)",
        "ClearError()",
        "EnableRobot()",
        "GetPose()",  # the InverseSolution() probe at the default pose (no pose read)
        "InverseSolution(300.0,0.0,50.0,0.0,0,0)",
        "DisableRobot()",
        "ResetRobot()",
    ]
    assert fake_time.sleeps == [1.0]


def test_get_pose_parses_the_reply(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    fake_mg400.script("GetPose", "0,{300.5,-2,50,10,0,0},GetPose();")

    assert arm.get_pose() == [300.5, -2.0, 50.0, 10.0, 0.0, 0.0]


def test_get_pose_is_not_logged_at_info(
    arm: MG400Arm, fake_mg400: FakeMG400, caplog: pytest.LogCaptureFixture
) -> None:
    # Robot Status polls the pose 4 times a second: at INFO it would flood the Bridge log.
    fake_mg400.script("GetPose", "0,{300.5,-2,50,10,0,0},GetPose();")

    with caplog.at_level(logging.INFO):
        arm.get_pose()

    assert "GetPose" not in caplog.text


def test_get_pose_without_values_is_empty(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    fake_mg400.script("GetPose", "0,{},GetPose();")

    assert not arm.get_pose()


def test_dropped_connection_reconnects_and_retries_once(
    arm: MG400Arm, fake_mg400: FakeMG400
) -> None:
    fake_mg400.script("GetPose", None, "0,{1,2,3,4},GetPose();")

    assert arm.get_pose() == [1.0, 2.0, 3.0, 4.0]
    assert fake_mg400.connection_count == 2


def test_second_failure_is_raised(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    fake_mg400.script("GetPose", None)

    with pytest.raises(ConnectionError):
        arm.get_pose()


@pytest.mark.parametrize(
    ("reply", "expected"),
    [
        (IDLE, "enabled"),
        (RUNNING, "enabled"),
        (DISABLED, "disabled"),
        (ERROR, "error"),
        ("0,{6},RobotMode();", "drag"),  # BACKDRIVE: the arm is moved by hand
        ("0,{8},RobotMode();", "drag"),  # RECORDING: a drag being recorded
    ],
)
def test_get_mode_names_the_robot_mode(
    arm: MG400Arm, fake_mg400: FakeMG400, reply: str, expected: str
) -> None:
    fake_mg400.script("RobotMode", reply)

    assert arm.get_mode() == expected


def test_get_mode_is_unknown_when_the_reply_has_no_value(
    arm: MG400Arm, fake_mg400: FakeMG400
) -> None:
    fake_mg400.script("RobotMode", "-1,{},RobotMode();")
    assert arm.get_mode() == "unknown"

    fake_mg400.script("RobotMode", "0,{3},RobotMode();")  # not in the known table
    assert arm.get_mode() == "unknown"


@pytest.mark.parametrize(
    ("reply", "expected"),
    [
        ("0,{[[],[],[],[],[],[],[]]},GetErrorID();", 0),
        ("0,{[[22],[],[],[],[],[],[]]},GetErrorID();", 22),
        ("0,{[[],[],[18,19],[],[],[],[]]},GetErrorID();", 18),
    ],
)
def test_get_error_id_returns_the_first_error(
    arm: MG400Arm, fake_mg400: FakeMG400, reply: str, expected: int
) -> None:
    fake_mg400.script("GetErrorID", reply)

    assert arm.get_error_id() == expected


def test_clear_error_sends_clear_error_only(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    arm.clear_error()

    assert fake_mg400.received == ["ClearError()"]


def test_mode_8_is_named_recording() -> None:
    assert MODE_NAMES[8] == "RECORDING"


def test_start_drag_and_stop_drag_use_the_dashboard_port(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    arm.start_drag()
    arm.stop_drag()

    assert fake_mg400.received == ["StartDrag()", "StopDrag()"]
    assert fake_motion.received == []


@pytest.mark.parametrize("command", ["StartDrag", "StopDrag"])
def test_a_refused_drag_command_raises(arm: MG400Arm, fake_mg400: FakeMG400, command: str) -> None:
    fake_mg400.script(command, f"-1,{{}},{command}();")

    with pytest.raises(RobotError, match=f"arm refused {command}"):
        getattr(arm, "start_drag" if command == "StartDrag" else "stop_drag")()


# ADR-0036: enable() probes InverseSolution() once, so the Bridge knows before any target whether
# the arm's own solver checks every move.


def test_reach_is_not_checked_before_enable(arm: MG400Arm) -> None:
    assert arm.is_reach_checked is False


def test_enable_probes_inverse_solution_at_the_current_pose(
    arm: MG400Arm, fake_mg400: FakeMG400
) -> None:
    fake_mg400.script("GetPose", "0,{310.5,-2,40,10,0,0},GetPose();")

    arm.enable()

    assert fake_mg400.received[-2:] == ["GetPose()", "InverseSolution(310.5,-2.0,40.0,10.0,0,0)"]
    assert arm.is_reach_checked is True


@pytest.mark.parametrize(
    "reply",
    [
        "-1,{},command not supported;",  # old firmware: the per-move check goes off too
        "-1,{},InverseSolution();",  # unclear: the solver answered, but refused the pose it is at
        "0,{},InverseSolution();",  # unclear: no joint angles
    ],
)
def test_an_unclear_or_missing_probe_answer_leaves_reach_unchecked(
    arm: MG400Arm, fake_mg400: FakeMG400, reply: str
) -> None:
    fake_mg400.script("InverseSolution", reply)

    arm.enable()

    assert arm.is_reach_checked is False


def test_an_unclear_probe_keeps_the_per_move_check_on(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("InverseSolution", "-1,{},InverseSolution();")
    arm.enable()

    with pytest.raises(ArmRefusedError, match="the arm's solver refuses it: .*unreachable"):
        arm.move_to(300, 0, 50, 0)

    assert fake_motion.received == []


def test_a_failed_probe_leaves_reach_unchecked_and_enable_still_returns(
    arm: MG400Arm, fake_mg400: FakeMG400
) -> None:
    fake_mg400.script("GetPose", None)  # drops the link, and again on the retry

    arm.enable()

    assert arm.is_reach_checked is False


def test_the_move_that_turns_the_check_off_mid_session_is_not_sent(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    # The Bridge let it past the band because the check was on: it must not go out unchecked.
    arm.enable()
    assert arm.is_reach_checked is True
    fake_mg400.script("InverseSolution", "-1,{},command not supported;")

    with pytest.raises(ArmRefusedError, match="the arm's solver refuses it: .*not checked"):
        arm.move_to(400, 0, 50, 0)

    assert fake_motion.received == []
    assert arm.is_reach_checked is False  # the Bridge applies the band from the next target
    arm.move_to(300, 0, 50, 0)
    assert len(fake_motion.received) == 1


def test_with_the_check_off_a_move_outside_the_reach_band_is_refused(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    # Old firmware, found on the first move: from then on the adapter holds the band itself.
    fake_mg400.script("InverseSolution", "-1,{},command not supported;")
    arm.move_to(300, 0, 50, 0)

    with pytest.raises(ArmRefusedError, match="reach band"):
        arm.move_to(400, 0, 50, 0)

    assert fake_motion.received == ["MovJ(300.00,0.00,50.00,0.00)"]


def test_a_check_turned_off_by_another_thread_never_lets_a_far_move_out(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    # The race in --record-map mode: the Bridge reads is_reach_checked (True) and lets a 400 mm
    # target past the band; the recorder thread's check_reach then turns the check off before
    # the control thread's move_to runs.
    arm.enable()
    bridge_saw = arm.is_reach_checked
    fake_mg400.script("InverseSolution", "-1,{},command not supported;")
    arm.check_reach(300, 0, 50, 0)  # the recorder thread

    with pytest.raises(ArmRefusedError, match="reach band"):
        arm.move_to(400, 0, 50, 0)  # the control thread

    assert bridge_saw is True
    assert fake_motion.received == []


def test_with_the_check_off_a_target_clamped_to_the_band_edge_is_sent(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    # No map: the core clamps into the band; float rounding at its edge is no new refusal.
    fake_mg400.script("InverseSolution", "-1,{},command not supported;")
    arm.move_to(300, 0, 50, 0)

    arm.move_to(*clamp_workspace(500.0, 400.0, 50.0, 0.0))
    arm.move_to(*clamp_workspace(10.0, 3.0, 50.0, 0.0))

    assert len(fake_motion.received) == 3


def test_check_reach_does_not_apply_the_band(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    # It answers for the arm's own solver only; with the check off it has nothing to say.
    assert arm.check_reach(400, 0, 50, 0) is None
    fake_mg400.script("InverseSolution", "-1,{},command not supported;")
    assert arm.check_reach(400, 0, 50, 0) is None
    assert arm.check_reach(450, 0, 50, 0) is None


def test_check_reach_returns_why_the_solver_refuses_a_pose(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    assert arm.check_reach(300, 0, 50, 0) is None
    fake_mg400.script("InverseSolution", "-1,{},InverseSolution();")
    assert "unreachable" in (arm.check_reach(450, 0, 50, 0) or "")
    fake_mg400.script("InverseSolution", "0,{10,100,30,0},InverseSolution();")  # j2 > 85
    assert "j2" in (arm.check_reach(300, 0, 50, 0) or "")
    assert fake_motion.received == []


def test_refused_enable_raises_naming_the_reply(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    fake_mg400.script("EnableRobot", "-1,{},  Dobot robot is Initializing;")

    with pytest.raises(RobotError, match="Initializing"):
        arm.enable()


def test_refused_speed_factor_raises(arm: MG400Arm, fake_mg400: FakeMG400) -> None:
    fake_mg400.script("SpeedFactor", "-1,{},  Dobot robot is Initializing;")

    with pytest.raises(RobotError, match="SpeedFactor"):
        arm.set_speed(10)


# move_path (ADR-0038): every point solved first, then MovL through all of them, blended by CP.

PATH = [(300.0, 0.0, 50.0, 0.0), (300.0, 20.0, 50.0, 0.0), (300.0, 40.0, 50.0, 0.0)]


def test_move_path_solves_every_point_then_sends_blended_movl_and_waits(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("RobotMode", IDLE, RUNNING, RUNNING, IDLE)

    arm.move_path(PATH)

    assert fake_motion.received == [
        "MovL(300.00,0.00,50.00,0.00)",
        "MovL(300.00,20.00,50.00,0.00)",
        "MovL(300.00,40.00,50.00,0.00)",
    ]
    assert fake_mg400.received == [
        "InverseSolution(300.0,0.0,50.0,0.0,0,0)",
        "InverseSolution(300.0,20.0,50.0,0.0,0,0)",
        "InverseSolution(300.0,40.0,50.0,0.0,0,0)",
        "RobotMode()",  # pre-move check
        "GetPose()",  # is the first point already under the arm?
        f"CP({PATH_BLEND_PCT})",
        "RobotMode()",
        "RobotMode()",
        "RobotMode()",
        "CP(1)",  # restored to the least blending the arm takes
    ]


def test_stream_sets_blending_once_queues_movl_without_waiting_then_ends(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    arm.stream_to(300, 0, 50, 0)
    arm.stream_to(300, 5, 50, 0)

    assert fake_motion.received == ["MovL(300.00,0.00,50.00,0.00)", "MovL(300.00,5.00,50.00,0.00)"]
    assert fake_mg400.received == [
        "InverseSolution(300,0,50,0,0,0)",
        "RobotMode()",  # pre-stream check
        f"CP({PATH_BLEND_PCT})",
        "InverseSolution(300,5,50,0,0,0)",  # no RobotMode() wait between the two
    ]

    fake_mg400.received.clear()
    fake_mg400.script("RobotMode", RUNNING, IDLE)
    arm.end_stream()

    assert fake_mg400.received == ["RobotMode()", "RobotMode()", "CP(1)"]


def test_a_first_point_already_under_the_arm_is_not_sent(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("GetPose", "0,{300.2,0.1,50,0.3,0,0},GetPose();")
    fake_mg400.script("RobotMode", IDLE, RUNNING, IDLE)

    arm.move_path(PATH)

    assert fake_motion.received == [
        "MovL(300.00,20.00,50.00,0.00)",
        "MovL(300.00,40.00,50.00,0.00)",
    ]


def test_a_first_point_away_from_the_arm_is_sent(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("GetPose", "0,{300,-1,50,0,0,0},GetPose();")
    fake_mg400.script("RobotMode", IDLE, RUNNING, IDLE)

    arm.move_path(PATH)

    assert fake_motion.received[0] == "MovL(300.00,0.00,50.00,0.00)"


def test_a_one_point_path_already_under_the_arm_sends_nothing(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("GetPose", "0,{300,0,50,0,0,0},GetPose();")

    arm.move_path(PATH[:1])

    assert fake_motion.received == []
    assert not any(c.startswith("CP(") for c in fake_mg400.received)


@pytest.mark.parametrize("index", [0, 1, 2], ids=["first", "middle", "last"])
def test_a_point_the_solver_refuses_sends_nothing_and_names_its_index(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400, index: int
) -> None:
    replies = [INVERSE_OK] * 3
    replies[index] = "-1,{},InverseSolution();"
    fake_mg400.script("InverseSolution", *replies)

    with pytest.raises(ArmRefusedError, match=f"^point {index}: the arm's solver refuses it"):
        arm.move_path(PATH)

    assert fake_motion.received == []
    assert not any(c.startswith("CP(") for c in fake_mg400.received)


def test_a_refused_movl_mid_path_stops_the_arm_and_raises(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_motion.script("MovL", "0,{},MovL();", "-1,{},MovL();")

    with pytest.raises(RobotError, match="refused MovL"):
        arm.move_path(PATH)

    assert len(fake_motion.received) == 2  # nothing after the refusal
    assert "ResetRobot()" in fake_mg400.received
    assert fake_mg400.received[-1] == "CP(1)"


def test_a_link_lost_mid_path_stops_the_arm_without_resending(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    # A reconnect would clear the points already queued and leave an unchecked line to the next.
    fake_motion.script("MovL", "0,{},MovL();", None)

    with pytest.raises(RobotError, match="link lost"):
        arm.move_path(PATH)

    assert len(fake_motion.received) == 2  # the dropped one is not sent again
    assert "ResetRobot()" in fake_mg400.received
    assert fake_mg400.received[-1] == "CP(1)"


def test_a_reset_while_a_path_is_being_sent_sends_no_more_points(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400, monkeypatch: pytest.MonkeyPatch
) -> None:
    exchange = MG400Arm._exchange

    def stop_after_the_first(port: TcpDashboard, command: str, is_verbose: bool) -> str:
        reply = exchange(port, command, is_verbose)
        if command.startswith("MovL"):
            arm.reset()  # the Bridge's UDP thread on a stop
        return reply

    monkeypatch.setattr(arm, "_exchange", stop_after_the_first)

    with pytest.raises(RobotError, match="stopped by a reset"):
        arm.move_path(PATH)

    assert fake_motion.received == ["MovL(300.00,0.00,50.00,0.00)"]
    assert fake_mg400.received.count("ResetRobot()") == 2
    assert fake_mg400.received[-1] == "CP(1)"

    monkeypatch.undo()
    arm.move_path(PATH)  # the next path is not stopped by the old reset
    assert len(fake_motion.received) == 4


def test_a_refused_cp_sends_no_motion(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_motion: FakeMG400
) -> None:
    fake_mg400.script("CP", "-1,{},CP();")

    with pytest.raises(RobotError, match="refused CP"):
        arm.move_path(PATH)

    assert fake_motion.received == []


def test_a_path_timeout_grows_with_its_points(
    arm: MG400Arm, fake_mg400: FakeMG400, fake_time: FakeTime
) -> None:
    fake_mg400.script("RobotMode", IDLE, RUNNING)

    with pytest.raises(RobotError, match="longer than"):
        arm.move_path(PATH)

    assert "ResetRobot()" in fake_mg400.received
    limit = 30.0 + len(PATH) * PATH_S_PER_POINT
    assert limit < fake_time.now < limit + 1
