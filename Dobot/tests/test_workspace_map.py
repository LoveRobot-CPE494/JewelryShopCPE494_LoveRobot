import json
from dataclasses import FrozenInstanceError
from pathlib import Path

import pytest

from hub.teleop.workspace_map import (
    REASON_ABOVE_Z_MAX,
    REASON_BELOW_FLOOR,
    REASON_DRAG_MODE,
    REASON_OUTSIDE_BAND,
    REASON_OUTSIDE_EDGE,
    REASON_UNMEASURED,
    Coverage,
    MapFile,
    PlaceholderWorkspaceMap,
    WorkspaceMapError,
    load_map_file,
    save_map_file,
)

GOOD = {
    "version": 1,
    "recorded": "2026-12-04T10:00:00",
    "r_deg": 0.0,
    "cell_mm": 5,
    "margin_mm": 20,
    "unmeasured_mm": 30,
    "floor": [[300, 0, 12.5], [310, 10, 12]],
    "edge": [[225, 0], [0, 225], [-225, 0]],
}


def write(tmp_path: Path, data: object) -> Path:
    path = tmp_path / "map.json"
    path.write_text(data if isinstance(data, str) else json.dumps(data), "utf-8")
    return path


def test_load_reads_a_version_1_file(tmp_path: Path) -> None:
    loaded = load_map_file(write(tmp_path, GOOD))
    assert loaded.version == 1
    assert loaded.recorded == "2026-12-04T10:00:00"
    assert loaded.floor == ((300.0, 0.0, 12.5), (310.0, 10.0, 12.0))
    assert loaded.edge == ((225.0, 0.0), (0.0, 225.0), (-225.0, 0.0))
    sizes = (loaded.cell_mm, loaded.margin_mm, loaded.unmeasured_mm)
    assert sizes == (5.0, 20.0, 30.0) and all(type(s) is float for s in sizes)
    with pytest.raises(FrozenInstanceError):
        loaded.r_deg = 1.0  # type: ignore[misc]


