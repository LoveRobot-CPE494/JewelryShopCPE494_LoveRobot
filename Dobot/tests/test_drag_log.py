import csv
from collections.abc import Callable, Sequence
from pathlib import Path

import pytest

from hub.teleop import drag_log
from hub.teleop.drag_log import DragLog, Sample, summarize, write_csv
from hub.teleop.record_map import MapRecorder, handle_key
from hub.teleop.workspace_map import load_map_file, save_map_file
from tests import maps
from tests.test_teleop_core import FakeArm


def at(distance_mm: float, z_mm: float, count: int = 5) -> list[Sample]:
    return [Sample(0.1 * index, distance_mm, 0.0, z_mm, 0.0) for index in range(count)]


def test_summary_gives_highest_z_and_count_per_band_and_flags_thin_bands() -> None:
    samples = [*at(405, 10), *at(407, 30), *at(415, -5, count=2)]
    lines = summarize(samples, failed_reads=0)
    assert "400-410 | 30.0 | 10" in lines
    assert "410-420 | -5.0 | 2  thinly covered" in lines


def test_transit_z_is_the_lowest_band_top_beyond_400_minus_20() -> None:
    lines = summarize([*at(350, 150), *at(405, 100), *at(444, -13)], failed_reads=0)
    assert lines[-1].startswith("suggested --transit-z -33.0")


def test_no_far_samples_suggests_nothing() -> None:
    lines = summarize(at(350, 150), failed_reads=0)
    assert "no --transit-z suggested" in lines[-1]
    assert "suggested --transit-z" not in "\n".join(lines)


def test_summary_counts_failed_reads() -> None:
    assert "3 failed reads" in summarize([], failed_reads=3)[0]


class ScriptArm(FakeArm):
    """Pose reads follow a script of poses or exceptions, then repeat the last."""

    def __init__(self, script: list[Sequence[float] | Exception | None]) -> None:
        super().__init__()
        self.script = script

    def get_pose(self) -> Sequence[float] | None:
        item = self.script.pop(0) if len(self.script) > 1 else self.script[0]
        if isinstance(item, Exception):
            raise item
        return item


def fake_wait(rounds: int) -> Callable[[float], bool]:
    """Return a `wait` that asks for one more sample `rounds` times, then ends logging."""
    left = [rounds]
    asked: list[float] = []

    def wait(seconds: float) -> bool:
        asked.append(seconds)
        left[0] -= 1
        return left[0] < 0

    wait.asked = asked  # type: ignore[attr-defined]
    return wait


def test_failed_and_short_reads_are_skipped_and_counted() -> None:
    arm = ScriptArm([OSError("x"), None, (1.0, 2.0), (3.0, 4.0, 5.0, 6.0)])
    log = DragLog(arm, clock=lambda: 0.0, wait=fake_wait(3))
    log.start()
    samples, failed_reads = log.stop()
    assert [(s.x_mm, s.y_mm, s.z_mm, s.r_deg) for s in samples] == [(3.0, 4.0, 5.0, 6.0)]
    assert failed_reads == 3


def test_thread_samples_every_interval_with_the_injected_clock() -> None:
    ticks = iter(range(100))
    wait = fake_wait(3)
    log = DragLog(FakeArm((300.0, 0.0, 5.0, 0.0)), clock=lambda: next(ticks) * 0.1, wait=wait)
    log.start()
    samples, failed_reads = log.stop()
    assert len(samples) == 4 and failed_reads == 0  # one at start, one per "go on"
    assert set(wait.asked) == {0.1}  # type: ignore[attr-defined]
    assert [round(s.time_s, 1) for s in samples] == [0.1, 0.2, 0.3, 0.4]  # clock 0 is the start


def recorder(arm: FakeArm, tmp_path: Path, rounds: int = 2) -> MapRecorder:
    return MapRecorder(
        arm,
        tmp_path / "map.json",
        sleep=lambda seconds: None,
        now=lambda: "T",
        make_log=lambda: DragLog(arm, wait=fake_wait(rounds)),
        log_dir=tmp_path,
        log_stamp=lambda: "STAMP",
    )


def dragging_arm() -> FakeArm:
    arm = FakeArm((420.0, 0.0, 7.5, 3.0))
    arm.mode = "drag"
    return arm


def test_l_refuses_outside_drag_mode(tmp_path: Path) -> None:
    map_recorder = recorder(FakeArm((400.0, 0.0, 0.0, 0.0)), tmp_path)
    assert "drag on first" in (handle_key(map_recorder, "l") or "")
    assert not list(tmp_path.glob("drag-log-*"))


def test_l_when_the_mode_read_fails_says_so_and_starts_nothing(tmp_path: Path) -> None:
    arm = dragging_arm()
    arm.mode_error = OSError("link down")
    map_recorder = recorder(arm, tmp_path)
    message = handle_key(map_recorder, "l") or ""
    assert "log not started" in message and "link down" in message
    assert map_recorder.finish_log() == ""


