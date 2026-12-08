---
status: accepted
---

# The grid sweep clears Unmeasured Edges at their highest corner

Amends [ADR-0039](0039-fill-unmeasured-floor-from-neighbours.md), "hovers 5 mm above the Floor Surface everywhere": the hover is now 10 mm, and more near an Unmeasured Edge.

On 2026-12-08, the first full sweep at 5 mm hover (#434, PR #469) hit the edge of a box at about (162, -247). The nearest touched points were on the box top (about -75 mm) and on the table beyond it (about -100 mm). The Floor Surface joins them with a straight slope, so it sat below the real edge: the sweep planned -77.5 mm where the box was at -74 mm. Six points added by hand on that edge fixed the spot. The rest of the map is the same: inside the Reach Edge, 150-380 triangle sides join points more than 5-20 mm apart in height across more than 20-30 mm. Several of these jumps are 80-99 mm high.

Decided:

- **The sweep hovers 10 mm above the Floor Surface, up from 5 mm.** The first full sweep showed that 5 mm leaves no room for a map that is a few mm off. The `--transit-z` lower bound follows: highest Floor Surface + 10 mm.
- **The grid sweep finds Unmeasured Edges from the map's own triangles.** A triangle of the Floor Surface whose corners differ in height by more than the hover (10 mm) is steep: an obstacle's edge may lie anywhere inside it.
- **A sweep point inside a steep triangle, or joined to its neighbour in the row by a line that crosses one, hovers 10 mm above that triangle's highest corner.** Both ends of such a line are lifted, so the whole line clears the triangle. Points are only raised, never dropped, and the rows do not change. On the 2026-12-08 map this lifts 90 of 252 points, 40 of them by more than 10 mm, at most 63 mm.
- **The Teleop Bridge and the Workspace Map do not change.** Teleop, Presets, Pack and the Planned Path still use the joined surface. A map-wide fix needs its own decision.

## Considered Options

- **Use the highest corner of every steep triangle in the map itself:** safe for every move, but it raises 32-45 % of the reachable floor by more than 5 mm on the 2026-12-08 map, so teleop and Pack lose most of the table next to obstacles.
- **Only list the Unmeasured Edges so a person touches more points there:** keeps all the reach, but 150+ sides means re-recording the outline of every obstacle, and nothing protects the sweep until then.
- **A larger hover alone:** 10 mm would just have cleared this edge (the planned point sat 3.4 mm under it at 5 mm hover), but other edges are 20 mm+ off, so the hover is raised and the lift is still needed.

## Consequences

- The sweep surveys 10 mm above the floor, and near tall obstacles up to about 70 mm, so it shows less about the floor there.
- The Bridge still checks each point and segment against the joined surface, so a lifted point is never refused for being too low.
- Teleop moves near an Unmeasured Edge keep today's risk until the map-wide decision is made.
