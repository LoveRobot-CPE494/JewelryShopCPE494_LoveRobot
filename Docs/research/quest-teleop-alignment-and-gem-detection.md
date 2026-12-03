# Controller alignment in AR Mode, and making Gem Pieces detectable

## Question

Research date 2026-12-04; final demo 2026-12-09 (5 days). **Target headset: Meta Quest 3S** (confirmed by the team; Quest 3 appears only as a comparison). Unity 6000.6.5f1, OpenXR 1.19.0, XRI 3.6.1, `com.unity.xr.meta-openxr` 2.7.0, AR Foundation 6.6.2, MG400 with Suction Cup, Quest over Link ([ADR-0027](../adr/0027-three-pcs-quest-staff-robot.md)).

1. In AR Mode, why does the virtual Controller ("the Joy", confirmed by the team) not sit where the real Controller is in passthrough? This is [#322 (Q-14)](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/322). The offset's size, and whether it is constant, are not known yet. Alignment with the MG400 is a separate, secondary question (1.4).
2. How can Gem Pieces (Cut: Round or Emerald; Color: red, green or blue) be detected and shown in the headset?

This note does not repeat [tracking stability and recenter](ar-tracking-stability-scene-switching.md), [passthrough per scene](quest-passthrough-per-scene.md) or [grip and aim model setup](../unity/QUEST_3_UNITY_XR_RESEARCH.md).

## Short answer

- **No cause is confirmed.** The files prove these differences between Teleop and the (working) Storefront. Test 1 and 2 first; 3 and 4 concern the arm, not what is seen:
  1. **The XR Interaction Simulator is on in Teleop and nothing turns it off.** It removes the real headset from the Input System. ADR-0015 already records that this froze the view in the Storefront. If it does so here, virtual things are wrong whenever the head moves, while passthrough is right.
  2. **Teleop draws the generic XRI Controller model on the aim pose.** The Storefront moved to a Touch Plus model at the grip pose (#317); Teleop did not.
  3. **Teleop sends the arm the aim position**, not the grip position, because `rightController` is wired. Turning the wrist then moves the arm.
  4. **Nothing ties headset space to the MG400.** This is by design (ADR-0017), so there is no calibration to be wrong.
- **Smallest fix:** turn the Simulator off in Teleop, then hide the Controller models in AR Mode. The real Controller is already visible in passthrough, so its model can no longer look misaligned. Confirm the Simulator cause first: hiding the model can mask it, and rays, overlays and the arm input would still be wrong.
- **Do not add an offset by eye.** A wrong model or pose (2) is a constant offset with a proper fix. Meta documents that passthrough itself diverges more as hands get nearer the face, so an offset tuned at one distance cannot remove that part.
- **Detection:** brief 4b does not require vision; a person finds the Dropped Gem. For the demo use labelled Stock Slots, matte markers/backgrounds and known slot poses. If detection is wanted, use **a fixed PC webcam above the pick area** with OpenCV, sending `Cut + Color + X, Y` to the Quest. It avoids the headset-camera Link limits.
- **On-headset camera detection is not a 5-day option with the installed packages**, although Quest 3S has the camera API. In `meta-openxr`, camera images are compiled out of the Editor and Windows builds, which is how the demo runs. Meta's MRUK component is documented over Link, but adds a package and is untested here.
- **Quest 3S changes nothing in the Controller fix** (same Controller, same passthrough camera spec). It lists no depth sensor, so do not rely on depth for Gem Pieces. The Android target-device list already includes 3S.
- **Vision needs a grill and an ADR** before any ticket.

## Part 1: Controller alignment in passthrough

### 1.1 Evidence in this repo

Paths are under `Unity/JewelryShop/` unless noted. "Evidence" is what the file says. "Hypothesis" is what it might cause.

| # | Evidence | Hypothesis | Affects |
|---|---|---|---|
| E1 | `Assets/Scenes/Teleop.unity:168-508` holds the XR Interaction Simulator prefab with no override that deactivates it. The prefab has `m_RemoveOtherHMDDevices: 1` (`Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab:1026`). XRI then removes every real `XRHMD` in OnEnable, and again whenever one is added (`com.unity.xr.interaction.toolkit` `Runtime/Inputs/Simulation/SimulatedDeviceLifecycleManager.cs`). `SimulatorAutoOff` (`Assets/Scripts/JewelryShop/Storefront/SimulatorAutoOff.cs:16-40`) is in `Storefront.unity` only; its script guid has 0 hits in `Teleop.unity`. [ADR-0015](../adr/0015-storefront-headset-locomotion.md) records the same setup freezing the head view on the real headset. | The camera follows a fake head. Simulated Controllers also share the rig's `<XRController>` bindings and can compete with the real ones. Passthrough is composited by the runtime and still follows the real head, so virtual content slides against it. | Seen alignment; world content |
| E2 | `Teleop.unity` has no `ControllerGripModel` (only `Storefront.unity` does). Teleop uses the stock rig, whose Right Controller Visual is the generic `UniversalController`, at local z -0.05 and turned 180° about Y (`.../Starter Assets/Prefabs/XR Origin (XR Rig).prefab:2693-2745`). Teleop does not override it. The rig's position action binds `pointerPosition` (aim) before `devicePosition` (grip): `Assets/Input/Shortcuts.inputactions:2838` and `:2849`. | A fixed offset and tilt: wrong model, on the wrong pose. ADR-0015 measured this generic body about 25° nose-up from the aim pose. | Seen alignment |
| E3 | `Teleop.unity:540` wires `rightController` to the aim-driven rig Transform, so `MG400Teleop.cs:205-208` sends its `localPosition`. The grip action (`Shortcuts.inputactions:985`, `devicePosition`) is used only when that field is empty. The branch `origin/feat/237-teleop-input-v2-reland` keeps this and also takes its Engage yaw from that Transform. | Pure wrist rotation moves the arm, contrary to ADR-0026 ("Turning the wrist does nothing"). If the tracked point is 10 cm from the wrist pivot, 30° moves it 2 x 10 cm x sin 15° = 5.2 cm (the 10 cm is assumed). Grip sits nearer the palm, so it reduces this but does not make it zero. For the yaw, aim is the right pose. | Arm / world content |
| E4 | Relative mapping only: `Dobot/src/hub/teleop/core.py:595-610` turns the Controller delta by the Engage yaw and adds it to the arm pose at Engage. No code holds a headset-to-MG400 transform. | The Controller and Suction Cup are never co-located, by design. A wrong direction comes from the yaw; a wrong distance from Scale or the workspace clamp (the 3 mm deadband is negligible at 10 cm) (`core.py:22-43`). | Arm / world content |
| E5 | Teleop leaves the tracking origin NotSpecified with a 1.36144 m offset (`XR Origin (XR Rig).prefab:927-928`, not overridden). Storefront sets mode 1 (Device) and 1.6 m (`Storefront.unity:6743-6748`). In core-utils 2.6.0, NotSpecified keeps the current mode, and the offset applies only in Device or Unbounded (`Runtime/XROrigin.cs:223-244`, `:640-660`). | Camera and Controllers are both under Camera Offset, so it moves them together. It **cannot** cause a Controller-only offset, but it changes the height of world-placed content. | World content, weak |
| E6 | Rig pose drivers use Update and BeforeRender (`XR Origin (XR Rig).prefab:130, 313, 513`, `m_UpdateType: 0`). | Not a lag cause by itself. Link adds video latency; nothing here measures it. | Seen alignment |
| E7 | The default Locomotion (move, turn, teleport) is in the Teleop rig and not disabled. | Stick input moves the rig, so world-placed virtual content jumps relative to the real room. Tracking-space `localPosition` is unaffected. | Arm / world content |

Only file content was inspected; no headset was used and the running device list was not read. E1 was not listed in #322. Note that #240's test (passthrough shows) does not rule it out, because passthrough does not depend on the Unity camera pose, and the status label is a child of the camera so it stays in view either way.

### 1.2 What the specifications and vendors say

- **Grip** is for a held object. For controllers, its origin is a fixed point inside the controller that roughly lines up with the palm. **Aim** is for pointing; its ray is runtime-dependent and often leaves the front tip. **grip_surface** (OpenXR 1.1) is the palm centroid at the palm's surface. Source: [OpenXR semantic paths](https://raw.githubusercontent.com/KhronosGroup/OpenXR-Docs/main/specification/sources/chapters/semantic_paths.adoc). So a model on aim needs a runtime-specific correction; a model authored at grip does not.
- Touch Plus exposes both grip and aim paths ([Meta Touch Plus](https://developers.meta.com/vr/documentation/native/pc/native-touch-plus-controllers/)). Unity maps them to `devicePose` and `pointerPose` (the installed `MetaQuestTouchPlusControllerProfile.cs:341-347` defines the two path constants). The fixed numeric offset between the two is not published on the pages read: UNVERIFIED. Read it from the device, as `ControllerGripModel` does (`ControllerGripModel.cs:25-29, 67-75`).
- **Passthrough distorts near the face.** Meta says that as a hand nears the face "the distortion of the passthrough feed increases", "resulting in greater divergence between the virtual hand and physical hand", says the misalignment "is minimized when the user has outstretched arms", and lists overlaying a virtual hand in passthrough mode as a Don't ([Hand representation](https://developers.meta.com/vr/design/hand-representation/)). The page is about hands; applying it to Controllers is our inference.
- Passthrough is a layer the compositor fills from an automatic environment reconstruction ([Meta Passthrough](https://developers.meta.com/horizon/documentation/unity/unity-passthrough/)). Cameras are not at the eyes, so the image must be reprojected; depth error then shows as a local shift. That mechanism is inference; no page read gives its size in mm.
- Camera image capture latency in the Passthrough Camera API is 20-40 ms ([PCA overview](https://developers.meta.com/horizon/documentation/unity/unity-pca-overview/)). This is **not** a figure for displayed passthrough or for Link; both are UNVERIFIED. Camera-to-display sync at 72 Hz is available on Quest 3 and 3S ([Passthrough best practices](https://developers.meta.com/vr/documentation/native/android/mobile-passthrough-bp/)).
- **AR Foundation vs Meta SDK passthrough:** `meta-openxr` uses Meta's OpenXR runtime and submits a passthrough composition layer ([changelog 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html)). Expecting the same reconstruction error from both is inference; changing SDK is not a supported fix.
- Controller tracking limits: the Meta pages read give no accuracy or occlusion figure. Meta does say camera-tracked Controllers use infrared LEDs seen by the headset cameras, and that when LEDs are hidden or lighting is hard, machine learning estimates the pose ([controller technology](https://developers.meta.com/vr/design/controllers-technology/)). Nothing on it separates 3S from 3. Test out-of-view, behind-the-arm and bright/dark cases. Loss handling is in the [tracking note](ar-tracking-stability-scene-switching.md).
- Controllers and hands together add no accuracy here. ADR-0003 rejects hand tracking, so skip it.
- **Recenter:** covered in the [tracking note](ar-tracking-stability-scene-switching.md). It moves the whole tracking space, so it cannot separate a Controller model from the Controller, but it does shift world-placed content.

### 1.3 VRChat: what applies

- VRChat fits an **avatar** to a player: set the real height, stand upright, calibrate with a zeroed playspace, and avoid playspace-offset tools ([Full-Body Tracking](https://docs.vrchat.com/docs/full-body-tracking)). Useful habits here: one known pose to calibrate, no manual offset beforehand.
- **It does not apply to passthrough AR.** In an opaque VR world the player cannot see the real hand, so an offset is not visible. The page does not mention passthrough. Its per-controller offsets were not found in public docs (see also [the XR research note](../unity/QUEST_3_UNITY_XR_RESEARCH.md#what-vrchat-documents)).

### 1.4 Secondary: aligning virtual content to the real MG400

| Method | Without Meta SDK? | Over Link | Verdict |
|---|---|---|---|
| Relative mapping (now) | Yes | Yes | Keep. Needs no registration |
| **3-point touch calibration:** touch the Controller to three marked, non-collinear points with known MG400 X/Y/Z, solve yaw + translation | Yes, own code | Untested | Use if an overlay must be in place. Redo after recenter or restart |
| Spatial anchor (`ARAnchorManager`, [support](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/anchors/platform-support.html); off here) | Yes | UNVERIFIED | Holds a calibration; does not find the robot |
| QR with MRUK, [listed for Quest 3S](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-qrcode-detection/): 6DoF pose, low update rate, not for moving objects, QR version 10 or less | No: Core SDK + MRUK v83 | Known issue: may work only on the first run | Not in 5 days |
| QR with AR Foundation markers: `meta-openxr` does **not** implement them; Unity OpenXR: Spatial Entities does ([platform support](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/features/markers/platform-support.html)). Unity staff called 0.1.0-exp.1 QR-only on Quest and not for production ([thread](https://discussions.unity.com/t/when-does-the-ar-marker-tracking-get-more-supported-plattforms/1703253); check for a newer version) | Yes, extra package | `XR_EXT_spatial_marker_tracking`: Quest 3S Yes; Meta PC Developer Mode only ([Khronos](https://github.khronos.org/OpenXR-Inventory/runtime_extension_support.html), read by column) | Not in 5 days |
| ArUco through MRUK: not offered ([QR and keyboard only](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-trackables/)) | No | No | Use ArUco with a PC webcam |

Absolute registration does not change the safety design: the arm would still be driven by relative moves. Using it to *drive* the arm reverses ADR-0017 and needs a new ADR.

### 1.5 On-device test: what is off, how much, and is it constant?

Run in Teleop, over Link, not Engaged, arm disabled (no Robot pen needed). The two rows marked Robot are the exception: a human runs them Engaged against a dry-run Teleop Bridge. Do the Simulator check first: if it changes the result, repeat the rest with it off.

**Measure first.** Put the real Controller against a ruler or grid, hold still, and write down the gap (cm, direction, angle) between one real button and the same spot on the model: left and right hand, at about 0.3 m, 0.5 m and arm's length, then with the wrist turned 90°, then after moving only the head by 30 cm. The same numbers everywhere, fixed to the Controller: constant (E2). Numbers that follow the head: E1. Numbers that grow near the face: passthrough. Headset capture may not show exactly what the eye sees, so also judge in the headset.

| Check | Result | Means |
|---|---|---|
| Disable the Simulator object in Play, or check Input Debugger > Devices for the real HMD | Real HMD missing while the Simulator is on; the fault goes away when it is off | E1 |
| Controller on the table, **move only the head** | Virtual model slides across the real one by a lot | E1 (frozen fake head); a small shift near the face is passthrough |
| Hold still, rotate the wrist | Constant offset and tilt fixed to the model | E2 |
| Same offset at 0.3 m and arm's length? | Same: E2. Larger near the face: passthrough reprojection | E2 / passthrough |
| Sweep fast, stop | Gap only while moving | Latency |
| Repeat the wrist check in the Storefront (Game Mode), judging the model against the felt Controller | Offset in both scenes: not specific to Teleop. Only in Teleop: E1 or E2 | Answers #322's "only in AR Mode?" |
| Draw a small sphere at grip and one at aim | Grip sphere inside the real handle, model elsewhere | E2; tracking is good |
| Both spheres off by the same amount | Head pose, origin or passthrough, not the model | E1, E5 |
| Robot (human, dry-run Teleop Bridge): turn the wrist without moving the hand | Target in the log moves | E3 |
| Robot, dry-run: move 10 cm in each axis after Engage | Right size, wrong direction: yaw. Wrong size: Scale or clamp | E4 |
| Place a cube at a real table corner, then recenter or push a stick | Cube shifts, Controllers stay matched | World registration (E5/E7), not the Controller |

### 1.6 Fix, smallest first

1. **Simulator off in Teleop** when a real headset is found: add the existing `SimulatorAutoOff` and wire the Simulator (it lives in the Storefront assembly; scene use needs no code move). Add a Teleop scene smoke test like the Storefront's. Editor pen plus a small test.
2. **Hide both Controller Visuals in AR Mode** (or show only a small aim dot). The real Controller shows through. Do this only after step 1 is tested, because it can mask E1. Editor pen. This follows Meta's hand guidance by analogy.
3. If a model is wanted: reuse `ControllerGripModel` + the Touch Plus model as the Storefront does.
4. **Drive the arm from grip.** Clearing `rightController` makes `MG400Teleop` read `devicePosition`. On the #237 branch that also changes the yaw source and tracking fallback, so do it in code there (grip for position, aim for yaw), with a test. Robot pen check on dry-run first.
5. Use one tracking origin mode in both scenes (the tracking note recommends Floor; the Storefront now uses Device, so which one is undecided) and switch off Locomotion in AR Mode.
6. Only then consider the 3-point calibration, after a grill.

## Part 2: Detecting Gem Pieces

### 2.1 Scope check

- **Brief:** 4b.i says the Maintenance Operator drives the arm to a gem at an examiner-chosen position, and "Markers or extra parts may be attached to identify the gem's position" ([summary](../brief/CPE494-Class-Project-Summary.md)). Vision is allowed, not required.
- **Brief item 5:** the arm picks by Cut and Color from the Gem Stock. Stock Slots already hold one Cut + Color each (GLOSSARY).
- **ADR-0003:** "The system does not need to know that piece's Cut + Color (automatic put-back may be added later if time allows)". So Gem detection is neither planned nor rejected: **out of current scope; needs a grill and ADR.**
- **ADR-0017** rejected "a marker on the table" for absolute mapping. Detection that only *displays* does not conflict; detection that *moves* the arm does.
- **Code:** no vision or camera code exists in `Dobot/`, and no taught pick pose: `Dobot/presets.json` holds three test Presets (Square, Suction test, Home). `Z_MIN_MM` is still a guess (#49).
- **Gem size is not in the repo** (Docs, GLOSSARY, ADRs searched). The table below assumes sizes. A human must measure the Gem Pieces. The existing Colors used in the Storefront do not prove which real Colors exist.

### 2.2 Passthrough Camera API (PCA) facts

| Item | Finding |
|---|---|
| Headsets | Quest 3S (and Quest 3), Horizon OS v74+ ([PCA overview](https://developers.meta.com/horizon/documentation/unity/unity-pca-overview/)) |
| Image | 1280x960; 1280x1280 (v83+); 1728x1728 on 3/3S (v209+). YUV420, 60 Hz, 20-40 ms capture latency, about 1-2% GPU and 45 MB per camera (same page) |
| Coverage | 1280x960 captures less than the wearer sees; 1280x1280 is taller but still not the full view (same page) |
| Permission | `horizonos.permission.HEADSET_CAMERA` (passthrough only) or `android.permission.CAMERA` (also avatar camera), plus Passthrough enabled (same page) |
| Policy | Camera data is Device User Data under Meta's Developer Data Use Policy (same page). Store review detail: not found. A sideloaded class demo does not need the Store |
| Intrinsics, pose | Focal length, principal point, sensor resolution, lens offset; `GetCameraPose()`, `ViewportPointToRay()` ([PCA Unity](https://developers.meta.com/vr/documentation/unity/unity-pca-documentation/)). Camera2 gives lens pose relative to the HMD centre ([native](https://developers.meta.com/vr/documentation/native/android/pca-native-documentation/)) |
| FOV | Not published in degrees for 3S. One third-party device read (model not confirmed as 3S) gives 73.3° ([issue](https://github.com/DavidJBarnes/wanly-console/issues/730); not primary). Read intrinsics at runtime |
| Meta component over Link | "Preview the passthrough camera on a physical device or through Meta Horizon Link v2.1 or later" ([migration](https://developers.meta.com/horizon/documentation/unity/unity-pca-migration-from-webcamtexture/)). Needs Meta MRUK v81+. Untested here; search results include older reports that it did not work in the Editor |
| Samples | [Unity-PassthroughCameraApiSamples](https://github.com/oculus-samples/Unity-PassthroughCameraApiSamples): Unity 6000.0.38f1+, MRUK v81+, Inference Engine 2.2.1; includes CameraToWorld and MultiObjectDetection |

**Without the Meta SDK (installed `meta-openxr` 2.7.0):**

- CPU images arrived in 2.4.0-pre.1, GPU images in 2.4.0, left/right/stereo in 2.6.0-pre.1 ([changelog](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html)). Turn on **Camera Image Support** on the Android tab; CPU needs API 32, GPU needs Vulkan, and "GPU image capture is not supported on Quest Link" ([image capture](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/camera/image-capture.html)).
- **Hard limit, from source:** `supportsCameraImage = true` and `TryGetIntrinsics` exist only under `#if UNITY_ANDROID && !UNITY_EDITOR` (`Runtime/Subsystems/Camera/MetaOpenXRCameraSubsystem.cs:136-140, 553-562`). So neither CPU nor GPU images work in Editor Play or a Windows build over Link.
- Here Camera Image Support is off on both platforms (`Assets/XR/Settings/OpenXR Package Settings.asset:726, 954`). The Meta Quest build profile has API 32 (`Assets/Settings/Build Profiles/Meta Quest.asset:292`; this contradicts the "29" still written in PASSTHROUGH.md), while the base setting is 26 (`ProjectSettings.asset:183`).
- The provider does not support choosing camera configurations (`:133-134`), so 1728x1728 is not selectable through this path in 2.7.0.
- `WebCamTexture` (Android only here) is the older route Meta has a migration page away from; a [3S issue](https://github.com/oculus-samples/Unity-PassthroughCameraApiSamples/issues/9) reports an empty device list.

### 2.3 Quest 3S (target), compared with Quest 3

| | Quest 3S | Quest 3 |
|---|---|---|
| Passthrough cameras | 4 MP, 18 PPD | Same |
| Depth sensor | **Not listed** | Yes |
| Display | 20 PPD, 96° x 90° | 25 PPD, 110° x 96° |
| Controllers | Touch Plus | Same |
| PCA | Yes, Horizon OS v74+; 1280x1280 from v83; 1728x1728 from v209 | Same |
| Depth API | Supported ([overview](https://developers.meta.com/vr/documentation/unity/unity-depthapi-overview/)), from 0.2 m | Supported |
| MRUK environment raycast | Supported ([page](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-environment-raycast/)) | Supported |
| MRUK QR | Supported | Supported |

Source for the first four rows: [Meta device comparison](https://developers.meta.com/vr/resources/compare-devices/). Meta does not say on the pages read how 3S computes depth or how accurate it is against Quest 3: UNVERIFIED. Its camera FOV and lens offsets are not published either. Passthrough geometry: the two list the same camera spec, so nothing read shows a different Controller offset; display FOV and sharpness differ. The 3S shows small Gem Pieces less sharply to the **wearer** (20 against 25 PPD). **Read the Horizon OS version on the headset** (Settings > About); it decides the PCA resolutions.

**Settings and 3S.** `OpenXR Package Settings.asset:1476-1491` (Meta Quest Support, Android) already enables target device Quest 3S (`quest3s`) and Quest 3 (`eureka`); OpenXR writes it to `com.oculus.supportedDevices`. The committed `Assets/Plugins/Android/AndroidManifest.xml` sets no device list of its own. If a manifest omitted the headset, Horizon OS would run the app in [compatibility mode](https://developers.meta.com/vr/essentials/compatibility-mode/) as an older model; speed and passthrough quality are unchanged. This matters only for an APK; over Link there is no Android manifest. Before an APK, check the merged manifest, the project's API level (below) and that Camera Image Support is off unless used. No setting found must change for 3S.

**Places that say only Quest 3 (not edited; not exhaustive):** `CLAUDE.md:3`; `README.md:3,10,96`; `GLOSSARY.md:3,10,14,222`; ADR-0001:9, 0003:5,7,21,24, 0015:7,44, 0021:7, 0027:15; `Docs/lan/LAN_SETUP.md:7`; `Docs/unity/PASSTHROUGH.md:3`; `Docs/unity/QUEST_3_UNITY_XR_RESEARCH.md`, `QUEST_CONTROLLER_RAY_RESEARCH.md` and `QUEST_VR_GRAB_RESEARCH.md` (titles and text); `Docs/research/ar-tracking-stability-scene-switching.md:5`, `quest-passthrough-per-scene.md`, `vr-motion-sickness-mitigation.md`; `Docs/progress_i/progress-report-1.md`; comments in `MG400Teleop.cs:1` and `Dobot/teleop/mg400_bridge.py:5`. The brief (`Docs/brief/CPE494-Class-Project-Summary.md:9,11`) says Meta Quest 3 and is the instructor's text; keep it, and record the approval of 3S separately. Device-specific claims to recheck: earlier notes' Quest 3 field-of-view and display figures.

### 2.4 Is a Gem Piece big enough? (calculation)

`pixels = fx x size / distance`, with `fx = (width/2) / tan(HFOV/2)`. **Assumed** HFOV 80° at width 1280 gives fx = 763 px (at 73.3°, fx = 860, 13% more). Gem sizes are **assumed**; scale linearly.

| Gem Piece | 0.3 m | 0.5 m | 1.0 m |
|---|---|---|---|
| 6 mm | 15 px | 9 px | 5 px |
| 10 mm | 25 px | 15 px | 8 px |
| 15 mm | 38 px | 23 px | 11 px |
| 25 mm | 64 px | 38 px | 19 px |

The listed 18 PPD describes displayed passthrough, not the PCA image, so it is no check on this table. 1728 wide at the same 80° gives 1.35 times these numbers.

Reading (engineering judgement, not sourced): **Color** needs about 5-10 clean px across; **Cut** (round against octagon-cornered rectangle) about 20-30 px. So at 1 m Color is marginal and Cut fails for 10 mm pieces; at 0.3-0.5 m Cut is borderline at 0.3 m and fails at 0.5 m. A fixed 1920x1080 webcam over a 400 mm-wide area (225 mm the other way) has 4.8 px/mm: a 10 mm piece is **48 px** wherever it lies (optics and focus permitting).

Difficulties: transparent and faceted pieces show the background and white highlights, so hue is unstable; red wraps in hue; auto exposure and white balance drift; pieces touching each other merge; an Emerald on its side is not its table face. Countermeasures: matte white or grey mat, diffuse fixed light, locked exposure and white balance, no shiny table, and reject uncertain results rather than guess.

### 2.5 Pixel to 3D

- PCA ray plus MRUK `EnvironmentRaycastManager` gives a point and normal; only inside the depth frustum, supported on Quest 3S ([environment raycast](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-environment-raycast/)). `meta-openxr` supports ray casts against Depth (installed `Documentation~/features/raycasts.md`); Link support UNVERIFIED.
- Depth is wrong for this target: "does not work well with transparent or reflective surfaces", and inaccurate for small or thin objects ([Meta depth](https://developers.meta.com/vr/design/mr-health-depth/)); unreliable under 0.2 m ([Depth API](https://developers.meta.com/vr/documentation/unity/unity-depthapi-overview/)). **Intersect the ray with the known table plane instead.**
- MRUK trackables cover keyboards and QR codes, not custom objects ([trackables](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-trackables/)). AR Foundation image and object tracking are not listed for Meta Quest (installed AR Foundation `Documentation~/index.md:73-75`).
- Suction placement needs roughly the Suction Cup tolerance (not measured). MG400 repeatability is ±0.05 mm ([Dobot](https://www.dobot-robots.com/products/desktop-four-axis/mg400.html)), so calibration and vision, not the arm, would dominate the error (inference).

### 2.6 Options

| Option | Quest standalone APK | Link (the demo) | Work | Assessment |
|---|---|---|---|---|
| (a) PCA + HSV/contour on headset | Yes | Not with `meta-openxr`; Meta MRUK path possible, untested | High: APK path, CV library, plane calibration | No for 9 Dec |
| (b) PCA + YOLO (Inference Engine) | Yes. Main thread, no NPU; Meta uses layer-by-layer and a tiny quantized YOLO; its boxes do not align perfectly ([Meta](https://developers.meta.com/vr/documentation/unity/unity-pca-sentis/)) | As (a) | Highest: custom dataset for 6 classes | No. Its stock 80 classes have no Gem Cut or Color (inference) |
| (c) PCA frames to PC | Yes, plus encode + network | As (a) | High; needs the pose at capture time | No |
| **(d) Fixed webcam + homography** | Independent of headset | **Yes** | Medium: 1-2 days for detect + calibrate (estimate), then a message and overlay | **Recommended if vision is approved** |
| (e) ArUco/QR on Stock Slots | QR by MRUK; ArUco no | ArUco on the webcam: yes | Low | Good helper: four corner tags calibrate (d). A tag on a slot says where the *slot* is, not whether a Gem Piece is there |
| **(f) No vision, taught slots** | Yes | **Yes** | Lowest | **Base plan** for item 5; needs measured slot poses and `Z_MIN_MM` |

### 2.7 Recommended shape of (d), for the grill

1. Fixed camera, straight down, over the MG400 table; Robot PC runs OpenCV.
2. Calibrate pixel to MG400 X/Y with a homography: it relates two planes as a 3x3 matrix with 8 degrees of freedom ([OpenCV homography, source doc](https://github.com/opencv/opencv/blob/4.x/doc/tutorials/features2d/homography/homography.markdown)), so use at least four points with known MG400 X/Y. Put ArUco tags at these points ([ArUco](https://raw.githubusercontent.com/opencv/opencv/4.x/doc/tutorials/objdetect/aruco_detection/aruco_detection.markdown); turn on subpixel corner refinement, off by default). Undistort first. The map is valid only at one height: gem tops are above the table, so check parallax away from the image centre.
3. Color: HSV `inRange`. OpenCV hue is 0-179 ([HSV](https://raw.githubusercontent.com/opencv/opencv/4.x/doc/py_tutorials/py_imgproc/py_colorspaces/py_colorspaces.markdown)); red needs two ranges, at both ends (inference from the wrap). Record real values from the Gem Pieces, not the tutorial's.
4. Cut: largest contour, then circularity `4 x pi x area / perimeter^2` and `minAreaRect` side ratio; `approxPolyDP` as a check ([contours](https://raw.githubusercontent.com/opencv/opencv/4.x/doc/py_tutorials/py_imgproc/py_contours/py_contour_features/py_contour_features.markdown)). A square Emerald is close to round in circularity, so tune on real pieces.
5. Send `{cut, color, x_mm, y_mm, confidence}` to the Quest beside Robot Status (new message: ADR). Show "Emerald, Red, X/Y" as text or a small top-down map. This **needs no headset-to-robot registration**. Drawing a ring on the real Gem Piece does (Part 1.4).
6. Display only. The Maintenance Operator still drives; detection never moves the arm in this step.

## Part 3: Plan for the five days (4-9 Dec)

| Order | Step | Who | Check on device |
|---|---|---|---|
| 1 | Simulator off in Teleop (1.6.1) | Editor pen; small test | Real HMD in Input Debugger; head-only test |
| 2 | Run the 1.5 table and film it; record the Horizon OS version of the 3S | Human | Answers #322 |
| 3 | Hide Controller Visuals, or use `ControllerGripModel` | Editor pen | Still, rotate, near and far; both hands |
| 4 | Grip for position, aim for yaw; with #237 (PR #328) | Code, then **Robot pen** | Dry-run first; then wrist turn does not move the arm beyond the 3 mm deadband |
| 5 | Measure Gem Pieces and Stock Slot poses; calibrate `Z_MIN_MM` (#49) | **Robot pen** | Bench test check 3 and 4 |
| 6 | Matte mat, fixed light, readable Cut + Color labels on slots | Human | Maintenance Operator can tell the six kinds apart through passthrough at real distance |
| 7 | Grill "is Gem detection in scope?"; if yes, ADR + spec + option (d), timeboxed to about one day; stop if it misses, say, 9 of 10 of the six kinds | Team | Photograph all six kinds under demo light first |

Do steps 1-6 first: they serve the 15 points of 4b and the mechanical item. Detection earns no points by itself in the brief.

## Open / unverified points

- E1-E4 as the cause of what the user saw: **none confirmed on a headset.**
- **Whether MR apps draw a Controller model in passthrough: not answered** (asked in #322). Nothing was found on it in Meta's [passthrough setup](https://developers.meta.com/horizon/documentation/unity/unity-passthrough-gs/), [MR design guideline](https://developers.meta.com/horizon/design/mr-design-guideline/) and PCA samples README, or Unity's [MR template manual](https://docs.unity3d.com/Packages/com.unity.template.mixed-reality@2.0/manual/index.html). No sample project was opened, so hiding the model (1.6 step 2) is by analogy with hands only.
- The Touch Plus model's pivot relative to the grip pose, beyond what ADR-0015 records.
- Size, direction and constancy of the Controller offset; which hand; whether there is lag. Horizon OS version of the Quest 3S.
- How Quest 3S computes depth, its accuracy, camera FOV and lens offsets.
- E1's effect on a 3S; ADR-0015's test named Quest 3.
- Whether other paths (an existing Link quirk, a removed Simulator at runtime) already disable the Simulator in Teleop.
- Numeric grip-to-aim offset of Touch Plus; passthrough error in mm; displayed passthrough and Link latency; Controller tracking accuracy and occlusion limits.
- PCA FOV and intrinsics; MRUK PCA over Link with this project; anchors, markers and environment raycast over Link.
- Current version of Unity OpenXR: Spatial Entities and its Quest support. The Khronos inventory was read by column position.
- Real Gem size, transparency and Colors; Suction Cup diameter; slot poses.
- Pixel thresholds for Color and Cut are judgement. OpenCV `docs.opencv.org` returned 403, so GitHub sources were used.
- Meta and Unity pages were read through a page summariser; check exact wording before quoting elsewhere.
