import csv
import math
from pathlib import Path
from typing import Any

import pytest

from hub.teleop import sweep
from hub.teleop.core import Z_MAX_MM
from hub.teleop.sweep import KIND_POINT, KIND_SKIPPED, KIND_TRANSIT, Step
from hub.teleop.workspace_map import Coverage, WorkspaceMapError, save_map_file
from tests import maps

# Floor 10 mm high over x 100-270, y -70-70; the edge is a box 150-260 x -60-60, so the
# distance from the base runs 150 to about 266.8. The Bridge keeps EDGE_INSET_MM inside it.
FLOOR = [(float(x), float(y), 10.0) for x in range(100, 271, 10) for y in range(-70, 71, 10)]
EDGE = ((150.0, -60.0), (260.0, -60.0), (260.0, 60.0), (150.0, 60.0))
FARTHEST_MM = math.hypot(260.0, 60.0)


TRANSIT_Z_MM = 100.0  # between the floor (10) + hover (10) and Z_MAX (150)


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


def test_z_is_the_hover_above_the_floor_surface_from_the_map() -> None:
    content = maps.map_file(FLOOR, edge=EDGE)
    workspace_map = maps.build(FLOOR, edge=EDGE)
    for step in points(sweep.plan_sweep(content, TRANSIT_Z_MM)):
        floor_mm = workspace_map.floor_height(step.x_mm, step.y_mm)
        assert floor_mm is not None and step.z_mm == floor_mm + sweep.HOVER_MM
    assert sweep.HOVER_MM == 10.0
    assert points(small_plan())[0].z_mm == 20.0  # floor 10 mm + 10 mm hover


