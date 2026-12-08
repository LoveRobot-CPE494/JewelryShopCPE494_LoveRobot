"""Pack from the Points File (ADR-0041), through TeleopCore with the FakeArm and a tmp file."""

from collections.abc import Callable
from pathlib import Path

import pytest

from hub.teleop.__main__ import DEFAULT_WORKSPACE_MAP, DryRunArm, load_workspace_map_or_warn
from hub.teleop.core import HOME_POSE, PUMP_BLOW_DO, PUMP_SUCK_DO, Preset, RobotError, TeleopCore
from hub.teleop.pack import PackSettings
from hub.teleop.workspace_map import (
    REASON_OUTSIDE_BAND,
    PlaceholderWorkspaceMap,
)
from tests import maps
from tests.test_teleop_core import (
    EXAMPLES,
    Clock,
    FakeArm,
    assert_never_both_on,
    send,
)

SUCK, BLOW = PUMP_SUCK_DO, PUMP_BLOW_DO
POINTS_FILE = Path(__file__).parents[1] / "points.csv"
TRANSIT_Z = 120.0
SMALL_POINTS = (
    "kind,id,name,x,y,z,r,full,note\n"
    "gem,1,Ruby Round,300,-30,10,0,1,keep me\n"
    "gem,2,Ruby Oval,300,30,10,5,1,\n"
    "gem,3,Topaz,320,0,10,0,0,empty\n"
    "drop,,Drop Point,300,90,0,0,,\n"
)


@pytest.fixture
def clock() -> Clock:
    return Clock()


@pytest.fixture
def arm() -> FakeArm:
    return FakeArm(pose=(300.0, 0.0, 50.0, 0.0))


def settings(tmp_path: Path, **options: float) -> PackSettings:
    return PackSettings(tmp_path / "points.csv", **{"transit_z_mm": TRANSIT_Z, **options})


def points_core(
    arm: object,
    clock: Clock,
    tmp_path: Path,
    text: str = SMALL_POINTS,
    *,
    pack_options: dict[str, float] | None = None,
    **options: object,
) -> TeleopCore:
    (tmp_path / "points.csv").write_bytes(text.encode())
    options = {"workspace_map": PlaceholderWorkspaceMap(), **options}
    return TeleopCore(
        arm,  # type: ignore[arg-type]
        clock,
        pack_settings=settings(tmp_path, **(pack_options or {})),
        **options,  # type: ignore[arg-type]
    )


def lines(arm: FakeArm) -> list[tuple[float, ...]]:
    """The one-point MovL legs a pack sent; the final Home is a longer Planned Path."""
    assert all(len(path) == 1 or path[-1] == HOME_POSE for path in arm.paths)
    return [path[0] for path in arm.paths if len(path) == 1]


def pack(core: TeleopCore, gems: object) -> None:
    send(core, type="pack", gems=gems, bow=False)
    core.tick()


def finish(core: TeleopCore, clock: Clock) -> None:
    for _ in range(300):
        if core.status()["pack"] is None:
            return
        clock.now += 1.0
        core.tick()
    raise AssertionError("pack never ended")


def test_pack_runs_the_path_per_gem_and_goes_home(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, [1])
    assert core.status()["pack"] == {"phase": "gem", "n": 1, "of": 1}
    finish(core, clock)

    assert [c for c in arm.calls if c[0] == "move_path"][:-1] == [
        ("move_path", (((300, -30, 120, 0),))),
        ("move_path", (((300, -30, 60, 0),))),
        ("move_path", (((300, -30, 10, 0),))),
        ("move_path", (((300, -30, 60, 0),))),
        ("move_path", (((300, -30, 120, 0),))),
        ("move_path", (((300, 90, 120, 0),))),
        ("move_path", (((300, 90, 50, 0),))),
        ("move_path", (((300, 90, 0, 0),))),
        ("move_path", (((300, 90, 50, 0),))),
        ("move_path", (((300, 90, 120, 0),))),
    ]
    assert arm.ends[-1] == HOME_POSE  # the final Home is a Planned Path, not a JointMovJ
    assert not any(c[0] == "move_joints" for c in arm.calls)
    assert arm.outputs == [
        (SUCK, False), (BLOW, False),  # starts with the pump off
        (BLOW, False), (SUCK, True),  # suck at the hole
        (SUCK, False), (BLOW, True),  # blow at the Drop Point
        (SUCK, False), (BLOW, False),  # then off
    ]  # fmt: skip
    assert_never_both_on(arm)
    status = core.status()
    assert (status["last_command"], status["result"], status["pump"]) == ("pack", "done", "off")


