import csv
import math
from pathlib import Path
from typing import Any

import pytest

from hub.teleop import sweep
from hub.teleop.core import Z_MAX_MM
from hub.teleop.sweep import KIND_POINT, KIND_SKIPPED, KIND_TRANSIT, Step
from hub.teleop.workspace_map import WorkspaceMapError, save_map_file
from tests import maps

# Floor 10 mm high over x 100-270, y -70-70; the edge is a box 150-260 x -60-60, so the
# distance from the base runs 150 to about 266.8. The Bridge keeps EDGE_INSET_MM inside it.
FLOOR = [(float(x), float(y), 10.0) for x in range(100, 271, 10) for y in range(-70, 71, 10)]
EDGE = ((150.0, -60.0), (260.0, -60.0), (260.0, 60.0), (150.0, 60.0))
FARTHEST_MM = math.hypot(260.0, 60.0)


TRANSIT_Z_MM = 100.0  # between the floor (10) + hover and Z_MAX (150)


def small_plan() -> list[Step]:
    return sweep.plan_sweep(maps.map_file(FLOOR, edge=EDGE), TRANSIT_Z_MM)


def points(steps: list[Step]) -> list[Step]:
    return [step for step in steps if step.kind == KIND_POINT]


def row_reaches() -> list[float]:
    rows: dict[int, set[float]] = {}
    for step in small_plan():
        rows.setdefault(step.row, set()).add(round(step.reach_mm, 6))
    assert all(len(reaches) == 1 for reaches in rows.values())
    return [next(iter(reaches)) for _, reaches in sorted(rows.items())]


def test_rows_are_arcs_at_most_50_mm_apart_from_the_nearest_to_the_farthest_reach() -> None:
    reaches = row_reaches()
    assert reaches[0] == pytest.approx(150.0, abs=sweep.ROW_INSET_MM + 1.0)
    assert reaches[-1] == pytest.approx(FARTHEST_MM, abs=sweep.ROW_INSET_MM + 1.0)
    gaps = [far - near for near, far in zip(reaches, reaches[1:], strict=False)]
    assert gaps and all(0.0 < gap <= 50.0 + 1e-9 for gap in gaps)
    assert gaps == pytest.approx([gaps[0]] * len(gaps))  # evenly spaced
    for step in small_plan():
        assert math.isclose(math.hypot(step.x_mm, step.y_mm), step.reach_mm, abs_tol=1e-6)


def test_points_are_at_most_20_mm_apart_along_a_row() -> None:
    row = [step for step in small_plan() if step.row == 1]
    gaps = [
        math.dist((before.x_mm, before.y_mm), (after.x_mm, after.y_mm))
        for before, after in zip(row, row[1:], strict=False)
    ]
    assert all(10.0 < gap <= 20.0 + 1e-9 for gap in gaps)


def test_alternate_rows_run_the_other_way() -> None:
    plan = small_plan()
    angle = {
        index: [math.atan2(step.y_mm, step.x_mm) for step in plan if step.row == index]
        for index in (0, 1, 2)
    }
    assert angle[0] == sorted(angle[0])
    assert angle[1] == sorted(angle[1], reverse=True)
    assert angle[2] == sorted(angle[2])


def test_points_outside_the_edge_are_skipped_not_sent() -> None:
    plan = small_plan()
    skipped = [step for step in plan if step.kind == KIND_SKIPPED]
    assert skipped and all(step.reason == "outside Reach Edge" for step in skipped)
    for step in points(plan):  # EDGE_INSET_MM inside the edge
        assert 160.0 <= step.x_mm <= 250.0 and abs(step.y_mm) <= 50.0


def test_a_transit_height_above_the_reach_ceiling_is_skipped_in_the_plan() -> None:
    # The ceiling allows the transit height up to 200 mm from the base, not beyond.
    ceiling = [(float(band), 200.0 if band < 200 else 80.0) for band in range(140, 280, 2)]
    plan = sweep.plan_sweep(maps.map_file(FLOOR, edge=EDGE, ceiling=ceiling), TRANSIT_Z_MM)
    assert points(plan) and all(step.reach_mm < 200.0 for step in points(plan))
    assert "above Reach Ceiling" in {step.reason for step in plan if step.reach_mm >= 200.0}


