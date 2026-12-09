# Dobot (PC / Python)

The hub on the PC ([ADR-0001](../Docs/adr/0001-pc-orchestrator-hub.md)):
- Receives Orders from the Quest (WebSocket/MQTT, not decided yet: Q-02); Teleop goes to the separate Teleop Bridge over UDP (see below)
- Drives the MG400 over TCP/IP (port 29999 dashboard, 30003 motion, 30004 feedback), including the two-mode pump through DO9 (suck) and DO10 (blow) ([ADR-0002](../Docs/adr/0002-suction-cup-end-effector.md), [ADR-0026](../Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
- Drives the conveyor and reads the bag sensor through the MG400's I/O, and drives the Arduino UNO (Bag Closer servo) over Serial ([ADR-0016](../Docs/adr/0016-mg400-io-runs-conveyor-uno-only-bag-closer.md))

## Teleop Bridge (`src/hub/teleop/`)

The Teleop Bridge ([ADR-0017](../Docs/adr/0017-teleop-udp-bridge-relative-mapping.md)) is the program to run. From `Dobot/` with the venv active:

```
python -m hub.teleop --dry-run          # no arm: logs each command instead
python -m hub.teleop --ip 192.168.1.6   # the real arm (--port 9000, --speed 30 by default)
```

To compare headset follow modes, run these separately with the same input:

```powershell
python -m hub.teleop --dry-run --trace-follow
python -m hub.teleop --dry-run --trace-follow --linear-follow
```

`--linear-follow` streams the Controller during Engage as blended MovL moves (`CP`), 25 times a
second by default (`--stream-hz`, more than 0 and at most 200; the headset sends at most once a
frame, and every move waits on the arm's IK check, so raise it only while `--trace-follow` shows
the arm call well under 1/rate), without waiting for each to finish (mode B in
[the command-mode note](../Docs/research/mg400-teleop-command-mode.md)). At most 2 targets are
left ahead of the arm, so a lost stream coasts that far at most, and nothing is sent from a pose
older than 0.2 s. A 1-euro filter on real time replaces the per-tick smoothing, with a 1 mm
deadband. Every target and the straight line to it from the last one are checked against the
Workspace Map, and targets under the floor are raised onto it. When Engage ends, the Bridge waits
for the queued moves before anything else moves. Without the flag, follow is a blocking MovJ.

### Fixed yaw

`--fixed-yaw DEG` ignores where the Controller points at Engage: the arm's front (+X) is headset
+Z turned DEG clockwise, seen from above, so hand moves follow the headset's own axes wherever the
Controller points. `scripts\start-bridge.cmd` passes `--fixed-yaw 180` (tested on the real arm,
2026-12-09: the easiest to play), and so do the Robot tasks; `--fixed-yaw point` goes back to the
Controller's pointing. Pick the value by where the player stands, with compass names as the lab
uses them:

| `--fixed-yaw` | Player's side |
|---|---|
| `180` (default) | North |
| `0` | South |
| `90` | East |
| `270` | West |

To change it:

- **Run Task:** "Robot: MovL (pick fixed yaw)" asks for the value.
- **Command line on the Robot PC:** `scripts\start-bridge.cmd --linear-follow --trace-follow --fixed-yaw 90`
  (the last `--fixed-yaw` wins over the default).
- **From this PC:** `powershell -ExecutionPolicy Bypass -File Dobot\scriptsobot.ps1 -Bridge -BridgeArgs '--linear-follow --trace-follow --fixed-yaw 90'`

Check it: recenter while facing the table, Engage, and move the hand to your right; the tip must
go to your right too. If it goes another way, try the next value. A recenter turns headset space,
so check again after one. The `[engage]` log line shows the yaw in use and whether it was fixed.
`--trace-follow` logs time from pose receipt to follow, preparation time, and time in the arm
call. Dry-run logs measure Bridge work. Actual movement and stopping times require the real
arm with the [remote-run safety rule](../Docs/lan/LAN_SETUP.md#1-remote-run-safety-rule-read-first).

`--suck-do 9` and `--blow-do 10` (the defaults) name the pump's digital outputs; the Bridge refuses to start when they are equal.

`--conveyor-do 2` (the default) names the conveyor's output and must differ from both pump outputs; `--conveyor-max-s 30` (the default, more than 0) is how long the conveyor runs after an On before the Bridge switches it off. `--exit-time-s 10` (the default) is how long an Order runs the conveyor after its pack; the Bridge refuses to start unless it is more than 0 and under `--conveyor-max-s`. `--pack-timeout-s 300` (the default, more than 0) is how long an Order's pack may run before the Bridge halts the arm and fails the Order.

It receives UDP on port 9000 and drives the MG400:
- `core.py`: no sockets or threads. Clamps every move to the safe workspace (reach 225-365 mm, Z, R), filters jitter, follows only fresh poses, and handles `stop`. All the Teleop limits live here. With a Workspace Map, a target is refused instead when it is outside its Reach Edge or closer than `EDGE_INSET_MM` inside it ([ADR-0037](../Docs/adr/0037-margins-inside-the-reach-edge-and-reach-ceiling.md)), below its Floor Surface (a jog target is raised onto it instead, below) or above Z_MAX, and the 225-365 mm reach band is not applied while the arm's own `InverseSolution()` checks every move; it still applies when that check is off ([ADR-0036](../Docs/adr/0036-reach-edge-replaces-the-estimated-reach-band.md)).
- `mg400_arm.py`: the MG400 adapter over the dashboard (29999) and motion (30003) ports, with the IK check and error recovery.
- `__main__.py`: the UDP listener, the 10 Hz control loop, and Robot Status (JSON, 4 times a second) to the last sender on UDP 9001 ([ADR-0024](../Docs/adr/0024-robot-panel-presets-and-robot-status.md)).

Robot beacon (`beacon.py`, [ADR-0023](../Docs/adr/0023-lan-host-address-and-udp-discovery.md)): once a second, `--dry-run` included, the Bridge broadcasts an 11-byte beacon (role `robot`, magic `JSRB`) with its LAN IPv4 and the Teleop port to UDP **7778** (the discovery port), so the Quest fills in the Robot Address with Automatic IP in LAN on. With two network cards it announces the one the MG400 (`--ip`) is not on; override with `--beacon-ip`. Firewall: outbound UDP 7778 is allowed by default on Windows; if outbound is blocked, allow it. `setup-lan.ps1 -Role robot` adds no rule for it.

Engage and the pump ([ADR-0026](../Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md)):
- `engage` (x, y, z of the Controller, m) may carry `yaw` and `scale`. `yaw` is the Controller's forward direction flattened onto the floor, in degrees clockwise seen from above (Unity: `atan2(forward.x, forward.z)`); the Bridge takes it once and turns the floor-plane mapping by it until Engage ends, so a move the way the Controller pointed goes to the arm's front (+X). Up/down is never turned, and turning the Controller during Engage does nothing. Missing means 0. A yaw that is not a finite number is skipped as a bad message (Robot Status: result `refused`, reason `bad message: ...`); nothing moves and any current Engage ends. `scale` multiplies the move and is clamped to 0.025-1; missing or not a number means 1. It is never above 1×.
- `pump` (`mode`: `suck`, `off` or `blow`) switches DO9 and DO10. Every switch turns the other output off first, so both are never on together. `off` is holding: the Gem Piece stays on by vacuum. The old `grip` (`value` 1 = suck, 0 = off) maps to it.
- `pump` and `grip` work only while Engaged; otherwise they touch no output and are refused with reason `not engaged`. A `grip` field inside a `pose` message is dropped silently while not Engaged (no Robot Status report). Every end of Engage (`release`, `stop`, `disable`, `home`, `joint`, `jog`, `move_to`, `move_path`, a Preset starting) sets the pump off. Nothing ever blows on its own. `--dry-run` logs each pump change (`[pump] suck`) and its DO calls.
- Robot Status carries `pump` (`suck`, `off` or `blow`; `off` before the first command) and still `suction` (true only while sucking) until the Unity side moves to `pump`.

The conveyor ([ADR-0016](../Docs/adr/0016-mg400-io-runs-conveyor-uno-only-bag-closer.md), spec #494):
- `conveyor` (`on`: `true` or `false`, a JSON bool) switches the conveyor's output (DO2). On is refused with reason `arm in error` while the arm is in error; otherwise it works whatever the state (disabled, stopped, engaged, a Preset or `pack` running). Off is always accepted.
- The Bridge switches it off on `stop`, on `disable` (even when the arm's disable fails), when the arm goes into error (the mode is read at most once a second while it runs), `--conveyor-max-s` after the last On, and on exit. `resume` never switches it back on. A failed off write is logged and retried every tick.
- Robot Status carries `conveyor_on` and `conveyor_s_left` (seconds until the cap, 0 when off). `--dry-run` logs the output write instead.

Robot Panel commands on 9000: `enable`, `disable`, `clear_error`, `resume`, `jog` (axis `x`/`y`/`z`, step ±1/10/50 mm) and `move_to` (x, y, z, r). After `stop`, every move is refused until `resume` or `engage`; after `disable`, until `enable`. A `jog` runs as a short Planned Path from the arm's real pose (below), so it is refused when that pose is unreadable. With a Workspace Map, a jog target under the Floor Surface is raised onto it instead of refused: a jog down stops on the table, and a jog sideways at the bottom slides along the table or, with a small hop at 45°, onto a block. A jog outside the Reach Edge (or within 10 mm of it), above the Reach Ceiling or above Z_MAX is still refused, with nothing sent.

`home` and every Preset `move` and `home` step run as a Planned Path too, like a `move_to`: a step whose path is impossible stops the Preset (pump off) with the reason. `home` is a Planned Path to HOME_POSE (284.6, 0, 121.2, 0; read from Robot Status after a JointMovJ(0,0,0,0) on 2026-12-08), refused with the reason, never clamped, when the map or Z_MAX does not hold it. Like any Planned Path it starts from the arm's real pose, so `home` is refused when that pose is unreadable or outside the map (`start ...; jog out first`): jog back into the map first, or, as a last resort, send `joint 0 0 0 0` (unchecked, below). `joint` (j1-j4, degrees) stays an expert command: it is a JointMovJ, so its path is **not planned or checked**; the Bridge logs `[joint] UNCHECKED` on each one. Mind the base and obstacles yourself.

A `move_to` runs as a Planned Path (ADR-0040): blended linear points that curve around the base, checked like a `move_path` before anything moves. With a Workspace Map it goes over what the map shows: wherever the Floor Surface + 10 mm is above the path, the tip rises on a 45° ramp, stays above it and comes back down to the target the same way (only the climb out of a start, or the descent into a target, that is itself lower may run under that line). It is refused, with nothing sent, only when no path works: the reason names the point, e.g. `point 3 (307, -43, 155): above Z_MAX`.

`move_path` (`points`: 1-100 objects of x, y, z, r; sent by the grid sweep on the PC, not the Quest, ADR-0038) runs the points as one blended linear move (MovL with `CP`). Every point, and the straight line between neighbours every 2.5 mm, is checked against the Workspace Map (with no map: points clamped like `move_to`, lines kept inside the reach band), and every point with the arm's `InverseSolution()`, before anything moves: one refusal sends nothing, and Robot Status reports `refused` with reason `point <index>: <why>` or `segment <index>: <why>` (the segment from point `index` to the next). `done` comes when the arm reaches the last point; `stop` halts a running path.

Example messages for every command and Robot Status packets: [`contract/teleop_examples.json`](contract/teleop_examples.json), read by the Python tests (and meant for the Unity tests).

### Preset Actions (`presets.json`)

The Robot Panel's Preset buttons run a Preset from [`presets.json`](presets.json), read when the Bridge starts (`--presets <file>` to use another; a missing or unreadable file means no Presets and a logged reason). Edit it and restart the Bridge, no rebuild. The Robot Panel sends `{"type": "preset", "id": 1}`; the Bridge runs it one step per control tick and reports progress in Robot Status.

```json
{"presets": [{"id": 1, "name": "Square", "steps": [
  {"type": "move", "x": 250, "y": -25, "z": 50, "r": 0},
  {"type": "pump", "mode": "suck"},
  {"type": "wait", "ms": 1000},
  {"type": "home"}
]}]}
```

- `id` is 1-9 and unique; `name` is the button label. Steps: `move` (x, y, z in mm, r in deg), `pump` (`mode` `suck`, `off` or `blow`), `wait` (`ms`, 0-60000) and `home` (to the pose the arm reaches at joint angles 0, 0, 0, 0: x 284.6, y 0, z 121.2, r 0). The old `suction` step (`on` true or false) still loads as `pump` `suck` or `off`.
- Checked on load: every `move` must be inside reach 225-365 mm (distance of x, y from the base), Z from `Z_MIN_MM` to 150 mm and R within +/-170. With a Workspace Map it must also pass the map, and the Reach Edge replaces the reach band while the arm's `InverseSolution()` check is on (ADR-0036). One bad step rejects the **whole** Preset (never clamped); it shows greyed out with the reason. A repeated id rejects that id (neither copy runs); an id outside 1-9 is skipped and logged; the other Presets still load.
- A Preset starts only when the arm is enabled and not in error, Stop is not latched and Teleop is not engaged. One runs at a time. `stop` or `engage` cancels it at once, and other moves are refused while it runs. Preset moves run at most 30 % speed whatever `--speed` says; the setting comes back when it ends.
- A Preset runs the pump without Engage. It starts with the pump off, and when it ends, fails or is cancelled the pump goes off, so it is never left blowing. The shipped "Suction test" releases by blowing for 0.5 s then stopping; 0.5 s is a placeholder until it is tuned on the real pump.
- `--dry-run` steps through a Preset and logs each call without moving the arm. The shipped Presets are placeholders; real positions wait for the `Z_MIN_MM` calibration (#49).

### Pack (`points.csv`, [ADR-0041](../Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md))

`{"type": "pack", "gems": [3, "Ruby Round"], "bow": false}` picks each named Tray Hole in order and drops its Gem Piece at the Drop Point, then adds the Bow (below) and goes Home. `{"type": "refill"}` marks every gem and bow row full. `"bow": false` skips the bow; a missing `bow` or `true` takes the lowest-numbered full Bow Spot; `"bow": 2` or `"bow": "Bow 2"` takes exactly that spot (id or name, like a gem), and is refused before any motion when it is unknown or empty, never falling back to another spot; anything else (a float, a list, null, an empty string) is a bad message. A string is always a name, so `"true"` is refused as an unknown spot. `gems` must still name at least one hole.

- [`points.csv`](points.csv) (`--points <file>` for another) is `kind,id,name,x,y,z,r,full`. The shipped points are placeholders inside the Workspace Map; teach the real ones (#457). Tray Holes are `gem` rows (id and name unique, a name is never all digits), plus exactly one `drop` row. It is read again and checked whole at the start of every `pack`: every point, each gem's hover (+50 mm) and its straight vertical leg must pass the Workspace Map (no map: the reach band, Z and R limits) and the arm's own solver while it checks reach. The Drop Point has no hover, so a high Drop Point is fine. One bad row refuses the run with `row N: ...` and nothing is clamped; an R outside +/-170 deg is refused too.
- **Travel Height** is the Drop Point's own taught z: the arm slides sideways only up there, so a gem never slides low into something the map does not know (the tray's posts were recorded as a surface). Each gem has a **lift height**: the highest z straight above its hole that passes the pack point checks (the Workspace Map with its Reach Ceiling and margin, Z_MAX, R, the solver), at most Travel Height and never under its hover (+50 mm); it is found by bisection to 0.5 mm, on the safe side. Two edge cases are accepted: where a gem's lift height is below Travel Height (the Reach Ceiling refuses anything higher there), the carrying Planned Path starts from the lift height; where the Drop Point is lower than a gem's hover, the lift height is the hover (never below it), above Travel Height.
- Per gem, empty: a Planned Path (10 mm over the Floor Surface) to above the hole at the lift height, then straight down into the hole. Suck and wait, then the **pump goes off** (off is holding, ADR-0026: the vacuum keeps the gem on, so it is carried with the pump off); the hole is written `full=0` just before the lift, whether or not the piece came up. Carrying: **one straight vertical up** from the hole to the lift height, then a Planned Path (30 mm) **straight to the Drop Point itself** (no hover above it); blow and wait, pump off. The next gem's legs start from the Drop Point; Home at the end. One step per tick; waits end on the clock. Other rows and columns of the file are kept as written.
- A path that turns while stretched out can leave the Reach Edge, so a gem farther from the base than the Drop Point goes through its **Pulled-in Point** (its own angle, at the Drop Point's distance, at its R). Empty: the Planned Path goes to it at Travel Height, straight down to the lift height, straight **push-out** to above the hole, straight down into it. Carrying: straight up to the lift height, straight **pull-in** to the Pulled-in Point, straight up to Travel Height, then the Planned Path to the Drop Point.
- Travel between points is a Planned Path ([ADR-0040](../Docs/adr/0040-planned-path-over-the-workspace-map.md)): it curves around the base and rises at 45 deg over a raised Floor Surface, keeping **30 mm** over it while a gem is carried and the usual 10 mm otherwise. Every taught point is reached at its taught R; along a path R turns linearly. Every leg of the run (the first one from the arm's real pose, each Planned Path, each climb, descent, push-out and pull-in) is planned and checked before any motion and sent exactly as checked: the map, R, the solver, and 30 mm over the Floor Surface carrying or 10 mm empty along every straight leg but the gem's own vertical in its hole. One that cannot run refuses the run naming the row and the leg (`row 10: pull-in, at lift height: ...`, `row 4: carrying leg, from its pulled-in point to the drop point: point 9 (...): outside Reach Edge`). Straight legs are MovL (`move_path` with one point). The final Home is planned when it is reached, as in a Preset. An unreadable pose refuses the run (`pose unreadable`; a dry run uses the default pose). Before any motion the Points File is rewritten with its own bytes, so a file held open by a spreadsheet refuses the run with `points file not saved`.
- **The Bow** (after the last gem; refused before any motion when no `bow` row is full or the file has no `standby`, `bowpoint` or `bin` row): the lowest-id full Bow Spot is reached like a gem (Planned Path at Travel Height, straight down to its lift height and onto it, at its taught R; a spot farther out than the Drop Point goes through its Pulled-in Point; no count of spots is assumed). Suck for the bow suck wait, **pump off** (the vacuum holds the rod), the spot is written `full=0` just before the lift, straight up, then a Planned Path (**50 mm** over the Floor Surface: the bow is about 30 mm tall) to **Bow Standby**, arriving at the **Bow Point's R** (the standby row's own R is ignored). A straight line into the Bow Point at its R, the bow wait (the magnet on the Gift Bag takes the bow), a straight line back to Bow Standby, then a Planned Path (50 mm) to the **Rod Bin point itself** at its taught R (no hover). Blow, wait, pump off, Home. The two Bow Standby / Bow Point lines (in and back out) are checked whole before any motion, like every other leg, with **no extra clearance over the Floor Surface** (like a gem's descent into its hole: both ends and the segment must pass the Workspace Map, Reach Edge, Reach Ceiling, Z_MAX and the solver, and the line may not dip into the Floor Surface). A refusal names the row and the leg.
- Settings: `--suck-wait-ms` (default 750; the pump goes off after it), `--blow-wait-ms` (default 300), `--bow-suck-wait-ms` (default 1000, the same at a Bow Spot) and `--bow-wait-ms` (default 500, at the Bow Point). There is no Transit Z any more: the old `--transit-z` flag of the Bridge is gone (the sweep's own `--transit-z` is a different tool and stays).
- `pack` starts under the Preset rules (refused while engaged, stopped, disabled, not enabled, or while a Preset or `pack` runs; speed capped at 50 % (`PACK_MAX_SPEED_PCT`, gems and bow alike; Presets stay at 30 %) and restored). `stop` ends it at once with the pump off; nothing resumes. A `pack` naming an empty or unknown hole is refused before any motion. Robot Status carries `pack`: `{"phase": "gem", "n": 2, "of": 3}` during the gems, `{"phase": "bow"}` from the bow pick, `{"phase": "rod"}` from leaving the Bow Point toward the Rod Bin, null when idle; refusals show in `last_command`, `result` and `reason`.
- `--dry-run` runs a `pack` without moving the arm and without writing the file, so it can be repeated.
- **Orders** ([ADR-0045](../Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md)): `{"type": "order", "order_id": "A1", "gems": [3, 7]}` (a non-empty `order_id` string; `gems` a non-empty list of Tray Hole ids, whole numbers only, no names; no `bow`: an Order always gets one) is accepted only when its `pack` starts at once: nothing runs, no other Order is packing or closing, not Engaged, Stop not latched, not disabled, the arm enabled, every hole full and the whole-run check passed. Otherwise it is declined with the reason and nothing moves; there is no queue. An Order arriving while another packs or closes is declined `busy: order '<id>' is running` without replacing the running Order in Robot Status (its Quest times out). Accepted, it packs every hole and the Bow, then runs the conveyor for the Exit Time and switches it off. Robot Status `order` is null or the latest Order `{"id", "state", "reason"}`: `packing` (from the tick it is accepted), `closing` (the conveyor runs), `done`, `declined`, or `failed` (a pack that ends early for any reason, Stop, disable, an arm error, or the pack running past `--pack-timeout-s`, which halts the arm like Stop; the conveyor goes off and nothing resumes). While an Order packs or closes, every command that moves or takes the arm or the conveyor (`pack`, `preset`, `move_path`, `move_to`, `jog`, `joint`, `home`, `engage`, `calibrate`, `refill`, `conveyor`) is refused `busy: order '<id>' is running` and a robot-frame `pose` is not followed; `stop`, `disable`, `clear_error`, `speed` and `resume` stay allowed. The last 32 `order_id`s keep their first answer: a repeat changes nothing, not even Robot Status, and never packs again. A message with no usable `order_id` is a bad message (`result` `refused`) and leaves `order` as it was.
- Robot Status `holes` maps every `gem` row's id (as a string) to `true` when full, read from the Points File for every status. With no Points File, or one that cannot be read or checked, it is `{}` (the reason is logged once per change) and the Bridge runs on. `--dry-run` never writes the file, so `holes` stays as it was.
- **Teach the points by hand** (ADR-0041, Robot PC console, Windows): `python -m hub.teleop --ip 192.168.1.6 --teach` (add `--points <file>` for another file; `--teach` and `--record-map` cannot be used together, they share the console keys). It guides you through gems 1-12, Bow Spots 1-4, the Drop Point, Bow Standby, the Bow Point and the Rod Bin and prints `next: gem 5`. **D** drag on/off, **Space** marks the current pose and moves on, **S** skips, **B** goes back one, **Q** quits; Q, or finishing the last point (or the single point), stops the whole Bridge, like record-map's Q. A mark reads the pose 5 times and is kept only when the readings spread less than 0.5 mm; the mean and its R are saved, and the file is saved after every kept mark (a new file gets the default names and `full=1`). `--teach gem7` (also `gem1`-`gem12`, `bow1`-`bow4`, `drop`, `standby`, `bowpoint`, `bin`) teaches that one point again and stops after it; it keeps the row's name, `full` and every other row as written. A mark outside the Workspace Map, the Reach Edge or the Reach Ceiling is saved with a printed warning, and `pack` refuses it later. Below the Floor Surface the warning says to record that area of the Workspace Map again first (add a floor point in `--record-map` mode at the true pick height).

Reach probe: `python -m hub.teleop.probe_reach --ip 192.168.1.6` (stop the Bridge first; nothing moves) asks the arm's `InverseSolution()` over Z_MIN_MM..Z_MAX_MM and prints the reach band per height, to set `MIN_REACH_MM` and `MAX_REACH_MM` (and the reach above) from data. Measured 2026-11-27 on y = 0: 215-375 mm at every height. The old copies in `teleop/` keep 170-420 and 440 mm; do not reuse them.

`Z_MIN_MM` (provisionally 0 mm, a guess, not a measured value) must be calibrated on the real arm (#49) before running without `--dry-run`, and a person not wearing the headset holds the real E-stop during every real-arm test.

### `teleop/` (reference only)

The teammate's original scripts, kept as a reference and left out of ruff. Do not run `mg400_bridge.py`; run `python -m hub.teleop` instead.

- `mg400_bridge.py`, `mg400_control.py`: the original Teleop Bridge and MG400 client, now ported into `src/hub/teleop/`.
- `pc_sender.py`: sends the same messages as the headset, for testing without it. Still in use: `python teleop/pc_sender.py` against the new program.

Step-by-step test guide (Thai): [`Docs/teleop/teleop-test-guide-th.pdf`](../Docs/teleop/teleop-test-guide-th.pdf). It predates the move: where it says `python mg400_bridge.py`, run `python -m hub.teleop` from `Dobot/`.
- `unity/MG400Teleop.cs`: moved into the Unity project (016-04, #210): `Unity/JewelryShop/Assets/Scripts/JewelryShop/Teleop/MG400Teleop.cs`. See [`Docs/teleop/README.md`](../Docs/teleop/README.md).

## LAN setup

Robot PC setup script (`scripts/setup-lan.ps1`) and SSH from an SSH Client: [`Docs/lan/LAN_SETUP.md`](../Docs/lan/LAN_SETUP.md).

Daily start (section 11 there): `scripts/robot.ps1` on the SSH Client finds the Robot PC, SSHes in, and starts (`-Bridge`) or stops (`-Stop`) the Bridge through `scripts/start-bridge.cmd` and `scripts/stop-bridge.cmd`, or runs `pc_sender.py` against it (`-Sender`).

## Development setup

Python 3.12 or newer. From the `Dobot/` folder:

```powershell
# Windows PowerShell
py -3.12 -m venv .venv
.venv\Scripts\Activate.ps1
```

```bash
# POSIX
python3.12 -m venv .venv
source .venv/bin/activate
```

```
pip install -e ".[dev]"
ruff check .
ruff format --check .
pytest
```

CI (`.github/workflows/dobot.yml`) runs the same three commands. Tests use a fake MG400
(`tests/fakes/`) and never connect to a real controller.