def test_pack_takes_one_step_per_tick_and_a_wait_ends_on_the_clock(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, pack_options={"suck_wait_ms": 300})
    pack(core, [1])
    for _ in range(5):  # gem marker, transit, hover, hole, suck
        core.tick()
    assert lines(arm)[-1] == (300, -30, 10, 0)
    assert arm.outputs[-1] == (SUCK, True)

    core.tick()  # starts the 300 ms wait
    clock.now = 0.29
    core.tick()
    assert len(lines(arm)) == 3
    clock.now = 0.31
    core.tick()  # the wait ends and the next step runs
    core.tick()
    assert lines(arm)[-1] == (300, -30, 60, 0)


def test_pack_resolves_holes_by_id_or_name_in_order(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, ["Ruby Oval", 1])
    finish(core, clock)

    assert [m for m in lines(arm) if m[2] == 10] == [(300, 30, 10, 5), (300, -30, 10, 0)]


@pytest.mark.parametrize(
    ("gems", "reason"),
    [
        ([9], "unknown gem 9"),
        (["Nope"], "unknown gem 'Nope'"),
        ([3], "gem 3 (row 4) is empty"),
        (["Topaz"], "is empty"),
        ([1, "Ruby Round"], "listed twice"),
    ],
)
def test_pack_refuses_a_bad_gem_list_before_any_motion(
    arm: FakeArm, clock: Clock, tmp_path: Path, gems: list, reason: str
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, gems)

    status = core.status()
    assert (status["last_command"], status["result"]) == ("pack", "refused")
    assert reason in status["reason"]
    assert arm.calls == [] and status["pack"] is None


@pytest.mark.parametrize("gems", [[], "1", [1.5], [True], [None], [""]])
def test_pack_with_a_malformed_gem_list_is_a_bad_message(
    arm: FakeArm, clock: Clock, tmp_path: Path, gems: object
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, gems)

    status = core.status()
    assert (status["last_command"], status["result"]) == ("pack", "refused")
    assert status["reason"].startswith("bad message")
    assert arm.calls == []


def test_pack_with_a_bow_is_refused_until_the_bow_ticket(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)

    send(core, type="pack", gems=[1], bow=True)
    core.tick()

    assert core.status()["result"] == "refused"
    assert "bow" in core.status()["reason"]
    assert arm.calls == []


def with_row(row: str) -> str:
    return SMALL_POINTS + row + "\n"


BAD_FILES = {
    "dup_id": (with_row("gem,1,Other,300,0,10,0,1,"), "row 6: gem id 1 repeats row 2"),
    "dup_name": (with_row("gem,7,Ruby Oval,300,0,10,0,1,"), "row 6: gem name 'Ruby Oval' repeats"),
    "digit_name": (with_row("gem,7,42,300,0,10,0,1,"), "row 6: name '42' is all digits"),
    "no_drop": ("".join(SMALL_POINTS.splitlines(True)[:-1]), "exactly one drop point, it has 0"),
    "two_drops": (with_row("drop,,Again,300,0,0,0,,"), "exactly one drop point, it has 2"),
    "bad_number": (with_row("gem,7,X,abc,0,10,0,1,"), "row 6: x 'abc' is not a number"),
    "nan": (with_row("gem,7,X,nan,0,10,0,1,"), "row 6: x 'nan' is not a number"),
    "bad_full": (with_row("gem,7,X,300,0,10,0,2,"), "row 6: full must be 0 or 1"),
    "bad_kind": (with_row("pear,7,X,300,0,10,0,1,"), "row 6: kind 'pear'"),
    "no_name": (with_row("gem,7,,300,0,10,0,1,"), "row 6: a gem needs a name"),
    "bad_id": (with_row("gem,x,Y,300,0,10,0,1,"), "row 6: id 'x' is not a whole number"),
    "too_wide": (with_row("gem,7,Y,300,0,10,0,1,,extra"), "row 6: more cells"),
    "no_column": ("kind,id,name\ngem,1,A\n", "no column x"),
}