def test_floor_far_from_any_point_is_filled_so_it_is_swept_not_skipped() -> None:
    # ADR-0039: inside the Reach Edge the map fills unmeasured floor from the points around it.
    far = [(1000.0, 0.0, 0.0), (1010.0, 0.0, 0.0), (1000.0, 10.0, 0.0)]
    plan = sweep.plan_sweep(maps.map_file(far, edge=EDGE), TRANSIT_Z_MM)
    assert points(plan) and "unmeasured" not in {step.reason for step in plan}
    assert all(step.z_mm == sweep.HOVER_MM for step in points(plan))


def test_z_is_25_mm_above_the_floor_surface_from_the_map() -> None:
    content = maps.map_file(FLOOR, edge=EDGE)
    workspace_map = maps.build(FLOOR, edge=EDGE)
    for step in points(sweep.plan_sweep(content, TRANSIT_Z_MM)):
        floor_mm = workspace_map.floor_height(step.x_mm, step.y_mm)
        assert floor_mm is not None and step.z_mm == floor_mm + sweep.HOVER_MM
    assert points(small_plan())[0].z_mm == 35.0  # floor 10 mm + 25 mm hover


def test_the_first_point_and_every_new_row_arrive_from_the_transit_height() -> None:
    pts = points(small_plan())
    assert pts[0].is_via_transit
    for before, after in zip(pts, pts[1:], strict=False):
        if after.row != before.row:
            assert after.is_via_transit


