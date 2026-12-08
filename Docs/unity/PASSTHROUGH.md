# AR Mode passthrough setup (ticket #240)

AR Mode (the Teleop scene) shows the real room behind the scene on a Meta Quest 3. The Storefront
(Game Mode) has no passthrough and none of these components. Decision and sources:
[research note](../research/quest-passthrough-per-scene.md), ADR-0026, ADR-0027 (demo runs on the
Quest PC over Quest Link).

## What the code does

`PassthroughController` (Teleop scene only) asks `PassthroughDecision` (Core, tested) on Start.
The scene camera keeps its normal background (that is the plain fallback). For passthrough the
controller sets it to solid colour alpha 0 and turns `ARCameraManager` on, then waits up to
`Start Timeout Seconds` (3 s) for the camera subsystem to run. If the camera or manager is unwired,
no XR loader runs, the session says Unsupported, or the subsystem does not run in time, it puts the
plain background back and a warning names the reason (`[Passthrough] plain background: ...`).
Once passthrough is confirmed it hides the `Virtual Floor` and both Touch Plus models (#358, #385); the plain fallback keeps them. The Grip Models stay active so the grip pose keeps tracking.

## Packages

`com.unity.xr.meta-openxr` 2.7.0 is in `Packages/manifest.json`. It pulls AR Foundation 6.x and XR
Composition Layers. No Meta XR Core SDK, no OVRManager (one rig only). The `JEWELRY_ARFOUNDATION`
define in `JewelryShop.Teleop.asmdef` turns the AR code on only when AR Foundation is installed.

## Human steps (Editor pen)

1. Open the project; confirm Package Manager resolved `Unity OpenXR: Meta` and AR Foundation, and the Console has no compile errors.
2. Project Settings > XR Plug-in Management > OpenXR, on the **Windows, Mac, Linux** tab (Link) and the **Android** tab (standalone Quest build): enable the Meta Quest feature group with only **Meta Quest: Session**, **Meta Quest: Camera (Passthrough)** and Composition Layers on (passthrough is a composition layer); keep the Oculus Touch Controller profile; XR Simulation off for Link runs.
3. Teleop scene, XR camera: leave its normal background (skybox or an opaque colour); do **not** set alpha 0 yourself, the controller does that only when passthrough runs. Tracked Pose Driver includes `centerEyePosition [XR HMD]`.
4. Teleop scene: add `ARCameraManager` to that camera and leave it **disabled**; add an empty object with `PassthroughController`; wire `Xr Camera`, `Camera Manager`, `Virtual Floor` (the Floor's Mesh Renderer) and `Controller Models` (the `TouchPlus_<Hand>` child of the `Grip Model` under each Controller Visual; never the `Grip Model` itself, #385). Add an `ARSession` only if you want one (it does not gate passthrough on OpenXR).
5. Teleop scene, XR camera: HDR off (done in the scene). The URP asset's 32-bit HDR buffer has no alpha, so it can show black. Keep post-processing off. `Teleop Status Label` is a child of this camera (1 m ahead, 0.2 m below, scale 0.5) so it stays in view.
6. Do not add any of these to Storefront. Save scenes.

## Quest Link app steps (PC)

1. Meta Horizon Link app > Settings > General: set Meta Horizon Link as the active OpenXR runtime.
2. Settings > Developer (may be Beta in older versions): turn on **Developer Runtime Features**, then **Passthrough over Meta Horizon Link**; accept the dialog.
3. Restart Unity. Use a USB cable with about 2 Gbps (Devices > USB Test).
4. Passthrough shows in the headset only, not in the Editor Game view.

## Unverified, check on the headset

- Android build: the Camera feature needs minimum API level 32; the Meta Quest build profile has 29.
- Unity's Passthrough feature works over Link in a Windows Standalone build, not only Editor Play Mode.
- Air Link passthrough.
- URP, HDR, post-processing and environment blend mode needs (the black-instead-of-transparent bug in 2.2.0 / 2.3.0-pre.2 should be fixed in 2.6.1+).
- Zero rendering cost in Storefront with the feature enabled project-wide but no `ARCameraManager`: measure.
- `ARCameraManager.subsystem` is null or not running when passthrough is unavailable (over Link with the setting off it may still run and show black), and what `ARSession.state` reads on Quest. The controller falls back on a subsystem not running within 3 s or a session state of Unsupported.
- Link app menu name (Beta vs Developer) on the installed version.

## Checked on the headset (2026-12-03, Editor Play over Quest Link)

- Passthrough on: the real room shows and the Console logs `passthrough is on`.
- `XR_FB_passthrough` missing from the runtime: the scene stays plain and the Console shows the warning.
