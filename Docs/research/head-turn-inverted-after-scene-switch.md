# Head turn inverted in the Storefront after Teleop (#383)

## Question

On a real headset (Quest 3S over Quest Link, Editor Play mode), going Storefront → Teleop → Storefront leaves the Storefront with the head turn going the wrong way: turning left/right or up/down moves the view the wrong way. Storefront → Teleop is fine. Starting in the Storefront is fine (not yet confirmed). Why does this happen, and how do we keep the view correct across mode switches?

Versions read from `Unity/JewelryShop/Library/PackageCache`: OpenXR 1.19.0, Meta OpenXR 2.7.0, AR Foundation 6.6.2, XR Composition Layers 2.6.0, XRI 3.6.1, Input System 1.20.0, XR Core Utils 2.6.0. The scene switch is `RightHandMenuBehaviour.LoadScene` → a plain `SceneManager.LoadScene(scene)` (`Unity/JewelryShop/Assets/Scripts/JewelryShop/HandMenu/RightHandMenuBehaviour.cs:130-136`).

**Evidence marks used below**

- **[S]** proven by source: package or project source, scene YAML, or a fetched primary doc page.
- **[L]** likely: follows from [S] facts, but no source states it.
- **[J]** speculation or judgement. Needs the headset to confirm.

`PC/` means `Unity/JewelryShop/Library/PackageCache/`. `Scenes/` means `Unity/JewelryShop/Assets/Scenes/`. Line numbers drift.

## Short answer