def test_a_single_skipped_point_between_two_sent_points_means_a_transit(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    class HoleMap(sweep.MeasuredWorkspaceMap):  # the map no longer leaves unmeasured holes
        def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
            if abs(y_mm) < 15 and 160 < x_mm < 240:
                return "above Reach Ceiling"
            return super().check(x_mm, y_mm, z_mm, r_deg)

    monkeypatch.setattr(sweep, "MeasuredWorkspaceMap", HoleMap)
    plan = sweep.plan_sweep(maps.map_file(FLOOR, edge=EDGE), TRANSIT_Z_MM)
    found = 0
    for index, step in enumerate(plan[1:-1], start=1):
        before, after = plan[index - 1], plan[index + 1]
        if step.reason == "above Reach Ceiling" and before.kind == after.kind == KIND_POINT:
            assert before.row == after.row and after.is_via_transit  # one skipped: up and over
            found += 1
    assert found
    low = [step for step in plan if step.kind == KIND_POINT and not step.is_via_transit]
    assert low  # neighbours with nothing skipped between them stay low


def test_limit_counts_points() -> None:
    limited = sweep.limit_plan(small_plan(), 3)
    assert len(points(limited)) == 3
    assert limited[-1].kind == KIND_POINT
    assert len(sweep.limit_plan(small_plan(), 10_000)) == len(small_plan())


class FakeBridge:
    """A Link that behaves like the Bridge: one result kept in Robot Status, no sequence id."""

    def __init__(
        self,
        refuse: dict[int, str] | None = None,
        alarm: dict[str, Any] | None = None,
        alarm_after: int | None = None,
        silent_at: int | None = None,
        refuse_at: set[tuple[float, float]] | None = None,
        pose: tuple[float, ...] = (300.0, 0.0, 50.0, 0.0),
    ) -> None:
        self.sent: list[dict[str, Any]] = []
        self.now = 0.0
        self.pose = pose
        self.result = ("", "", "")
        self.refuse = refuse or {}
        self.refuse_at = refuse_at or set()
        self.alarm, self.alarm_after, self.silent_at = alarm or {}, alarm_after, silent_at
        self.moves = 0

    def send(self, message: dict[str, Any]) -> None:
        self.sent.append(message)
        if message["type"] == "move_to":
            index = self.moves
            self.moves += 1
            if index == self.silent_at:
                return
            if (
                index in self.refuse
                or (message["x"], message["y"]) in self.refuse_at
                and message["z"] != TRANSIT_Z_MM
            ):
                self.result = ("move_to", "refused", self.refuse.get(index, "solver"))
            else:
                self.pose = (message["x"], message["y"], message["z"], message["r"])
                self.result = ("move_to", "done", "")
        elif message["type"] == "release":
            self.result = ("release", "done", "")

    def receive(self, timeout_s: float) -> dict[str, Any] | None:
        self.now += timeout_s
        status = {
            "type": "status",
            "mode": "enabled",
            "error_id": 0,
            "stop_latched": False,
            "x": self.pose[0],
            "y": self.pose[1],
            "z": self.pose[2],
            "r": self.pose[3],
            "last_command": self.result[0],
            "result": self.result[1],
            "reason": self.result[2],
        }
        if self.alarm_after is not None and self.moves > self.alarm_after:
            status.update(self.alarm)
        return status

    def drain(self) -> None:
        pass


def run(bridge: FakeBridge, steps: list[Step], **kwargs: float) -> tuple[list[sweep.Record], str]:
    return sweep.run_sweep(
        bridge, steps, 0.0, transit_z_mm=TRANSIT_Z_MM, clock=lambda: bridge.now, **kwargs
    )


def sent_moves(bridge: FakeBridge) -> list[tuple[float, float, float]]:
    return [(move["x"], move["y"], move["z"]) for move in bridge.sent if move["type"] == "move_to"]


def types(bridge: FakeBridge) -> list[str]:
    return [move["type"] for move in bridge.sent]


def test_the_first_move_goes_up_at_the_reported_pose_then_across_then_down() -> None:
    bridge = FakeBridge(pose=(300.0, 40.0, 50.0, 0.0))
    steps = sweep.limit_plan(small_plan(), 2)
    first = points(steps)[0]
    records, ended = run(bridge, steps)
    assert ended == ""
    moves = sent_moves(bridge)
    assert moves[0] == (300.0, 40.0, TRANSIT_Z_MM)
    assert moves[1] == (first.x_mm, first.y_mm, TRANSIT_Z_MM)
    assert moves[2] == (first.x_mm, first.y_mm, first.z_mm)
    sent = [record for record in records if record.step.kind != KIND_SKIPPED]
    assert [record.step.kind for record in sent[:3]] == [KIND_TRANSIT, KIND_TRANSIT, KIND_POINT]


def test_no_usable_pose_in_the_first_status_aborts_instead_of_guessing() -> None:
    class NoPose(FakeBridge):
        def receive(self, timeout_s: float) -> dict[str, Any] | None:
            status = super().receive(timeout_s)
            assert status is not None
            status["x"] = None
            return status

    bridge = NoPose()
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 3), move_timeout_s=1.0)
    assert "no answer" in ended
    assert "move_to" not in types(bridge)
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_every_move_is_sent_in_order_and_waits_for_its_result() -> None:
    bridge = FakeBridge()
    steps = sweep.limit_plan(small_plan(), 5)
    records, ended = run(bridge, steps)
    assert ended == ""
    done = [record for record in records if record.result == "done"]
    assert [record.step.kind for record in done].count(KIND_POINT) == 5
    sent = sent_moves(bridge)
    assert sent == [
        (record.step.x_mm, record.step.y_mm, record.step.z_mm)
        for record in records
        if record.result == "done"
    ]
    assert all(move["r"] == 0.0 for move in bridge.sent if move["type"] == "move_to")


def test_a_move_that_never_answers_times_out_and_stops() -> None:
    # The Bridge keeps the old "done"; its pose is not the target, so it is not this move'step.
    bridge = FakeBridge(silent_at=2)
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 5), move_timeout_s=1.0)
    assert "no answer" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_a_refused_point_is_logged_with_its_reason_and_the_sweep_goes_on() -> None:
    bridge = FakeBridge(refuse={2: "solver: no solution"})  # moves 0, 1 are the transit
    records, ended = run(bridge, sweep.limit_plan(small_plan(), 4))
    assert ended == ""
    refused = [record for record in records if record.result == "refused"]
    assert [(record.step.kind, record.reason) for record in refused] == [
        (KIND_POINT, "solver: no solution")
    ]
    assert [record.result for record in records if record.step.kind == KIND_POINT].count(
        "done"
    ) == 3


