"""Grid sweep of the Workspace Map through the running Teleop Bridge (029-09).

    python -m hub.teleop.sweep --transit-z 100 --dry-plan      # print the plan, send nothing
    python -m hub.teleop.sweep --transit-z 100                 # the first 20 points (--limit)
    python -m hub.teleop.sweep --transit-z 100 --limit 100000  # the whole map

`--transit-z` is the height (mm) the arm travels at between points: measure one the arm reaches
everywhere in the map (it reaches less far up than near the table). It must lie from the highest
Floor Surface in the map plus the hover height up to Z_MAX, or the sweep sends nothing.

Run the Bridge first, at a low speed (`python -m hub.teleop --speed 10`). The sweep sends the
same `move_to` and `move_path` messages the Bridge takes from the Quest or a script (UDP 9000) and
waits on Robot Status (UDP 9001) for each result before the next, so every point passes the
Bridge's own checks (Reach Edge, Reach Ceiling, Floor Surface, Z_MAX, the arm's InverseSolution()).
Its only rule of its own is the `--transit-z` bound; it never talks to the MG400. The Bridge sends
Robot Status to whoever sent last: keep the Quest (and any other sender) off the Bridge during a
sweep.

Rows are arcs at a constant distance from the base, at most 50 mm apart, from the nearest to the
farthest the Reach Edge reaches, swept back and forth. Points lie about 20 mm apart along a row,
10 mm above the Floor Surface. Floor the map filled from its neighbours (ADR-0039) is surveyed like
measured floor. Points outside the Reach Edge or above the Reach Ceiling are not sent. Near an
Unmeasured Edge (a map triangle whose corners differ by more than the hover, ADR-0042) a point,
and its neighbour when the line between them crosses one, hovers 10 mm above that triangle's
highest corner instead, so the sweep never runs under an obstacle edge the map never touched.

Each row runs as continuous stretches (`move_path`, ADR-0038, at most 100 points; a longer row is
several stretches). The Bridge refuses a whole path and names only its first failure, so a refused
`point i` is logged with its reason and left out, and the points either side are asked again as
stretches of their own. A refused `segment i` (the line from point i to i+1) splits there without
dropping a point: both points may be fine, only the line between them is not. A stretch is never
joined to another by a low move: the first move, each new stretch and each new row go up to the
transit height where the arm reports it is, across at that height, then down. A refused transit
move ends the sweep: the arm's solver may refuse a transit height it cannot reach, and only a
measured `--transit-z` avoids that.

No Robot Status within FIRST_STATUS_TIMEOUT_S of the first command means the Bridge is not
running. Ctrl+C or Esc, an alarm, a latched stop, a move with no answer or any error sends
`stop`, then `disable`, and ends the sweep. The sweep never enables the arm. The MG400's
E-stop stays the hard stop. The CSV has one line per point (done, refused with its reason, or
skipped) and one per transit move.
"""

import argparse
import csv
import json
import logging
import math
import re
import socket
import sys
import time
from collections import Counter
from collections.abc import Callable, Sequence
from dataclasses import dataclass, replace
from datetime import datetime
from pathlib import Path
from typing import Any, Protocol

from hub.teleop.core import MOVE_PATH_MAX_POINTS, STATUS_PORT, UDP_PORT, Z_MAX_MM
from hub.teleop.workspace_map import (
    MapFile,
    MeasuredWorkspaceMap,
    Triangle,
    WorkspaceMapError,
    floor_triangles,
    load_map_file,
)

logger = logging.getLogger("hub.teleop")

ROW_GAP_MM = 50.0  # rows are at most this far apart
# The first and last rows lie this far inside the Reach Edge's distances; more than ARRIVE_MM,
# so an arm reported just short of a target is still inside the Edge.
ROW_INSET_MM = 5.0
STEP_MM = 20.0  # points along a row are at most this far apart
HOVER_MM = 10.0  # above the Floor Surface
ARRIVE_MM = 2.0  # the reported pose is this close to the target when a move has finished
DEFAULT_LIMIT = 20
DEFAULT_MOVE_TIMEOUT_S = 30.0
# The answer to the opening `release`; later waits use the move timeout.
FIRST_STATUS_TIMEOUT_S = 3.0
NO_BRIDGE_MESSAGE = "no Robot Status from the Bridge — is it running?"
PATH_TIMEOUT_MM = 100.0  # a move_path waits the move timeout for each this much path length
# The Bridge names the first failure of a refused path: "point 3: ..." or "segment 3: ...".
_PATH_REFUSAL = re.compile(r"(?P<what>point|segment) (?P<index>\d+): (?P<why>.*)", re.DOTALL)
_POLL_S = 0.05
_ESC = "\x1b"

