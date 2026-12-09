"""Pack from the Points File (ADR-0041), through TeleopCore with the FakeArm and a tmp file."""

import math
import re
from collections.abc import Callable, Sequence
from itertools import pairwise
from pathlib import Path

import pytest

from hub.teleop.__main__ import DEFAULT_WORKSPACE_MAP, DryRunArm, load_workspace_map_or_warn
from hub.teleop.core import (
    FLOOR_CLEARANCE_MM,
    HOME_POSE,
    MOVE_PATH_SAMPLE_MM,
    PUMP_BLOW_DO,
    PUMP_SUCK_DO,
    Z_MAX_MM,
    Preset,
    RobotError,
    TeleopCore,
)
from hub.teleop.pack import CARRY_CLEARANCE_MM, LIFT_TOLERANCE_MM, PackSettings
from hub.teleop.workspace_map import (
    CEILING_MARGIN_MM,
    REASON_OUTSIDE_BAND,
    MeasuredWorkspaceMap,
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


def shipped_points_all_full() -> str:
    """The shipped file with every spot full: a real pack on the arm leaves its flags at 0."""
    text = POINTS_FILE.read_text("utf-8")
    return re.sub(r"^((?:gem|bow),.*),[01]$", r"\1,1", text, flags=re.MULTILINE)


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
    return PackSettings(tmp_path / "points.csv", **options)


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

    assert arm.ends == [
        (300, -30, 60, 0),  # a Planned Path to the hover
        (300, -30, 10, 0),  # straight down
        (300, -30, 60, 0),  # straight up
        (300, 90, 0, 0),  # a Planned Path to the Drop Point itself
        HOME_POSE,  # the final Home is a Planned Path, not a JointMovJ
    ]
    assert arm.paths[1:3] == [((300, -30, 10, 0),), ((300, -30, 60, 0),)]  # one-point MovL
    assert len(arm.paths[0]) > 1 and len(arm.paths[3]) > 1
    assert not any(c[0] == "move_joints" for c in arm.calls)
    assert arm.outputs == [
        (SUCK, False), (BLOW, False),  # starts with the pump off
        (BLOW, False), (SUCK, True),  # suck at the hole
        (SUCK, False), (BLOW, False),  # off after the suck wait: the vacuum holds the gem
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
    for _ in range(3):  # (the gem marker ran with the pack) hover, hole, suck
        core.tick()
    assert arm.ends[-1] == (300, -30, 10, 0)
    assert arm.outputs[-1] == (SUCK, True)

    core.tick()  # starts the 300 ms wait
    clock.now = 0.29
    core.tick()
    assert len(arm.ends) == 2
    clock.now = 0.31
    core.tick()  # the wait ends and the next step runs: the pump goes off, nothing moves yet
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]
    assert len(arm.ends) == 2
    core.tick()  # the hole is written empty
    core.tick()  # then the gem is carried out of the hole with the pump off
    assert arm.ends[-1] == (300, -30, 60, 0)
    assert core.status()["pump"] == "off"


def test_the_suck_wait_defaults_to_750_ms_and_the_blow_wait_to_300() -> None:
    settings = PackSettings(Path("points.csv"))
    assert (settings.suck_wait_ms, settings.blow_wait_ms) == (750, 300)


def test_the_bow_suck_wait_defaults_to_1000_ms_and_the_bow_wait_to_500() -> None:
    settings = PackSettings(Path("points.csv"))
    assert (settings.bow_suck_wait_ms, settings.bow_wait_ms) == (1000, 500)


def test_pack_resolves_holes_by_id_or_name_in_order(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, ["Ruby Oval", 1])
    finish(core, clock)

    assert [m for m in arm.ends if m[2] == 10] == [(300, 30, 10, 5), (300, -30, 10, 0)]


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


def test_a_drop_point_whose_hover_would_pass_z_max_is_reached_with_no_hover(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    text = SMALL_POINTS.replace("drop,,Drop Point,300,90,0", "drop,,Drop Point,300,90,140")
    core = points_core(arm, clock, tmp_path, text, workspace_map=maps.build(maps.table()))

    pack(core, [1])
    finish(core, clock)

    assert core.status()["result"] == "done"
    drop = (300, 90, 140, 0)
    blow_at = next(i for i, c in enumerate(arm.calls) if c == ("set_digital_output", BLOW, True))
    moves = [c[1] for c in arm.calls[:blow_at] if c[0] == "move_path"]
    assert moves[-1][-1] == drop  # the gem is released at the taught Drop Point pose
    assert all(point[2] <= drop[2] for path in arm.paths for point in path)  # nothing above it


# The real taught file (2026-12-08). Its tray is 250-371 mm out on +y; the Drop Point is high.
TAUGHT_POINTS = """\
kind,id,name,x,y,z,r,full
gem,1,Ruby Round,157.79,370.13,-77.08,42.88,1
gem,2,Ruby Oval,198.43,370.55,-78.06,37.83,1
gem,3,Sapphire Round,239.57,371.23,-77.86,33.41,1
gem,4,Sapphire Oval,238.46,330.41,-77.25,30.17,1
gem,5,Emerald Round,198.35,329.27,-77.05,34.93,1
gem,6,Emerald Oval,158.86,330.21,-76.05,40.24,1
gem,7,Diamond Round,159.42,291.55,-75.29,37.32,1
gem,8,Diamond Oval,198.41,292.16,-75.79,31.69,1
gem,9,Amethyst Round,238.13,292.36,-76.53,26.74,1
gem,10,Amethyst Oval,238.24,251.62,-75.49,22.51,1
gem,11,Topaz Round,198.18,250.41,-75.32,27.59,1
gem,12,Topaz Oval,158.64,250.17,-74.84,33.59,1
drop,,Drop Point,369.82,-44.32,137.85,34.7,
"""
TAUGHT_TABLE_Z_MM = -90.0
# Gems 2 and 3 are farther out than the Drop Point: each is pulled in to its 372.5 mm, then
# carried round that arc at Travel Height (the Drop Point's 137.85). The pillar stands on it, half
# way, 17.85 mm under Travel Height: the carrying path rises over it, the empty one need not.
PILLAR, PILLAR_TOP_MM = (337.1, 158.6), 120.0
ABOVE_GEM_3 = (239.57, 371.23, 0.0, 33.41)  # the arm starts here, clear of the pillar


def pillar_map(top_mm: float) -> MeasuredWorkspaceMap:
    """A table under the taught tray and Drop Point, with a 20 mm pillar between them."""
    table = [
        (float(x), float(y), TAUGHT_TABLE_Z_MM)
        for x in range(100, 461, 10)
        for y in range(-100, 421, 10)
        if math.dist((x, y), PILLAR) > 25
    ]
    pillar = [
        (PILLAR[0] + x_offset_mm, PILLAR[1] + y_offset_mm, top_mm)
        for x_offset_mm in (-10, 0, 10)
        for y_offset_mm in (-10, 0, 10)
    ]
    return maps.build(table + pillar)


def over_raised_floor(
    workspace_map: MeasuredWorkspaceMap, start: Sequence[float], path: Sequence[Sequence[float]]
) -> list[float]:
    """How far above the Floor Surface the sent path runs, every 1 mm, where it is raised."""
    heights_mm = []
    for leg_start, leg_end in pairwise([start, *path]):
        samples = max(1, math.ceil(math.dist(leg_start[:3], leg_end[:3])))
        for sample in range(samples + 1):
            x, y, z = (
                leg_start[axis] + (leg_end[axis] - leg_start[axis]) * sample / samples
                for axis in range(3)
            )
            floor_mm = workspace_map.floor_height(x, y)
            if floor_mm is not None and floor_mm > TAUGHT_TABLE_Z_MM + 1:
                heights_mm.append(z - floor_mm)
    return heights_mm


def test_the_taught_file_carries_over_a_pillar_by_30_mm_and_travels_empty_by_10(
    clock: Clock, tmp_path: Path
) -> None:
    arm = FakeArm(pose=ABOVE_GEM_3)
    workspace_map = pillar_map(PILLAR_TOP_MM)
    core = points_core(arm, clock, tmp_path, TAUGHT_POINTS, workspace_map=workspace_map)

    pack(core, [3, 2])
    assert (core.status()["result"], core.status()["reason"]) == ("done", "")
    finish(core, clock)

    gem3, gem2 = (239.57, 371.23, -77.86, 33.41), (198.43, 370.55, -78.06, 37.83)
    drop = (369.82, -44.32, 137.85, 34.7)
    # No Reach Ceiling here: both lift straight up to Travel Height, the Drop Point's z.
    above3, above2 = (*gem3[:2], drop[2], gem3[3]), (*gem2[:2], drop[2], gem2[3])
    pulled_in3, pulled_in2 = arm.ends[0], arm.ends[6]  # at Travel Height and the gem's R
    assert pulled_in3[2:] == above3[2:] and pulled_in2[2:] == above2[2:]
    # Every taught point at its taught R, and no hover above the Drop Point.
    assert arm.ends == [
        *(pulled_in3, above3, gem3, above3, pulled_in3, drop),
        *(pulled_in2, above2, gem2, above2, pulled_in2, drop, HOME_POSE),
    ]
    carry3, empty, carry2 = arm.paths[5], arm.paths[6], arm.paths[11]
    # The planner holds the clearance at samples MOVE_PATH_SAMPLE_MM apart; a 45 deg ramp off the
    # pillar's edge may cut that much between two of them (ADR-0040).
    corner_cut_mm = MOVE_PATH_SAMPLE_MM
    over_pillar = over_raised_floor(workspace_map, pulled_in3, carry3)
    assert over_pillar and min(over_pillar) >= CARRY_CLEARANCE_MM - corner_cut_mm
    on_top = [z for x, y, z, _ in carry3 if math.dist((x, y), PILLAR) < 10]
    assert on_top and min(on_top) >= PILLAR_TOP_MM + CARRY_CLEARANCE_MM  # over it, not round it
    assert (
        min(over_raised_floor(workspace_map, pulled_in2, carry2), default=99) >= 30 - corner_cut_mm
    )
    back = over_raised_floor(workspace_map, drop, empty)
    assert (
        back
        and FLOOR_CLEARANCE_MM - corner_cut_mm <= min(back) < CARRY_CLEARANCE_MM - corner_cut_mm
    )


def test_a_leg_with_no_planned_path_refuses_the_run_naming_the_row_and_the_leg(
    clock: Clock, tmp_path: Path
) -> None:
    arm = FakeArm(pose=ABOVE_GEM_3)
    # Carrying over it needs 135 + 30 mm, above Z_MAX. Nothing is lifted lower or clamped.
    core = points_core(arm, clock, tmp_path, TAUGHT_POINTS, workspace_map=pillar_map(135.0))

    pack(core, [3])

    reason = core.status()["reason"]
    assert reason.startswith("row 4: carrying leg, from its pulled-in point to the drop point: ")
    assert arm.calls == []


class FollowingArm(FakeArm):
    """A FakeArm whose pose follows each path it is sent, so Home starts from the Drop Point."""

    def move_path(self, points: Sequence[Sequence[float]]) -> None:
        super().move_path(points)
        self.pose = tuple(points[-1])


# A Reach Edge 340 mm round the base with a narrow lobe out to 500 mm along +y: the far gem sits in
# the lobe, and a Planned Path that turns while still stretched out leaves it.
LOBE_EDGE = (
    [(340 * math.cos(math.radians(a)), 340 * math.sin(math.radians(a))) for a in range(-90, 85, 6)]
    + [(40.0, 500.0), (-40.0, 500.0)]
    + [
        (340 * math.cos(math.radians(a)), 340 * math.sin(math.radians(a)))
        for a in range(96, 271, 6)
    ]
)
LOBE_POINTS = (
    "kind,id,name,x,y,z,r,full\n"
    "gem,1,Far,0,450,10,20,1\n"
    "gem,2,Near,250,50,10,5,1\n"
    "drop,,Drop Point,300,0,50,0,\n"
)


def lobe_map(*raised: tuple[float, float, float]) -> MeasuredWorkspaceMap:
    floor = [
        (float(x), float(y), -20.0) for x in range(-100, 401, 10) for y in range(-100, 521, 10)
    ]
    return maps.build(floor + list(raised), edge=LOBE_EDGE)


def test_a_far_gem_is_reached_through_its_pulled_in_point_and_carried_back_through_it(
    clock: Clock, tmp_path: Path
) -> None:
    # The far gem comes second: the leg back from the Drop Point to it, like its carrying leg,
    # would turn while stretched out and leave the lobe.
    arm = FollowingArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = points_core(arm, clock, tmp_path, LOBE_POINTS, workspace_map=lobe_map())

    pack(core, [2, 1])
    assert (core.status()["result"], core.status()["reason"]) == ("done", "")
    finish(core, clock)

    far_hover, pulled_in = (0, 450, 60, 20), (0, 300, 60, 20)  # at the drop's 300 mm, same z, r
    near_hover, drop = (250, 50, 60, 5), (300, 0, 50, 0)
    assert [tuple(round(v, 6) for v in end) for end in arm.ends] == [
        *(near_hover, (250, 50, 10, 5), near_hover, drop),  # the near gem: unchanged
        *(pulled_in, far_hover, (0, 450, 10, 20), far_hover, pulled_in, drop, HOME_POSE),
    ]
    assert len(arm.paths[3]) > 1 and len(arm.paths[4]) > 1  # Planned Paths: carry, then back
    assert arm.paths[5] == (arm.ends[5],)  # the push-out is one straight MovL
    assert arm.paths[8] == (arm.ends[8],)  # and so is the pull-in
    assert len(arm.paths[9]) > 1  # then the carrying Planned Path


@pytest.mark.parametrize(
    ("top_mm", "leg"),
    [
        (55.0, "row 2: push-out, at lift height: "),  # 5 mm under it: the empty arm keeps 10
        (40.0, "row 2: pull-in, at lift height: "),  # 20 mm: carrying keeps 30
    ],
)
def test_a_push_out_or_pull_in_too_close_over_the_floor_refuses_the_run_naming_it(
    clock: Clock, tmp_path: Path, top_mm: float, leg: str
) -> None:
    arm = FollowingArm(pose=(0.0, 450.0, 40.0, 20.0))
    block = [(float(x), float(y), top_mm) for x in (-10, 0, 10) for y in (370, 380, 390)]
    core = points_core(arm, clock, tmp_path, LOBE_POINTS, workspace_map=lobe_map(*block))

    pack(core, [1])

    assert core.status()["reason"].startswith(leg)
    assert arm.calls == []


# A Drop Point at 100 mm, and a Reach Ceiling that holds 200 mm out to 400 mm from the base and
# 85 mm beyond: the near gem lifts to Travel Height, the far one only to 80 (85 less the margin).
CEILING_POINTS = (
    "kind,id,name,x,y,z,r,full\n"
    "gem,1,Far,0,420,10,20,1\n"
    "gem,2,Near,250,50,10,5,1\n"
    "drop,,Drop Point,300,0,100,0,\n"
)
FAR_LIFT_MM = 85.0 - CEILING_MARGIN_MM


def ceiling_map(*raised: tuple[float, float, float]) -> MeasuredWorkspaceMap:
    floor = [
        (float(x), float(y), -20.0) for x in range(-100, 401, 10) for y in range(-100, 471, 10)
    ]
    bands = [(float(start), 200.0 if start < 400 else 85.0) for start in range(0, 600, 2)]
    edge = ((-500.0, -500.0), (600.0, -500.0), (600.0, 500.0), (-500.0, 500.0))
    return maps.build(floor + list(raised), edge=edge, ceiling=bands)


def test_a_gem_goes_straight_up_to_its_lift_height_and_slides_only_at_travel_height(
    clock: Clock, tmp_path: Path
) -> None:
    arm = FollowingArm(pose=(300.0, 0.0, 100.0, 0.0))
    core = points_core(arm, clock, tmp_path, CEILING_POINTS, workspace_map=ceiling_map())

    pack(core, [1, 2])
    assert (core.status()["result"], core.status()["reason"]) == ("done", "")
    finish(core, clock)

    ends = arm.ends
    lift = ends[1][2]  # found from the map, never above its ceiling less the margin
    assert FAR_LIFT_MM - LIFT_TOLERANCE_MM <= lift <= FAR_LIFT_MM
    rounded = [tuple(round(value, 6) for value in end) for end in ends]
    lift = round(lift, 6)
    assert rounded == [
        (0, 300, 100, 20),  # empty, at Travel Height, to above the Pulled-in Point
        (0, 300, lift, 20),  # straight down to the lift height
        (0, 420, lift, 20),  # push-out, at the lift height
        (0, 420, 10, 20),  # straight down into the hole
        (0, 420, lift, 20),  # after the suck: one straight vertical up to the lift height
        (0, 300, lift, 20),  # pull-in, at the lift height
        (0, 300, 100, 20),  # straight up to Travel Height
        (300, 0, 100, 0),  # the Planned Path at Travel Height to the Drop Point
        (250, 50, 100, 5),  # the near gem: above its hole at Travel Height
        (250, 50, 10, 5),  # straight down
        (250, 50, 100, 5),  # straight up to Travel Height
        (300, 0, 100, 0),
        HOME_POSE,
    ]
    assert all(len(arm.paths[i]) == 1 for i in (1, 2, 3, 4, 5, 6, 9, 10))  # straight MovL
    for carry in (arm.paths[7], arm.paths[11]):  # the arcs stay at Travel Height
        assert all(abs(point[2] - 100) < 1e-6 for point in carry)


def test_a_leg_off_the_hole_too_close_over_the_floor_refuses_naming_it(
    clock: Clock, tmp_path: Path
) -> None:
    arm = FollowingArm(pose=(300.0, 0.0, 100.0, 0.0))
    # 20 mm under the far gem's pull-in: the empty push-out (10 mm) passes, carrying (30) does not.
    block = [(float(x), float(y), FAR_LIFT_MM - 20) for x in (-10, 0, 10) for y in (350, 360)]
    core = points_core(arm, clock, tmp_path, CEILING_POINTS, workspace_map=ceiling_map(*block))

    pack(core, [1])

    assert core.status()["reason"].startswith("row 2: pull-in, at lift height: ")
    assert arm.calls == []


def test_pack_asks_the_arms_solver_about_every_point_before_any_motion(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)
    arm.reach_refusal = "unreachable: -1,{},InverseSolution();"

    pack(core, [1])

    assert core.status()["reason"] == "row 2: point unreachable: -1,{},InverseSolution();"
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
    for _ in range(6):  # hover, hole, suck, wait starts, then idle ticks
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
    moves_before = len(arm.ends)

    send(core, type="stop")
    core.tick()
    for _ in range(5):
        clock.now += 1.0
        core.tick()

    assert core.status()["pack"] is None
    assert len(arm.ends) == moves_before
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


@pytest.mark.parametrize(("setting", "capped"), [(80, 50), (100, 50), (40, 40), (10, 10)])
def test_pack_runs_at_most_50_percent_and_the_speed_comes_back(
    arm: FakeArm, clock: Clock, tmp_path: Path, setting: int, capped: int
) -> None:
    core = points_core(arm, clock, tmp_path, speed_percent=setting)

    pack(core, [1])
    finish(core, clock)
    core.tick()

    assert [c for c in arm.calls if c[0] == "set_speed"] == [
        ("set_speed", capped),
        ("set_speed", setting),
    ]


def test_a_speed_command_during_a_pack_stays_at_the_pack_cap(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, speed_percent=10)
    pack(core, [1])

    send(core, type="speed", value=90)
    core.tick()
    assert [c for c in arm.calls if c[0] == "set_speed"][-1] == ("set_speed", 50)

    send(core, type="stop")
    core.tick()
    assert [c for c in arm.calls if c[0] == "set_speed"][-1] == ("set_speed", 90)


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
        shipped_points_all_full(),
        workspace_map=workspace_map,
    )

    send(core, type="pack", gems=list(range(1, 13)), bow=True)
    core.tick()

    assert (core.status()["result"], core.status()["reason"]) == ("done", "")
    assert core.status()["pack"] == {"phase": "gem", "n": 1, "of": 12}


def test_only_the_gems_vertical_legs_are_straight_movl_the_rest_planned_paths(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path)

    pack(core, [1, 2])
    finish(core, clock)

    assert arm.moves == []  # no MovJ arc that could leave the checked region
    assert len(arm.paths) == 9  # per gem: to the hover, down, up, to the drop; then Home
    assert [len(path) for path in arm.paths[1:3] + arm.paths[5:7]] == [1, 1, 1, 1]
    assert arm.ends[-1] == HOME_POSE
    assert not any(c[0] == "move_joints" for c in arm.calls)


def test_the_first_leg_from_the_arms_pose_is_planned_before_any_motion(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    arm.pose = (100.0, 0.0, 50.0, 0.0)  # inside the reach band's inner circle: no path out
    core = TeleopCore(arm, clock, pack_settings=settings(tmp_path))
    (tmp_path / "points.csv").write_text(SMALL_POINTS, "utf-8")

    pack(core, [1])

    reason = core.status()["reason"]
    assert reason.startswith("row 2: first leg, from the arm to above its hole: start (100, 0, 50)")
    assert REASON_OUTSIDE_BAND in reason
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
    for _ in range(6):  # hover, hole, suck, wait starts, then idle ticks
        core.tick()
    legs = len(arm.ends)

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
    assert len(arm.ends) == legs  # no lift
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


@pytest.mark.parametrize("bow", [1.5, [], None, ""])
def test_a_bow_that_is_not_a_bool_an_id_or_a_name_is_a_bad_request(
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


# --- the rabbit bow (#456) ---

BOW_ROWS = (
    "bow,1,Bow 1,320,-60,10,0,0,\n"  # empty: the bow comes from the lowest FULL spot, Bow 2
    "bow,2,Bow 2,320,-100,10,0,1,\n"
    "bow,3,Bow 3,320,-140,10,0,1,\n"
    "standby,,Bow Standby,300,-90,60,10,\n"  # its R is ignored: the arm arrives at the Bow Point's
    "bowpoint,,Bow Point,330,-90,40,20,\n"
    "bin,,Rod Bin,250,150,30,-5,\n"
)
BOW_POINTS = SMALL_POINTS + BOW_ROWS
_PULL = math.hypot(300, 90) / math.hypot(320, -100)  # Bow 2 is farther out than the Drop Point
PULLED_IN = (320 * _PULL, -100 * _PULL, 60, 0)
BOW_PATH = [
    PULLED_IN,  # a Planned Path to Bow 2's pulled-in point, at Travel Height
    (320, -100, 60, 0),  # straight out to above it
    (320, -100, 10, 0),  # straight down onto it
    (320, -100, 60, 0),  # straight up
    PULLED_IN,  # straight back in
    (300, -90, 60, 20),  # a Planned Path to Bow Standby, at the Bow Point's R
    (330, -90, 40, 20),  # straight into the Bow Point
    (300, -90, 60, 20),  # straight back out
    (250, 150, 30, -5),  # a Planned Path to the Rod Bin itself, at its taught R
    HOME_POSE,
]


def ticks_until_waiting(core: TeleopCore) -> None:
    for _ in range(100):  # the clock stands still, so a wait holds the pack
        core.tick()


def test_pack_adds_the_bow_after_the_last_gem(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)

    send(core, type="pack", gems=[1])  # no `bow`: it defaults to true
    core.tick()
    finish(core, clock)

    assert core.status()["result"] == "done"
    assert [tuple(round(v, 6) for v in end) for end in arm.ends[4:]] == [
        tuple(round(v, 6) for v in end) for end in BOW_PATH
    ]
    assert arm.ends[3] == (300, 90, 0, 0)  # the last gem's drop
    straight = [i for i, path in enumerate(arm.paths[4:]) if len(path) == 1]
    assert {1, 2, 3, 4, 6, 7} <= set(straight)  # the MovL legs; 0, 5 and 8 are Planned Paths
    assert 8 not in straight  # the way to the Rod Bin is long
    assert arm.outputs == [
        (SUCK, False), (BLOW, False),  # starts with the pump off
        (BLOW, False), (SUCK, True), (SUCK, False), (BLOW, False),  # gem: suck, off (holding)
        (SUCK, False), (BLOW, True), (SUCK, False), (BLOW, False),  # blow at the Drop Point, off
        (BLOW, False), (SUCK, True), (SUCK, False), (BLOW, False),  # bow: suck, off (holding)
        (SUCK, False), (BLOW, True), (SUCK, False), (BLOW, False),  # blow at the Rod Bin, off
    ]  # fmt: skip
    assert_never_both_on(arm)


def test_bow_false_skips_the_bow(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)

    pack(core, [1])  # bow=False
    finish(core, clock)

    assert arm.ends[-1] == HOME_POSE and len(arm.ends) == 5
    assert "bow,2,Bow 2,320,-100,10,0,1," in (tmp_path / "points.csv").read_text("utf-8")


def test_the_bow_waits_come_from_the_settings(arm: FakeArm, clock: Clock, tmp_path: Path) -> None:
    core = points_core(
        arm,
        clock,
        tmp_path,
        BOW_POINTS,
        pack_options={"suck_wait_ms": 0, "blow_wait_ms": 0, "bow_suck_wait_ms": 1000},
    )
    send(core, type="pack", gems=[1])
    for _ in range(100):
        core.tick()  # gem 1 runs with no waits, until the bow's suck wait
    assert arm.ends[-1] == (320, -100, 10, 0) and arm.outputs[-1] == (SUCK, True)
    clock.now = 0.9
    ticks_until_waiting(core)
    assert arm.outputs[-1] == (SUCK, True)  # still sucking
    clock.now = 1.1
    ticks_until_waiting(core)
    assert arm.ends[-1] == (330, -90, 40, 20)  # sucked 1000 ms, off, lifted, at the Bow Point
    assert arm.outputs[-4:] == [(BLOW, False), (SUCK, True), (SUCK, False), (BLOW, False)]
    before = len(arm.ends)
    clock.now = 1.5
    ticks_until_waiting(core)
    assert len(arm.ends) == before  # the 500 ms bow wait is not over
    clock.now = 1.7
    ticks_until_waiting(core)
    assert arm.ends[-1] == HOME_POSE


def test_the_bow_spot_is_written_empty_when_the_arm_lifts_from_it(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)
    path = tmp_path / "points.csv"
    send(core, type="pack", gems=[1])
    for _ in range(100):  # to the bow's suck wait
        clock.now += 0.5
        core.tick()
        if arm.ends[-1:] == [(320, -100, 10, 0)] and arm.outputs[-1] == (SUCK, True):
            break
    assert "bow,2,Bow 2,320,-100,10,0,1," in path.read_text("utf-8")  # not lifted yet
    finish(core, clock)

    saved = path.read_text("utf-8")
    assert "bow,1,Bow 1,320,-60,10,0,0," in saved  # was empty
    assert "bow,2,Bow 2,320,-100,10,0,0," in saved  # picked
    assert "bow,3,Bow 3,320,-140,10,0,1," in saved  # next in line


def test_status_shows_the_gem_bow_and_rod_phases(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)
    send(core, type="pack", gems=[1])
    core.tick()
    phases = []
    for _ in range(100):
        clock.now += 1.0
        core.tick()
        if core.status()["pack"] is None:
            break
        if (pack_status := core.status()["pack"]) not in phases:
            phases.append(pack_status)
    assert phases == [{"phase": "gem", "n": 1, "of": 1}, {"phase": "bow"}, {"phase": "rod"}]


@pytest.mark.parametrize(
    ("kind", "reason"),
    [
        ("bow", "no full bow spot"),
        ("standby", "needs a standby row"),
        ("bowpoint", "needs a bowpoint row"),
        ("bin", "needs a bin row"),
    ],
)
def test_a_bow_pack_is_refused_before_any_motion_when_a_piece_is_missing(
    arm: FakeArm, clock: Clock, tmp_path: Path, kind: str, reason: str
) -> None:
    rows = BOW_ROWS.splitlines()
    if kind == "bow":
        rows = [row.replace(",1,", ",0,") if row.startswith("bow") else row for row in rows]
    else:
        rows = [row for row in rows if not row.startswith(kind)]
    core = points_core(arm, clock, tmp_path, SMALL_POINTS + "\n".join(rows) + "\n")

    send(core, type="pack", gems=[1])
    core.tick()

    assert core.status()["result"] == "refused"
    assert reason in core.status()["reason"]
    assert arm.calls == []


@pytest.mark.parametrize(("at", "row"), [((300, -90), 9), ((330, -90), 10), ((250, 150), 11)])
def test_a_bow_point_the_solver_refuses_names_its_row(
    arm: FakeArm, clock: Clock, tmp_path: Path, at: tuple[int, int], row: int
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)
    arm.check_reach = lambda x, y, z, r: "no solution" if (x, y) == at else None  # type: ignore[method-assign]

    send(core, type="pack", gems=[1])
    core.tick()

    assert core.status()["result"] == "refused"
    assert core.status()["reason"] == f"row {row}: point no solution"
    assert arm.calls == []


def test_a_bow_leg_that_cannot_run_refuses_the_run_naming_the_row_and_the_leg(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)
    # The solver refuses the middle of the way to the Rod Bin (y 100 to 140), never the ends.
    arm.check_reach = lambda x, y, z, r: "no solution" if 100 < y < 140 else None  # type: ignore[method-assign]

    send(core, type="pack", gems=[1])
    core.tick()

    reason = core.status()["reason"]
    assert reason.startswith("row 11: carrying leg, from bow standby to the rod bin: point ")
    assert reason.endswith("no solution")
    assert arm.calls == []


def test_a_stop_during_the_bow_cancels_at_once_and_the_pump_ends_off(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)
    send(core, type="pack", gems=[1])
    for _ in range(100):
        clock.now += 0.5
        core.tick()
        if core.status()["pack"] == {"phase": "bow"} and arm.outputs[-1] == (SUCK, True):
            break
    assert core.status()["pack"] == {"phase": "bow"}
    moves_before = len(arm.ends)

    send(core, type="stop")
    core.tick()
    for _ in range(5):
        clock.now += 1.0
        core.tick()

    assert core.status()["pack"] is None
    assert len(arm.ends) == moves_before
    assert arm.outputs[-2:] == [(SUCK, False), (BLOW, False)]


def test_the_shipped_points_file_packs_the_bow_in_a_dry_run(clock: Clock, tmp_path: Path) -> None:
    workspace_map = load_workspace_map_or_warn(DEFAULT_WORKSPACE_MAP)
    core = points_core(
        DryRunArm(),
        clock,
        tmp_path,
        shipped_points_all_full(),
        workspace_map=workspace_map,
        dry_run=True,
    )

    send(core, type="pack", gems=[1])
    core.tick()

    assert (core.status()["result"], core.status()["reason"]) == ("done", "")


def bow_map(*raised: tuple[float, float, float]) -> MeasuredWorkspaceMap:
    return maps.build(maps.table() + list(raised))


def test_the_bow_point_lines_need_no_clearance_over_the_floor_but_never_dip_into_it(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    # Bow Point (350, -60, 40) stands 10 mm over a raised floor: under the 50 mm of a carrying leg.
    far_spots = (
        BOW_POINTS.replace(",320,-", ",270,-")
        .replace(  # bow spots clear of the bumps
            "300,-90,60,10", "300,-60,60,10"
        )
        .replace("330,-90,40,20", "350,-60,40,20")
    )
    near_floor = [(float(x), float(y), 30.0) for x in (345, 350, 355) for y in (-65, -60, -55)]
    core = points_core(arm, clock, tmp_path, far_spots, workspace_map=bow_map(*near_floor))
    send(core, type="pack", gems=[1])
    core.tick()
    assert (core.status()["result"], core.status()["reason"]) == ("done", "")

    # A bump between Bow Standby and the Bow Point puts the straight line itself under the floor.
    bump = [(315.0, float(y), 58.0) for y in (-65, -60, -55)]
    arm2 = FakeArm(pose=(300.0, 0.0, 50.0, 0.0))
    core = points_core(arm2, clock, tmp_path, far_spots, workspace_map=bow_map(*bump))
    send(core, type="pack", gems=[1])
    core.tick()
    assert core.status()["reason"].startswith("row 10: line, from bow standby to the bow point: ")
    assert arm2.calls == []


BOW_1_FULL = BOW_POINTS.replace("bow,1,Bow 1,320,-60,10,0,0,", "bow,1,Bow 1,320,-60,10,0,1,")


@pytest.mark.parametrize("bow", [2, "Bow 2", 3, "Bow 3"])
def test_the_bow_message_can_name_the_spot_and_only_it_is_picked(
    arm: FakeArm, clock: Clock, tmp_path: Path, bow: object
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_1_FULL)
    y = {2: -100, "Bow 2": -100, 3: -140, "Bow 3": -140}[bow]  # type: ignore[index]

    send(core, type="pack", gems=[1], bow=bow)
    core.tick()
    finish(core, clock)

    assert core.status()["result"] == "done"
    assert any(end[:3] == (320, y, 10) for end in arm.ends)
    saved = (tmp_path / "points.csv").read_text("utf-8")
    assert "bow,1,Bow 1,320,-60,10,0,1," in saved  # the lowest full spot was not taken
    assert f"{y},10,0,0," in saved  # the named one is empty now


@pytest.mark.parametrize(
    ("bow", "reason"),
    [
        (9, "unknown bow 9"),
        ("true", "unknown bow 'true'"),
        ("False", "unknown bow 'False'"),
        ("Nope", "unknown bow 'Nope'"),
        (1, "bow 1 (row 6) is empty"),
        ("Bow 1", "bow 'Bow 1' (row 6) is empty"),
    ],
)
def test_a_named_bow_that_is_unknown_or_empty_is_refused_with_no_motion(
    arm: FakeArm, clock: Clock, tmp_path: Path, bow: object, reason: str
) -> None:
    core = points_core(arm, clock, tmp_path, BOW_POINTS)  # Bow 1 is empty, 2 and 3 are full

    send(core, type="pack", gems=[1], bow=bow)
    core.tick()

    assert core.status()["result"] == "refused"
    assert reason in core.status()["reason"]
    assert arm.calls == []


def test_a_refusal_on_the_way_to_a_bow_spot_says_bow_spot_never_hole(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    near = BOW_POINTS.replace(",320,-", ",250,-")  # nearer than the Drop Point: no pulled-in point
    core = points_core(arm, clock, tmp_path, near)
    # The solver refuses the middle of the way from the Drop Point (y 90) to Bow 2 (y -100).
    arm.check_reach = lambda x, y, z, r: "no solution" if -80 < y < -60 else None  # type: ignore[method-assign]

    send(core, type="pack", gems=[1])
    core.tick()

    reason = core.status()["reason"]
    assert reason.startswith("row 7: leg from the drop point to ")
    assert "bow spot" in reason and "hole" not in reason
    assert arm.calls == []


def test_a_rod_bin_taught_too_high_for_a_hover_still_plans_but_the_point_itself_is_checked(
    arm: FakeArm, clock: Clock, tmp_path: Path
) -> None:
    high = BOW_POINTS.replace(",320,-", ",270,-").replace(
        "bin,,Rod Bin,250,150,30,-5", f"bin,,Rod Bin,250,150,{Z_MAX_MM - 10},-5"
    )
    core = points_core(
        arm, clock, tmp_path, high, workspace_map=maps.build(maps.table())
    )  # +50 mm: over Z_MAX
    for bow in (False, True):
        send(core, type="pack", gems=[1], bow=bow)
        core.tick()
        finish(core, clock)
        assert (core.status()["result"], core.status()["reason"]) == ("done", "")
        (tmp_path / "points.csv").write_text(high, "utf-8")  # the bow emptied Bow 2

    too_high = high.replace(f"{Z_MAX_MM - 10}", f"{Z_MAX_MM + 10}")
    core = points_core(arm, clock, tmp_path, too_high, workspace_map=maps.build(maps.table()))
    send(core, type="pack", gems=[1], bow=False)
    core.tick()
    assert core.status()["reason"].startswith("row 11: point ")
