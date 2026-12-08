"""Pack (ADR-0041): the CSV Points File, its whole-file check, and the steps of one `pack`.

Pure functions, no arm and no clock: `TeleopCore` runs the steps it builds here one per tick.
The file is `kind,id,name,x,y,z,r,full`; it is read again and checked whole at the start of every
`pack`, and nothing is ever clamped.
"""

import codecs
import csv
import io
import math
import os
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from pathlib import Path
from typing import Any

DEFAULT_WAIT_MS = 300.0  # the suck wait and the blow wait
HOVER_MM = 50.0  # every gem pick goes straight down from here and straight back up
CARRY_CLEARANCE_MM = 30.0  # a Planned Path carrying a gem keeps this far over the Floor Surface
COLUMNS = ("kind", "id", "name", "x", "y", "z", "r", "full")
KINDS = ("gem", "bow", "drop", "standby", "bowpoint", "bin")
_TRAYS = ("gem", "bow")  # the kinds that have many rows, an id, a name and a `full` flag

Pose = tuple[float, float, float, float]
Refusal = Callable[[Pose], str | None]
LegRefusal = Callable[[Pose, Pose], str | None]
# Why a straight MovL from start to end, kept the clearance (mm) over the Floor Surface, is
# refused; None when it is not.
LineRefusal = Callable[[Pose, Pose, float], str | None]
# Plans a checked Planned Path from start to target keeping the clearance (mm) over the Floor
# Surface; returns its points, or raises PackError with the reason.
Planner = Callable[[Pose, Pose, float], Sequence[Pose]]


class PackError(Exception):
    """The Points File or the request is refused; the message names the row or the Tray Hole."""


@dataclass(frozen=True)
class PackSettings:
    """The Bridge's pack settings: the Points File and the two waits."""

    points_file: Path
    suck_wait_ms: float = DEFAULT_WAIT_MS
    blow_wait_ms: float = DEFAULT_WAIT_MS


@dataclass(frozen=True)
class Point:
    """One taught point; `row` is its line in the file (the header is line 1)."""

    row: int
    kind: str
    id: int | None
    name: str
    x: float
    y: float
    z: float
    r: float
    full: bool

    def at(self, z_mm: float) -> Pose:
        """Return this point's x, y and r at height `z_mm`."""
        return (self.x, self.y, z_mm, self.r)


def _read_rows(path: Path) -> tuple[list[str], list[dict[str, str]], bytes]:
    try:
        raw = path.read_bytes()
        text = raw.decode("utf-8-sig")
    except (OSError, UnicodeDecodeError) as error:
        raise PackError(f"points file {path} unreadable: {error}") from None
    reader = csv.DictReader(io.StringIO(text, newline=""))
    missing = [c for c in COLUMNS if c not in (reader.fieldnames or [])]
    if missing:
        raise PackError(f"points file has no column {', '.join(missing)}")
    rows = []
    for number, cells in enumerate(reader, 2):
        if None in cells:
            raise PackError(f"row {number}: more cells than the {len(COLUMNS)} columns")
        rows.append({k: v or "" for k, v in cells.items()})  # a short row has None cells
    return list(reader.fieldnames or []), rows, raw


def _number(row: int, column: str, text: str) -> float:
    try:
        value = float(text)
    except ValueError:
        value = math.nan
    if not math.isfinite(value):
        raise PackError(f"row {row}: {column} {text!r} is not a number")
    return value


def _parse_row(row: int, cells: dict[str, str]) -> Point:
    kind, name = cells["kind"].strip(), cells["name"].strip()
    if kind not in KINDS:
        raise PackError(f"row {row}: kind {kind!r} is not one of {', '.join(KINDS)}")
    point_id: int | None = None
    if kind in _TRAYS:
        try:
            point_id = int(cells["id"])
        except ValueError:
            raise PackError(f"row {row}: id {cells['id']!r} is not a whole number") from None
        if not name:
            raise PackError(f"row {row}: a {kind} needs a name")
        if name.isdigit():
            raise PackError(
                f"row {row}: name {name!r} is all digits, it could be mistaken for an id"
            )
    full = cells["full"].strip()
    if kind in _TRAYS and full not in ("0", "1"):
        raise PackError(f"row {row}: full must be 0 or 1, got {full!r}")
    x, y, z, r = (_number(row, c, cells[c]) for c in ("x", "y", "z", "r"))
    return Point(row, kind, point_id, name, x, y, z, r, full == "1")