KIND_POINT = "point"
KIND_TRANSIT = "transit"
KIND_SKIPPED = "skipped"  # a point the sweep never sent

RESULT_DONE = "done"  # the Bridge's own words for a move
RESULT_REFUSED = "refused"
RESULT_SKIPPED = "skipped"  # a point the sweep never sent


@dataclass(frozen=True)
class Step:
    """One line of the plan: a point to survey, or a point left out."""

    kind: str
    row: int
    x_mm: float
    y_mm: float
    z_mm: float
    reach_mm: float  # distance from the base
    reason: str = ""  # why a skipped point was left out


def highest_floor_mm(content: MapFile) -> float:
    """Return the highest Floor Surface height the map knows (measured or filled, margin included).

    Falls back to the highest raw floor point when no grid cell is known inside the Reach Edge.

    Raises:
        WorkspaceMapError: the map has no floor points (`load_map_file` accepts an empty floor).
    """
    if not content.floor:
        raise WorkspaceMapError("the map has no floor points: record the floor first")
    coverage = MeasuredWorkspaceMap(content, z_max_mm=Z_MAX_MM).coverage()
    heights = [
        height
        for heights_row, known_row, filled_row in zip(
            coverage.heights, coverage.measured, coverage.filled, strict=True
        )
        for height, is_measured, is_filled in zip(heights_row, known_row, filled_row, strict=True)
        if is_measured or is_filled
    ]
    return max(heights or [z_mm for _, _, z_mm in content.floor])


def transit_z_problem(content: MapFile, transit_z_mm: float) -> str | None:
    """Return why `transit_z_mm` may not be used, or None when it is in bounds."""
    lowest_mm = highest_floor_mm(content) + HOVER_MM
    if not math.isfinite(transit_z_mm) or not lowest_mm <= transit_z_mm <= Z_MAX_MM:
        return (
            f"--transit-z {transit_z_mm:g} is out of bounds: it must be from {lowest_mm:g} mm "
            f"(highest Floor Surface plus {HOVER_MM:g} mm hover) to {Z_MAX_MM:g} mm (Z_MAX)"
        )
    return None


def plan_sweep(content: MapFile, transit_z_mm: float) -> list[Step]:
    """Return the points in order, skipped ones included.

    Z comes from the map's own Floor Surface; the Reach Edge and unmeasured floor come from its
    own `check` (it fills unmeasured floor, ADR-0039). That check does not depend on the height
    within the accepted `--transit-z` bounds, so the arm's own solver can still refuse a transit
    move, which ends the sweep: the measured `--transit-z` is what avoids that.
    """
    if len(content.edge) < 3:
        return []
    workspace_map = MeasuredWorkspaceMap(content, z_max_mm=Z_MAX_MM)
    edge = content.edge
    nearest_mm = min(
        _distance_to_side(start, end) for start, end in zip(edge, edge[1:] + edge[:1], strict=True)
    )
    farthest_mm = max(math.hypot(x_mm, y_mm) for x_mm, y_mm in edge)
    angles_rad = [math.atan2(y_mm, x_mm) for x_mm, y_mm in edge]
    first_rad, span_rad = min(angles_rad), max(angles_rad) - min(angles_rad)
    steps: list[Step] = []
    for row, reach_mm in enumerate(_row_reaches(nearest_mm, farthest_mm)):
        count = max(1, math.ceil(reach_mm * span_rad / STEP_MM))
        row_rad = [first_rad + span_rad * index / count for index in range(count + 1)]
        for angle_rad in row_rad[:: -1 if row % 2 else 1]:
            x_mm, y_mm = reach_mm * math.cos(angle_rad), reach_mm * math.sin(angle_rad)
            reason = workspace_map.check(x_mm, y_mm, transit_z_mm, content.r_deg)
            if reason:
                steps.append(Step(KIND_SKIPPED, row, x_mm, y_mm, 0.0, reach_mm, reason))
                continue
            z_mm = (workspace_map.floor_height(x_mm, y_mm) or 0.0) + HOVER_MM
            steps.append(Step(KIND_POINT, row, x_mm, y_mm, z_mm, reach_mm))
    return lift_over_unmeasured_edges(steps, floor_triangles(content))


