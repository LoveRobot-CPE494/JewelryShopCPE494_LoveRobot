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
import threading
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from pathlib import Path
from typing import Any

DEFAULT_SUCK_WAIT_MS = 750.0  # sucking at the hole; then the pump goes off and the vacuum holds
DEFAULT_BLOW_WAIT_MS = 300.0  # blowing at the Drop Point
DEFAULT_BOW_SUCK_WAIT_MS = 1000.0  # sucking at a Bow Spot; then the pump goes off, vacuum holds
DEFAULT_BOW_WAIT_MS = 500.0  # at the Bow Point, while the magnet on the Gift Bag takes the bow
HOVER_MM = 50.0  # every gem pick goes straight down from here and straight back up
CARRY_CLEARANCE_MM = 30.0  # a Planned Path carrying a gem keeps this far over the Floor Surface
BOW_CLEARANCE_MM = 50.0  # carrying the Bow Rod: the bow is about 30 mm tall, plus 20 mm
LIFT_TOLERANCE_MM = 0.5  # a gem's lift height is found to within this, on the safe side
COLUMNS = ("kind", "id", "name", "x", "y", "z", "r", "full")
KINDS = ("gem", "bow", "drop", "standby", "bowpoint", "bin")
GEM_MARKER, BOW_MARKER, ROD_MARKER = "gem", "bow", "rod"  # steps that only mark a pack phase
PROGRESS_MARKERS = (GEM_MARKER, BOW_MARKER, ROD_MARKER)
_NO_HOVER = ("drop", "standby", "bowpoint", "bin")  # reached as taught, no hover over them
_TRAYS = ("gem", "bow")  # the kinds that have many rows, an id, a name and a `full` flag

# Held by every swap of the Points File and by the Robot Status `holes` read on another thread:
# on Windows a replace fails while another handle has the file open.
POINTS_FILE_LOCK = threading.Lock()

Pose = tuple[float, float, float, float]
Refusal = Callable[[Pose], str | None]
LegRefusal = Callable[[Pose, Pose], str | None]
# Why a straight MovL from start to end, kept the clearance (mm) over the Floor Surface, is
# refused; None when it is not. No clearance (None) for the gem's own vertical in its hole.
LineRefusal = Callable[[Pose, Pose, float | None], str | None]
# Plans a checked Planned Path from start to target keeping the clearance (mm) over the Floor
# Surface; returns its points, or raises PackError with the reason.
Planner = Callable[[Pose, Pose, float], Sequence[Pose]]


class PackError(Exception):
    """The Points File or the request is refused; the message names the row or the Tray Hole."""


@dataclass(frozen=True)
class PackSettings:
    """The Bridge's pack settings: the Points File and the waits."""

    points_file: Path
    suck_wait_ms: float = DEFAULT_SUCK_WAIT_MS
    blow_wait_ms: float = DEFAULT_BLOW_WAIT_MS
    bow_suck_wait_ms: float = DEFAULT_BOW_SUCK_WAIT_MS
    bow_wait_ms: float = DEFAULT_BOW_WAIT_MS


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
            # Two holes may hold the same Gem, so gem names repeat;
            # a name picks the first such hole.
            if point.kind in _TRAYS and not (point.kind == "gem" and field == "name"):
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
    """Check every point, and the hover and vertical leg of each gem and bow; raise PackError."""
    for point in points:
        if why := point_refusal(point.at(point.z)):
            raise PackError(f"row {point.row}: point {why}")
        if point.kind in _NO_HOVER:
            continue
        if why := point_refusal(point.at(point.z + HOVER_MM)):
            raise PackError(f"row {point.row}: hover {why}")
        if why := leg_refusal(point.at(point.z + HOVER_MM), point.at(point.z)):
            raise PackError(f"row {point.row}: vertical leg {why}")


def _find_spot(points: Sequence[Point], kind: str, want: int | str) -> Point | None:
    return next(
        (
            point
            for point in points
            if point.kind == kind and (point.id if isinstance(want, int) else point.name) == want
        ),
        None,
    )


