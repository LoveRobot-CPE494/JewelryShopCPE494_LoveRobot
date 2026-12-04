---
status: accepted
---

# With a Workspace Map, the Reach Edge and the arm's own solver replace the estimated reach band

Amends [ADR-0034](0034-measured-workspace-map-replaces-estimated-clamps.md), "The solver stays a cap".

ADR-0034 kept the fixed reach band of 225–365 mm as a cap on the Reach Edge. That band is an estimate: it was found by asking the MG400's solver along one line (y = 0) at one height (#49). The first real recording (2026-12-04) put the tip at 205–449 mm from the base by drag teaching, so the arm really reaches there. Yet the band refused 33 of the 73 floor points, and only about a quarter of the ring inside it was usable.

The real solver cap already runs on every move. Before each `MovJ`, the MG400 adapter asks the arm `InverseSolution()` for the target and refuses the move if the arm has no solution. The fixed band only stands in for that check.

Decided:

- **With a valid Workspace Map, the reach band is not applied.** A target is allowed only inside the Reach Edge, which the team measured, and the arm's own `InverseSolution()` check still refuses anything the arm cannot reach. This holds for Teleop targets, Robot Panel moves, and Preset Actions, both when they are loaded and when they run.
- **The band stays as the fallback.** With no map, or a bad one, the 225–365 mm band and the Z clamps apply as before. If the arm's firmware has no `InverseSolution()` (the adapter then turns its check off), the band applies even with a map. Something independent of the recording therefore always caps the Reach Edge.
- **The recorder flags what the solver refuses, not what is outside the band.** A marked point the arm's solver cannot reach is flagged, as ADR-0034 asked. A point outside the old band is not flagged.

## Considered Options

- **Widen the constants to about 200–450 mm everywhere:** simple, but it loosens the no-map fallback too. Real reach also varies with Z, so one ring is wrong at some heights.
- **Re-measure the band first with `probe_reach` on more lines and heights:** the most cautious option. But it is another estimate of something the arm already answers on every move, and it delays a usable map.

## Consequences

- A careless Reach Edge, traced beyond where the arm should go, is no longer pulled in by the band. Trace the loop where the arm *should* work, not just where it can.
- Safety at the outer edge now rests on the recording plus the per-move `InverseSolution()` check. The joint-limit alarm that the check prevents stays prevented.
- The Glossary entry for Reach Edge no longer calls the solver's band the reach limit when a map exists.