def lift_over_unmeasured_edges(steps: list[Step], triangles: Sequence[Triangle]) -> list[Step]:
    """Lift points near an Unmeasured Edge to HOVER_MM above its highest corner (ADR-0042).

    A triangle whose corners differ by more than HOVER_MM is steep: an object's edge lies
    somewhere inside it, and its sloped surface can sit more than the hover below that edge. A
    point inside a steep triangle, or joined to its neighbour in the row by a line that crosses
    one, hovers above the highest corner of every such triangle. Both ends of such a line are
    lifted, so the whole line clears the triangle. Points are only ever raised, never dropped.
    """
    steep = [corners for corners in triangles if _rise_mm(corners) > HOVER_MM]
    lifted = list(steps)
    for index, step in enumerate(steps):
        if step.kind != KIND_POINT:
            continue
        here = (step.x_mm, step.y_mm)
        lines = [
            (here, (other.x_mm, other.y_mm))
            for other in (
                steps[index - 1] if index else None,
                steps[index + 1] if index + 1 < len(steps) else None,
            )
            if other and other.kind == KIND_POINT and other.row == step.row
        ]
        tops = [
            max(z_mm for _, _, z_mm in corners)
            for corners in steep
            if _in_triangle(here, corners)
            or any(_line_crosses_triangle(start, end, corners) for start, end in lines)
        ]
        if tops and max(tops) + HOVER_MM > step.z_mm:
            lifted[index] = replace(step, z_mm=max(tops) + HOVER_MM)
    return lifted


def _rise_mm(corners: Triangle) -> float:
    heights = [z_mm for _, _, z_mm in corners]
    return max(heights) - min(heights)


def _cross(o: tuple[float, float], a: tuple[float, float], b: tuple[float, float]) -> float:
    return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])


def _in_triangle(point: tuple[float, float], corners: Triangle) -> bool:
    a, b, c = ((x_mm, y_mm) for x_mm, y_mm, _ in corners)
    sides = (_cross(a, b, point), _cross(b, c, point), _cross(c, a, point))
    return all(side >= 0 for side in sides) or all(side <= 0 for side in sides)


def _lines_cross(
    p1: tuple[float, float],
    p2: tuple[float, float],
    q1: tuple[float, float],
    q2: tuple[float, float],
) -> bool:
    # Touching counts as crossing: the safe side.
    d1, d2 = _cross(q1, q2, p1), _cross(q1, q2, p2)
    d3, d4 = _cross(p1, p2, q1), _cross(p1, p2, q2)
    return d1 * d2 <= 0 and d3 * d4 <= 0


def _line_crosses_triangle(
    start: tuple[float, float], end: tuple[float, float], corners: Triangle
) -> bool:
    a, b, c = ((x_mm, y_mm) for x_mm, y_mm, _ in corners)
    return (
        _in_triangle(start, corners)
        or _in_triangle(end, corners)
        or any(_lines_cross(start, end, p, q) for p, q in ((a, b), (b, c), (c, a)))
    )


def stretches(steps: Sequence[Step]) -> list[list[Step]]:
    """Group the points to send into stretches: neighbours of one row with nothing skipped between.

    A stretch has at most MOVE_PATH_MAX_POINTS points; a longer one is cut (a transit joins them).
    """
    groups: list[list[Step]] = []
    open_row: int | None = None  # the row of the last group, while no skipped point ended it
    for step in steps:
        if step.kind != KIND_POINT:
            open_row = None
        elif open_row == step.row and len(groups[-1]) < MOVE_PATH_MAX_POINTS:
            groups[-1].append(step)
        else:
            groups.append([step])
            open_row = step.row
    return groups