@pytest.mark.parametrize(("text", "reason"), BAD_FILES.values(), ids=BAD_FILES.keys())
def test_a_bad_points_file_refuses_the_run_naming_the_row(
    arm: FakeArm, clock: Clock, tmp_path: Path, text: str, reason: str
) -> None:
    core = points_core(arm, clock, tmp_path, text)

    pack(core, [1])

    assert reason in core.status()["reason"]
    assert core.status()["result"] == "refused"
    assert arm.calls == []


def test_a_blank_line_in_the_file_is_skipped(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path, SMALL_POINTS + ",,,,,,,,\n")

    pack(core, [1])

    assert core.status()["result"] == "done"


def test_a_missing_points_file_or_none_configured_refuses(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = TeleopCore(arm, clock, pack_settings=PackSettings(tmp_path / "nope.csv"))
    pack(core, [1])
    assert "unreadable" in core.status()["reason"]

    core = TeleopCore(arm, clock)
    pack(core, [1])
    assert core.status()["reason"] == "no points file"


def test_the_points_file_is_read_again_at_every_pack(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)
    pack(core, [1])
    finish(core, clock)

    (tmp_path / "points.csv").write_text(SMALL_POINTS.replace("Ruby Oval", "Renamed"), "utf-8")
    pack(core, ["Ruby Oval"])
    assert "unknown gem" in core.status()["reason"]
    pack(core, ["Renamed"])
    assert core.status()["result"] == "done"


def test_pack_refuses_a_point_below_the_floor_naming_the_row(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    text = SMALL_POINTS.replace("gem,2,Ruby Oval,300,30,10", "gem,2,Ruby Oval,300,30,-60")
    core = points_core(arm, clock, tmp_path, text, workspace_map=maps.build(maps.table()))

    pack(core, [1])

    assert core.status()["reason"].startswith("row 3: point ")
    assert arm.calls == []


def test_pack_refuses_a_transit_z_that_is_too_low_or_outside_the_map(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    low = points_core(arm, clock, tmp_path, pack_options={"transit_z_mm": 40.0})
    pack(low, [1])
    assert "row 2: Transit Z 40 is below its hover 60" in low.status()["reason"]

    high = points_core(
        arm,
        clock,
        tmp_path,
        pack_options={"transit_z_mm": 200.0},
        workspace_map=maps.build(maps.table()),
    )
    pack(high, [1])
    assert "row 2: Transit Z above Z_MAX" in high.status()["reason"]
    assert arm.calls == []


def test_pack_refuses_a_transit_leg_that_cuts_inside_the_reach_band(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    # Both ends are in reach, but the straight line between them passes by the base.
    text = SMALL_POINTS.replace("gem,1,Ruby Round,300,-30", "gem,1,Ruby Round,240,-100")
    text = text.replace("drop,,Drop Point,300,90", "drop,,Drop Point,-240,100")
    (tmp_path / "points.csv").write_text(text, "utf-8")
    core = TeleopCore(arm, clock, pack_settings=settings(tmp_path))

    pack(core, [2])

    reason = core.status()["reason"]
    assert reason == f"row 2: Transit Z leg to the drop point {REASON_OUTSIDE_BAND}"
    assert arm.calls == []


def test_pack_refuses_far_points_with_no_map_and_never_clamps(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    text = SMALL_POINTS.replace("gem,2,Ruby Oval,300,30", "gem,2,Ruby Oval,600,30")
    (tmp_path / "points.csv").write_text(text, "utf-8")
    core = TeleopCore(arm, clock, pack_settings=settings(tmp_path))

    pack(core, [1])

    assert core.status()["reason"] == f"row 3: point {REASON_OUTSIDE_BAND}"
    assert arm.calls == []


def test_a_hole_is_written_empty_when_the_arm_lifts_and_all_else_is_kept(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)
    path = tmp_path / "points.csv"

    pack(core, [1])
    for _ in range(6):  # gem marker, transit, hover, hole, suck, wait starts
        core.tick()
    assert path.read_text("utf-8") == SMALL_POINTS  # the arm has not lifted yet
    clock.now = 1.0
    core.tick()  # the wait ends: the row is written empty, then the lift
    core.tick()

    saved = path.read_text("utf-8").splitlines()
    assert saved[1] == "gem,1,Ruby Round,300,-30,10,0,0,keep me"
    assert saved[2:] == SMALL_POINTS.splitlines()[2:]
    assert saved[0] == "kind,id,name,x,y,z,r,full,note"


def test_a_stop_before_the_lift_leaves_the_hole_full_and_the_pump_off(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)
    pack(core, [1, 2])
    for _ in range(5):
        core.tick()
    moves_before = len(lines(arm))

    send(core, type="stop")
    core.tick()
    for _ in range(5):
        clock.now += 1.0
        core.tick()

    assert core.status()["pack"] is None
    assert len(lines(arm)) == moves_before
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]
    assert (tmp_path / "points.csv").read_text("utf-8") == SMALL_POINTS
    pack(core, [1])  # nothing resumes on its own, and stop still holds
    assert core.status()["reason"] == "stop latched"


def test_refill_marks_every_gem_full(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path)

    send(core, type="refill")
    core.tick()

    assert core.status()["result"] == "done"
    lines = (tmp_path / "points.csv").read_text("utf-8").splitlines()
    assert lines[3] == "gem,3,Topaz,320,0,10,0,1,empty"
    assert lines[4] == "drop,,Drop Point,300,90,0,0,,"
    pack(core, [3])
    assert core.status()["result"] == "done"


def test_refill_is_refused_while_a_pack_runs(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path)
    pack(core, [1])

    send(core, type="refill")
    core.tick()

    assert core.status()["reason"] == "pack running"


def test_saving_keeps_a_bom_and_crlf(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path)
    path = tmp_path / "points.csv"
    path.write_bytes(b"\xef\xbb\xbf" + SMALL_POINTS.replace("\n", "\r\n").encode())

    send(core, type="refill")
    core.tick()

    assert path.read_bytes().startswith(b"\xef\xbb\xbfkind,id")
    assert path.read_bytes().count(b"\r\n") == 5


@pytest.mark.parametrize(
    ("setup", "reason"),
    [
        (lambda core, arm: send(core, type="engage", x=0.0, y=1.0, z=0.3), "teleop engaged"),
        (lambda core, arm: send(core, type="stop"), "stop latched"),
        (lambda core, arm: send(core, type="disable"), "disabled"),
        (lambda core, arm: setattr(arm, "mode", "error"), "arm not enabled (error)"),
        (lambda core, arm: send(core, type="preset", id=1), "preset running"),
        (lambda core, arm: send(core, type="pack", gems=[2], bow=False), "pack running"),
    ],
)
def test_pack_runs_only_when_a_preset_could(
    arm: FakeArm, clock: Clock, tmp_path: Path, setup: Callable, reason: str
) -> None:
    core = points_core(arm, clock, tmp_path, presets=[Preset(1, "Wait", (("wait", 5.0),))])
    setup(core, arm)
    core.tick()
    speeds = [c for c in arm.calls if c[0] == "set_speed"]

    pack(core, [1])

    assert core.status()["reason"] == reason
    assert (core.status()["last_command"], core.status()["result"]) == ("pack", "refused")
    assert [c for c in arm.calls if c[0] == "set_speed"] == speeds  # nothing new started


def test_a_preset_is_refused_while_a_pack_runs(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path, presets=[Preset(1, "Wait", (("wait", 5.0),))])
    pack(core, [1])

    send(core, type="preset", id=1)
    core.tick()

    assert core.status()["reason"] == "pack running"
    assert core.status()["running_preset"] is None


def test_pack_runs_at_most_30_percent_and_the_speed_comes_back(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, speed_percent=80)

    pack(core, [1])
    finish(core, clock)
    core.tick()

    assert [c for c in arm.calls if c[0] == "set_speed"] == [("set_speed", 30), ("set_speed", 80)]


def test_status_shows_pack_progress_and_matches_the_example(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)
    example = next(e for e in EXAMPLES["status"] if e["name"] == "pack_running")["message"]
    assert core.status()["pack"] is None

    pack(core, [1, 2])
    status = core.status()
    assert status["pack"] == {"phase": "gem", "n": 1, "of": 2}
    assert status["pack"].keys() == example["pack"].keys()
    assert status["running_preset"] is None
    for _ in range(60):
        clock.now += 1.0
        core.tick()
        if core.status()["pack"]["n"] == 2:
            break
    assert core.status()["pack"] == {"phase": "gem", "n": 2, "of": 2}


def test_an_arm_error_aborts_the_pack_and_the_pump_goes_off(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)
    pack(core, [1])
    arm.path_error = RobotError("alarm")

    core.tick()
    core.tick()

    assert core.status()["pack"] is None
    assert (core.status()["last_command"], core.status()["result"]) == ("pack", "refused")
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]


def test_dry_run_packs_without_the_arm_and_leaves_the_file_alone(
    clock: Clock, tmp_path: Path
) -> None:
    core = points_core(DryRunArm(), clock, tmp_path, dry_run=True)

    pack(core, [1, 2])
    finish(core, clock)

    assert core.status()["result"] == "done"
    assert (tmp_path / "points.csv").read_text("utf-8") == SMALL_POINTS


def test_the_shipped_points_file_packs_against_the_real_workspace_map(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    workspace_map = load_workspace_map_or_warn(DEFAULT_WORKSPACE_MAP)
    core = points_core(
        arm,
        clock,
        tmp_path,
        POINTS_FILE.read_text("utf-8"),
        workspace_map=workspace_map,
    )

    pack(core, list(range(1, 13)))

    assert (core.status()["result"], core.status()["reason"]) == ("done", "")
    assert core.status()["pack"] == {"phase": "gem", "n": 1, "of": 12}


def test_every_pack_leg_is_a_straight_movl_and_home_is_a_planned_path(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, [1, 2])
    finish(core, clock)

    assert arm.moves == []  # no MovJ arc that could leave the checked region
    assert len(arm.paths) == 21
    assert all(len(path) == 1 for path in arm.paths[:-1])
    assert arm.ends[-1] == HOME_POSE
    assert not any(c[0] == "move_joints" for c in arm.calls)


def test_the_first_leg_from_the_arms_pose_is_checked_as_a_line(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    arm.pose = (-240.0, 100.0, 50.0, 0.0)  # the line to the first hole passes by the base
    core = TeleopCore(arm, clock, pack_settings=settings(tmp_path))
    (tmp_path / "points.csv").write_text(SMALL_POINTS, "utf-8")

    pack(core, [1])

    assert core.status()["reason"] == f"first leg: {REASON_OUTSIDE_BAND}"
    assert arm.calls == []


@pytest.mark.parametrize("pose", [None, OSError("down"), RobotError("alarm")])
def test_pack_is_refused_when_the_arms_pose_is_unreadable(
    arm: FakeArm, clock: Clock, tmp_path: Path, pose: object
) -> None:
    arm.pose = pose  # type: ignore[assignment]
    core = points_core(arm, clock, tmp_path)

    pack(core, [1])

    assert core.status()["reason"] == "pose unreadable"
    assert arm.calls == []


def test_pack_is_refused_before_motion_when_the_file_cannot_be_written(
    arm: FakeArm, clock: Clock, tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    core = points_core(arm, clock, tmp_path)

    def locked(*_: object) -> None:
        raise PermissionError("open in Excel")

    monkeypatch.setattr("hub.teleop.pack.os.replace", locked)
    pack(core, [1])

    assert core.status()["reason"].startswith("points file not saved")
    assert arm.calls == []
    assert sorted(f.name for f in tmp_path.iterdir()) == ["points.csv"]  # no .tmp left
    assert (tmp_path / "points.csv").read_text("utf-8") == SMALL_POINTS


def test_a_lock_taken_mid_run_ends_the_pack_with_the_pump_off_and_nothing_moving(
    arm: FakeArm, clock: Clock, tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    core = points_core(arm, clock, tmp_path)
    pack(core, [1])
    for _ in range(6):  # gem marker, transit, hover, hole, suck, wait starts
        core.tick()
    legs = len(lines(arm))

    def locked(*_: object) -> None:
        raise PermissionError("open in Excel")

    monkeypatch.setattr("hub.teleop.pack.os.replace", locked)
    clock.now = 1.0
    core.tick()  # the wait ends: the empty mark fails before the lift
    core.tick()

    status = core.status()
    assert status["pack"] is None
    assert (status["last_command"], status["result"]) == ("pack", "refused")
    assert status["reason"].startswith("points file not saved")
    assert len(lines(arm)) == legs  # no lift
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]
    assert sorted(f.name for f in tmp_path.iterdir()) == ["points.csv"]
    assert (tmp_path / "points.csv").read_text("utf-8") == SMALL_POINTS


def test_a_zero_padded_id_is_marked_by_its_number_and_written_as_it_was(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    text = SMALL_POINTS.replace("gem,2,Ruby Oval", "gem,02,Ruby Oval")
    core = points_core(arm, clock, tmp_path, text)

    pack(core, [2])
    finish(core, clock)

    assert "gem,02,Ruby Oval,300,30,10,5,0," in (tmp_path / "points.csv").read_text("utf-8")


def test_saving_keeps_an_lf_file_lf_and_quoted_cells_quoted(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    text = SMALL_POINTS.replace("keep me", '"keep, me"')
    core = points_core(arm, clock, tmp_path, text)

    send(core, type="refill")
    core.tick()

    saved = (tmp_path / "points.csv").read_bytes()
    assert b"\r" not in saved
    assert b'gem,1,Ruby Round,300,-30,10,0,1,"keep, me"\n' in saved


@pytest.mark.parametrize("bow", ["yes", 1, "true", None])
def test_a_bow_that_is_not_a_boolean_is_a_bad_request(
    arm: FakeArm, clock: Clock, tmp_path: Path, bow: object
) -> None:
    core = points_core(arm, clock, tmp_path)

    send(core, type="pack", gems=[1], bow=bow)
    core.tick()

    status = core.status()
    assert (status["last_command"], status["result"]) == ("pack", "refused")
    assert status["reason"].startswith("bad message")
    assert arm.calls == []


def test_refill_without_a_points_file_is_refused(arm: FakeArm, clock: Clock) -> None:
    core = TeleopCore(arm, clock)

    send(core, type="refill")
    core.tick()

    assert core.status()["reason"] == "no points file"


def test_pack_refuses_an_r_outside_the_range_even_with_a_map_and_never_clamps(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    text = SMALL_POINTS.replace("gem,2,Ruby Oval,300,30,10,5", "gem,2,Ruby Oval,300,30,10,200")
    core = points_core(arm, clock, tmp_path, text, workspace_map=maps.build(maps.table()))

    pack(core, [1])

    assert core.status()["reason"].startswith("row 3: point r=200 is outside")
    assert arm.calls == []