def test_round_trip(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    original = load_map_file(write(tmp_path, GOOD))
    save_map_file(path, original)
    assert load_map_file(path) == original
    assert [p.name for p in tmp_path.iterdir()] == ["map.json"]  # no temp file left


def test_empty_floor_and_edge_are_valid(tmp_path: Path) -> None:
    empty = {**GOOD, "floor": [], "edge": []}
    loaded = load_map_file(write(tmp_path, empty))
    assert loaded.floor == () and loaded.edge == ()


def test_save_replaces_an_existing_file(tmp_path: Path) -> None:
    path = write(tmp_path, GOOD)
    save_map_file(path, MapFile(1, "2027-01-01T00:00:00", 0.0, 5, 20, 30, (), ()))
    assert load_map_file(path).recorded == "2027-01-01T00:00:00"


def test_save_failure_keeps_old_file_and_removes_temp(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    path = write(tmp_path, GOOD)
    before = path.read_text("utf-8")

    def boom(*_: object) -> None:
        raise OSError("disk full")

    monkeypatch.setattr("hub.teleop.workspace_map.os.replace", boom)
    with pytest.raises(OSError, match="disk full"):
        save_map_file(path, load_map_file(path))
    assert path.read_text("utf-8") == before
    assert [p.name for p in tmp_path.iterdir()] == ["map.json"]


def test_missing_file(tmp_path: Path) -> None:
    with pytest.raises(WorkspaceMapError, match=r"nope\.json.*not found"):
        load_map_file(tmp_path / "nope.json")


def test_bad_json(tmp_path: Path) -> None:
    with pytest.raises(WorkspaceMapError, match=r"map\.json.*not valid JSON"):
        load_map_file(write(tmp_path, "{oops"))


def test_top_level_not_an_object(tmp_path: Path) -> None:
    with pytest.raises(WorkspaceMapError, match="JSON object"):
        load_map_file(write(tmp_path, [1, 2]))


@pytest.mark.parametrize(
    "field",
    ["version", "recorded", "r_deg", "cell_mm", "margin_mm", "unmeasured_mm", "floor", "edge"],
)
def test_missing_field(tmp_path: Path, field: str) -> None:
    data = {k: v for k, v in GOOD.items() if k != field}
    with pytest.raises(WorkspaceMapError, match=f"missing field.*{field}"):
        load_map_file(write(tmp_path, data))


@pytest.mark.parametrize(
    ("field", "value"),
    [
        ("recorded", 5),
        ("r_deg", "0"),
        ("r_deg", True),
        ("cell_mm", True),
        ("margin_mm", None),
        ("unmeasured_mm", "30"),
        ("floor", "x"),
        ("floor", [[1, 2]]),
        ("floor", [[1, 2, "3"]]),
        ("floor", [[1, 2, True]]),
        ("edge", [[1, 2, 3]]),
        ("edge", [[1, "2"]]),
        ("edge", {"a": 1}),
    ],
)
def test_wrong_type(tmp_path: Path, field: str, value: object) -> None:
    with pytest.raises(WorkspaceMapError, match=field):
        load_map_file(write(tmp_path, {**GOOD, field: value}))


@pytest.mark.parametrize(
    ("field", "value"),
    [
        ("r_deg", "NaN"),
        ("cell_mm", "Infinity"),
        ("floor", "[[1, 2, NaN]]"),
        ("edge", "[[-Infinity, 2]]"),
    ],
)
def test_non_finite_number(tmp_path: Path, field: str, value: str) -> None:
    text = json.dumps({**GOOD, field: "@"}).replace('"@"', value)
    with pytest.raises(WorkspaceMapError, match=field):
        load_map_file(write(tmp_path, text))


@pytest.mark.parametrize("field", ["cell_mm", "margin_mm", "unmeasured_mm"])
@pytest.mark.parametrize("value", [0, -5])
def test_sizes_must_be_positive(tmp_path: Path, field: str, value: int) -> None:
    with pytest.raises(WorkspaceMapError, match=f"{field}.*positive"):
        load_map_file(write(tmp_path, {**GOOD, field: value}))


def test_not_utf8(tmp_path: Path) -> None:
    path = tmp_path / "map.json"
    path.write_bytes(b"\xff\xfe{")
    with pytest.raises(WorkspaceMapError, match=r"map\.json.*cannot read"):
        load_map_file(path)


def test_save_refuses_a_non_finite_number(tmp_path: Path) -> None:
    bad = MapFile(1, "2027-01-01T00:00:00", float("nan"), 5.0, 20.0, 30.0, (), ())
    with pytest.raises(ValueError):
        save_map_file(tmp_path / "map.json", bad)
    assert list(tmp_path.iterdir()) == []


@pytest.mark.parametrize("version", [2, 0, "1", True])
def test_unknown_version(tmp_path: Path, version: object) -> None:
    with pytest.raises(WorkspaceMapError, match="version"):
        load_map_file(write(tmp_path, {**GOOD, "version": version}))


def test_placeholder_allows_everything_and_covers_nothing() -> None:
    placeholder = PlaceholderWorkspaceMap()
    assert placeholder.check(0.0, 0.0, -999.0, 0.0) is None
    assert placeholder.check(1e6, 1e6, 1e6, 500.0) is None
    assert placeholder.coverage() == Coverage((), (), (), (), ())


def test_reason_strings_are_fixed() -> None:
    assert REASON_OUTSIDE_EDGE == "outside Reach Edge"
    assert REASON_OUTSIDE_BAND == "outside reach band"
    assert REASON_UNMEASURED == "unmeasured"
    assert REASON_BELOW_FLOOR == "below Floor Surface"
    assert REASON_ABOVE_Z_MAX == "above Z_MAX"
    assert REASON_DRAG_MODE == "drag mode"
