"""Teach mode (ADR-0041): the key handler against the FakeArm, asserting file and messages."""

import logging
from collections.abc import Callable
from pathlib import Path

import pytest

from hub.teleop.__main__ import main, shut_down
from hub.teleop.core import RobotError
from hub.teleop.pack import Pose, load_points
from hub.teleop.teach import POINT_NAMES, Teacher, handle_key
from hub.teleop.workspace_map import REASON_BELOW_FLOOR, REASON_OUTSIDE_EDGE
from tests.test_record_map import SeqArm
from tests.test_teleop_core import FakeArm

STEADY = (300.0, 50.0, 12.0, 5.0)


def teacher(
    arm: FakeArm,
    tmp_path: Path,
    only: str | None = None,
    refusal: Callable[[Pose], str | None] | None = None,
) -> Teacher:
    return Teacher(
        arm,
        tmp_path / "points.csv",
        refusal or (lambda pose: None),
        only=only,
        sleep=lambda s: None,
    )


def rows(tmp_path: Path) -> list[list[str]]:
    lines = (tmp_path / "points.csv").read_text("utf-8").splitlines()
    return [line.split(",") for line in lines[1:]]


def test_a_mark_saves_the_mean_with_r_and_defaults_then_says_what_is_next(tmp_path: Path) -> None:
    xs = [300.0, 300.1, 300.2, 300.1, 300.1]
    arm = SeqArm([(x, 50.0, 12.0, 5.0) for x in xs])
    t = teacher(arm, tmp_path)
    assert t.prompt() == "next: gem 1"
    message = handle_key(t, " ")
    assert rows(tmp_path) == [["gem", "1", "Ruby Round", "300.1", "50.0", "12.0", "5.0", "1"]]
    assert "gem 1" in message and message.endswith("next: gem 2")


def test_unsteady_readings_save_nothing_and_stay_on_the_point(tmp_path: Path) -> None:
    arm = SeqArm([(300.0 + i * 0.2, 50.0, 12.0, 0.0) for i in range(5)])
    t = teacher(arm, tmp_path)
    message = handle_key(t, " ")
    assert "hold still" in message
    assert not (tmp_path / "points.csv").exists()
    assert t.prompt() == "next: gem 1"


def test_the_whole_order_with_default_names_loads_back_through_pack(tmp_path: Path) -> None:
    t = teacher(FakeArm(STEADY), tmp_path)
    last = ""
    for _ in range(len(POINT_NAMES)):
        last = handle_key(t, " ")
    assert "all points taught" in last and t.is_done
    points = load_points(tmp_path / "points.csv")
    assert [p.kind for p in points] == ["gem"] * 12 + ["bow"] * 4 + [
        "drop",
        "standby",
        "bowpoint",
        "bin",
    ]
    assert points[6].name == "Diamond Round" and points[11].name == "Topaz Oval"
    assert [p.name for p in points[12:]] == [
        "Bow 1",
        "Bow 2",
        "Bow 3",
        "Bow 4",
        "Drop Point",
        "Bow Standby",
        "Bow Point",
        "Rod Bin",
    ]
    assert all(p.full for p in points[:16])


def test_teaching_again_keeps_name_full_and_every_other_row_as_written(tmp_path: Path) -> None:
    (tmp_path / "points.csv").write_bytes(
        b"\xef\xbb\xbfkind,id,name,x,y,z,r,full,note\r\n"
        b"gem,1,Mine,1,2,3,0,0,keep\r\n"
        b"gem,2,Other,4,5,6,0,1,me\r\n"
        b"drop,,Drop Point,7,8,9,0,,\r\n"
    )
    t = teacher(FakeArm(STEADY), tmp_path, only="gem1")
    handle_key(t, " ")
    assert (tmp_path / "points.csv").read_bytes() == (
        b"\xef\xbb\xbfkind,id,name,x,y,z,r,full,note\r\n"
        b"gem,1,Mine,300.0,50.0,12.0,5.0,0,keep\r\n"
        b"gem,2,Other,4,5,6,0,1,me\r\n"
        b"drop,,Drop Point,7,8,9,0,,\r\n"
    )


def test_teaching_one_point_stops_after_it_and_after_a_skip(tmp_path: Path) -> None:
    t = teacher(FakeArm(STEADY), tmp_path, only="bowpoint")
    assert t.prompt() == "next: bow point"
    assert "taught" in handle_key(t, " ") and t.is_done
    assert rows(tmp_path)[0][:3] == ["bowpoint", "", "Bow Point"]
    skipper = teacher(FakeArm(STEADY), tmp_path, only="drop")
    handle_key(skipper, "s")
    assert skipper.is_done


def test_skip_back_and_quit(tmp_path: Path) -> None:
    t = teacher(FakeArm(STEADY), tmp_path)
    assert handle_key(t, "s") == "skipped gem 1; next: gem 2"
    assert handle_key(t, "b") == "back; next: gem 1"
    assert "first point" in handle_key(t, "B")  # nothing before the first point
    handle_key(t, "s")
    handle_key(t, " ")  # gem 2 saved
    assert not t.is_done
    assert "quit" in handle_key(t, "q") and t.is_done
    assert [r[1] for r in rows(tmp_path)] == ["2"]


