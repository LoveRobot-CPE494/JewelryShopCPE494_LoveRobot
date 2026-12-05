---
status: accepted
---

# The Bridge runs a checked list of points without stopping, as a `move_path` message

Amends [ADR-0024](0024-robot-panel-presets-and-robot-status.md): the Teleop Bridge gains a message, sent by the grid sweep on the PC rather than by the Quest.

The grid sweep (#407) sends one `move_to` per point and waits for the arm to stop there before it sends the next. The Bridge runs each `move_to` as one blocking `MovJ`. Robot Status reaches the sweep 4 times a second (`STATUS_HZ`). So the arm speeds up and brakes every 20 mm along a row and waits up to a quarter second at each point. The team wants the sweep to move along a row without stopping.

Decided:

- **A new Bridge message, `move_path`**, carries a list of points (`x`, `y`, `z`, `r` each). `move_to` and every other message are unchanged, and the Quest is unaffected.
- **The whole path is checked before the arm moves.** Each point passes the checks a `move_to` target passes: the Workspace Map and the arm's `InverseSolution()`. Points along the straight line between neighbours are checked against the Workspace Map at its cell spacing, so a Floor Surface that rises between two points, or the Reach Edge margin or Reach Ceiling ([ADR-0037](0037-margins-inside-the-reach-edge-and-reach-ceiling.md)), cannot be crossed unseen. If anything fails, the Bridge sends **nothing**. Robot Status then reports `last_command: move_path`, `result: refused`, the index of the failing point (or of the segment's start) and the reason. A path never starts and then stops at a refused point.
- **A passed path runs as one continuous move**: linear moves through every point, blended so the arm does not brake at each one. Robot Status reports `result: done` when the arm reaches the last point. *Unverified:* this assumes the MG400's TCP/IP interface offers blended linear moves; the adapter uses only `MovJ` and `JointMovJ` today. #433 confirms it first and returns the question to the team if it does not.
- **Stop works as before.** `stop` (or `release`) during a path halts the arm. Esc, Ctrl+C and an alarm in the sweep still send `stop` then `disable`.
- **The sweep splits a row at refused points.** It asks per stretch, and a refused point is recorded and skipped. The stretches either side run as their own paths, with a transit between them, so one bad point does not lose its row.

## Considered Options

- **Keep `move_to` per point and send Robot Status faster during a sweep:** smaller, and every point is still a stop with its own result, but the arm still brakes every 20 mm.
- **Raise the speed only:** no code change, but the stops remain.
- **Send the whole row and let the arm refuse mid-path:** the arm would stop part-way at an unknown point, and the sweep could not tell which points were reached.

## Consequences

- "Reached" is known per stretch, not per point. "Allowed" is still known per point and per segment, because the whole stretch is checked before it runs.
- Blending lets the arm leave the straight line near each point. On an arc with points 20 mm apart, the chord itself sits less than 0.3 mm inside the arc at 200 mm from the base. The blend radius is set small enough to keep the corner cut within that same order.
- The sweep's CSV keeps one line per point, because Robot Status names the refused point.
