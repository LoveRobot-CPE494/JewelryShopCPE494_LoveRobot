---
status: accepted
---

# Teleop controls v2: A toggles Engage, a two-mode pump, a Hand Menu on each hand, AR and Game Modes

Amended by [ADR-0044](0044-customers-belongings-receipt-pocket-belongings-menu.md): in Game Mode, left X opens the Belongings Menu at the left Controller.

Decided (grill, 2026-11-25). Holding Grip for the whole of a Teleop session tires the hand, and the real pump has two modes (suck and blow) that one on/off DO cannot express. The right Controller is remapped, the Robot Panel becomes a radial Hand Menu, and the headset switches between the Teleop scene and the Storefront from a menu.

Amends [ADR-0002](0002-suction-cup-end-effector.md), [ADR-0003](0003-quest-controllers-for-teleoperation.md), [ADR-0017](0017-teleop-udp-bridge-relative-mapping.md) and [ADR-0024](0024-robot-panel-presets-and-robot-status.md). ADR-0025 is reserved for the three-PC LAN (#228).

## Right Controller in AR Mode

| Input | Action |
|---|---|
| A | **Engage** on; press again to end it. Replaces the Grip-held Deadman |
| Hand position | Arm X/Y/Z, relative to where it was at Engage, 1:1 by default (unchanged from ADR-0017). Turning the wrist does nothing; R stays where it was |
| Trigger, held | Pump sucks (DO9). Let go: the pump stops and the Gem Piece stays held |
| Grip, held | Pump blows (DO10) and the Gem Piece drops. Let go: it stops |
| B | Software stop, and it ends Engage. The pump holds first, as on every Engage end (amended 2026-12-03, #237; first decided as "does not touch the pump") |
| Stick up/down | Nudge Z while Engaged, unchanged. Left/right is unused |
| Stick click | Show or hide the right Hand Menu |

On the left Controller, a stick click shows or hides the left Hand Menu in AR Mode, and warps in Game Mode (below).

- **Engage ends on its own** when the right Controller loses tracking, the headset is taken off, or the app loses focus. Opening either Hand Menu, pressing B and leaving AR Mode also end it. Opening a menu is a pause, not an emergency stop. Closing a menu never re-Engages; the operator presses A again. A brief tracking loss is tolerated: Engage ends only after a few untracked frames in a row (a setting tuned on the headset, 2 by default), and a Controller that disappears counts as untracked. In Editor Play Mode (Quest Link) the app loses focus when the Editor stops being the active window. No pose is sent while the Controller is untracked (amended 2026-12-03, #237). Since the mapping is relative (ADR-0017), a shift of the tracking space while the Controller stays tracked would move the arm by the same amount, so Engage also ends on a recenter (the tracking origin updated, possibly several times per recenter: it ends once) or a boundary change, and before sending a pose that moved farther than a set distance in one frame from the last tracked pose (5 cm by default, a setting on `MG400Teleop` tuned on the headset; exactly the limit is allowed). A pose missing the Position or Rotation tracking bit counts as untracked. A is refused for a short settle after each recenter or boundary change (0.5 s by default, restarted by every event), and a press during it is ignored, not remembered (amended 2026-12-08, #326).
- **The Quest holds the pump itself when Engage ends** (amended 2026-12-03, #237): it sends `pump off` while still Engaged, then `release`, or `stop` for B, because the Bridge refuses `pump` once Engage has ended. `release` is repeated twice, about 0.1 s apart (at once on a pause, a disable, a Robot Address change or a Controller that appears mid-Engage), since UDP may lose the first. B's three `stop` are followed by the same two. A new Engage sends one owed `release` first and drops the rest. The Bridge's own `stop` still leaves the pump alone; on B the hold comes from the Quest's `pump off`. Before this amendment, B left a held Trigger's pump sucking until the next Engage ended.
- **The pump works only while Engaged.** Whenever Engage ends, leaving AR Mode included, the pump goes to hold: it stops and the Gem Piece stays on. Nothing ever blows on its own. The Teleop Bridge never drives DO9 and DO10 on together.
- **"Forward" is where the right Controller points at Engage** (amended 2026-12-03, #235; first decided as the head's facing). The Engage message carries the Controller's forward direction flattened onto the floor, as a yaw in degrees, clockwise seen from above, and the Bridge turns the mapping by it about the vertical axis only, so the fixed `HEADSET_YAW_DEG` is no longer needed. The yaw is taken once and held until Engage ends; turning the Controller during Engage does nothing. Without a yaw the Bridge uses 0. The mapping sends that direction to the arm's front (+X), so the HUD reminds the operator to point the Controller the way the arm reaches, not at the arm, when pressing A.
- **Scale is 0.25×, 0.5× or 1×**, chosen in the Robot Panel, sent with Engage and shown on the HUD. 1× is the default and the Bridge never accepts more than 1×.
- **Amended (2026-12-04): the index finger moves the arm.** Until the v2 controls above land (#237, PR #328), the Teleop scene still runs the v1 controls, with Trigger and Grip swapped: hold the Trigger (index finger) to move the arm, hold the Grip (middle finger) for suction. The operator wants the arm on the front button. This also replaces the Hold Grip row of ADR-0003 and the Grip wording of ADR-0017 for the v1 controls.
- **Amended (2026-12-08): the v2 table stands, and lifting the Trigger never blows.** The v2 controls above replace the v1 swap; there is no v1 fallback. The pump follows the buttons held: with Trigger and Grip both held, suck wins. Letting go of the Trigger while the Grip is still held stops the pump and the Gem Piece stays on; it blows only on a fresh Grip press after the Trigger is let go. A Grip pressed while sucking does not count.

## Hand Menus

- A **radial menu at each Controller** (the mechanic VRChat uses, in our own visual style), toggled by clicking that hand's stick where that hand has a menu. Tilt past about 70 % to highlight a slot (it grows and lightens), hold it about 0.15 s, and let the stick return to centre to select. A flick through a slot selects nothing. **The bottom slot is always Back** (up one level); at the top level it closes the menu.
- **Right Hand Menu, both modes:** AR, Game, Home.
- **Left Hand Menu = the Robot Panel, AR Mode only:** Enable, Disable, Clear Error, Resume, Preset ▸, Speed ▸ (10/30/50 %, no 100 %), Scale ▸ (0.25×/0.5×/1×). Preset ▸ lists the Presets from Robot Status, with a rejected one greyed out and its reason shown (unchanged from ADR-0024). The wrist panel pressed by a ray, jog and typed X/Y/Z/R move-to from ADR-0024 are dropped. Robot Status shows on the HUD.
- In Game Mode the left stick click warps the Customer back to the Storefront's start point. While the right Hand Menu is open in Game Mode, the right stick picks slots instead of teleporting.
- Anyone wearing the headset can open the menus; there is no hidden unlock. The arm still moves only after Engage.

## AR and Game Modes

- **AR Mode** is the Teleop scene with the real room shown through the headset cameras (passthrough). **Game Mode** is the Storefront. They are separate scenes: entering AR Mode closes the Storefront and its Staff Link, and returning to Game Mode starts the Storefront afresh.
- **Amended (2026-12-04): a Staff Call is held, not ended, while the headset is in AR Mode.** The Customer's body is still standing in the shop; only the headset has gone to the Teleop scene. The Staff Link still closes, but when it drops while the Staff is Serving, the Staff Console keeps the call, Cheryll stays where she is (no warp to the Staff Room) and the Customer Avatar stands still at its last pose. When the Storefront reconnects, the Staff Console sends Resume and the Customer goes straight back to In call, with no new Staff Call, no Answer and no warp to the Staff Door. The hold has no time limit: the call stays held until the Staff hangs up, which ends it as before (Cheryll back to the Staff Room). Considered: keeping the Staff Link up through the Teleop scene (voice and Cheryll's copy would need handling in a scene that has no shop).
- Passthrough is a separate, lower-priority (P2) piece built in parallel with the rest. If it does not work over Quest Link in time, AR Mode is the Teleop scene without passthrough.

## Teleop Bridge messages

A new `pump` message with mode `suck`, `off` or `blow`. The old `grip` message stays (`1` = suck, `0` = off), so `pc_sender.py` and the existing tests keep working. Engage gains `yaw` and `scale`. The DO numbers live in config.

## HUD

An original sci-fi look of floating translucent panels, not a copy of any game's UI. It shows the mode, Engage state, Scale, pump state (sucking, holding, blowing), the Robot PC link, robot mode and error, and the Stop latch. The Controller gives a short haptic pulse whenever Engage starts or ends. Claude makes the rough layout and the human polishes it ([ADR-0014](0014-claude-rough-layout-via-unity-mcp.md)).

**Amended (grill, 2026-12-04, #239):** the look, layout and HUD Boot are settled.

- **Style:** an original look inspired by an Iron Man–style helmet display and Sword Art Online (SAO), borrowing only the feel. No logos, fonts, exact shapes, names or sounds from either. Cyan and white, with amber for warnings and red for errors, because cyan stands out against most rooms in passthrough.
- **Helmet layout:** the pieces sit at the edges of a slight curve and leave the centre of view clear for the arm. Top left: the mode, robot mode and error, the Robot PC link and the Stop latch. Top right: Engage, Scale and pump state. Lower centre: HUD Notices. The HUD follows the head with a small, smooth lag, never locked rigidly to it. Panels that slide in are polish; labels pinned to real objects (the arm, the Suction Cup) are left for later.
- **HUD Notice:** a short message for a change ("ENGAGED", "STOP", "ERR 23") that fades on its own. Short labels and codes are in English; hints and sentences are in Thai.
- **HUD Boot on every entry to AR Mode:** about 2 s, skippable with any Controller button. The view starts black for at most 0.5 s, then the passthrough and the HUD frames flicker on, and the link, robot mode and pump each come online with a tick or a cross (the link from whether Robot Status arrives, the rest from its fields), so the boot is also a pre-flight check. The black is kept short because the arm may be moving when AR Mode is entered.
- **Engage waits for the HUD Boot.** A does not start Engage until the boot ends or is skipped. Stop (B) works throughout.
- **Sound:** soft, original chime-like UI sounds for the boot and HUD Notices, with a distinct tone for errors.
- **Cut order:** readability first. If time runs short, sound goes first, then the animations.

Considered: a HUD locked to the head (tiring, covers the arm), anchored beside the arm or on the wrist (out of view while driving), and an SAO-style "Link Start" tunnel of light (hides the real room next to a moving robot).

## Considered Options

- **Keep the Grip-held Deadman:** safer by construction, but it tires the hand over a session. The automatic end of Engage covers the common failures (a dropped Controller, the headset taken off).
- **Pump on/off on one DO:** the real pump has separate suck and blow outputs, and blowing is what makes a Gem Piece let go cleanly.
- **Trigger to select in the menus, as in VRChat:** the right Trigger already sucks. Flick-and-release with a dwell time keeps every button to one job.
- **Keep the ray-pressed wrist panel:** two interaction styles on one headset. One radial style on both hands is easier to learn.
- **Scale above 1×:** it magnifies hand tremor. Re-Engaging covers long reaches.

## Consequences

- #222 (the wrist Robot Panel) is replaced by the left Hand Menu ticket. #210 is unchanged and comes first for the Teleop input work.
- The Bridge's suction moves from DO1 to DO9 (suck) and DO10 (blow); ADR-0002 and the Preset suction step follow.
- `Z_MIN_MM` (#49), the real E-stop and the remote-run safety rule (#228) still apply unchanged.