def _row_reaches(nearest_mm: float, farthest_mm: float) -> list[float]:
    # Distances evenly spaced, at most ROW_GAP_MM apart, the first and last just inside the Edge.
    low_mm = max(nearest_mm + ROW_INSET_MM, 1.0)
    high_mm = farthest_mm - ROW_INSET_MM
    if high_mm <= low_mm:
        return [low_mm]
    count = math.ceil((high_mm - low_mm) / ROW_GAP_MM) + 1
    return [low_mm + (high_mm - low_mm) * index / (count - 1) for index in range(count)]


def limit_plan(steps: list[Step], limit: int) -> list[Step]:
    """Keep the steps up to the `limit`-th point to survey."""
    seen = 0
    for index, step in enumerate(steps):
        if step.kind == KIND_POINT:
            seen += 1
            if seen == limit:
                return steps[: index + 1]
    return steps


def _distance_to_side(start: tuple[float, float], end: tuple[float, float]) -> float:
    # Distance from the base (0, 0) to the segment start-end.
    (start_x, start_y), (end_x, end_y) = start, end
    length2 = (end_x - start_x) ** 2 + (end_y - start_y) ** 2
    along = 0.0
    if length2:
        along = max(
            0.0, min(1.0, -(start_x * (end_x - start_x) + start_y * (end_y - start_y)) / length2)
        )
    return math.hypot(start_x + along * (end_x - start_x), start_y + along * (end_y - start_y))


class Link(Protocol):
    """The two UDP directions of the Bridge, as the sweep sees them."""

    def send(self, message: dict[str, Any]) -> None:
        """Send one command to the Bridge."""

    def receive(self, timeout_s: float) -> dict[str, Any] | None:
        """Return the next Robot Status, or None when none arrives within `timeout_s`."""

    def drain(self) -> None:
        """Drop the Robot Status already waiting."""


class UdpLink:
    """The real Link: commands to `host`:9000, Robot Status on 9001 (its own socket)."""

    def __init__(self, host: str, port: int = UDP_PORT, status_port: int = STATUS_PORT) -> None:
        """Bind the status port and aim commands at the Bridge."""
        self._target = (host, port)
        self._out = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self._in = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self._in.bind(("0.0.0.0", status_port))

    def send(self, message: dict[str, Any]) -> None:
        """Send one command to the Bridge."""
        self._out.sendto(json.dumps(message).encode("utf-8"), self._target)

    def receive(self, timeout_s: float) -> dict[str, Any] | None:
        """Return the next Robot Status, or None on timeout; malformed packets are skipped."""
        self._in.settimeout(timeout_s)
        try:
            data, _ = self._in.recvfrom(4096)
            status = json.loads(data.decode("utf-8"))
        except (TimeoutError, BlockingIOError, ConnectionResetError):  # Blocking: timeout 0
            return None
        except (UnicodeDecodeError, json.JSONDecodeError):
            return None
        return status if isinstance(status, dict) else None

    def drain(self) -> None:
        """Drop the Robot Status already waiting."""
        while self.receive(0.0) is not None:
            pass


@dataclass(frozen=True)
class Record:
    """One CSV line."""

    step: Step
    result: str  # done / refused / skipped
    reason: str = ""


class _Abort(Exception):  # noqa: N818 - control flow, not an error
    """The sweep must end: the message says why."""


def _alarm(status: dict[str, Any]) -> str | None:
    # Only an "enabled" status is trusted: "unknown" carries a made-up pose (the Bridge's last
    # target, maybe a refused one) and "drag" a pose moved by hand.
    if status.get("mode") == "error" or status.get("error_id", 0):
        return f"alarm: mode {status.get('mode')}, error_id {status.get('error_id')}"
    if status.get("stop_latched"):
        return "stop latched"
    if status.get("mode") != "enabled":
        return f"the arm is not enabled: mode {status.get('mode')}"
    return None


def _no_key() -> bool:
    return False


def esc_pressed() -> bool:
    """Return True when Esc was typed on the console (Windows; elsewhere always False)."""
    try:
        import msvcrt  # noqa: PLC0415 - Windows-only
    except ImportError:
        return False
    while msvcrt.kbhit():
        if msvcrt.getwch() == _ESC:
            return True
    return False


def _is_number(value: object) -> bool:
    return type(value) in (int, float) and math.isfinite(value)  # type: ignore[arg-type]


