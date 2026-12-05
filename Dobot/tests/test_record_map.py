import json
import logging
from collections.abc import Sequence
from pathlib import Path

import pytest

from hub.teleop.record_map import MapRecorder, handle_key
from hub.teleop.workspace_map import WorkspaceMapError, load_map_file, save_map_file
from tests import maps
from tests.test_teleop_core import FakeArm

STEADY = (300.0, 50.0, 12.0, 0.0)


class SeqArm(FakeArm):
    """Returns the queued poses in turn, then the last one."""

    def __init__(self, poses: list[tuple[float, ...]]) -> None:
        super().__init__()
        self.queue = list(poses)

    def get_pose(self) -> Sequence[float] | None:
        return self.queue.pop(0) if len(self.queue) > 1 else self.queue[0]


def recorder(arm: FakeArm, tmp_path: Path) -> MapRecorder:
    return MapRecorder(arm, tmp_path / "map.json", sleep=lambda s: None, now=lambda: "T")


def test_steady_floor_mark_is_kept_and_saved(tmp_path: Path) -> None:
    rec = recorder(FakeArm(STEADY), tmp_path)
    message = rec.mark_floor()
    saved = load_map_file(tmp_path / "map.json")
    assert saved.floor == ((300.0, 50.0, 12.0),)
    assert saved.edge == ()
    assert saved.r_deg == 0.0
    assert (saved.cell_mm, saved.margin_mm, saved.unmeasured_mm) == (5, 20, 30)
    assert saved.recorded == "T"
    assert "1 floor, 0 edge" in message


def test_marks_and_undo_keep_a_version_2_file_and_its_ceiling(tmp_path: Path) -> None:
    ceiling = ((188.0, 41.0), (190.0, 60.0))
    save_map_file(tmp_path / "map.json", maps.map_file([], edge=(), ceiling=ceiling))
    rec = recorder(FakeArm(STEADY), tmp_path)
    rec.mark_floor()
    rec.mark_edge()
    rec.undo()
    saved = load_map_file(tmp_path / "map.json")
    assert (saved.version, saved.ceiling) == (2, ceiling)
    assert (len(saved.floor), len(saved.edge)) == (1, 0)


def test_a_new_file_is_version_1_with_no_ceiling(tmp_path: Path) -> None:
    recorder(FakeArm(STEADY), tmp_path).mark_floor()
    saved = load_map_file(tmp_path / "map.json")
    assert (saved.version, saved.ceiling) == (1, ())


def test_kept_point_is_the_mean(tmp_path: Path) -> None:
    xs = [300.0, 300.1, 300.2, 300.1, 300.1]
    arm = SeqArm([(x, 50.0, 12.0, 0.0) for x in xs])
    recorder(arm, tmp_path).mark_floor()
    assert load_map_file(tmp_path / "map.json").floor[0][0] == pytest.approx(300.1)


def test_unsteady_readings_are_rejected(tmp_path: Path) -> None:
    arm = SeqArm([(300.0 + i * 0.2, 50.0, 12.0, 0.0) for i in range(5)])  # 0.8 mm spread
    message = recorder(arm, tmp_path).mark_floor()
    assert "hold still" in message
    assert not (tmp_path / "map.json").exists()


def test_edge_and_floor_go_to_their_own_lists(tmp_path: Path) -> None:
    rec = recorder(FakeArm(STEADY), tmp_path)
    rec.mark_edge()
    rec.mark_floor()
    saved = load_map_file(tmp_path / "map.json")
    assert saved.edge == ((300.0, 50.0),)
    assert saved.floor == ((300.0, 50.0, 12.0),)


def test_undo_removes_the_latest_point_of_either_kind(tmp_path: Path) -> None:
    rec = recorder(FakeArm(STEADY), tmp_path)
    rec.mark_floor()
    rec.mark_edge()
    assert "edge" in rec.undo()
    saved = load_map_file(tmp_path / "map.json")
    assert (len(saved.floor), len(saved.edge)) == (1, 0)
    rec.undo()
    assert load_map_file(tmp_path / "map.json").floor == ()
    assert rec.undo() == "nothing to undo"


def test_starting_on_an_existing_file_keeps_its_points(tmp_path: Path) -> None:
    recorder(FakeArm(STEADY), tmp_path).mark_floor()
    second = recorder(FakeArm((310.0, 40.0, 12.0, 0.0)), tmp_path)
    second.mark_edge()
    saved = load_map_file(tmp_path / "map.json")
    assert len(saved.floor) == 1 and len(saved.edge) == 1
    second.undo()  # latest is the edge; the loaded floor point is still there
    assert len(load_map_file(tmp_path / "map.json").floor) == 1


def test_bad_existing_file_raises(tmp_path: Path) -> None:
    (tmp_path / "map.json").write_text("{", "utf-8")
    with pytest.raises(WorkspaceMapError):
        recorder(FakeArm(STEADY), tmp_path)