def pick_gems(points: Sequence[Point], wanted: Sequence[int | str]) -> list[Point]:
    """Resolve Tray Holes by id (int) or name (str); unknown, repeated or empty ones raise."""
    chosen: list[Point] = []
    for want in wanted:
        hole = _find_spot(points, "gem", want)
        if hole is None:
            raise PackError(f"unknown gem {want!r}")
        if hole in chosen:
            raise PackError(f"gem {want!r} is listed twice")
        if not hole.full:
            raise PackError(f"gem {want!r} (row {hole.row}) is empty")
        chosen.append(hole)
    return chosen


def bow_rows(points: Sequence[Point]) -> tuple[Point, Point, Point]:
    """Return the Bow Standby, Bow Point and Rod Bin rows; raise PackError when one is missing."""
    found = []
    for kind in ("standby", "bowpoint", "bin"):
        row = next((point for point in points if point.kind == kind), None)
        if row is None:
            raise PackError(f"the bow needs a {kind} row, the file has none")
        found.append(row)
    return found[0], found[1], found[2]


def pick_bow(points: Sequence[Point], want: int | str | None = None) -> Point:
    """Return the Bow Spot `want` (id or name), or the lowest-id full one when `want` is None.

    Raises:
        PackError: A bow row is missing, `want` is unknown or empty (never another spot), or no
            Bow Spot is full.
    """
    bow_rows(points)
    if want is not None:
        spot = _find_spot(points, "bow", want)
        if spot is None:
            raise PackError(f"unknown bow {want!r}")
        if not spot.full:
            raise PackError(f"bow {want!r} (row {spot.row}) is empty")
        return spot
    spots = sorted((p for p in points if p.kind == "bow" and p.full), key=lambda p: p.id or 0)
    if not spots:
        raise PackError("no full bow spot is left for the bow")
    return spots[0]


def lift_height(gem: Point, top_mm: float, point_refusal: Refusal) -> float:
    """Return the highest z over the spot that passes, at most `top_mm`, never under the hover."""
    # A bisection: what refuses a point straight above the hole (the Reach Ceiling, Z_MAX, the
    # solver's reach) only gets worse going up. The hover passed `check_geometry`.
    low_mm, high_mm = gem.z + HOVER_MM, top_mm
    if high_mm <= low_mm:
        return low_mm
    if point_refusal(gem.at(high_mm)) is None:
        return high_mm
    while high_mm - low_mm > LIFT_TOLERANCE_MM:
        middle_mm = (low_mm + high_mm) / 2
        if point_refusal(gem.at(middle_mm)) is None:
            low_mm = middle_mm
        else:
            high_mm = middle_mm
    return low_mm