def _is_finished(status: dict[str, Any], command: str, target: tuple[float, float, float]) -> bool:
    if status.get("last_command") != command:
        return False
    if status.get("result") == RESULT_REFUSED:
        return True  # `_clear_refusal` keeps an old refusal from being taken for this
    pose = (status.get("x"), status.get("y"), status.get("z"))
    if status.get("result") != RESULT_DONE or not all(map(_is_number, pose)):
        return False
    return math.dist(pose, target) <= ARRIVE_MM  # type: ignore[arg-type]


class _Sweeper:
    """Sends the moves one at a time and keeps what it needs to end safely."""

    def __init__(
        self,
        link: Link,
        r_deg: float,
        move_timeout_s: float,
        transit_z_mm: float,
        clock: Callable[[], float],
        is_esc: Callable[[], bool],
    ) -> None:
        self._link, self._r_deg, self._timeout_s = link, r_deg, move_timeout_s
        self._transit_z_mm = transit_z_mm
        self._clock, self._is_esc = clock, is_esc
        self.records: list[Record] = []

    def run(self, steps: Sequence[Step]) -> None:
        # An earlier session may have left a refusal in Robot Status: overwrite it first. The
        # answer to this first command is what tells whether the Bridge is running at all.
        self._clear_refusal(FIRST_STATUS_TIMEOUT_S, NO_BRIDGE_MESSAGE)
        for step in steps:
            if step.kind == KIND_SKIPPED:
                self.records.append(Record(step, RESULT_SKIPPED, step.reason))
        work = stretches(steps)
        while work:
            work[:0] = self._stretch(work.pop(0))

    def _stretch(self, points: list[Step]) -> list[list[Step]]:
        # Run one stretch via a transit; return what is left to run when the Bridge refused it.
        self._transit(points[0])
        status = self._move_path(points)
        if status.get("result") == RESULT_DONE:
            self.records.extend(Record(point, RESULT_DONE) for point in points)
            return []
        reason = str(status.get("reason", ""))
        self._clear_refusal()
        named = _PATH_REFUSAL.match(reason)
        index = int(named["index"]) if named else len(points)
        if not named or index >= len(points):  # no usable index: every point is refused
            self.records.extend(Record(point, RESULT_REFUSED, reason) for point in points)
            return []
        if named["what"] == "segment":
            # Segment i joins points i and i+1, each maybe fine on its own: split there, drop none.
            logger.warning("[sweep] %s; the stretch is split there", reason)
            return [part for part in (points[: index + 1], points[index + 1 :]) if part]
        self.records.append(Record(points[index], RESULT_REFUSED, named["why"]))
        return [part for part in (points[:index], points[index + 1 :]) if part]

    def _transit(self, step: Step) -> None:
        # Up or down at the reported pose (never at a point the arm may not have reached),
        # then across.
        here_x_mm, here_y_mm = self._reported_xy()
        for x_mm, y_mm in ((here_x_mm, here_y_mm), (step.x_mm, step.y_mm)):
            move = Step(KIND_TRANSIT, step.row, x_mm, y_mm, self._transit_z_mm, step.reach_mm)
            result, reason = self._move(x_mm, y_mm, self._transit_z_mm)
            self.records.append(Record(move, result, reason))
            if result != RESULT_DONE:
                raise _Abort(f"transit move refused: {reason}")

    def _reported_xy(self) -> tuple[float, float]:
        self._link.drain()

        def has_pose(status: dict[str, Any]) -> bool:
            return _is_number(status.get("x")) and _is_number(status.get("y"))

        status = self._wait(has_pose, "a Robot Status with a pose")
        return float(status["x"]), float(status["y"])

    def _move_path(self, points: list[Step]) -> dict[str, Any]:
        # Returns the Robot Status that ends it: done at the last point, or refused. The wait
        # grows with the path: the move timeout covers each PATH_TIMEOUT_MM of it.
        self._link.drain()
        self._link.send(
            {
                "type": "move_path",
                "points": [
                    {"x": p.x_mm, "y": p.y_mm, "z": p.z_mm, "r": self._r_deg} for p in points
                ],
            }
        )
        last = (points[-1].x_mm, points[-1].y_mm, points[-1].z_mm)
        length_mm = sum(
            math.dist((a.x_mm, a.y_mm, a.z_mm), (b.x_mm, b.y_mm, b.z_mm))
            for a, b in zip(points, points[1:], strict=False)
        )
        return self._wait(
            lambda status: _is_finished(status, "move_path", last),
            "a move_path",
            self._timeout_s * max(1, math.ceil(length_mm / PATH_TIMEOUT_MM)),
        )

    def _move(self, x_mm: float, y_mm: float, z_mm: float) -> tuple[str, str]:
        self._link.drain()
        self._link.send({"type": "move_to", "x": x_mm, "y": y_mm, "z": z_mm, "r": self._r_deg})

        status = self._wait(
            lambda status: _is_finished(status, "move_to", (x_mm, y_mm, z_mm)), "a move_to"
        )
        return str(status["result"]), str(status.get("reason", ""))

    def _clear_refusal(
        self, timeout_s: float | None = None, timeout_message: str | None = None
    ) -> None:
        # Robot Status keeps the last result until another command runs, so a second refusal
        # would look like the first. `release` (it only ends an Engage) overwrites it.
        self._link.send({"type": "release"})
        self._wait(
            lambda status: status.get("last_command") == "release",
            "release",
            timeout_s,
            timeout_message,
        )

    def _wait(
        self,
        is_done: Callable[[dict[str, Any]], bool],
        what: str,
        timeout_s: float | None = None,
        timeout_message: str | None = None,
    ) -> dict[str, Any]:
        # The first Robot Status for which `is_done`; ends the sweep on an alarm, Esc or timeout
        limit_s = self._timeout_s if timeout_s is None else timeout_s
        deadline_s = self._clock() + limit_s
        while True:
            if self._is_esc():
                raise _Abort("Esc pressed")
            status = self._link.receive(_POLL_S)
            if status is not None:
                alarm = _alarm(status)
                if alarm:
                    raise _Abort(alarm)
                if is_done(status):
                    return status
            if self._clock() >= deadline_s:
                raise _Abort(timeout_message or f"no answer to {what} in {limit_s:g} s")