def test_a_row_is_one_stretch_and_a_skipped_point_splits_it(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    clean = sweep.stretches(small_plan())
    rows = [group[0].row for group in clean]
    assert len(rows) == len(set(rows))  # no skip inside a row: one stretch per row
    assert all(len({step.row for step in group}) == 1 for group in clean)

    class HoleMap(sweep.MeasuredWorkspaceMap):  # a patch the map refuses, away from the row ends
        def check(self, x_mm: float, y_mm: float, z_mm: float, r_deg: float) -> str | None:
            if abs(y_mm) < 15 and 160 < x_mm < 240:
                return "above Reach Ceiling"
            return super().check(x_mm, y_mm, z_mm, r_deg)

    monkeypatch.setattr(sweep, "MeasuredWorkspaceMap", HoleMap)
    split = sweep.stretches(sweep.plan_sweep(maps.map_file(FLOOR, edge=EDGE), TRANSIT_Z_MM))
    assert len(split) > len(clean)
    assert any(a[0].row == b[0].row for a, b in zip(split, split[1:], strict=False))


def test_a_stretch_has_at_most_the_bridges_path_size() -> None:
    row = [Step(KIND_POINT, 0, 200.0 + i, 0.0, 15.0, 200.0) for i in range(250)]
    assert [len(group) for group in sweep.stretches(row)] == [100, 100, 50]


def test_the_highest_floor_counts_filled_cells(monkeypatch: pytest.MonkeyPatch) -> None:
    # One measured cell at 10 mm, one filled-only cell at 77 mm: the transit bound follows 77.
    coverage = Coverage(
        x_axis=(200.0, 205.0),
        y_axis=(0.0,),
        heights=((10.0,), (77.0,)),
        measured=((True,), (False,)),
        edge=EDGE,
        filled=((False,), (True,)),
    )
    monkeypatch.setattr(sweep.MeasuredWorkspaceMap, "coverage", lambda self: coverage)
    content = maps.map_file(FLOOR, edge=EDGE)
    assert sweep.highest_floor_mm(content) == 77.0
    assert sweep.transit_z_problem(content, 77.0 + sweep.HOVER_MM - 0.1)
    assert sweep.transit_z_problem(content, 77.0 + sweep.HOVER_MM) is None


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
        self.paths = 0
        self.refuse_path: dict[int, str] = {}  # nth move_path -> the Bridge's reason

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
        elif message["type"] == "move_path":
            index = self.paths
            self.paths += 1
            refusal = self.refuse_path.get(index)
            if refusal:
                self.result = ("move_path", "refused", refusal)
            else:
                last = message["points"][-1]
                self.pose = (last["x"], last["y"], last["z"], last["r"])
                self.result = ("move_path", "done", "")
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


def sent_paths(bridge: FakeBridge) -> list[list[tuple[float, float, float]]]:
    return [
        [(p["x"], p["y"], p["z"]) for p in move["points"]]
        for move in bridge.sent
        if move["type"] == "move_path"
    ]


def line(count: int) -> list[Step]:
    return [Step(KIND_POINT, 1, 200.0, 15.0 * i - 60.0, 15.0, 200.0) for i in range(count)]


def row_steps(row: int, limit: int | None = None) -> list[Step]:
    # The points of one row, in order, as the plan has them.
    steps = [step for step in points(small_plan()) if step.row == row]
    return steps[:limit]


def types(bridge: FakeBridge) -> list[str]:
    return [move["type"] for move in bridge.sent]


def test_the_first_move_goes_up_at_the_reported_pose_then_across_then_down() -> None:
    bridge = FakeBridge(pose=(300.0, 40.0, 50.0, 0.0))
    steps = row_steps(1, 2)
    first = steps[0]
    records, ended = run(bridge, steps)
    assert ended == ""
    assert sent_moves(bridge) == [
        (300.0, 40.0, TRANSIT_Z_MM),
        (first.x_mm, first.y_mm, TRANSIT_Z_MM),
    ]
    # no direct low move_to: the path itself carries the arm down to the first point
    assert sent_paths(bridge) == [[(s.x_mm, s.y_mm, s.z_mm) for s in steps]]
    assert [record.step.kind for record in records if record.step.kind != KIND_SKIPPED] == [
        KIND_TRANSIT,
        KIND_TRANSIT,
        KIND_POINT,
        KIND_POINT,
    ]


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


def test_a_row_without_refusals_is_one_move_path_and_every_point_is_done() -> None:
    bridge = FakeBridge()
    steps = row_steps(1)
    records, ended = run(bridge, steps)
    assert ended == ""
    assert len(sent_paths(bridge)) == 1 and len(sent_paths(bridge)[0]) == len(steps)
    assert all(move["r"] == 0.0 for move in bridge.sent if move["type"] == "move_to")
    assert all(p["r"] == 0.0 for m in bridge.sent if m["type"] == "move_path" for p in m["points"])
    assert [r.result for r in records if r.step.kind == KIND_POINT] == ["done"] * len(steps)
    assert all(move[2] == TRANSIT_Z_MM for move in sent_moves(bridge))  # only transits


def test_each_row_is_its_own_stretch_with_a_transit_between_and_no_low_move_to() -> None:
    bridge = FakeBridge()
    steps = sweep.limit_plan(small_plan(), 10_000)
    _, ended = run(bridge, steps)
    assert ended == ""
    assert len(sent_paths(bridge)) == len({step.row for step in points(steps)})
    assert all(move[2] == TRANSIT_Z_MM for move in sent_moves(bridge))
    kinds = [m["type"] for m in bridge.sent if m["type"] in ("move_to", "move_path")]
    assert kinds == ["move_to", "move_to", "move_path"] * len(sent_paths(bridge))


def test_a_refused_point_splits_the_row_and_is_recorded_with_its_reason() -> None:
    steps = line(10)
    bridge = FakeBridge()
    bridge.refuse_path = {0: "point 4: above Reach Ceiling"}
    records, ended = run(bridge, steps)
    assert ended == ""
    paths = sent_paths(bridge)
    xyz = [(s.x_mm, s.y_mm, s.z_mm) for s in steps]
    # the whole path went first, then points 0-3 and 5-9, each after its own transit
    assert paths == [xyz, xyz[:4], xyz[5:]]
    kinds = [m["type"] for m in bridge.sent if m["type"] in ("move_to", "move_path")]
    assert kinds == ["move_to", "move_to", "move_path"] * 3
    outcome = [(r.result, r.reason) for r in records if r.step.kind == KIND_POINT]
    assert outcome.count(("refused", "above Reach Ceiling")) == 1
    refused = next(r.step for r in records if r.result == "refused")
    assert (refused.x_mm, refused.y_mm) == (steps[4].x_mm, steps[4].y_mm)
    assert [result for result, _ in outcome].count("done") == 9
    assert all(move[2] == TRANSIT_Z_MM for move in sent_moves(bridge))
    assert types(bridge).count("release") == 2  # the opening one and one after the refusal


def test_a_refused_segment_splits_there_and_drops_no_point() -> None:
    # segment 3 is the line from point 3 to point 4: both points are fine on their own
    steps = line(10)
    bridge = FakeBridge()
    bridge.refuse_path = {0: "segment 3: below Floor Surface"}
    records, ended = run(bridge, steps)
    assert ended == ""
    xyz = [(s.x_mm, s.y_mm, s.z_mm) for s in steps]
    assert sent_paths(bridge) == [xyz, xyz[:4], xyz[4:]]
    assert [r.result for r in records if r.step.kind == KIND_POINT] == ["done"] * 10


def test_a_refused_segment_at_the_last_point_leaves_no_empty_stretch() -> None:
    # No segment starts at the last point; were one named there, nothing is left after it.
    steps = line(10)
    bridge = FakeBridge()
    bridge.refuse_path = {0: "segment 9: below Floor Surface"}
    records, ended = run(bridge, steps)
    assert ended == ""
    xyz = [(s.x_mm, s.y_mm, s.z_mm) for s in steps]
    assert sent_paths(bridge) == [xyz, xyz]
    assert [r.result for r in records if r.step.kind == KIND_POINT] == ["done"] * 10


def test_two_refused_points_leave_stretches_each_side_and_a_lone_point_is_still_sent() -> None:
    steps = line(6)
    bridge = FakeBridge()
    # first path: point 1 refused -> [0] and [2..5]; then the second one refuses its point 1 (=3)
    bridge.refuse_path = {0: "point 1: solver", 2: "point 1: solver"}
    records, ended = run(bridge, steps)
    assert ended == ""
    xyz = [(s.x_mm, s.y_mm, s.z_mm) for s in steps]
    assert sent_paths(bridge) == [xyz, xyz[:1], xyz[2:], xyz[2:3], xyz[4:]]
    assert [r.result for r in records if r.step.kind == KIND_POINT].count("refused") == 2


def test_a_refusal_without_a_point_index_refuses_the_whole_stretch_and_goes_on() -> None:
    steps = row_steps(1, 3) + row_steps(2, 3)
    bridge = FakeBridge()
    bridge.refuse_path = {0: "the arm is busy"}
    records, ended = run(bridge, steps)
    assert ended == ""
    assert len(sent_paths(bridge)) == 2
    outcome = [r.result for r in records if r.step.kind == KIND_POINT]
    assert outcome == ["refused"] * 3 + ["done"] * 3


def test_a_stretch_with_a_refused_transit_after_a_split_still_ends_the_sweep() -> None:
    bridge = FakeBridge()
    bridge.refuse_path = {0: "point 2: x"}
    bridge.refuse = {4: "solver"}  # transits 0, 1 for the first path; 2, 3 for [0..1]; 4 is next
    _, ended = run(bridge, line(6))
    assert "transit move refused" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]


