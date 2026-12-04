---
status: accepted
---

# A Room Map measured with the Controller, after an Arm Calibration, is for layout planning only

Amends [ADR-0017](0017-teleop-udp-bridge-relative-mapping.md) in one place: headset space and arm space are now tied together by a calibration, for viewing only. Teleop still drives the arm by relative moves.

The Workspace Map ([ADR-0034](0034-measured-workspace-map-replaces-estimated-clamps.md)) only covers where the tip can go. To plan where the conveyor, the Bag Closer and the Gem Stock should stand, the team also wants the space around the arm: walls, furniture, objects the arm cannot reach. Dragging the arm to each of them is slow or impossible, so the left Controller measures them instead.

Decided:

- **Planning only, never safety.** The Teleop Bridge never uses the Room Map to allow or refuse a move. The Controller is accurate to a few millimetres up to about a centimetre, which is good enough to place a conveyor but not to keep the arm off it.
- **Arm Calibration with three touches.** The arm is moved to three spread-out poses, and the bottom end of the Controller's handle, held upright, is touched to the Suction Cup at each one. From the three pairs the program solves the rotation and position between headset space and arm space, and reports the leftover error. Above about 10 mm it asks for a new calibration. It must be redone after every recenter and every app restart.
- **Points are marked on the Controller.** In a mapping mode, the left Controller's X button sends its position to the Robot PC with a `mark` message. The keyboard stays as a backup.
- **Named objects.** Each object (for example "conveyor") is started by name on the Robot PC's keyboard, its top corners are touched, and it becomes a box. The coverage plot draws the Room Map around the Workspace Map, each object in its own colour.
- **Best-effort.** This is the second phase. It is wanted by the 2026-12-09 demo but may come later.

## Considered Options

- **A QR code or spatial anchor to find the arm:** needs extra packages and is untested over Link (see [the alignment research](../research/quest-teleop-alignment-and-gem-detection.md)).
- **Keyboard-only marking with a streamed Controller pose:** needs a second person at the PC while the first walks around the room.

## Consequences

- Unity gets a mapping mode and one new message, the only Unity work in either phase.
- The headset must be on and the app running while mapping, because the Controller is tracked only then.
