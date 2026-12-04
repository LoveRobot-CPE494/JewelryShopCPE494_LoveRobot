"""Grid sweep of the Workspace Map through the running Teleop Bridge (029-09).

    python -m hub.teleop.sweep --dry-plan             # print the plan, send nothing
    python -m hub.teleop.sweep                        # the first 20 points (--limit)
    python -m hub.teleop.sweep --limit 100000         # the whole map

Run the Bridge first, at a low speed (`python -m hub.teleop --speed 10`). The sweep sends the
same `move_to` messages the Quest does (UDP 9000) and waits on Robot Status (UDP 9001) for each
result before the next, so every point passes the Bridge's own checks (Reach Edge, unmeasured
floor, Floor Surface, Z_MAX, the arm's InverseSolution()). It holds no safety rule of its own and
never talks to the MG400. The Bridge sends Robot Status to whoever sent last: keep the Quest
(and any other sender) off the Bridge during a sweep.

Rows are arcs at a constant distance from the base, at most 50 mm apart, from the nearest to the
farthest the Reach Edge reaches, swept back and forth. Points lie about 20 mm apart along a row,
50 mm above the Floor Surface. Points outside the Reach Edge or on unmeasured floor are not sent;
the Bridge's refusals are logged and the sweep goes on.

Low moves run only between neighbouring points of one row. Everything else (the first move, a
new row, after a skipped or refused point) goes straight up to Z_MAX where the arm reports it
is, across at Z_MAX, then down.

Ctrl+C or Esc, an alarm, a latched stop, a move with no answer or any error sends `stop`, then
`disable`, and ends the sweep. The sweep never enables the arm. The MG400's E-stop stays the
hard stop. The CSV has one line per point or transit move.
"""

import argparse
import csv
import json
import logging
import math
import socket
import sys
import time
from collections import Counter
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path
from typing import Any, Protocol

from hub.teleop.core import STATUS_PORT, UDP_PORT, Z_MAX_MM
from hub.teleop.workspace_map import (
    MapFile,
    MeasuredWorkspaceMap,
    WorkspaceMapError,
    load_map_file,
)

logger = logging.getLogger("hub.teleop")

ROW_GAP_MM = 50.0  # rows are at most this far apart
# The first and last rows lie this far inside the Reach Edge's distances; more than ARRIVE_MM,
# so an arm reported just short of a target is still inside the Edge.
ROW_INSET_MM = 5.0
STEP_MM = 20.0  # points along a row are at most this far apart
HOVER_MM = 50.0  # above the Floor Surface
ARRIVE_MM = 2.0  # the reported pose is this close to the target when a move has finished
DEFAULT_LIMIT = 20
DEFAULT_MOVE_TIMEOUT_S = 30.0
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
    is_via_top: bool = False  # arrive from Z_MAX: first point, new row, or something skipped before