def load_points(path: Path) -> list[Point]:
    """Read and check the whole file for its content; PackError names the first bad row."""
    _, rows, _ = _read_rows(path)
    points = [
        _parse_row(number, cells)
        for number, cells in enumerate(rows, 2)
        if any(v.strip() for v in cells.values())  # a blank line left by Excel is skipped
    ]
    seen: dict[tuple[str, str, Any], int] = {}
    for point in points:
        for field, value in (("id", point.id), ("name", point.name)):
            if point.kind in _TRAYS:
                if (earlier := seen.setdefault((point.kind, field, value), point.row)) != point.row:
                    raise PackError(
                        f"row {point.row}: {point.kind} {field} {value!r} repeats row {earlier}"
                    )
    if (count := sum(point.kind == "drop" for point in points)) != 1:
        raise PackError(f"the file needs exactly one drop point, it has {count}")
    return points


def check_geometry(
    points: Sequence[Point], point_refusal: Refusal, leg_refusal: LegRefusal
) -> None:
    """Check every point, and every hover and vertical leg but the Drop Point's; raise PackError."""
    for point in points:
        if why := point_refusal(point.at(point.z)):
            raise PackError(f"row {point.row}: point {why}")
        if point.kind == "drop":
            continue
        if why := point_refusal(point.at(point.z + HOVER_MM)):
            raise PackError(f"row {point.row}: hover {why}")
        if why := leg_refusal(point.at(point.z + HOVER_MM), point.at(point.z)):
            raise PackError(f"row {point.row}: vertical leg {why}")


def pick_gems(points: Sequence[Point], wanted: Sequence[int | str]) -> list[Point]:
    """Resolve Tray Holes by id (int) or name (str); unknown, repeated or empty ones raise."""
    holes = [point for point in points if point.kind == "gem"]
    chosen: list[Point] = []
    for want in wanted:
        hole = next(
            (
                point
                for point in holes
                if (point.id if isinstance(want, int) else point.name) == want
            ),
            None,
        )
        if hole is None:
            raise PackError(f"unknown gem {want!r}")
        if hole in chosen:
            raise PackError(f"gem {want!r} is listed twice")
        if not hole.full:
            raise PackError(f"gem {want!r} (row {hole.row}) is empty")
        chosen.append(hole)
    return chosen


def build_steps(
    points: Sequence[Point],
    gems: Sequence[Point],
    settings: PackSettings,
    start: Pose,
    plan: Planner,
    line_refusal: LineRefusal,
    *,
    empty_clearance_mm: float,
) -> tuple[tuple[Any, ...], ...]:
    """Return the Preset-style steps of one pack, every leg planned and checked; see the README."""
    suck_s, blow_s = settings.suck_wait_ms / 1000, settings.blow_wait_ms / 1000
    drop = next(point for point in points if point.kind == "drop")
    at_drop = drop.at(drop.z)
    drop_reach_mm = math.hypot(drop.x, drop.y)

    def leg(
        gem: Point, name: str, here: Pose, target: Pose, clearance_mm: float
    ) -> tuple[Any, ...]:
        try:
            return ("path", tuple(plan(here, target, clearance_mm)))
        except PackError as error:
            raise PackError(f"row {gem.row}: {name}: {error}") from None

    def line(gem: Point, name: str, here: Pose, target: Pose, clearance_mm: float) -> list[Any]:
        if why := line_refusal(here, target, clearance_mm):
            raise PackError(f"row {gem.row}: {name}: {why}")
        return [("line", *target)]

    empty_mm, carry_mm = empty_clearance_mm, CARRY_CLEARANCE_MM
    steps: list[tuple[Any, ...]] = []
    here, from_name = start, "first leg, from the arm"
    for number, gem in enumerate(gems, 1):
        hover = gem.at(gem.z + HOVER_MM)
        if (reach_mm := math.hypot(gem.x, gem.y)) > drop_reach_mm:
            scale = drop_reach_mm / reach_mm
            inward = (gem.x * scale, gem.y * scale, hover[2], gem.r)
            push_out = line(gem, "push-out, toward its hover", inward, hover, empty_mm)
            to_hover = [leg(gem, f"{from_name} to its pulled-in point", here, inward, empty_mm)]
            to_hover += push_out
            carry_out = line(
                gem, "pull-in, from its hover toward the base", hover, inward, carry_mm
            )
            carry_out.append(
                leg(
                    gem,
                    "carrying leg, from the pull-in to the drop point",
                    inward,
                    at_drop,
                    carry_mm,
                )
            )
        else:
            to_hover = [leg(gem, f"{from_name} to its hover", here, hover, empty_mm)]
            carry_out = [
                leg(gem, "carrying leg, from its hover to the drop point", hover, at_drop, carry_mm)
            ]
        here, from_name = at_drop, "leg from the drop point"
        steps += [("gem", number), *to_hover, ("line", *gem.at(gem.z))]
        steps += [("pump", "suck"), ("wait", suck_s), ("empty", gem.id), ("line", *hover)]
        steps += [*carry_out, ("pump", "blow"), ("wait", blow_s), ("pump", "off")]
    return (*steps, ("home",))