def test_a_move_path_that_never_answers_times_out_and_stops_and_is_not_recorded() -> None:
    class Silent(FakeBridge):
        def send(self, message: dict[str, Any]) -> None:
            if message["type"] == "move_path":
                self.sent.append(message)  # the Bridge keeps the old "done" and its old pose
                return
            super().send(message)

    bridge = Silent()
    records, ended = run(bridge, row_steps(1, 4), move_timeout_s=1.0)
    assert "no answer to a move_path" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]
    assert not [r for r in records if r.step.kind == KIND_POINT and r.result == "done"]


def test_a_longer_stretch_waits_longer_for_its_path() -> None:
    class Slow(FakeBridge):
        def send(self, message: dict[str, Any]) -> None:
            if message["type"] == "move_path":
                self.sent.append(message)
                return
            super().send(message)

    bridge = Slow()
    row = [Step(KIND_POINT, 0, 200.0, 20.0 * i - 100.0, 15.0, 200.0) for i in range(11)]  # 200 mm
    _, ended = run(bridge, row, move_timeout_s=10.0)
    assert "no answer to a move_path in 20 s" in ended


def test_an_alarm_during_a_stretch_does_not_record_its_points_as_done() -> None:
    bridge = FakeBridge(
        alarm={"mode": "error", "error_id": 9}, alarm_after=1
    )  # the alarm shows while the path runs
    records, ended = run(bridge, row_steps(1, 5))
    assert "alarm" in ended
    assert types(bridge)[-2:] == ["stop", "disable"]
    assert not [r for r in records if r.step.kind == KIND_POINT and r.result == "done"]