def run_sweep(
    link: Link,
    steps: Sequence[Step],
    r_deg: float,
    *,
    transit_z_mm: float,
    move_timeout_s: float = DEFAULT_MOVE_TIMEOUT_S,
    clock: Callable[[], float] = time.monotonic,
    is_esc: Callable[[], bool] = _no_key,
) -> tuple[list[Record], str]:
    """Send each stretch as a move_path and wait for its result; return the records and end reason.

    The end reason is "" when the whole plan ran. On Ctrl+C, Esc, an alarm, a latched stop, a
    move with no answer, no Robot Status at all from the Bridge, a refused transit move or any
    error it sends `stop`, then `disable`
    (disable even if `stop` could not be sent); never `enable`.
    """
    sweeper = _Sweeper(link, r_deg, move_timeout_s, transit_z_mm, clock, is_esc)
    try:
        sweeper.run(steps)
        return sweeper.records, ""
    except _Abort as stop:
        ended = str(stop)
    except KeyboardInterrupt:
        ended = "Ctrl+C"
    except Exception as error:  # noqa: BLE001 - whatever went wrong, the arm must be stopped
        logger.exception("[sweep] error")
        ended = f"error: {type(error).__name__}: {error}"
    for command in ("stop", "disable"):
        try:
            link.send({"type": command})
        except BaseException:  # noqa: BLE001 - even a second Ctrl+C: the next one is still sent
            logger.exception("[sweep] could not send %s", command)
            ended += f"; {command} was interrupted"
    return sweeper.records, ended


def write_csv(path: Path, records: Sequence[Record]) -> None:
    """Write one line per point or transit move."""
    with path.open("w", newline="", encoding="utf-8") as file:
        writer = csv.writer(file)
        writer.writerow(["kind", "row", "x_mm", "y_mm", "z_mm", "reach_mm", "result", "reason"])
        for record in records:
            step = record.step
            kind = KIND_POINT if step.kind == KIND_SKIPPED else step.kind
            numbers = (step.x_mm, step.y_mm, step.z_mm, step.reach_mm)
            writer.writerow(
                [kind, step.row, *(f"{value:.1f}" for value in numbers), record.result]
                + [record.reason]
            )


