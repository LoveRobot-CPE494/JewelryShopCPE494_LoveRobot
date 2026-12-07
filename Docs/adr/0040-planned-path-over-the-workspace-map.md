---
status: accepted
---

# The Bridge plans every Cartesian move as a checked path over the Workspace Map

Amends [ADR-0034](0034-measured-workspace-map-replaces-estimated-clamps.md) ("below Floor Surface means refused", for jog and Engage), [ADR-0037](0037-margins-inside-the-reach-edge-and-reach-ceiling.md) (its margins now hold along the whole path) and [ADR-0038](0038-move-path-runs-a-checked-row-without-stopping.md) (blended `MovL` is now how every Cartesian move runs).

On 2026-12-06 a `move_to` from (-214, 344, -80) to (300, -40, -19) drove the Suction Cup tip into the top of a pole. The pole was in the Workspace Map: its top is a raised patch of Floor Surface (about -67 to -29 mm). The Bridge checked only the target. The arm ran the move as one `MovJ`, which swings around the base on a curve the Bridge never sees; 28 of 200 points along that swing were below the Floor Surface.

Decided:

- **Every Cartesian move is a Planned Path**, sent as blended `MovL` points: `move_to`, Preset steps, `home`, jog and Engage. The Bridge plans the path, checks every point and the line between neighbours against the Workspace Map, and the arm runs exactly that path. `MovJ` is no longer used for Cartesian moves.
- **Around the base.** A path changes its angle around the base and its distance from the base together, so it never cuts through the no-go zone near the base the way a straight line between far-apart points would. Short moves stay nearly straight.
- **Over the map** (`move_to`, Preset steps, `home`): wherever the Floor Surface plus a **10 mm clearance** is above the path, the tip rises on a **45° ramp**, stays above it, and comes back down to the target the same way, all as one blended path. The Floor Surface already widens each obstacle sideways by its margin.
- **Refused only when impossible.** A path that would have to go above the Reach Ceiling's margin, above Z_MAX, or outside the Reach Edge or within 10 mm of it is refused before anything moves. Robot Status says where along the path.
- **The margins keep `MovL` clear of the arm's limits.** The Reach Edge inset and the Reach Ceiling margin hold at every point of a path, so a straight-line move never runs into the poses near the reach limit where the arm would alarm.
- **Jog and Engage slide along the top.** A jog or Engage target below the Floor Surface is raised to it instead of refused, so the tip slides over the table or an obstacle. Outside the Reach Edge or above the Reach Ceiling is still refused. Each step is a short Planned Path like any other.
- **No Workspace Map:** the same planner without a Floor Surface. Paths still curve around the base and stay inside the estimated reach band.
- **Unchanged:** `move_path` keeps its exact, checked points with no lifting (the sweep wants exact heights). `joint` (`JointMovJ`) cannot be planned; it stays an expert command, logged loudly as unchecked and marked so in the Dobot README. `stop` halts a Planned Path at once. Speed limits are unchanged.
- **Robot test, with someone at the E-stop:** repeat the move that hit the pole and watch the tip lift over it and arrive; measure the corner cut of the ramp over the pole and lower the blend for Planned Paths if it is more than about 5 mm; Engage feels as before and raises no alarm near the Reach Edge; jogging down onto the table and then sideways slides along it.

## Considered Options

- **Keep `MovJ` and model its curve** (joint angles at both ends, interpolated, forward kinematics along the way): exact only if our MG400 model is exact; a modelling error is a silent hole.
- **Keep `MovJ` and always lift to one transit height first:** the swing itself stays unchecked, and one height must clear every Floor Surface and stay under the Reach Ceiling everywhere.
- **Check the path and refuse when it crosses the map:** safe, but the operator then plans every detour by hand, through intermediate targets, for the commonest blocked case: a raised Floor Surface between two clear spots, which going over solves on its own.

## Consequences

- The map protects only the Suction Cup tip. The arm body is still unchecked; the pole was hit by the tip.
- Blending rounds the corners of a ramp toward the obstacle. The 10 mm clearance covers it only while the cut is small, which is why the robot test measures it.
- `MovL` alarms near poses the arm cannot pass straight through, where `MovJ` would not. The Reach Edge inset keeps paths away from the reach limit; the robot test checks that Engage near the edge raises no alarm.
- Engage changes feel: the tip no longer stops dead at the Floor Surface, it slides.