def test_a_stretch_longer_than_the_bridge_takes_is_sent_as_several_with_transits() -> None:
    bridge = FakeBridge()
    row = [Step(KIND_POINT, 0, 200.0, 0.1 * i, 15.0, 200.0) for i in range(120)]
    _, ended = run(bridge, row)
    assert ended == ""
    assert [len(path) for path in sent_paths(bridge)] == [100, 20]
    assert all(move[2] == TRANSIT_Z_MM for move in sent_moves(bridge))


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
    bridge = FakeBridge()
    bridge.refuse_path = {0: "point 2: solver"}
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
    assert "1 stretches" in out  # ... (one row of the small map holds more than 4 points)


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


@pytest.mark.parametrize("flags", [[], ["--transit-z", "19.9"], ["--transit-z", "150.1"]])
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


@pytest.mark.parametrize("value", ["20", "150"])  # floor 10 + 10 mm hover, Z_MAX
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


# Unmeasured Edge (ADR-0042): near a steep triangle the sweep hovers above its highest corner.

STEEP = (
    (0.0, 0.0, 10.0),
    (40.0, 0.0, 60.0),
    (0.0, 40.0, 10.0),
)  # a box top at 60 over a table at 10
GENTLE = ((0.0, 0.0, 10.0), (40.0, 0.0, 14.0), (0.0, 40.0, 10.0))  # rises 4 mm: within the hover


def point(x_mm: float, y_mm: float, z_mm: float = 15.0, row: int = 0) -> Step:
    return Step(KIND_POINT, row, x_mm, y_mm, z_mm, math.hypot(x_mm, y_mm))


def test_a_point_inside_a_steep_triangle_hovers_above_its_highest_corner() -> None:
    lifted = sweep.lift_over_unmeasured_edges([point(10.0, 10.0)], [STEEP])

    assert lifted[0].z_mm == 60.0 + sweep.HOVER_MM


def test_a_triangle_that_rises_less_than_the_hover_changes_nothing() -> None:
    steps = [point(10.0, 10.0)]

    assert sweep.lift_over_unmeasured_edges(steps, [GENTLE]) == steps


def test_both_ends_of_a_line_across_a_steep_triangle_are_lifted() -> None:
    # Neither point is inside the triangle; the line between them crosses it.
    steps = [point(10.0, -10.0), point(10.0, 50.0)]

    lifted = sweep.lift_over_unmeasured_edges(steps, [STEEP])

    assert [step.z_mm for step in lifted] == [70.0, 70.0]


def test_no_line_joins_points_of_different_rows_or_across_a_skipped_point() -> None:
    skipped = Step(KIND_SKIPPED, 0, 10.0, 20.0, 0.0, 22.4, "outside Reach Edge")
    steps = [point(10.0, -10.0), point(10.0, 50.0, row=1), skipped, point(10.0, -20.0, row=1)]

    lifted = sweep.lift_over_unmeasured_edges(steps, [STEEP])

    assert lifted == steps  # each point is outside the triangle and has no line across it


def test_a_point_already_higher_is_never_lowered() -> None:
    steps = [point(10.0, 10.0, z_mm=90.0)]

    assert sweep.lift_over_unmeasured_edges(steps, [STEEP]) == steps


def test_the_plan_clears_a_box_whose_edge_was_never_measured() -> None:
    # Table at 10 up to x 190, a box top at 60 from x 220: its edge lies somewhere between, and
    # the plain slope there sits up to 50 mm under it.
    xs = (100.0, 130.0, 160.0, 190.0, 220.0, 250.0, 280.0)
    ys = (-90.0, -60.0, -30.0, 0.0, 30.0, 60.0, 90.0)
    floor = [(x, y, 60.0 if x >= 220.0 else 10.0) for x in xs for y in ys]
    plan = sweep.plan_sweep(maps.map_file(floor, edge=EDGE), TRANSIT_Z_MM)

    near_edge = [step for step in points(plan) if 189.0 <= step.x_mm <= 220.0]
    assert near_edge and all(step.z_mm >= 60.0 + sweep.HOVER_MM for step in near_edge)
    # x 187, y +-36: on the table side, and the line to its neighbour stays off the steep floor.
    table_side = [step for step in points(plan) if step.x_mm < 188.0]
    assert table_side and all(step.z_mm < 60.0 + sweep.HOVER_MM for step in table_side)