def build_steps(
    points: Sequence[Point],
    gems: Sequence[Point],
    settings: PackSettings,
    start: Pose,
    plan: Planner,
    line_refusal: LineRefusal,
    point_refusal: Refusal,
    *,
    empty_clearance_mm: float,
    bow: Point | None = None,
) -> tuple[tuple[Any, ...], ...]:
    """Return the Preset-style steps of one pack, every leg planned and checked; see the README."""
    suck_s, blow_s = settings.suck_wait_ms / 1000, settings.blow_wait_ms / 1000
    drop = next(point for point in points if point.kind == "drop")
    at_drop, travel_mm = drop.at(drop.z), drop.z  # Travel Height: the Drop Point's own z
    drop_reach_mm = math.hypot(drop.x, drop.y)

    def leg(
        row: Point, name: str, here: Pose, target: Pose, clearance_mm: float
    ) -> tuple[Any, ...]:
        try:
            return ("path", tuple(plan(here, target, clearance_mm)))
        except PackError as error:
            raise PackError(f"row {row.row}: {name}: {error}") from None

    def line(
        row: Point, name: str, here: Pose, target: Pose, clearance_mm: float | None
    ) -> tuple[Any, ...]:
        if why := line_refusal(here, target, clearance_mm):
            raise PackError(f"row {row.row}: {name}: {why}")
        return ("line", *target)

    steps: list[tuple[Any, ...]] = []
    here, from_name = start, "first leg, from the arm"

    def pick(
        spot: Point,
        noun: str,
        wait_s: float,
        carry_mm: float,
        goal: Pose,
        goal_name: str,
    ) -> list[tuple[Any, ...]]:
        at_spot, lift_mm = spot.at(spot.z), lift_height(spot, travel_mm, point_refusal)
        above_spot = spot.at(lift_mm)
        # The sideways Planned Path starts and ends over `slide_xy`: the Pulled-in Point for a far
        # spot (a path stretched out could leave the Reach Edge), else the spot itself.
        is_far = (reach_mm := math.hypot(spot.x, spot.y)) > drop_reach_mm
        if is_far:
            scale = drop_reach_mm / reach_mm
            slide_xy, slide_mm, slide_place = (
                (spot.x * scale, spot.y * scale),
                max(lift_mm, travel_mm),
                "its pulled-in point",
            )
        else:
            slide_xy, slide_mm, slide_place = (spot.x, spot.y), lift_mm, f"above its {noun}"
        slide_at_lift, slide_end = (*slide_xy, lift_mm, spot.r), (*slide_xy, slide_mm, spot.r)
        to_spot = [leg(spot, f"{from_name} to {slide_place}", here, slide_end, empty_clearance_mm)]
        if slide_mm > lift_mm:
            to_spot.append(
                line(
                    spot,
                    "descent, at its pulled-in point",
                    slide_end,
                    slide_at_lift,
                    empty_clearance_mm,
                )
            )
        if is_far:
            to_spot.append(
                line(
                    spot,
                    "push-out, at lift height",
                    slide_at_lift,
                    above_spot,
                    empty_clearance_mm,
                )
            )
        onto = "into its hole" if noun == "hole" else f"onto its {noun}"
        to_spot.append(line(spot, f"descent, {onto}", above_spot, at_spot, None))
        from_spot = [line(spot, f"climb, above its {noun}", at_spot, above_spot, None)]
        if is_far:
            from_spot.append(
                line(spot, "pull-in, at lift height", above_spot, slide_at_lift, carry_mm)
            )
        if slide_mm > lift_mm:
            from_spot.append(
                line(spot, "climb, at its pulled-in point", slide_at_lift, slide_end, carry_mm)
            )
        carry_name = f"carrying leg, from {slide_place} to {goal_name}"
        from_spot.append(leg(spot, carry_name, slide_end, goal, carry_mm))
        # Off after the suck wait (ADR-0026: off is holding): the piece is carried by the vacuum.
        # The spot is written empty just before the lift.
        return [
            *to_spot,
            ("pump", "suck"),
            ("wait", wait_s),
            ("pump", "off"),
            ("empty", spot.kind, spot.id),
            *from_spot,
        ]

    for number, gem in enumerate(gems, 1):
        steps += [
            (GEM_MARKER, number),
            *pick(gem, "hole", suck_s, CARRY_CLEARANCE_MM, at_drop, "the drop point"),
        ]
        here, from_name = at_drop, "leg from the drop point"
        steps += [("pump", "blow"), ("wait", blow_s), ("pump", "off")]
    if bow is not None:
        standby, bow_point, rod_bin = bow_rows(points)
        # Carried from Bow Standby on at the Bow Point's R; the standby row's own R is unused.
        at_standby = standby.at(standby.z)[:3] + (bow_point.r,)
        at_bow_point, at_bin = bow_point.at(bow_point.z), rod_bin.at(rod_bin.z)
        bow_suck_s = settings.bow_suck_wait_ms / 1000
        steps += [
            (BOW_MARKER,),
            *pick(bow, "bow spot", bow_suck_s, BOW_CLEARANCE_MM, at_standby, "bow standby"),
        ]
        steps += [
            line(
                bow_point,
                "line, from bow standby to the bow point",
                at_standby,
                at_bow_point,
                None,  # like a gem's descent: ends in contact, so no clearance over the floor
            ),
            ("wait", settings.bow_wait_ms / 1000),
            (ROD_MARKER,),
            line(bow_point, "line, back to bow standby", at_bow_point, at_standby, None),
            leg(
                rod_bin,
                "carrying leg, from bow standby to the rod bin",
                at_standby,
                at_bin,
                BOW_CLEARANCE_MM,
            ),
            ("pump", "blow"),
            ("wait", blow_s),
            ("pump", "off"),
        ]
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
        with POINTS_FILE_LOCK:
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