def test_after_a_refusal_the_next_move_is_up_at_the_reported_pose_not_a_low_move() -> None:
    steps = sweep.limit_plan(small_plan(), 6)
    pts = points(steps)
    # two neighbours on one row, both refused; the third point would otherwise be a low move
    index = next(
        first
        for first in range(1, 4)
        if not any(pts[first + offset].is_via_transit for offset in range(3))
    )
    bridge = FakeBridge(
        refuse_at={(pts[index].x_mm, pts[index].y_mm), (pts[index + 1].x_mm, pts[index + 1].y_mm)}
    )
    records, ended = run(bridge, steps)
    assert ended == ""
    results = [record.result for record in records if record.step.kind == KIND_POINT]
    assert results[index : index + 2] == ["refused"] * 2
    moves = sent_moves(bridge)
    # The arm stayed on pts[index - 1] after the first refusal; after the second it is above
    # pts[index + 1] (the transit's across move put it there).
    for refused, here in ((pts[index], pts[index - 1]), (pts[index + 1], pts[index + 1])):
        at = moves.index((refused.x_mm, refused.y_mm, refused.z_mm))
        assert moves[at + 1] == (here.x_mm, here.y_mm, TRANSIT_Z_MM)  # up at the reported pose
    third = moves.index((pts[index + 2].x_mm, pts[index + 2].y_mm, pts[index + 2].z_mm))
    assert moves[third - 1][2] == TRANSIT_Z_MM  # down from transit, not a low move


def test_a_refused_transit_move_stops_the_sweep() -> None:
    bridge = FakeBridge(refuse={0: "unmeasured"})
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 4))
    assert "transit move refused" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_an_alarm_or_a_latched_stop_sends_stop_then_disable_and_never_enable() -> None:
    for alarm in ({"mode": "error", "error_id": 17}, {"error_id": 3}, {"stop_latched": True}):
        bridge = FakeBridge(alarm=alarm, alarm_after=2)
        _, ended = run(bridge, sweep.limit_plan(small_plan(), 8))
        assert ended
        assert types(bridge)[-2:] == ["stop", "disable"]
        assert "enable" not in types(bridge)
        assert len(sent_moves(bridge)) < 8


def test_esc_sends_stop_then_disable() -> None:
    bridge = FakeBridge()
    presses = iter([False, False, True])
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 8), is_esc=lambda: next(presses, True))
    assert ended == "Esc pressed"
    assert types(bridge)[-2:] == ["stop", "disable"]
    assert "enable" not in types(bridge)


def test_ctrl_c_sends_stop_then_disable() -> None:
    class Interrupting(FakeBridge):
        def receive(self, timeout_s: float) -> dict[str, Any] | None:
            if self.moves == 2:
                raise KeyboardInterrupt
            return super().receive(timeout_s)

    bridge = Interrupting()
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 8))
    assert ended == "Ctrl+C"
    assert types(bridge)[-2:] == ["stop", "disable"]
    assert "enable" not in types(bridge)


def test_an_error_on_receive_sends_stop_then_disable() -> None:
    class Broken(FakeBridge):
        def receive(self, timeout_s: float) -> dict[str, Any] | None:
            if self.moves == 2:
                raise OSError("network is down")
            return super().receive(timeout_s)

    bridge = Broken()
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 8))
    assert "OSError" in ended and "network is down" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_an_error_on_send_still_sends_stop_and_disable_even_if_stop_fails() -> None:
    class Broken(FakeBridge):
        def __init__(self) -> None:
            super().__init__()
            self.attempts: list[str] = []

        def send(self, message: dict[str, Any]) -> None:
            self.attempts.append(message["type"])
            if message["type"] in ("move_to", "stop"):
                raise OSError("send failed")
            super().send(message)

    bridge = Broken()
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 3))
    assert "send failed" in ended
    assert bridge.attempts[-2:] == ["stop", "disable"]
    assert "enable" not in bridge.attempts