1. **No root cause is proven from the files.** No setting or script in the repo, and no package source read here, makes the head rotation run backwards after a scene load. The cause has to be found on the headset. One headset run with the probe in [Diagnostic steps](#diagnostic-steps) can settle it.
2. **First, find out what "inverted" means. There are two cases, and they have different causes:**
   - **(A) The view is stuck to the face.** The camera stops following the head, so the world turns *with* you. People often call this "the wrong way". **This is the most likely reading [L].** In Unity it means the Storefront camera's Tracked Pose Driver is not getting the real headset's pose. Either the real `XRHMD` is no longer the device behind `XRI Head/Rotation`, or the Tracked Pose Driver thinks rotation is not tracked.
   - **(B) A true mirror.** Yaw and pitch run backwards at the same speed, and roll is normal. No constant offset (a recenter, a tracking-origin change, an XR Origin rotation) can cause this. The maths is below. Only a mirror applied to the *changing* head pose can, such as a missing or doubled left/right-handed conversion of the head rotation, or a mirrored transform in the camera's parent chain. Nothing in our scenes or scripts does this [S], so (B) would point at the runtime or plugin [J].
3. **What the simulator does once it runs [S]:** `SimulatedDeviceLifecycleManager.OnEnable` removes every real `XRHMD` from the Input System and keeps removing any that get added later. `OnDisable` and scene unload never add them back. If the simulator ever runs once in a Play session, the real headset is gone from Input System head tracking for the rest of that session, in every scene. That gives case (A) exactly. **But since #357, both scenes switch the simulator off before it can run** ([S], details in [F1](#f1-the-simulator-can-remove-the-real-headset-for-the-whole-session)). So this path only matters if `SimulatorAutoOff` fails on some load. The probe checks for that.
4. **Real differences between the scenes that the check should note, but that cannot by themselves cause an inversion:**
   - The Storefront XR Origin asks for **Device** tracking with a 1.6 m offset. Teleop leaves it at **Not Specified** with the prefab's 1.36144 m. XR Origin calls `TryRecenter()` in Device mode on every scene start, so every load snaps your heading to where you face. That is a jump, not an inversion.
   - Passthrough sets the persistent default composition layer to `Premultiply` and never sets it back.
5. **Recommended first step (code, about 40 lines):** add a temporary `HeadTrackingProbe` to both scenes and do one round trip on the headset ([Diagnostic steps](#diagnostic-steps)). The log will show whether the cause is (A1) a real headset missing or simulated, (A2) tracking state None, or (B) a mirror in the device value or in the transform chain.
6. **Recommended fixes:** apply the one that matches the probe result ([Fix options](#fix-options)). Whatever it shows, also give both scenes the same tracking origin mode (Floor) and make `SimulatorAutoOff` fail safe (`removeOtherHMDDevices = false` while a real headset is connected). Both are cheap and remove two ways the scenes can differ.

## Findings

### F0. What survives a non-additive scene load

A plain `LoadScene` destroys both scenes' XR Origin, camera, Tracked Pose Driver and simulator objects. These survive the load:

| Survives | Why | Mark |
|---|---|---|
| Input System devices (real `XRHMD`, any `XRSimulatedHMD` / `XRSimulatedController`) | Devices are global, not scene objects. The simulator adds and removes them with `InputSystem.AddDevice` / `RemoveDevice` (`PC/com.unity.xr.interaction.toolkit@530ce2e6c59e/Runtime/Inputs/Simulation/SimulatedDeviceLifecycleManager.cs:429-468`) | [S] |
| The shared `InputActionAsset` (`Assets/Input/Shortcuts.inputactions`): enabled state, resolved controls, action callbacks | It is an asset. Both scenes' `InputActionManager` and Tracked Pose Drivers point at it (`Scenes/Storefront.unity:6998-7005`, `Scenes/Teleop.unity:1393-1400`, `m_ActionAssets` at `Storefront.unity:7029`, `Teleop.unity:503`) | [S] |
| The XR input subsystem's tracking origin mode and recenter state | The XR loader is never stopped. It starts `AfterAssembliesLoaded` / `BeforeSplashScreen` (`PC/com.unity.xr.management@2ad85c7dd480/Runtime/XRGeneralSettings.cs:106-121`), and no project script stops it | [S] |
| The Composition Layer Manager and its hidden default scene layer | Made as `HideAndDontSave` / `DontUnloadUnusedAsset`-flagged objects (`PC/com.unity.xr.compositionlayers@4101f28daab7/Runtime/Services/CompositionLayerManager.cs:416-452`, `Runtime/Layers/DefaultLayerData.cs:32`) | [S] for the flags, [L] that they survive the load |
| Statics (e.g. `SimulatedDeviceLifecycleManager.instance`) | Plain C# statics. Domain reload is also **off** in this project (`ProjectSettings/EditorSettings.asset:29-30`, `m_EnterPlayModeOptions: 3`), so statics also survive from one Play session to the next | [S] |

No project script calls `DontDestroyOnLoad`, `TrySetTrackingOriginMode`, `TryRecenter`, `InputSystem.RemoveDevice/AddDevice`, or writes the camera's or XR Origin's rotation. Searched `Assets/Scripts` for `XROrigin|TrySetTrackingOriginMode|TryRecenter|InputSystem.(Remove|Add|Disable)Device|DontDestroyOnLoad|Camera.main|.rotation =|RotateAround`. The only hits are UI panels that face the head, avatar and Staff code, and `SimulatorEyeHeight`, which only moves the Camera Offset's Y in simulator mode (`Assets/Scripts/JewelryShop/Storefront/SimulatorEyeHeight.cs:29-32`) [S].

### F1. The simulator can remove the real headset for the whole session

- `SimulatedDeviceLifecycleManager.OnEnable`, when `m_RemoveOtherHMDDevices` is true, removes every `XRHMD` that is not an `XRSimulatedHMD`. It also subscribes to `onDeviceChange` and removes any real HMD added later (`SimulatedDeviceLifecycleManager.cs:209-219`, `:536-551`). The prefab has `m_RemoveOtherHMDDevices: 1` (`Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab:1026`) [S].
- `OnDisable` → `RemoveDevices()` removes only the *simulated* devices (`:235-244`, `:461-468`). Nothing adds the real HMD back [S]. The real headset stays missing from the Input System after the simulator object is destroyed by a scene load [L, follows from the code].
- With the real HMD gone, `<XRHMD>/centerEyeRotation` resolves to no device, or to a leftover simulated HMD that nothing updates. The Tracked Pose Driver then keeps the camera's last local pose (`PC/com.unity.inputsystem@7a4e1a2a8194/InputSystem/Runtime/Plugins/XR/TrackedPoseDriver.cs:454-476`, `:579-606`) → case (A) [S for the driver, L for the symptom].
- **Guard in place since #357 [S]:** both scenes have `SimulatorAutoOff` on the simulator GameObject, wired to it (`Scenes/Storefront.unity:8897-8907`, `Scenes/Teleop.unity:528-539`). It runs at `DefaultExecutionOrder(-30000)`, before the lifecycle manager's order (-29995). It turns the GameObject off when an XR display is running or a non-simulated HMD exists (`Assets/Scripts/JewelryShop/Storefront/SimulatorAutoOff.cs:15-40`). The lifecycle manager lives on that same GameObject (prefab components list, `XR Interaction Simulator.prefab:10-15`, `:1023`), so it never gets `Awake`/`OnEnable`.
- Unity's manual lists only `[RuntimeInitializeOnLoadMethod]`, `OnDisable` and `OnDestroy` as *not* following the execution order ([Script execution order](https://docs.unity.com/en-us/engine/6000.0/manual/scripting/managing-update-order/script-execution-order)). That `Awake` follows it is therefore [L], not stated.
- The XRI auto-loader that would add a `DontDestroyOnLoad` simulator is **off** (`Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset:15`, `m_AutomaticallyInstantiateSimulatorPrefab: 0`; loader code `PC/.../Simulation/XRInteractionSimulatorLoader.cs:18-64`) [S].
- **Result:** with the current scenes the simulator should never run on the headset [L]. It stays on the list only because (a) its failure gives exactly the reported symptom, (b) #357 showed it went wrong before, and (c) with domain reload off, Editor state carries over between Play sessions [J]. The probe below and the Console line `SimulatorAutoOff: real headset found…` (one per scene load) prove or rule it out.

### F2. Head binding and the Tracked Pose Driver

- The camera's Tracked Pose Driver uses references into `Shortcuts.inputactions` `XRI Head`. `Rotation` is bound to `<XRHMD>/centerEyeRotation` **and** `<HandheldARInputDevice>/deviceRotation`; `Tracking State` is bound to `<XRHMD>/trackingState` [S, read from the asset]. `<XRHMD>` matches **both** a real HMD and an `XRSimulatedHMD`, because `XRSimulatedHMD` derives from `XRHMD`. The lifecycle manager's own `device is XRHMD && !(device is XRSimulatedHMD)` test relies on this (`SimulatedDeviceLifecycleManager.cs:214`) [S].
- `HandheldARInputDevice` is registered only for the product `(XR Simulation)` (`PC/com.unity.xr.arfoundation@d57b0b4d336a/Runtime/Simulation/Input/InputLayoutLoader.cs:33-37`). On Quest/Link it does not appear [S].
- The driver takes its values from the action's `performed` callbacks and reads them directly once after enable (`TrackedPoseDriver.cs:241-305`, `:365-395`, `:454-476`). With `m_IgnoreTrackingState: 0` (XR Origin prefab, `Main Camera`), it writes rotation only while the tracking state has the Rotation bit (`:579-606`). If the state reads `None` (action disabled, or the bound device reports 0), the camera freezes → case (A) [S].
- XR Origin's `Awake` only warns when the camera has no Tracked Pose Driver: "its transform will not be updated by an XR device" (`PC/com.unity.xr.core-utils@a8b900321199/Runtime/XROrigin.cs:550-575`) [S]. That a frozen camera looks "stuck to the face" on Quest is [L]: Unity renders the eyes from the camera transform while the compositor shows the frame at the real head pose.

### F3. Tracking origin: the scenes differ, but a constant offset cannot invert

- Storefront XR Origin overrides: `m_RequestedTrackingOriginMode: 1` (Device), `m_CameraYOffset: 1.6` (`Scenes/Storefront.unity:6743-6749`). Teleop has no override, so it uses the prefab's `0` (Not Specified) and `1.36144` (`Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab:927-928`) [S].
- `XROrigin.SetupCamera`: Not Specified just reads the current mode. Device/Floor calls `TrySetTrackingOriginMode`. Then, **if the current or requested mode is Device, it calls `inputSubsystem.TryRecenter()`** (`XROrigin.cs:308-360`). After the first Storefront sets Device, Teleop inherits Device and also recenters. So every scene start recenters [S].
- Unity OpenXR maps Device to the OpenXR LOCAL space ([OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html); package copy `PC/com.unity.xr.openxr@55edf9b26dd2/Documentation~/input.md:209-220`) [S].
- **Why this cannot invert the turn [S, maths]:** a recenter or origin change gives a reported head rotation `R' = L · R · C` with constant `L`, `C`. A real yaw is `R → Y(θ)·R`, so `R' → (L·Y(θ)·L⁻¹)·R'`. The turn keeps its sense about the axis `L·Y`. It reverses only if `L` turns the world upside down, and then the whole view would be upside down. So the origin difference explains a heading snap or a height change at load, not a mirrored turn.
- **What does produce (B) [S, maths]:** a reflection conjugation `M·R·M` with `M = diag(1, 1, -1)` (a Z mirror, the OpenXR right-handed ↔ Unity left-handed flip) maps rotations about X and Y to their inverses and keeps rotations about Z. That is pitch and yaw reversed, roll normal, and an upright picture at rest. This is the signature to test for. The flip lives in the native OpenXR plugin; its C# source shows no head-pose conversion (searched `PC/com.unity.xr.openxr@55edf9b26dd2`) [S]. Unity Transform rotations ignore scale, so a negative-scale parent does **not** mirror a child camera's rotation [L].

### F4. Teleop's AR / passthrough state that outlives the scene

- Teleop has an `ARCameraManager` (disabled in the scene, `Scenes/Teleop.unity:1561-1579`) that `PassthroughController` turns on (`Assets/Scripts/JewelryShop/Teleop/PassthroughController.cs:56-60`). Teleop has **no** `ARSession` component (search for `EditorClassIdentifier: Unity.XR.ARFoundation` finds only the camera manager). The Storefront has neither [S].
- On scene unload `ARCameraManager.OnDisable` stops the camera subsystem (`PC/com.unity.xr.arfoundation@d57b0b4d336a/Runtime/ARFoundation/Common/SubsystemLifecycleManager.cs:109-115`). The Meta subsystem's `Stop()` destroys the passthrough composition layer (`PC/com.unity.xr.meta-openxr@be94766ae5f9/Runtime/Subsystems/Camera/MetaOpenXRCameraSubsystem.cs:469-497`, `:982-1000`) [S].
- **Carry-over [S]:** `Start()` sets the default (eye-buffer) composition layer to `BlendType.Premultiply` (`MetaOpenXRCameraSubsystem.cs:438-444`), and `Stop()` does not set it back. The manager and default layer are persistent hidden objects (F0). This changes how the Storefront eye buffer's alpha is blended after Teleop, not any pose. **Not a cause of the inversion [L].** Watch for a dark or see-through sky in the Storefront after the return.
- AR Foundation's `ARSession` and the OpenXR session are separate: on Quest the session belongs to XR Plug-in Management ([earlier note](ar-tracking-stability-scene-switching.md#q1-how-ar-is-implemented-on-quest)).

### F5. Known issues searched

- No Unity Issue Tracker entry found for "head rotation inverted after a scene load" with OpenXR on Quest Link [S, search on 2026-12-04].
- **UUM-120295:** heading is off by the recenter angle after a Player restart on Quest. Closed as "expected based on the OpenXR spec for LOCAL_FLOOR", a feature request ([issue](https://issuetracker.unity.com/issues/16344/gameobject-orientation-incorrect-when-restarting-player-after-recentering-the-view-on-meta-quest-and-android-xr)). This is an offset, not an inversion. It matches F3.
- **OXRB-656:** XRI controllers inverted on Quest 3 with OpenXR 1.16.0-pre, not in 1.15.1, Won't Fix ([issue](https://issuetracker.unity.com/issues/13370/xr-interaction-toolkit-xr-controllers-are-inverted-by-y-axis-when-using-meta-quest-3-with-openxr-plugin)). It covers controllers, not the head, and appears without any scene switch. Low relevance, but it shows a plugin-side inversion on Quest 3 has happened before. If the probe shows (B) in the device value itself, compare with an APK build and report it [J].

## Diagnostic steps

In order: cheapest and most decisive first. Do them in one Play session: start in the Storefront, go to Teleop, come back.

1. **Classify the symptom (headset, 1 minute).** Face a clear landmark, then turn 90° left.
   - The landmark stays straight ahead, glued to your face → case (A).
   - The landmark swings left past you, about twice your turn → case (B).
   - Also tilt your head sideways (roll). In (B) roll should look correct, in (A) the whole view tilts with you.
   - Also note: do the Controllers and the thumbstick move correctly? In (A1) they should work, because only the HMD is removed. If they also freeze, the shared actions are disabled (A2).
2. **Console (no code).** Check that `SimulatorAutoOff: real headset found, XR Interaction Simulator off.` appears **once for each scene load** (3 times for S→T→S). A missing line means the simulator ran on that load → F1 is the cause. Also look for XR Origin warnings ("not supported by the SDK") and `[Passthrough]` lines.
3. **Input Debugger (Window > Analysis > Input Debugger) after the return.** Check whether a real HMD (OpenXR/Oculus head device) is listed, whether any `XRSimulatedHMD` / `XRSimulatedController` is listed, and whether there are two HMDs. Open the real HMD and turn your head: does `centerEyeRotation` change? Does it go the right way? Compare with the same check right after starting in the Storefront.
4. **Inspector on the Storefront `Main Camera` while turning.** Does its local rotation change? If not → (A). If it changes the wrong way while the Input Debugger's value goes the right way → something between the action and the transform. If the device value itself is mirrored → the plugin or runtime (B).
5. **Temporary probe (code, if 1–4 do not settle it).** A `HeadTrackingProbe` MonoBehaviour in both scenes, removed once the cause is known. On `Start`, and once per second for 5 s, it logs:
   - every `InputSystem.devices` entry that `is XRHMD`, with `is XRSimulatedHMD` and `added`
   - for the camera driver's rotation action: `action.enabled`, `action.activeControl?.device`, `action.controls` with their devices
   - the tracking-state action value
   - the camera's `localRotation.eulerAngles` next to the real HMD's `centerEyeRotation.ReadValue().eulerAngles`
   - `XROrigin.CurrentTrackingOriginMode`

   One S→T→S run then shows A1 (no real HMD or a simulated one), A2 (action disabled or state None) or B (the device value or the transform chain mirrored).
6. **Narrow the scope.** Do a second S→T→S round trip (same or worse?), try an APK build, and try starting in Teleop (T→S→T) to see whether leaving Teleop or re-entering the Storefront triggers it.

## Fix options

Ordered by what the probe shows. The two "always" items are cheap hygiene worth doing anyway.

| # | When | Fix | Pen |
|---|---|---|---|
| 1 | **Always (recommended first, with the probe)** | Make `SimulatorAutoOff` fail safe: before deciding, set the lifecycle manager's `removeOtherHMDDevices = false` whenever any non-simulated `XRHMD` exists or an XR display is running. Then even a simulator that does start can no longer remove the real headset. The property is public (`SimulatedDeviceLifecycleManager.cs:48-52`). Keep the current switch-off. | code |
| 2 | **Always** | Give both XR Origins the same tracking setup: Floor (prior note, recommendation 5), the same `CameraYOffset`. With Floor and the same mode in both scenes, XR Origin no longer calls `TryRecenter()` on every load (`XROrigin.cs:356-359`), so the heading snap at load goes away too. | Editor (Inspector) |
| 3 | A1: real HMD missing or a simulated one bound | Besides 1: on `SceneManager.sceneLoaded` (or in `SimulatorAutoOff.Awake`), remove any leftover `XRSimulatedHMD` / `XRSimulatedController` when a real headset is present. Re-adding a removed native device is untested here [J]; restarting Play is the manual recovery. | code |
| 4 | A2: action disabled or tracking state None | Check that the Storefront `InputActionManager` is active and enabled after the load. If the state stays `None` while the device is tracked, test `Ignore Tracking State` on the camera's Tracked Pose Driver as a stop-gap only. | Editor / code |
| 5 | B: device value itself mirrored | Not fixable in our scenes. Confirm in an APK build and with a fresh Link session, then report to Unity (OpenXR plugin) with the probe log. Workaround [J]: avoid the round trip by keeping one XR Origin (a persistent rig), which the prior note left open. | human + issue |
| 6 | B: device value fine, camera mirrored | Check the runtime hierarchy of `XR Origin (XR Rig)` / `Camera Offset` / `Main Camera` for any rotation or scale left over from Teleop. Nothing like this exists in the YAML, so it would be a runtime write; the probe log would name it. | code |

Not recommended: `ARSession.Reset` or tracking-origin switching at load. Both reset or move tracking ([earlier note](ar-tracking-stability-scene-switching.md), recommendation 8). Also not recommended: a persistent rig before the probe shows it is needed.

## Open / unverified points

- Which case (A or B) the user sees. This is the deciding fact; issue #383's open points ask for a video.
- That `DefaultExecutionOrder` orders `Awake` across a newly loaded scene. The manual implies it but does not state it.
- Whether the Composition Layer manager and default layer actually survive a single-mode load, and whether `Premultiply` visibly changes the Storefront.
- Whether Input System device removals carry over between Editor Play sessions with domain reload off.
- What `TryRecenter()` does inside Unity OpenXR for LOCAL space (native code, no source).
- Whether the order of the old scene's `OnDisable` and the new scene's `OnEnable` matters for the shared action asset. Both directions use the same order, so it cannot explain an asymmetric bug [L].

## Sources

- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.interaction.toolkit@530ce2e6c59e/Runtime/Inputs/Simulation/SimulatedDeviceLifecycleManager.cs`, `XRInteractionSimulatorLoader.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.inputsystem@7a4e1a2a8194/InputSystem/Runtime/Plugins/XR/TrackedPoseDriver.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.core-utils@a8b900321199/Runtime/XROrigin.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.management@2ad85c7dd480/Runtime/XRGeneralSettings.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.meta-openxr@be94766ae5f9/Runtime/Subsystems/Camera/MetaOpenXRCameraSubsystem.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.compositionlayers@4101f28daab7/Runtime/Services/CompositionLayerManager.cs`, `Runtime/Layers/DefaultLayerData.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.arfoundation@d57b0b4d336a/Runtime/Simulation/Input/InputLayoutLoader.cs`, `Runtime/ARFoundation/Common/SubsystemLifecycleManager.cs`
- `Unity/JewelryShop/Library/PackageCache/com.unity.xr.openxr@55edf9b26dd2/Documentation~/input.md`
- Project: `Scenes/Storefront.unity`, `Scenes/Teleop.unity`, `Assets/Input/Shortcuts.inputactions`, `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset`, `ProjectSettings/EditorSettings.asset`, `SimulatorAutoOff.cs`, `SimulatorEyeHeight.cs`, `PassthroughController.cs`, `RightHandMenuBehaviour.cs`
- https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html
- https://docs.unity.com/en-us/engine/6000.0/manual/scripting/managing-update-order/script-execution-order
- https://issuetracker.unity.com/issues/16344/gameobject-orientation-incorrect-when-restarting-player-after-recentering-the-view-on-meta-quest-and-android-xr
- https://issuetracker.unity.com/issues/13370/xr-interaction-toolkit-xr-controllers-are-inverted-by-y-axis-when-using-meta-quest-3-with-openxr-plugin
- Prior notes: [ar-tracking-stability-scene-switching.md](ar-tracking-stability-scene-switching.md), [quest-passthrough-per-scene.md](quest-passthrough-per-scene.md)