def plan_sweep(content: MapFile) -> list[Step]:
    """Return the points in order, skipped ones included, each marked low-move or via Z_MAX.

    Z comes from the map's own Floor Surface; the Reach Edge and unmeasured floor come from its
    own `check`, asked at Z_MAX so only those two can refuse.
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
    last_row = -1  # the row of the last point that will be sent
    is_unbroken = False  # no skipped point since the last one that will be sent
    for row, reach_mm in enumerate(_row_reaches(nearest_mm, farthest_mm)):
        count = max(1, math.ceil(reach_mm * span_rad / STEP_MM))
        row_rad = [first_rad + span_rad * index / count for index in range(count + 1)]
        for angle_rad in row_rad[:: -1 if row % 2 else 1]:
            x_mm, y_mm = reach_mm * math.cos(angle_rad), reach_mm * math.sin(angle_rad)
            reason = workspace_map.check(x_mm, y_mm, Z_MAX_MM, content.r_deg)
            if reason:
                steps.append(Step(KIND_SKIPPED, row, x_mm, y_mm, 0.0, reach_mm, reason))
                is_unbroken = False
                continue
            z_mm = (workspace_map.floor_height(x_mm, y_mm) or 0.0) + HOVER_MM
            is_via_top = row != last_row or not is_unbroken
            steps.append(Step(KIND_POINT, row, x_mm, y_mm, z_mm, reach_mm, is_via_top=is_via_top))
            last_row, is_unbroken = row, True
    return steps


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


class _Sweeper:
    """Sends the moves one at a time and keeps what it needs to end safely."""

    def __init__(
        self,
        link: Link,
        r_deg: float,
        move_timeout_s: float,
        clock: Callable[[], float],
        is_esc: Callable[[], bool],
    ) -> None:
        self._link, self._r_deg, self._timeout_s = link, r_deg, move_timeout_s
        self._clock, self._is_esc = clock, is_esc
        self.records: list[Record] = []
        self._is_low_ok = False  # the arm is where the last done point left it

    def run(self, steps: Sequence[Step]) -> None:
        # An earlier session may have left a refusal in Robot Status: overwrite it first.
        self._clear_refusal()
        for step in steps:
            if step.kind == KIND_SKIPPED:
                self.records.append(Record(step, RESULT_SKIPPED, step.reason))
                continue
            if step.is_via_top or not self._is_low_ok:
                self._transit(step)
            result, reason = self._move(step.x_mm, step.y_mm, step.z_mm)
            self.records.append(Record(step, result, reason))
            self._is_low_ok = result == RESULT_DONE
            if not self._is_low_ok:
                self._clear_refusal()

    def _transit(self, step: Step) -> None:
        # Up at the reported pose (never at a point the arm may not have reached), then across.
        here_x_mm, here_y_mm = self._reported_xy()
        for x_mm, y_mm in ((here_x_mm, here_y_mm), (step.x_mm, step.y_mm)):
            move = Step(KIND_TRANSIT, step.row, x_mm, y_mm, Z_MAX_MM, step.reach_mm)
            result, reason = self._move(x_mm, y_mm, Z_MAX_MM)
            self.records.append(Record(move, result, reason))
            if result != RESULT_DONE:
                raise _Abort(f"transit move refused: {reason}")

    def _reported_xy(self) -> tuple[float, float]:
        self._link.drain()

        def has_pose(status: dict[str, Any]) -> bool:
            return _is_number(status.get("x")) and _is_number(status.get("y"))

        status = self._wait(has_pose, "a Robot Status with a pose")
        return float(status["x"]), float(status["y"])

    def _move(self, x_mm: float, y_mm: float, z_mm: float) -> tuple[str, str]:
        self._link.drain()
        self._link.send({"type": "move_to", "x": x_mm, "y": y_mm, "z": z_mm, "r": self._r_deg})

        def finished(status: dict[str, Any]) -> bool:
            if status.get("last_command") != "move_to":
                return False
            if status.get("result") == RESULT_REFUSED:
                return True  # `_clear_refusal` keeps an old refusal from being taken for this
            pose = (status.get("x"), status.get("y"), status.get("z"))
            if status.get("result") != RESULT_DONE or not all(map(_is_number, pose)):
                return False
            return math.dist(pose, (x_mm, y_mm, z_mm)) <= ARRIVE_MM  # type: ignore[arg-type]

        status = self._wait(finished, "a move_to")
        return str(status["result"]), str(status.get("reason", ""))

    def _clear_refusal(self) -> None:
        # Robot Status keeps the last result until another command runs, so a second refusal
        # would look like the first. `release` (it only ends an Engage) overwrites it.
        self._link.send({"type": "release"})
        self._wait(lambda status: status.get("last_command") == "release", "release")

    def _wait(self, is_done: Callable[[dict[str, Any]], bool], what: str) -> dict[str, Any]:
        # The first Robot Status for which `is_done`; ends the sweep on an alarm, Esc or timeout.
        deadline_s = self._clock() + self._timeout_s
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
                raise _Abort(f"no answer to {what} in {self._timeout_s:g} s")


def run_sweep(
    link: Link,
    steps: Sequence[Step],
    r_deg: float,
    *,
    move_timeout_s: float = DEFAULT_MOVE_TIMEOUT_S,
    clock: Callable[[], float] = time.monotonic,
    is_esc: Callable[[], bool] = _no_key,
) -> tuple[list[Record], str]:
    """Send each point's move_to and wait for its result; return the records and why it ended.

    The end reason is "" when the whole plan ran. On Ctrl+C, Esc, an alarm, a latched stop, a
    move with no answer, a refused transit move or any error it sends `stop`, then `disable`
    (disable even if `stop` could not be sent); never `enable`.
    """
    sweeper = _Sweeper(link, r_deg, move_timeout_s, clock, is_esc)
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
    parser.add_argument("--dry-plan", action="store_true", help="print the plan, send nothing")
    parser.add_argument("--csv", type=Path, help="CSV file (default: sweep-<time>.csv)")
    parser.add_argument("--timeout", type=float, default=DEFAULT_MOVE_TIMEOUT_S, help="s per move")
    args = parser.parse_args(argv)
    logging.basicConfig(level=logging.INFO, format="%(message)s")
    try:
        content = load_map_file(args.map)
    except WorkspaceMapError as error:
        parser.error(str(error))
    steps = limit_plan(plan_sweep(content), args.limit)
    if args.dry_plan:
        for step in steps:
            note = "via Z_MAX" if step.is_via_top and step.kind == KIND_POINT else step.reason
            print(  # noqa: T201 - the console is the interface
                f"{step.kind:8} row {step.row} x {step.x_mm:7.1f} y {step.y_mm:7.1f} "
                f"z {step.z_mm:6.1f} reach {step.reach_mm:5.1f} {note}".rstrip()
            )
        points = sum(step.kind == KIND_POINT for step in steps)
        print(f"{points} points to survey, nothing sent")  # noqa: T201
        return 0
    link = UdpLink(args.host)
    print("Sweeping through the Bridge; Esc or Ctrl+C stops and disables the arm.")  # noqa: T201
    records, ended = run_sweep(
        link, steps, content.r_deg, move_timeout_s=args.timeout, is_esc=esc_pressed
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