def summarize(records: Sequence[Record]) -> list[str]:
    """One line per distance band (row) over the surveyed points; transit moves do not count."""
    bands: dict[int, Counter[str]] = {}
    reach_mm: dict[int, float] = {}
    for record in records:
        step = record.step
        if step.kind == KIND_TRANSIT:
            continue
        bands.setdefault(step.row, Counter())
        reach_mm[step.row] = step.reach_mm
        if record.result == RESULT_DONE:
            bands[step.row][RESULT_DONE] += 1
        elif record.result == RESULT_REFUSED:
            bands[step.row][f"{RESULT_REFUSED} ({record.reason})"] += 1
        else:
            bands[step.row][record.reason or record.result] += 1
    return [
        f"reach {reach_mm[row]:.0f}: "
        + ", ".join(f"{count} {what}" for what, count in counts.items())
        for row, counts in sorted(bands.items())
    ]


def _at_least_one(text: str) -> int:
    value = int(text)
    if value < 1:
        raise argparse.ArgumentTypeError(f"must be 1 or more, not {value}")
    return value


def main(argv: Sequence[str] | None = None) -> int:
    """Run the sweep; return the process exit code."""
    from hub.teleop.__main__ import DEFAULT_WORKSPACE_MAP  # noqa: PLC0415 - heavy shell imports

    parser = argparse.ArgumentParser(
        prog="python -m hub.teleop.sweep",
        description=__doc__,
        formatter_class=argparse.RawDescriptionHelpFormatter,
    )
    parser.add_argument("--map", type=Path, default=DEFAULT_WORKSPACE_MAP, help="Workspace Map")
    parser.add_argument("--host", default="127.0.0.1", help="the Teleop Bridge's address")
    parser.add_argument(
        "--limit", type=_at_least_one, default=DEFAULT_LIMIT, help="points to survey (1 or more)"
    )
    parser.add_argument(
        "--transit-z",
        type=float,
        required=True,
        help="mm to travel at between points: a measured height the arm reaches, from the highest "
        "Floor Surface plus the hover height up to Z_MAX",
    )
    parser.add_argument("--dry-plan", action="store_true", help="print the plan, send nothing")
    parser.add_argument("--csv", type=Path, help="CSV file (default: sweep-<time>.csv)")
    parser.add_argument("--timeout", type=float, default=DEFAULT_MOVE_TIMEOUT_S, help="s per move")
    args = parser.parse_args(argv)
    logging.basicConfig(level=logging.INFO, format="%(message)s")
    try:
        content = load_map_file(args.map)
        problem = transit_z_problem(content, args.transit_z)
    except WorkspaceMapError as error:
        parser.error(str(error))
    if problem:
        parser.error(problem)  # before any message is sent
    steps = limit_plan(plan_sweep(content, args.transit_z), args.limit)
    if args.dry_plan:
        for step in steps:
            print(  # noqa: T201 - the console is the interface
                f"{step.kind:8} row {step.row} x {step.x_mm:7.1f} y {step.y_mm:7.1f} "
                f"z {step.z_mm:6.1f} reach {step.reach_mm:5.1f} {step.reason}".rstrip()
            )
        groups = stretches(steps)
        print(f"{len(groups)} stretches, each reached via a transit")  # noqa: T201
        points = sum(step.kind == KIND_POINT for step in steps)
        print(f"{points} points to survey, nothing sent")  # noqa: T201
        return 0
    link = UdpLink(args.host)
    print("Sweeping through the Bridge; Esc or Ctrl+C stops and disables the arm.")  # noqa: T201
    records, ended = run_sweep(
        link,
        steps,
        content.r_deg,
        transit_z_mm=args.transit_z,
        move_timeout_s=args.timeout,
        is_esc=esc_pressed,
    )
    path = args.csv or Path(f"sweep-{datetime.now():%Y%m%d-%H%M%S}.csv")
    write_csv(path, records)
    for line in summarize(records):
        print(line)  # noqa: T201
    print(f"CSV: {path}")  # noqa: T201
    if ended:
        print(f"STOPPED ({ended}): stop and disable sent; enable the arm by hand.")  # noqa: T201
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