def _int_or_none(text: str) -> int | None:
    try:
        return int(text)
    except ValueError:
        return None


def _swap_in(path: Path, data: bytes) -> None:
    # A temporary file swapped in, so a crash never leaves a half file; the same two steps fail
    # the same way when a spreadsheet holds the file open.
    temporary = path.with_name(path.name + ".tmp")
    try:
        temporary.write_bytes(data)
        os.replace(temporary, path)
    except OSError as error:
        temporary.unlink(missing_ok=True)
        raise PackError(f"points file not saved: {error}") from None


def check_writable(path: Path) -> None:
    """Rewrite the file with its own bytes, so a pack never starts on a file it cannot save."""
    _swap_in(path, _read_rows(path)[2])


def write_full(path: Path, full: bool, only: tuple[str, int] | None = None) -> None:
    """Set `full` on the gem and bow rows (or only the row `only` = (kind, id)); keep the rest.

    Re-reads the file, so a person's edit since the pack began is kept. It keeps the file's BOM
    and line ending, and the id as written ("03" is gem 3).
    """
    fieldnames, rows, raw = _read_rows(path)
    changed = 0
    for cells in rows:
        kind = cells["kind"].strip()
        if kind in _TRAYS and (only is None or (kind, _int_or_none(cells["id"])) == only):
            cells["full"] = "1" if full else "0"
            changed += 1
    if only is not None and not changed:
        raise PackError(f"{only[0]} {only[1]} is no longer in the points file")
    _write_rows(path, fieldnames, rows, raw)


def _write_rows(path: Path, fieldnames: list[str], rows: list[dict[str, str]], raw: bytes) -> None:
    text = io.StringIO(newline="")
    ending = "\r\n" if b"\r\n" in raw else "\n"
    writer = csv.DictWriter(text, fieldnames=fieldnames or list(COLUMNS), lineterminator=ending)
    writer.writeheader()
    writer.writerows(rows)
    bom = codecs.BOM_UTF8 if raw.startswith(codecs.BOM_UTF8) else b""
    _swap_in(path, bom + text.getvalue().encode())


def taught_poses(path: Path) -> list[tuple[str, int | None, str, Pose]]:
    """Return (kind, id, name, pose) of each row with readable numbers; [] for a missing file.

    Unlike `load_points` it checks nothing else, so it works on a half-taught file.
    """
    if not path.exists():
        return []
    found = []
    for cells in _read_rows(path)[1]:
        try:
            pose = tuple(float(cells[column]) for column in ("x", "y", "z", "r"))
        except ValueError:
            continue
        found.append(
            (cells["kind"].strip(), _int_or_none(cells["id"]), cells["name"].strip(), pose)
        )
    return found


def save_taught(path: Path, kind: str, point_id: int | None, default_name: str, pose: Pose) -> None:
    """Teach one point (teach mode, ADR-0041): set x, y, z, r of its row, or append a new row.

    A row already there keeps its name, `full`, every other cell and every other row as written;
    a new row gets `default_name` and `full` 1 (gem and bow rows only). A missing file is created.
    Re-reads the file, so a person's edit since the last mark is kept.
    """
    fieldnames, rows, raw = _read_rows(path) if path.exists() else (list(COLUMNS), [], b"")
    cells = next(
        (
            row
            for row in rows
            if row["kind"].strip() == kind
            and (kind not in _TRAYS or _int_or_none(row["id"]) == point_id)
        ),
        None,
    )
    if cells is None:
        cells = dict.fromkeys(fieldnames, "")
        cells.update(kind=kind, id="" if point_id is None else str(point_id), name=default_name)
        if kind in _TRAYS:
            cells["full"] = "1"
        rows.append(cells)
    for column, value in zip(("x", "y", "z", "r"), pose, strict=True):
        cells[column] = repr(round(value, 2))
    _write_rows(path, fieldnames, rows, raw)
