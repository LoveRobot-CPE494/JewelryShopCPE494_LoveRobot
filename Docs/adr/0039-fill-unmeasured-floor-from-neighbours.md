---
status: accepted
---

# Fill unmeasured floor inside the Reach Edge from the floor points around it

Amends [ADR-0034](0034-measured-workspace-map-replaces-estimated-clamps.md), "Unmeasured means refused".

The floor was recorded again on 2026-12-05 (#435). Afterwards, 96.3 % of the area inside the Reach Edge was measured. The rest is one wedge tip of about 79 cm² near the far edge, where the arm can hardly lift, plus a few spots under 5 cm². The team looked at the table and found it clear in those spots.

Decided:

- **Every unmeasured spot inside the Reach Edge gets a Floor Surface height computed from the floor points around it.** The height is interpolated from those points, and continues the surface beyond the outermost ones. It is computed each time the map is built, and the map file format does not change.
- **The Bridge uses filled heights like measured ones.** A target above a filled spot is allowed, at or above its height, as for a measured spot. `unmeasured` is no longer a refusal inside the Reach Edge. Outside the Reach Edge, targets are refused as before. The Reach Edge margin and the Reach Ceiling ([ADR-0037](0037-margins-inside-the-reach-edge-and-reach-ceiling.md)) apply to filled spots as to measured ones.
- **The coverage plot shows filled spots apart from measured ones**, so the operator can see where the height is estimated.
- **The grid sweep surveys filled spots too, and hovers 5 mm above the Floor Surface everywhere**, down from 25 mm. Its `--transit-z` lower bound follows: highest Floor Surface + 5 mm. The team checked the table by eye and judged 5 mm enough over both measured and filled spots.

## Considered Options

- **The highest of the nearest floor points:** a filled spot could never sit below its neighbours, so it is safer on a sloping floor. It was not chosen because the filled area is small and clear.
- **Keep refusing unmeasured spots and touch the rest by hand:** the safest option, but the wedge tip is near the reach limit and hard to touch.

## Consequences

- A target can go lower than it really should where the true floor rises above the interpolated surface. Re-record a spot if something is placed there.
- At 5 mm hover, a floor error of more than 5 mm reaches the table. That covers both a measurement error and a filled height that is too low. Watch the first full sweep from the E-stop.
- The Glossary's Floor Surface now covers filled heights.