def test_a_status_without_its_fields_is_an_error_that_stops_the_arm() -> None:
    class Bare(FakeBridge):
        def receive(self, timeout_s: float) -> dict[str, Any] | None:
            status = super().receive(timeout_s)
            assert status is not None
            if self.moves >= 1:
                status["last_command"] = "move_to"
                status["result"] = "done"
                status["x"] = status["y"] = status["z"] = 0  # no `reason`, wrong pose: times out
            return status

    bridge = Bare()
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 3), move_timeout_s=1.0)
    assert ended
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_csv_and_summary(tmp_path: Path) -> None:
    bridge = FakeBridge(refuse={5: "solver"})
    records, _ = run(bridge, sweep.limit_plan(small_plan(), 4))
    path = tmp_path / "out.csv"
    sweep.write_csv(path, records)
    with path.open(encoding="utf-8") as file:
        rows = list(csv.DictReader(file))
    assert len(rows) == len(records)
    assert {entry["kind"] for entry in rows} == {"point", "transit"}
    assert any(entry["result"] == "skipped" and entry["reason"] for entry in rows)
    assert any(entry["result"] == "refused" and entry["reason"] == "solver" for entry in rows)
    band = next(line for line in sweep.summarize(records) if "refused (solver)" in line)
    assert band.startswith("reach ") and "3 done" in band


def test_dry_plan_sends_nothing_and_limit_applies(
    tmp_path: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    path = tmp_path / "map.json"
    save_map_file(path, maps.map_file(FLOOR, edge=EDGE))

    def no_socket(*_: object, **__: object) -> None:
        raise AssertionError("a dry plan opened a socket")

    monkeypatch.setattr(sweep, "UdpLink", no_socket)
    assert sweep.main(["--map", str(path), "--dry-plan", "--limit", "4", "--transit-z", "100"]) == 0
    out = capsys.readouterr().out
    assert "4 points to survey, nothing sent" in out
    assert out.count("point ") == 4


def test_the_udp_link_drains_without_blocking() -> None:
    link = sweep.UdpLink("127.0.0.1", status_port=0)
    link.drain()
    assert link.receive(0.01) is None


def test_a_status_that_is_not_enabled_is_not_trusted_and_ends_the_sweep() -> None:
    for mode in ("unknown", "drag", "disabled", "error"):
        bridge = FakeBridge(alarm={"mode": mode}, alarm_after=0)
        _, ended = run(bridge, sweep.limit_plan(small_plan(), 5))
        assert ended, mode
        assert types(bridge)[-2:] == ["stop", "disable"]
        assert not [
            move for move in sent_moves(bridge) if move[2] != TRANSIT_Z_MM
        ]  # nothing went low


def test_the_first_status_with_a_made_up_pose_sends_no_move() -> None:
    bridge = FakeBridge(alarm={"mode": "unknown"}, alarm_after=-1)
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 5))
    assert "unknown" in ended
    assert "move_to" not in types(bridge)
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_a_second_ctrl_c_while_stopping_still_sends_disable() -> None:
    class Impatient(FakeBridge):
        def send(self, message: dict[str, Any]) -> None:
            if message["type"] == "stop":
                self.sent.append(message)
                raise KeyboardInterrupt
            super().send(message)

    bridge = Impatient(alarm={"stop_latched": True}, alarm_after=-1)
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 5))
    assert "stop was interrupted" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]


@pytest.mark.parametrize("value", ["0", "-3"])
def test_limit_must_be_one_or_more(value: str, capsys: pytest.CaptureFixture[str]) -> None:
    with pytest.raises(SystemExit):
        sweep.main(["--dry-plan", "--limit", value, "--transit-z", "100"])
    assert "1 or more" in capsys.readouterr().err


def test_the_row_inset_is_more_than_the_arrival_tolerance() -> None:
    assert sweep.ROW_INSET_MM > sweep.ARRIVE_MM


def test_no_move_is_sent_at_z_max_and_every_transit_uses_the_transit_height() -> None:
    bridge = FakeBridge()
    records, ended = run(bridge, sweep.limit_plan(small_plan(), 5))
    assert ended == ""
    assert Z_MAX_MM != TRANSIT_Z_MM
    assert all(move[2] != Z_MAX_MM for move in sent_moves(bridge))
    transits = [record.step for record in records if record.step.kind == KIND_TRANSIT]
    assert transits and all(step.z_mm == TRANSIT_Z_MM for step in transits)