def test_a_mark_the_arms_solver_refuses_is_kept_and_flagged(
    tmp_path: Path, caplog: pytest.LogCaptureFixture
) -> None:
    arm = FakeArm((300.0, 0.0, 12.0, 0.0))
    arm.reach_refusal = "(300, 0, 12, 0) is unreachable: -1,{},InverseSolution();"
    rec = recorder(arm, tmp_path)
    with caplog.at_level(logging.WARNING, logger="hub.teleop"):
        message = rec.mark_floor()
    assert "the arm's solver refuses it" in message and "unreachable" in message
    assert "solver refuses" in caplog.text
    assert len(load_map_file(tmp_path / "map.json").floor) == 1


@pytest.mark.parametrize("x", [100.0, 420.0])
def test_a_mark_outside_the_old_reach_band_is_not_flagged(tmp_path: Path, x: float) -> None:
    message = recorder(FakeArm((x, 0.0, 12.0, 0.0)), tmp_path).mark_edge()
    assert "[" not in message and "band" not in message


def test_with_the_solver_check_off_a_mark_says_it_was_not_asked(tmp_path: Path) -> None:
    arm = FakeArm(STEADY)
    arm.is_reach_checked = False
    arm.reach_refusal = "would refuse"  # never asked
    message = recorder(arm, tmp_path).mark_floor()
    assert "[solver not asked: InverseSolution check off]" in message
    assert "refuses" not in message


def test_a_mark_that_finds_the_firmware_lacks_the_solver_says_so(tmp_path: Path) -> None:
    arm = FakeArm(STEADY)

    def lacks(*_: float) -> str | None:
        arm.is_reach_checked = False  # what MG400Arm does on "command not supported"
        return None

    arm.check_reach = lacks  # type: ignore[method-assign]
    message = recorder(arm, tmp_path).mark_floor()
    assert "[solver not asked: this firmware has no InverseSolution()]" in message
    assert len(load_map_file(tmp_path / "map.json").floor) == 1


def test_a_failed_solver_question_keeps_the_mark_and_says_so(tmp_path: Path) -> None:
    arm = FakeArm(STEADY)

    def boom(*_: float) -> str | None:
        raise OSError("link down")

    arm.check_reach = boom  # type: ignore[method-assign]
    message = recorder(arm, tmp_path).mark_floor()
    assert "solver not asked: link down" in message
    assert len(load_map_file(tmp_path / "map.json").floor) == 1


def test_a_mark_at_another_r_is_kept(tmp_path: Path) -> None:
    # R follows the arm as it swings around the base (148 deg between two marks on the real
    # arm), and the map is of the flange point, which R does not move: R is not checked.
    arm = FakeArm(STEADY)
    rec = recorder(arm, tmp_path)
    rec.mark_floor()
    arm.pose = (300.0, 60.0, 12.0, 119.3)
    assert "rejected" not in rec.mark_floor()
    saved = load_map_file(tmp_path / "map.json")
    assert len(saved.floor) == 2
    assert saved.r_deg == 0.0  # the first mark's R, kept for reference


def test_no_pose_is_rejected(tmp_path: Path) -> None:
    assert "no pose" in recorder(FakeArm(None), tmp_path).mark_floor()


def test_drag_toggles(tmp_path: Path) -> None:
    arm = FakeArm(STEADY)
    rec = recorder(arm, tmp_path)
    rec.toggle_drag()
    assert arm.mode == "drag"
    rec.toggle_drag()
    assert arm.mode == "enabled"


def test_keys_call_the_recorder(tmp_path: Path) -> None:
    arm = FakeArm(STEADY)
    rec = recorder(arm, tmp_path)
    assert handle_key(rec, "x") is None
    handle_key(rec, " ")
    handle_key(rec, "E")
    assert rec.counts == (1, 1)
    handle_key(rec, "u")
    assert rec.counts == (1, 0)
    handle_key(rec, "d")
    assert arm.mode == "drag"
    assert json.loads((tmp_path / "map.json").read_text("utf-8"))["version"] == 1


def test_a_failed_save_keeps_the_point_out_and_says_so(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    rec = recorder(FakeArm(STEADY), tmp_path)
    rec.mark_floor()

    def boom(*_: object) -> None:
        raise OSError("disk full")

    monkeypatch.setattr("hub.teleop.record_map.save_map_file", boom)
    message = rec.mark_floor()
    undo_message = rec.undo()

    assert "not saved" in message and "disk full" in message
    assert "not saved" in undo_message
    assert rec.counts == (1, 0)  # the memory matches the file
    monkeypatch.undo()
    assert rec.undo().startswith("undid last floor point")
    assert load_map_file(tmp_path / "map.json").floor == ()


def test_floor_mark_prints_the_nearest_next_point(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    rec = recorder(SeqArm([STEADY]), tmp_path)
    assert "next:" not in rec.mark_floor()  # no Reach Edge yet
    edge = [[250, -100], [350, -100], [350, 100], [250, 100]]
    path.write_text(json.dumps({**json.loads(path.read_text()), "edge": edge}))
    rec = recorder(SeqArm([STEADY]), tmp_path)
    message = rec.mark_floor()
    assert "| next: x=" in message and " left)" in message
    assert "next:" not in rec.mark_edge()
