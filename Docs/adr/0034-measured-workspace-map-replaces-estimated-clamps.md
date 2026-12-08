---
status: accepted
---

# A Workspace Map measured with the arm's own tip replaces the estimated Teleop clamps

Amends [ADR-0017](0017-teleop-udp-bridge-relative-mapping.md): the safe workspace is no longer the fixed reach band and Z range in `core.py`.

The Teleop Bridge clamps every move to a reach band of 225–365 mm and Z from `Z_MIN_MM` to 150 mm. The reach band was found by asking the MG400's solver along one line (y = 0) only, and `Z_MIN_MM = 0` is a guess (#49). Neither knows about the table, the conveyor, the Stock Slots or anything else around the arm, and the real free space is not a ring. So the team measures it: a Workspace Map is recorded by moving the Suction Cup tip around the real setup and marking points, and the Bridge allows a move only where the map says it is free.

Decided:

- **The tip measures, nothing else.** Points come from the arm's own pose (its encoders), in the arm's own coordinates, which are the ones the Bridge checks. Big moves are made by drag teaching (moving the arm by hand); fine moves by Teleop. A person marks each point on the Robot PC's keyboard while the tip rests on it.
- **The Bridge records.** A `--record-map` mode of the Teleop Bridge appends marked points to the map file. One program holds the arm connection, both while dragging and while Teleop moves the arm.
- **Floor Surface plus Reach Edge, not cubes.** Floor points (on the table and on the top corners of each obstacle) are joined into triangles seen from above. The triangles are sampled into a fine height grid and every cell is raised to the highest value within the margin around it, so an obstacle grows sideways by the margin even when a touched point lands a little inside its edge. The margin is sideways only: the tip may go down to the Floor Surface itself, because picking up a Dropped Gem means reaching the table. The Reach Edge is one closed loop traced at the edge of reach. A move is allowed only inside the Reach Edge, at or above the Floor Surface, and at or below `Z_MAX_MM`. Starting values: 5 mm grid, 20 mm margin.
- **The solver stays a cap.** The Reach Edge can shrink the reach band the MG400's solver gives, never grow it. A marked point the solver says is unreachable is flagged. *Amended by [ADR-0036](0036-reach-edge-replaces-the-estimated-reach-band.md): with a map, the arm's per-move `InverseSolution()` check is the cap, not the estimated band.*
- **Unmeasured means refused.** A grid cell with no floor point within 30 mm is unmeasured, and so is anything outside the Reach Edge. It is off limits until someone records it. The coverage plot greys out exactly these cells. *Amended by [ADR-0039](0039-fill-unmeasured-floor-from-neighbours.md): inside the Reach Edge, unmeasured spots are filled from the floor points around them and allowed; the plot shows them apart from measured ones.*
- **The file keeps raw points.** `Dobot/config/workspace_map.json` holds the marked points, the Reach Edge loop, the margin and the date. The Bridge builds the grid when it starts, so changing the margin or the cell size never needs a new recording.
- **No map, old clamps.** If the file is missing or of a format the code does not know, the Bridge uses the estimated clamps and logs a warning. The demo does not stop because a file is missing.
- **The Bridge reads the pose by asking, not from the feedback port.** At each mark it asks `GetPose()` several times and keeps the point only if the readings agree. How many programs port 30004 accepts at once is not documented ([research](../research/mg400-workspace-map-recording.md)). Drag mode is entered with `StartDrag()` and left with `StopDrag()`, and the Bridge refuses every move while the arm reports drag mode.
- **numpy becomes the hub's first required dependency; matplotlib is an optional extra.** The Bridge needs numpy to build the height grid when it starts. Only the coverage plot needs matplotlib. SciPy is not needed.
- **Progress is seen on the PC, not in the headset.** A coverage plot on the Robot PC shows the Floor Surface from above, with unmeasured areas in grey, and in 3D, updating while points are recorded.

## Considered Options

- **Octree of free, obstacle and unknown cubes, filled from the tip's path:** a path is a thin line, so the map stays full of holes unless the whole volume is swept for hours.
- **The solver's reach minus obstacle boxes:** least work, but the outer limit would still not be measured.
- **The Quest Controller as the measuring point:** its position is in headset space, jitters by millimetres, drifts, needs a calibration that adds its own error, and can sit where the arm cannot reach. It stays a planning tool ([ADR-0035](0035-controller-room-map-for-layout-planning.md)).
- **A digital twin of the arm in Unity, synchronised from live joint angles:** it needs an MG400 model and Unity work, and only shows coverage, which a plot shows too.

## Consequences

- Only the tip is checked against the Floor Surface. The arm's links can still hit something the tip clears; checking the whole body is later work.
- The surface has one height per X/Y position, so it cannot hold space under an overhang, such as a shelf the arm reaches under.
- Preset Actions are checked against the same map when they are loaded.
- A refused Teleop move just does not happen. The HUD does not show the Bridge's reason yet; that is a Unity ticket after the demo.
- Moving anything on the table means recording again.