def test_back_and_mark_replaces_the_row_not_a_second_one(tmp_path: Path) -> None:
    t = teacher(FakeArm(STEADY), tmp_path)
    handle_key(t, " ")
    handle_key(t, "b")
    handle_key(t, " ")
    assert len(rows(tmp_path)) == 1


def test_a_refused_mark_is_saved_with_a_warning(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    t = teacher(FakeArm(STEADY), tmp_path, refusal=lambda pose: REASON_OUTSIDE_EDGE)
    with caplog.at_level(logging.WARNING, logger="hub.teleop"):
        message = handle_key(t, " ")
    assert len(rows(tmp_path)) == 1
    assert "WARNING" in message and REASON_OUTSIDE_EDGE in message and "pack will refuse" in message
    assert "Workspace Map" not in message
    assert "outside Reach Edge" in caplog.text


def test_below_the_floor_surface_adds_the_adr_0041_hint(tmp_path: Path) -> None:
    t = teacher(FakeArm(STEADY), tmp_path, refusal=lambda pose: REASON_BELOW_FLOOR)
    message = handle_key(t, " ")
    assert len(rows(tmp_path)) == 1
    assert REASON_BELOW_FLOOR in message
    assert "record that area of the Workspace Map again" in message
    assert "floor point" in message


def test_the_check_gets_the_mean_pose(tmp_path: Path) -> None:
    seen: list[tuple[float, ...]] = []
    t = teacher(FakeArm(STEADY), tmp_path, refusal=lambda pose: seen.append(pose))
    handle_key(t, " ")
    assert seen == [STEADY]


def test_d_toggles_drag(tmp_path: Path) -> None:
    arm = FakeArm(STEADY)
    t = teacher(arm, tmp_path)
    assert "drag on" in handle_key(t, "d")
    assert arm.mode == "drag" and ("start_drag",) in arm.calls
    assert handle_key(t, "d") == "drag off"


def test_a_file_that_cannot_be_saved_is_reported(tmp_path: Path) -> None:
    (tmp_path / "points.csv").mkdir()
    message = handle_key(teacher(FakeArm(STEADY), tmp_path), " ")
    assert "not saved" in message


def test_unrelated_keys_do_nothing(tmp_path: Path) -> None:
    assert handle_key(teacher(FakeArm(STEADY), tmp_path), "x") is None


def test_the_teach_flag_rejects_an_unknown_point_and_record_map(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    with pytest.raises(SystemExit):
        main(["--dry-run", "--teach", "gem13"])
    err = capsys.readouterr().err
    assert "gem13" in err and "gem1" in err and "bowpoint" in err
    with pytest.raises(SystemExit):
        main(["--dry-run", "--teach", "--record-map", str(tmp_path / "m.json")])
    assert "--record-map" in capsys.readouterr().err


def test_a_mark_on_top_of_another_point_is_saved_with_a_warning(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    t = teacher(FakeArm(STEADY), tmp_path)
    assert "same place" not in handle_key(t, " ")  # gem 1
    with caplog.at_level(logging.WARNING, logger="hub.teleop"):
        message = handle_key(t, " ")  # gem 2, the arm never moved
    assert "WARNING: same place as gem 1 (0.0 mm away); did the arm move?" in message
    assert "same place as gem 1" in caplog.text
    assert len(rows(tmp_path)) == 2  # still saved


def test_a_mark_just_outside_2_mm_gets_no_warning(tmp_path: Path) -> None:
    arm = SeqArm([STEADY] * 5 + [(302.5, 50.0, 12.0, 5.0)] * 5)
    t = teacher(arm, tmp_path)
    handle_key(t, " ")
    assert "same place" not in handle_key(t, " ")


def test_teaching_a_point_again_is_not_compared_with_its_own_old_row(tmp_path: Path) -> None:
    t = teacher(FakeArm(STEADY), tmp_path, only="gem1")
    handle_key(t, " ")
    again = teacher(FakeArm(STEADY), tmp_path, only="gem1")
    assert "same place" not in handle_key(again, " ")


class DragStuckArm(FakeArm):
    def stop_drag(self) -> None:
        self.calls.append(("stop_drag",))
        raise RobotError("StopDrag refused")


def test_shutting_down_in_drag_mode_stops_drag_before_the_disable() -> None:
    arm = FakeArm(STEADY)
    arm.mode = "drag"
    shut_down(arm, conveyor_do=2, suck_do=9, blow_do=10)
    names = [call[0] for call in arm.calls]
    assert names.index("stop_drag") < names.index("disable")
    assert ("set_digital_output", 2, False) in arm.calls


def test_a_drag_stop_that_fails_still_disables(caplog: pytest.LogCaptureFixture) -> None:
    arm = DragStuckArm(STEADY)
    arm.mode = "drag"
    with caplog.at_level(logging.WARNING, logger="hub.teleop"):
        shut_down(arm, conveyor_do=2, suck_do=9, blow_do=10)
    assert ("disable",) in arm.calls and ("set_digital_output", 9, False) in arm.calls
    assert "StopDrag refused" in caplog.text


def test_shutting_down_out_of_drag_mode_does_not_stop_drag() -> None:
    arm = FakeArm(STEADY)
    shut_down(arm, conveyor_do=2, suck_do=9, blow_do=10)
    assert ("stop_drag",) not in arm.calls and ("disable",) in arm.calls