def test_plan_sweep_takes_the_transit_height_without_changing_the_points() -> None:
    content = maps.map_file(FLOOR, edge=EDGE)
    assert sweep.plan_sweep(content, 60.0) == sweep.plan_sweep(content, Z_MAX_MM)


def test_a_map_without_floor_points_is_a_clear_error() -> None:
    with pytest.raises(WorkspaceMapError, match="no floor points"):
        sweep.highest_floor_mm(maps.map_file([], edge=EDGE))


def test_main_reports_a_map_without_floor_points_as_a_usage_error(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    path = tmp_path / "map.json"
    save_map_file(path, maps.map_file([], edge=EDGE))
    with pytest.raises(SystemExit) as exit_info:
        sweep.main(["--map", str(path), "--dry-plan", "--transit-z", "100"])
    assert exit_info.value.code == 2
    assert "no floor points" in capsys.readouterr().err


def test_an_arm_above_the_transit_height_goes_straight_down_to_it_first() -> None:
    bridge = FakeBridge(pose=(300.0, 40.0, Z_MAX_MM, 0.0))
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 1))
    assert ended == ""
    assert sent_moves(bridge)[0] == (300.0, 40.0, TRANSIT_Z_MM)


def test_the_highest_floor_comes_from_the_map() -> None:
    raised = [*FLOOR, (200.0, 0.0, 42.0)]
    assert sweep.highest_floor_mm(maps.map_file(FLOOR, edge=EDGE)) == 10.0
    assert sweep.highest_floor_mm(maps.map_file(raised, edge=EDGE)) >= 42.0


def test_transit_z_bounds_include_the_exact_boundaries() -> None:
    content = maps.map_file(FLOOR, edge=EDGE)
    lowest_mm = sweep.highest_floor_mm(content) + sweep.HOVER_MM
    assert sweep.transit_z_problem(content, lowest_mm) is None
    assert sweep.transit_z_problem(content, Z_MAX_MM) is None
    assert sweep.transit_z_problem(content, lowest_mm - 0.1)
    assert sweep.transit_z_problem(content, Z_MAX_MM + 0.1)
    assert sweep.transit_z_problem(content, float("nan"))


@pytest.mark.parametrize("flags", [[], ["--transit-z", "34.9"], ["--transit-z", "150.1"]])
def test_main_refuses_a_missing_or_out_of_bounds_transit_z_before_any_message(
    flags: list[str],
    tmp_path: Path,
    capsys: pytest.CaptureFixture[str],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    path = tmp_path / "map.json"
    save_map_file(path, maps.map_file(FLOOR, edge=EDGE))

    def no_socket(*_: object, **__: object) -> None:
        raise AssertionError("a link was opened")

    monkeypatch.setattr(sweep, "UdpLink", no_socket)
    with pytest.raises(SystemExit) as exit_info:
        sweep.main(["--map", str(path), *flags])
    assert exit_info.value.code != 0
    assert "transit-z" in capsys.readouterr().err


@pytest.mark.parametrize("value", ["35", "150"])
def test_main_accepts_the_boundary_transit_z(value: str, tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    save_map_file(path, maps.map_file(FLOOR, edge=EDGE))
    assert sweep.main(["--map", str(path), "--dry-plan", "--limit", "2", "--transit-z", value]) == 0


def test_no_bridge_stops_within_three_seconds_with_its_message() -> None:
    class Silent(FakeBridge):
        def receive(self, timeout_s: float) -> dict[str, Any] | None:
            self.now += timeout_s
            return None

    bridge = Silent()
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 5))  # default 30 s move timeout
    assert ended == "no Robot Status from the Bridge — is it running?"
    assert bridge.now <= sweep.FIRST_STATUS_TIMEOUT_S + 0.2
    assert types(bridge) == ["release", "stop", "disable"]


def test_later_waits_keep_the_move_timeout_not_the_first_status_one() -> None:
    bridge = FakeBridge(silent_at=0)
    _, ended = run(bridge, sweep.limit_plan(small_plan(), 5), move_timeout_s=10.0)
    assert "no answer to a move_to in 10 s" in ended
    assert bridge.now > sweep.FIRST_STATUS_TIMEOUT_S