def test_l_twice_writes_the_csv_and_the_summary_and_leaves_the_map(tmp_path: Path) -> None:
    map_recorder = recorder(dragging_arm(), tmp_path)
    assert "logging" in (handle_key(map_recorder, "L") or "")
    message = handle_key(map_recorder, "L") or ""
    with (tmp_path / "drag-log-STAMP.csv").open(encoding="utf-8") as file:
        rows = list(csv.reader(file))
    assert rows[0] == ["time_s", "x_mm", "y_mm", "z_mm", "r_deg", "distance_mm"]
    assert len(rows) == 1 + 3
    assert rows[1][1:] == ["420.00", "0.00", "7.50", "3.00", "420.00"]
    assert "420-430 | 7.5 | 3  thinly covered" in message
    assert "suggested --transit-z -12.5" in message
    assert not (tmp_path / "map.json").exists()


def test_drag_off_while_logging_ends_the_log_and_reports_it(tmp_path: Path) -> None:
    map_recorder = recorder(dragging_arm(), tmp_path)
    handle_key(map_recorder, "l")
    message = handle_key(map_recorder, "d") or ""
    assert message.startswith("drag off") and "suggested --transit-z" in message
    assert (tmp_path / "drag-log-STAMP.csv").exists()
    assert map_recorder.finish_log() == ""


def test_finish_log_writes_a_running_log_and_is_quiet_otherwise(tmp_path: Path) -> None:
    map_recorder = recorder(dragging_arm(), tmp_path)
    assert map_recorder.finish_log() == ""
    map_recorder.toggle_log()
    assert "saved" in map_recorder.finish_log()
    assert (tmp_path / "drag-log-STAMP.csv").exists()
    assert map_recorder.finish_log() == ""


def write_log(path: Path, points: list[tuple[float, float, float]]) -> Path:
    write_csv(path, [Sample(0.1 * i, x, y, z, 0.0) for i, (x, y, z) in enumerate(points)])
    return path


def version_1_map(tmp_path: Path) -> Path:
    path = tmp_path / "workspace_map.json"
    save_map_file(path, maps.map_file(maps.table()))
    return path


def test_into_map_merges_logs_keeps_the_highest_z_per_2_mm_band_and_writes_version_2(
    tmp_path: Path,
) -> None:
    path = version_1_map(tmp_path)
    before = load_map_file(path)
    first = write_log(tmp_path / "drag-log-1.csv", [(189.5, 0.0, 41.0), (430.0, 0.0, 59.0)])
    second = write_log(
        tmp_path / "drag-log-2.csv", [(0.0, 188.2, 40.0), (0.0, 189.9, 41.4), (448.9, 0.0, -21.0)]
    )
    assert drag_log.main(["--into-map", str(path), str(first), str(second)]) == 0
    after = load_map_file(path)
    assert after.version == 2
    assert after.ceiling == ((188.0, 41.4), (430.0, 59.0), (448.0, -21.0))
    assert (after.floor, after.edge) == (before.floor, before.edge)
    assert [p.name for p in tmp_path.iterdir() if p.suffix == ".tmp"] == []


def test_into_map_expands_a_pattern_and_a_rerun_replaces_the_ceiling(tmp_path: Path) -> None:
    path = version_1_map(tmp_path)
    write_log(tmp_path / "drag-log-1.csv", [(300.0, 0.0, 100.0)])
    write_log(tmp_path / "drag-log-2.csv", [(310.0, 0.0, 90.0)])
    assert drag_log.main(["--into-map", str(path), str(tmp_path / "drag-log-*.csv")]) == 0
    assert load_map_file(path).ceiling == ((300.0, 100.0), (310.0, 90.0))
    newer = write_log(tmp_path / "newer.csv", [(320.0, 0.0, 80.0)])
    assert drag_log.main(["--into-map", str(path), str(newer)]) == 0
    assert load_map_file(path).ceiling == ((320.0, 80.0),)


@pytest.mark.parametrize("log_name", ["missing.csv", "empty.csv", "drag-log-none-*.csv"])
def test_into_map_with_no_usable_log_leaves_the_map(tmp_path: Path, log_name: str) -> None:
    path = version_1_map(tmp_path)
    write_log(tmp_path / "empty.csv", [])
    before = path.read_bytes()
    with pytest.raises(SystemExit):
        drag_log.main(["--into-map", str(path), str(tmp_path / log_name)])
    assert path.read_bytes() == before


def test_into_map_refuses_a_missing_map(tmp_path: Path) -> None:
    log = write_log(tmp_path / "drag-log-1.csv", [(300.0, 0.0, 100.0)])
    with pytest.raises(SystemExit):
        drag_log.main(["--into-map", str(tmp_path / "nope.json"), str(log)])
    assert not (tmp_path / "nope.json").exists()
