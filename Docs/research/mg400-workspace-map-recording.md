# Recording the Workspace Map on the MG400

## Question

Research date 2026-12-04; final demo 2026-12-09. Builds on [ADR-0034](../adr/0034-measured-workspace-map-replaces-estimated-clamps.md) (Workspace Map: Floor Surface plus Reach Edge, recorded by the Teleop Bridge's `--record-map` mode) and [ADR-0035](../adr/0035-controller-room-map-for-layout-planning.md) (Room Map after an Arm Calibration). Nothing here was run on the real arm.

1. How do we enter and leave drag teaching, what mode does the arm report, and can the Teleop Bridge keep its connection and read the pose meanwhile?
2. What does feedback port 30004 send, and is it better than polling `GetPose()` on 29999?
3. Does the MG400 or DobotStudio Pro already do part of the job?
4. What are the arm's published reach and joint ranges, next to the measured 215–375 mm band?
5. Which Python pieces build the Floor Surface, the Reach Edge, the 30 mm rule, the coverage plot and the key input?
6. Phase 2 only: the 3-point solve for the Arm Calibration.

Sources: **[P]** = TCP/IP Remote Control Interface Guide (4-axis), 2024-04-19, for controller V1.6.0.0 ([PDF](https://github.com/Dobot-Arm/TCP-IP-Protocol-4AXis/blob/master/TCP_IP%20Remote%20Control%20Interface%20Guide%20(4axis)_20240419_en.pdf)). **[SDK]** = Dobot's [TCP-IP-4Axis-Python](https://github.com/Dobot-Arm/TCP-IP-4Axis-Python). **[DSP]** = [DobotStudio Pro User Guide (MG400 & M1 Pro) V2.8.0](https://www.pololu.com/file/0J2074/DobotStudio%20Pro%20User%20Guide%20(MG400&M1%20Pro)%20V2.8.0_20240226_en.pdf). **[HW]** = [MG400 Hardware User Guide V2.3, 2024-12-09](https://funduinoshop.com/media/pdf/1f/84/8a/Dobot-MG400-Hardware-User-Guide_V2-3_20241209_en.pdf) (Dobot's document on a reseller's host). Page numbers are the printed ones.

## Short answer

- **Drag teaching has two ways in.** The forearm's hand-guiding button (long press while enabled and idle; press again to lock the joints) [HW p.9], or `StartDrag()` / `StopDrag()` on 29999 [P p.13]. Both are refused while there is an alarm. While dragging, `RobotMode()` returns **6** (BACKDRIVE, "Drag mode") [P p.29].
- **Whether our TCP connections stay up and `GetPose()` answers during drag is not documented. UNVERIFIED.** Test it first on the real arm (see the end).
- **The Bridge's loops will not fight drag on their own.** They send moves only while Engaged, during a Preset, or on a jog / `move_to` command. But `mg400_arm.py` counts mode 6 as "enabled", and a move sent in mode 6 would wait 30 s and then `ResetRobot()`. Refuse every move while the mode is 6.
- **Keep polling `GetPose()` to mark points.** A mark happens with the tip at rest, so 4 Hz polling is enough. Port 30004 sends a 1440-byte packet every 8 ms [P p.4, ch.4]. Use it only if the live trail in the plot needs it.
- **Nothing built in does our job.** DobotStudio Pro V2.8.0 for the MG400 has no safety zones or virtual walls (searched; none found). It has collision detection levels 0–5 (`SetCollisionLevel`), 10 user coordinate systems, and a Points page that saves the current pose. The Points page could be a manual backup, nothing more.
- **Spec:** reach 440 mm, repeatability ±0.05 mm, J1 ±160°, J2 −25…85°, J3 −25…105°, J4 ±360° [HW p.40]. These joint ranges are exactly `JOINT_LIMITS_DEG` in `core.py`. The 375 mm outer edge we measured fits inside the 440 mm reach.
- **SciPy is not installed anywhere here.** The global Python 3.12.4 has numpy 2.4.1 and matplotlib 3.11.2. The `Dobot/.venv` has neither (only pytest, ruff). `matplotlib.tri` gives a Delaunay triangulation and linear interpolation without SciPy. So today can be numpy + matplotlib only.
- **The plot and the keys have to run on the Robot PC's own desktop.** Over SSH there is most likely no window (inference, UNVERIFIED). Mark keys in the plot window (`key_press_event`); `msvcrt` in the console is the backup.
- **The pose is the flange's (Tool 0), not the Suction Cup's,** unless a tool frame is set [P, GetPose]. This is fine if the Bridge also moves in Tool 0. But if the cup is off the J4 axis, its X/Y shift with R, so record with a fixed R.

## 1. Drag teaching

**Facts.**

- Hand-guiding button on the forearm: "When the robot arm is enabled and not running a program, long press the button and then you can drag the joints for teaching. After dragging the robot arm to the teaching point, press the end button again and the joints will be locked" [HW p.9, "End button and interface"].
- "During the dragging process, you need to hold the robot arm with your hands, otherwise it may lift or fall slowly" [HW p.9].
- Base light: blue flashing means hand-guiding status [HW p.8]. In DobotStudio Pro the Enabling button flashes blue in drag mode, and then the software "cannot disable the robot or control the robot motion" [DSP p.16–17].
- "Incorrect load settings may cause collision detection anomaly alarms or robot uncontrolled during dragging" [DSP p.16].
- `StartDrag()`: "The robot arm enters the drag mode. The robot arm cannot enter the drag mode through this command in error status." Reply `ErrorID,{},StartDrag();`. `StopDrag()` works the same way to leave [P p.13]. The SDK sends exactly these strings ([`dobot_api.py:504-509`](https://github.com/Dobot-Arm/TCP-IP-4Axis-Python/blob/main/dobot_api.py#L504-L509)).
- `RobotMode()`: 6 = ROBOT_MODE_BACKDRIVE, "Drag mode". 8 = ROBOT_MODE_RECORDING, "Trajectory recording mode". 9 = error, "highest priority" [P p.29].
- Feedback byte 1028 is `DragStatus` [P ch.4].

**Repo facts.** `mg400_arm.py:17-31` names mode 8 `SINGLE_MOVE` (Dobot says RECORDING) and puts 6 in `_MODES_ENABLED`. `_wait_done()` (`:193-212`) leaves only on 5 (idle), 9/10 (error) or 4 (disabled). A move sent in mode 6 would therefore loop until `move_timeout_s` (30 s) and then send `ResetRobot()`. `core.tick()` (`core.py:299-318`) sends a move only for a fresh Engaged pose, a Preset step, or a queued command. The status thread sends `core.status()` 4 times a second once a Quest has sent something (`__main__.py:107-118`), and `status()` reads the mode and the pose from the arm (`core.py:320-327`). `_recover()` (`mg400_arm.py:181`) runs from `_wait_done()` and the move path when the arm reports error, pause or disabled; whether a drag can trigger it is not known, so the mode-6 refusal must come before any move is sent.

**Not documented, UNVERIFIED:** whether the dashboard and motion sockets stay connected through drag; whether `GetPose()` answers during drag or only after the joints are locked; whether a motion command sent in mode 6 is refused, queued, or ends drag; whether the button and `StartDrag()` give the same mode.

**Inference.** Use a PC key to toggle drag: `StartDrag()` / `StopDrag()`. The person then never has to reach the button, and the Bridge always knows the state. Keep the button as the backup. Mark a point after the joints are locked, or after the pose has stopped changing.

## 2. Feedback port 30004 against `GetPose()` polling

**Facts.**

- Ports: 29999 dashboard, 30003 motion. 30004 sends robot information every 8 ms; 30005 every 200 ms; 30006 every 50 ms by default. Each packet is 1440 bytes [P p.4]. TCP/IP needs controller V1.5.5.0 or above [P p.4]. The SDK supports V1.5.6.0 and above ([README](https://github.com/Dobot-Arm/TCP-IP-4Axis-Python#readme)).
- Packets are little-endian [P ch.4]. Offsets used here, checked against the SDK's numpy `dtype` ([`dobot_api.py:13`](https://github.com/Dobot-Arm/TCP-IP-4Axis-Python/blob/main/dobot_api.py#L13)):

| Field | Byte | Type | Meaning [P ch.4] |
|---|---|---|---|
| MessageSize | 0 | uint16 | packet length |
| RobotMode | 24 | uint64 | same values as `RobotMode()` |
| TestValue | 48 | uint64 | `0x0123456789ABCDEF`, a framing check |
| QActual | 432 | 6 × double | actual joint positions (J1–J4 used) |
| ToolVectorActual | 624 | 6 × double | "TCP actual Cartesian coordinates" |
| DragStatus | 1028 | char | drag status |

- Dobot's own UI reads it by `recv` until 1440 bytes, `np.frombuffer(data, dtype=MyType)`, checks `test_value == 0x123456789abcdef`, then shows `q_actual` and `tool_vector_actual` ([`ui.py:419-450`](https://github.com/Dobot-Arm/TCP-IP-4Axis-Python/blob/main/ui.py#L419-L450)).
- `GetPose(User=0,Tool=0)` returns `{X,Y,Z,R}`, and `GetAngle()` returns `{J1,J2,J3,J4}`, both immediate commands [P p.29–30].

**UNVERIFIED:** how many clients 30004 accepts at once (the guide does not say); whether `ToolVectorActual` holds X, Y, Z, R in its first four places on the MG400 (Dobot's UI shows it as coordinates, which suggests so); the exact firmware on our controller.

**Inference.** A mark is taken with the tip at rest, so `GetPose()` is enough. Take 5 readings about 50 ms apart and accept the mark only if they spread less than 0.5 mm; the spread number is ours, not Dobot's. 30004 adds a socket that must be read all the time or its buffer fills. It adds value only for a live tip trail, and a 4 Hz `GetPose()` trail is fine for a plot.

## 3. What the MG400 and DobotStudio Pro already offer

| Feature | What the source says | Use today? |
|---|---|---|
| Safety zones / virtual walls | None found in [DSP] (searched "zone", "wall", "limit", "interference"). Absent from [P]'s command list. | No. UNVERIFIED for newer CRStudio firmware. |
| Collision detection | Levels 0 (off) to 5 (most sensitive). Set in the software, or `SetCollisionLevel(level)`, a queue command that "only takes effect in the current TCP/IP control mode" [P; DSP p.38–39]. The buzzer beeps 3 times when it pauses [HW p.9]. | Yes, as a second guard while Teleop does fine moves near the table. Pick the level on the real arm. |
| User coordinate systems | 10; user 0 is the base and cannot be changed. On the 4-axis arm they are made from two points (P0 the origin, P0→P1 the +X axis) [DSP p.25–27]. `User(index)`, `SetUser`, `CalcUser` [P]. | No. The map stays in the base frame (User 0), the frame the Bridge moves in. |
| Tool coordinate systems | `Tool(index)`, `SetTool`, `CalcTool` [P]. `GetPose()` defaults to Tool 0 [P]. | Not today. Record and move in Tool 0 together. |
| Points page | "After moving the robot arm to a specified point, click Add to save the current point"; the point list can be exported to a file [DSP p.60]. | Backup only. The export format is UNVERIFIED, and Studio and the Bridge on one arm at once is untested. |
| TCP/IP mode | Set the mode to "TCP/IP secondary development" in DobotStudio Pro ([SDK README](https://github.com/Dobot-Arm/TCP-IP-4Axis-Python#readme), step 3; [DSP p.43]). | Already how the Bridge runs. |

## 4. Published workspace and kinematics

**Facts** [HW Appendix A, p.40]: model DT-MG400-4R075-01; reach 440 mm; rated load 500 g, max 750 g; repeatability ±0.05 mm; J1 ±160°, J2 −25…85°, J3 −25…105°, J4 −360…360°; 300°/s per joint. The workspace is drawn in Figure 5.5 with the notice: "operate within the workspace and minimize proximity to the working range boundary" [HW p.16].

**Repo:** `core.py:42-47` has the same four joint ranges. `probe_reach.py` measured 215–375 mm at every Z from 0 to 150 on y = 0, through `InverseSolution()` (README, 2026-11-27).

**Inference.** 440 mm is the longest reach at the best height. Our 375 mm has to hold from Z 0 to 150, so it is smaller, which is consistent. The inner radius in Figure 5.5 was not read (it is an image): UNVERIFIED. ±0.05 mm repeatability means the encoder pose is far finer than the 5 mm grid. The error in a mark comes from where the tip rests (cup squeeze, slope), not from the arm.

## 5. Python building blocks

Installed (checked on this machine, 2026-12-04): global Python 3.12.4 with numpy 2.4.1 and matplotlib 3.11.2 (backend TkAgg). SciPy: not installed. `Dobot/.venv`: no numpy or matplotlib. `pyproject.toml` lists no runtime dependencies.

| Need | numpy + matplotlib only (today) | With SciPy (`pip install scipy`) |
|---|---|---|
| Triangulate floor points seen from above, then interpolate onto the 5 mm grid | `matplotlib.tri.Triangulation(x, y)` computes a Delaunay triangulation when no triangles are given. `LinearTriInterpolator(tri, z)(gx, gy)` returns a masked array, masked outside the triangulation (installed docstrings). | `scipy.interpolate.LinearNDInterpolator(points, z, fill_value=nan)` triangulates with Qhull and returns `fill_value` outside the convex hull ([doc](https://docs.scipy.org/doc/scipy/reference/generated/scipy.interpolate.LinearNDInterpolator.html)). |
| Raise each cell to the highest value within 20 mm | `numpy.lib.stride_tricks.sliding_window_view` over a 9 × 9 window (20 mm / 5 mm = 4 cells each side), masked to a disc, then `max`. | `scipy.ndimage.maximum_filter(z, footprint=disc, mode='reflect')`. "The behavior of this function with NaN elements is undefined" ([doc](https://docs.scipy.org/doc/scipy/reference/generated/scipy.ndimage.maximum_filter.html)), so fill masked cells with a very low number first. |
| "No floor point within 30 mm" → refused | Brute force: about 26 000 cells (800 × 800 mm) × a few hundred points is small for numpy. | `cKDTree(points).query(cells, distance_upper_bound=30)`: missing neighbours get distance `inf` ([doc](https://docs.scipy.org/doc/scipy/reference/generated/scipy.spatial.cKDTree.query.html)). |
| Inside the Reach Edge | `matplotlib.path.Path(loop).contains_points(cells)`. "The path is always treated as closed"; the result is undefined for points exactly on the line (installed docstring). Its `radius` can grow or shrink the area. | same |
| Live coverage plot | `plt.ion()` and `plt.pause(0.05)`. `pause` runs the GUI event loop and redraws the active figure ([doc](https://matplotlib.org/stable/api/_as_gen/matplotlib.pyplot.pause.html)). Top view: `imshow` of the Floor Surface with refused cells in grey and the Reach Edge drawn on top. 3D: `mpl_toolkits.mplot3d` scatter of the points. | same |
| Keys | `fig.canvas.mpl_connect('key_press_event', on_key)` works while the plot window has focus. Console backup: `msvcrt.kbhit()` "Returns a nonzero value if a keypress is waiting"; `msvcrt.getwch()` reads one key, does not wait for Enter, and does not echo ([doc](https://docs.python.org/3/library/msvcrt.html)). | same |

**Inference.**

- Pick one key path. When the plot window has focus, console keys (`msvcrt`) do not see the key presses. So mark from the plot window, and keep the console only for typed input such as names.
- Over SSH: the Windows OpenSSH server most likely cannot open a window on the Robot PC's desktop, and `msvcrt` under an SSH session is untested. Both UNVERIFIED. Run `--record-map` from a terminal on the Robot PC itself. Over SSH, save the plot as a PNG after each mark instead.
- The triangles ramp from a table point up to an obstacle's top corner. The ramp lies outside the obstacle and only raises the Floor Surface, so it errs on the safe side, but it costs space. Touch table points close to each obstacle's foot to keep ramps short.
- Keep the 20 mm margin in the grid, not in `contains_points(radius=…)`. The `radius` sign is easy to get wrong.
- Leave `scipy` out. As decided in ADR-0034, numpy goes in `dependencies` in `Dobot/pyproject.toml` (the Bridge builds the grid at start), and matplotlib goes in an optional extra, for example `map = ["matplotlib"]`, used only by the coverage plot.

## 6. Phase 2: the Arm Calibration solve (brief)

**Facts.** The Kabsch algorithm finds the rotation that best aligns two sets of paired vectors. SciPy's `Rotation.align_vectors(a, b)` "estimates the rotation" with it and returns `rssd`; it estimates rotation only, not translation ([doc](https://docs.scipy.org/doc/scipy/reference/generated/scipy.spatial.transform.Rotation.align_vectors.html)). Umeyama's method adds translation (and scale) in closed form: S. Umeyama, "Least-squares estimation of transformation parameters between two point patterns", IEEE TPAMI 13(4):376–380, 1991, doi:10.1109/34.88573.

**Recipe (numpy only).** Controller points `P` (3 × 3, converted to mm and to a right-handed frame first), arm points `Q`. Take the centroids `p̄`, `q̄`. Let `H = (P − p̄)ᵀ (Q − q̄)` and `U S Vᵀ = svd(H)`. Then `d = sign(det(V Uᵀ))`, `R = V diag(1, 1, d) Uᵀ`, `t = q̄ − R p̄`. No scale: both sides are in mm. The residual is the RMS of `|R pᵢ + t − qᵢ|`; ADR-0035 asks for a new calibration above about 10 mm.

**Inference.** Unity is left-handed and the MG400 base frame is right-handed (inference from the base figure, UNVERIFIED). Flip one axis before the solve. If not, the `d` term "fixes" the reflection and leaves a large residual. With exactly 3 pairs the residual is weak: 3 pairs nearly fit any rigid motion. Place the three poses far apart and not on one line, and check a 4th touch as a test point.

## Use today

1. Add `StartDrag()`, `StopDrag()` and a `robot_mode()` read to the `Arm` seam. In `--record-map`, a key toggles drag. Refuse every move (Engage, jog, `move_to`, Preset) while `RobotMode()` is 6, with reason `drag mode`.
2. Treat mode 6 as its own state, not "enabled". Name mode 8 `RECORDING`, as in [P p.29].
3. A mark = 5 × `GetPose()` about 50 ms apart; accept the mark if the spread is under 0.5 mm. Store X, Y, Z, R and the kind (`floor` / `edge`) in `Dobot/config/workspace_map.json`.
4. Record with R fixed, for example 0. Write that R into the file.
5. Build with numpy + matplotlib only: `Triangulation` + `LinearTriInterpolator` → 5 mm grid → 9 × 9 disc max → refuse cells with no point within 30 mm, cells outside the Reach Edge (`Path.contains_points`), and anything outside the solver band.
6. Coverage plot with `plt.ion()` / `plt.pause`, keys from `key_press_event`, `msvcrt` as the console backup, and a PNG saved after each mark.
7. Add numpy to `dependencies` and matplotlib to a `map` extra in `Dobot/pyproject.toml` (ADR-0034), install them into `Dobot/.venv`, and run the coverage plot from the Robot PC's own desktop.
8. Keep 30004 out of phase 1.

## Risks / check on the real arm (Robot pen, humans only)

- [ ] Do the dashboard and motion sockets stay up through the hand-guiding button and through `StartDrag()` / `StopDrag()`? Does `GetPose()` answer during drag, or only after the joints are locked?
- [ ] What does `RobotMode()` show in each case: 6 for both the button and `StartDrag()`?
- [ ] What does a motion command sent in mode 6 do: refused, queued, or does it end drag? Test once with a tiny `MovJ` and a hand on the E-stop.
- [ ] Load settings in DobotStudio Pro match the Suction Cup. A wrong load can make the arm drift while dragged [DSP p.16]. Hold the arm all the time while dragging [HW p.9].
- [ ] Is the Suction Cup on the J4 axis? Turn R by 90° at rest and watch `GetPose()` X/Y. If they move, the cup is off-axis: record and run with one fixed R.
- [ ] How much does the cup squeeze when it rests on the table? Compare Z touching lightly with Z pressed.
- [ ] Choose a collision level for record mode that stops on a light touch but not on normal Teleop moves.
- [ ] Controller firmware version (TCP/IP needs V1.5.5.0+, the SDK V1.5.6.0+, the guide covers V1.6.0.0).
- [ ] Does a window and `msvcrt` work when started over SSH? Expect not; run on the Robot PC desktop.
- [ ] A person not wearing the headset holds the real E-stop during every test.
