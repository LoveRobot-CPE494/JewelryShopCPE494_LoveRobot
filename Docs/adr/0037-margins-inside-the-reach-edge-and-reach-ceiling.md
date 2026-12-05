---
status: accepted
---

# Keep a margin inside the Reach Edge and below a measured Reach Ceiling

Amends [ADR-0036](0036-reach-edge-replaces-the-estimated-reach-band.md), "With a Workspace Map, the Reach Edge and the arm's own solver replace the estimated reach band".

ADR-0036 made the recorded Reach Edge the reach limit and left every height question to the arm's `InverseSolution()` check. Two things on 2026-12-05 showed that is not enough:

- **The Reach Edge was traced at the arm's hard limit.** Dragging the tip to the edge turns the arm red: its encoder warns that the pose is past the limit set on the joints. A target right on the recorded edge sits on that limit.
- **How high the arm reaches changes fast with distance, on both sides.** Two drag logs (#424, kept on the Robot PC) agree within 1 mm. Far out, the highest z falls from 59 mm at 430 mm to −21 mm at 449 mm. Near the base it falls from 188 mm at 200 mm to 41 mm at 189 mm, where the Reach Edge's nearest point lies. The solver did not keep the encoder from warning there, so it cannot be the only height check.

Decided:

- **Edge margin.** A target must be inside the Reach Edge loop and at least `EDGE_INSET_MM` = 10 mm from every segment of it: a true distance inset, not a radial shrink (that would move the near-base side the wrong way). A target inside the margin is refused as `outside Reach Edge`, like one outside the loop. It is a code constant in `workspace_map.py`; maps keep their format and are not re-recorded.
- **Reach Ceiling.** A Workspace Map may carry a Reach Ceiling: for each 2 mm band of distance from the base, the highest z the tip reached in drag logs. A target above that band's ceiling minus 5 mm is refused as `above Reach Ceiling`. Within a band the band's value applies; a band with no samples takes the lower of its neighbours; a distance outside the measured bands is refused. The ceiling is built from drag logs by a command (`python -m hub.teleop.drag_log --into-map …`), taking the highest z per band across every log given; it is stored in the map file as a `ceiling` field of `[band_start_mm, z_mm]` pairs, and the file becomes version 2. The angle around the base is ignored: the reach is taken as the same at every angle.
- **Who checks.** Everything that checks the Workspace Map applies both: the Teleop Bridge (Teleop targets, Robot Panel moves, Preset Actions), the grid sweep's plan, and the coverage plot. `Z_MAX_MM` and the per-move `InverseSolution()` check stay as they are.
- **Old maps.** A version 1 map, with no Reach Ceiling, still loads and is enforced as before (`Z_MAX_MM` and the edge margin); the Bridge warns at start that the map has no Reach Ceiling.

## Considered Options

- **Re-record the Reach Edge 1 cm further in:** no code, but slow, and tracing a line 1 cm short of a limit by hand is as hard as tracing the limit.
- **A per-height reach limit probed with `probe_reach`:** the arm's solver answers it, and the solver is what let the encoder warn.
- **A fixed Z cap per distance in code:** the reach depends on the tool and the mounting, so it belongs with the measured map.

## Consequences

- A sweep transit height above the ceiling at a row is now skipped in the plan, not refused mid-sweep.
- ADR-0036's consequence that "the joint-limit alarm that the check prevents stays prevented" no longer holds on its own: the margins here are what keep the arm off that alarm. ADR-0036's advice to trace the loop where the arm *should* work was not followed in the 2026-12-04 recording; the edge margin stands in for it.
- The far rows of the map shrink: with the margins, the farthest usable distance is about 439 mm, and there targets may go up to about 30 mm.
- Re-measuring the ceiling is a drag log plus one command; the edge itself is not re-traced.
- The Glossary gains Reach Ceiling, and Reach Edge names its margin.
