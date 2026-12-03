# AR tracking stability and Teleop/Storefront scene switching on Quest (Unity OpenXR + AR Foundation)

## Question

Unity 6000.6.5f1, URP 17.6, OpenXR 1.19, XRI 3.6.1, Quest 3 over Quest Link (possibly an Android build), `com.unity.xr.meta-openxr` 2.7 + AR Foundation for passthrough. Two scenes loaded with a full (non-additive) scene load, each with its own XR Origin: **Storefront** (Game Mode) and **Teleop** (AR Mode, passthrough, right Controller drives a real MG400 with a RELATIVE mapping: position and a yaw are taken once at Engage). Questions:

1. How AR works on Quest through OpenXR + AR Foundation, and what is session-wide vs per-scene.
2. What causes pose jumps and drift, and how to detect them.
3. Scene-switching practice (loader/session lifecycle, persistent rig, duplicates, black frame, `ARSession.Reset`).
4. Anchors on Meta OpenXR (persistence, scene loads, Link).
5. What this app should do.

Context read: [ADR-0026](../adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md), [ADR-0017](../adr/0017-teleop-udp-bridge-relative-mapping.md), and `Docs/research/quest-passthrough-per-scene.md` (it exists on branch `feat/240-passthrough-ar-mode`, not yet on `main`).

## Short answer

- On Quest, AR Foundation does not own the session. The OpenXR session is created by XR Plug-in Management; enabling or disabling `ARSession` "has no effect on enabling or disabling AR". Passthrough is switched by `ARCameraManager`. So "AR per scene" is really "which components exist in the scene".
- The tracking space is a runtime-wide thing. Unity maps Device mode to the OpenXR LOCAL space, Floor mode to LOCAL_FLOOR (or STAGE when recentering is disallowed). A user recenter changes the origin and Unity forwards it as `XRInputSubsystem.trackingOriginUpdated` (possibly several times per recenter).
- Primary sources do NOT say whether a full scene load restarts the XR loader. The XR Management doc says the loader starts once, before the first scene, in a built player, and stops only if you call `StopSubsystems`/`DeinitializeLoader`. That strongly implies a scene load does not restart it, but no page states it. UNVERIFIED, needs a headset test.
- Recenter is the main hazard for the relative mapping: it moves the Controller's reported pose with no hand motion. Treat `trackingOriginUpdated` (and any not-tracking state) as an end-of-Engage event, exactly like tracking loss.
- Anchors help only for placing virtual content at a fixed real spot. They do not stabilise the Controller pose that drives the arm. Anchor support over Link is not documented. They are not a fix for this app's safety problem.
- Safest scene-switch rule: never switch scenes while Engaged (already true: leaving AR Mode ends Engage), and re-derive everything from the Controller pose at the next Engage. The relative mapping makes a scene-to-scene origin shift harmless as long as no Engage is active across it.

## Findings

### Q1. How AR is implemented on Quest

- Each AR scene needs two GameObjects, `ARSession` and `XR Origin`. XR Origin "handles device tracking and converts trackables into Unity's coordinate space". Source: [AR Foundation 6.1 scene setup](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/project-setup/scene-setup.html).
- On OpenXR platforms (Meta Quest, Android XR) AR Foundation cannot create or destroy the session: "enabling or disabling the `ARSession` has no effect on enabling or disabling AR". Source: [ARSession 6.1](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html). The `ARSession.state` values are None, Unsupported, CheckingAvailability, NeedsInstall, Installing, Ready, SessionInitializing, SessionTracking (same page).
- Do not enable more than one of the same manager in a scene ([ARSession 6.6](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/features/session/arsession.html)).
- Passthrough: enabling the `ARCameraManager` turns passthrough on, disabling it turns it off; camera needs a transparent background; Tracked Pose Driver needs `centerEyePosition [XR HMD]`. Source: [Meta OpenXR 2.7 scene setup](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/scene-setup.html) and the passthrough note in the existing research file.
- Planes, meshes, bounding boxes, occlusion need the Android permission `com.oculus.permission.USE_SCENE`; the managers stay disabled until it is granted (same scene setup page). Planes/trackables "can become misaligned with their physical counterparts over the duration of an AR session" ([Meta OpenXR 2.7 session](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/session.html)).
- Tracking origin modes: Unity OpenXR "maps Unity's `TrackingOriginModeFlags` to OpenXR reference spaces at runtime". Device = OpenXR local space; Unbounded = the Microsoft unbounded space; Floor = best floor-level space the runtime supports ("Unity approximates one" if there is no native local floor). Stage is attached by default where possible; with `AllowRecentering` false, Floor uses the stage space. Source: [Unity OpenXR 1.17 Input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html).
- `XROrigin` has `RequestedTrackingOriginMode`, `CurrentTrackingOriginMode` and `CameraYOffset` ("Camera height to be used when in `Device` Tracking Origin Mode to define the height of the user from the floor"). Source: [XROrigin API 2.5](https://docs.unity3d.com/Packages/com.unity.xr.core-utils@2.5/api/Unity.XR.CoreUtils.XROrigin.html). In Floor mode the offset is not used (the page only describes Device mode; the Floor behaviour is not stated, so treat as UNVERIFIED).
- OpenXR reference spaces (spec): LOCAL is "world-locked origin, gravity-aligned"; it "locks in both its initial position and orientation", which the runtime may define as app launch position or another calibrated zero. STAGE is a runtime-defined flat rectangle with origin on the floor, optional support. LOCAL_FLOOR is like LOCAL with the origin at estimated floor level and must be supported. Source: [XrReferenceSpaceType](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrReferenceSpaceType.html).
- Meta's own (OVR) tracking origin guidance: Eye Level tracks relative to the device, Floor Level relative to the floor with height from boundary setup; "On Quest, the Stage tracking origin will not directly respond to user recentering"; "Using Stage tracking origin is not recommended for any application"; for mixed reality "use the Floor Level tracking origin together with Spatial Anchors to synchronize the tracking space". Source: [Meta: Configure camera settings](https://developers.meta.com/horizon/documentation/unity/unity-ovrcamerarig/). This is the OVR stack; Unity OpenXR's mapping above is the one this app uses.

Session-wide vs per-scene:

| Item | Scope | Source |
|---|---|---|
| XR loader / OpenXR session | Whole app run, started before first scene in a build | [XR Management end user](https://docs.unity3d.com/Packages/com.unity.xr.management@4.5/manual/EndUser.html) |
| Passthrough feature enable (project settings) | Project / platform tab | existing research note |
| `ARCameraManager` (passthrough on/off) | Per scene (a component) | [Meta scene setup](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/scene-setup.html) |
| `ARSession`, `XROrigin` | Per scene objects, but not the owners of the session on Quest | [ARSession 6.1](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html) |
| Tracking origin / reference space | Runtime-wide; XROrigin requests a mode on enable (UNVERIFIED: exact moment) | [OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html) |

### Q2. Pose jumps and drift, and how to detect them

Causes and sources:

- **User recenter** (holding the Meta/Oculus button, or "Reset view"): the OpenXR spec says the reference-space change event "may occur due to the user recentering the space explicitly, or the runtime otherwise switching" the definition ([XrEventDataReferenceSpaceChangePending](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrEventDataReferenceSpaceChangePending.html)). Unity: "The most common trigger is a user-initiated recenter"; one recenter may produce several events, and "a follow-up event may arrive within several frames and reflect a more accurate tracking state" ([Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)). Meta (OVR): recentering resets x/y/z position to the origin and y rotation to 0 ([Meta camera settings](https://developers.meta.com/horizon/documentation/unity/unity-ovrcamerarig/)).
- **How the jump shows up:** the event carries `poseInPreviousSpace` (the new natural origin in the previous space), `poseValid` (false if the runtime cannot tell, contents undefined) and `changeTime`; the change applies only to `xrLocateSpace`/`xrLocateViews` calls at or after `changeTime` ([spec](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrEventDataReferenceSpaceChangePending.html)). So a Controller pose can step by the full recenter offset in one frame while the hand is still. Note Unity's `trackingOriginUpdated` is documented as "An event ... [the subsystem] calls when it changes the origin it reports devices at" ([XRInputSubsystem](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/xr/xrinputsubsystem)); whether the event fires before, at, or after the first stepped pose is not documented (UNVERIFIED).
- **Boundary / guardian change:** `XRInputSubsystem.boundaryChanged` fires "when it changes its tracking boundary" ([XRInputSubsystem](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/xr/xrinputsubsystem)). The spec says the event also covers the bounds changing. Meta's OVR layer has a `TrackingOriginChangePending` event for a recenter-like change (search summary of [OVRManager](https://developers.meta.com/vr/reference/unity/v205/class_o_v_r_manager/); full page not read).
- **Switching the tracking origin mode**: `TrySetTrackingOriginMode` "attempts to set the TrackingOriginModeFlags" and returns true only if the origin actually changes ([XRInputSubsystem](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/xr/xrinputsubsystem)). Switching Device to Floor changes the reported origin, so it is a pose jump by definition. Device vs Floor of Unity's mapping: [OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html).
- **Camera offset / height:** changing `CameraYOffset` or the XROrigin transform moves the camera in world space but not in tracking space. The Controller reads in the same rig, so a world-space delta computed in tracking space is unaffected; one computed in world space is. This is an inference, not a quote.
- **Tracking loss / relocalization:** `InputTrackingState` is a flags enum (None, Position, Rotation, Velocity, ...); Position and Rotation bits must be set before the pose is valid ([InputTrackingState](https://docs.unity3d.com/ScriptReference/XR.InputTrackingState.html), details via search summary). `ARSession.notTrackingReason` is "The reason AR tracking was lost" ([ARSession API](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/api/UnityEngine.XR.ARFoundation.ARSession.html)). What pose Quest reports on re-acquisition (a step, a smooth correction) is not described in the sources read: UNVERIFIED.
- **Link specifics:** Meta's Core SDK 68.0 notes list that walking out of the boundary 2-5 seconds and returning puts the user in a black passthrough scene for a few seconds (search summary of Meta release notes, old version, current status UNVERIFIED). Meta's OVR doc says "Reset Tracker on Load" is only available for Link PC-VR apps (search summary; unclear whether it applies to Unity OpenXR). Over Link, the Unity page lists "Spatial data over Meta Horizon Link" as a developer feature needed for OpenXR Meta features ([Link page](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/link.html)).

Detection options (all primary-source APIs, none tested here):

| Signal | What it tells you | Source |
|---|---|---|
| `XRInputSubsystem.trackingOriginUpdated` | origin/recenter changed; handler must tolerate multiple calls | [OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html) |
| `XRInputSubsystem.boundaryChanged` | boundary changed | [XRInputSubsystem](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/xr/xrinputsubsystem) |
| `TrackedDevice.isTracked`, `trackingState` (`InputTrackingState`) | per-device tracking | [Input System tracked devices](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.16/manual/TrackedInputDevices.html), [InputTrackingState](https://docs.unity3d.com/ScriptReference/XR.InputTrackingState.html) |
| `ARSession.state`, `stateChanged`, `notTrackingReason` | AR system status; on OpenXR the session is not Unity-owned, so use as a hint | [ARSession API](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/api/UnityEngine.XR.ARFoundation.ARSession.html) |
| Own pose-step detector (see Recommendations) | any jump, whatever its cause | inference |

Best practice from the sources: Unity says design the `trackingOriginUpdated` handler to be safe to call multiple times and, if it cannot, "coalesce events by waiting for a short stabilization period" ([OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)). "Treat recenter as an end-of-control event" is not a vendor recommendation; it is this note's recommendation for a relative-mapped robot.

`OpenXRSettings.SetAllowRecentering` customises recentering behaviour ([OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)). The page does not say it can block a user's system recenter on Quest. UNVERIFIED. Meta says on Quest recentering "can only be triggered by the system" for the OVRResetOrientation helper (search summary).

### Q3. Scene switching

- **Loader lifecycle:** "By default, XR Plug-in Management initializes automatically and starts your XR environment when the application loads"; in a built player this is "immediately before the first Scene loads"; in Play mode it is "immediately after the first Scene loads, but before `Start`" ([XR Management end user](https://docs.unity3d.com/Packages/com.unity.xr.management@4.5/manual/EndUser.html)). `StopSubsystems` and `DeinitializeLoader` are explicit calls. The page does not state that a scene load leaves XR running. Strong inference: it does, since nothing in a scene load calls those. UNVERIFIED, headset-test it (watch for a Link/compositor flicker on load).
- **Cost of a full scene load:** the sources give no number. A non-additive load destroys the old XR Origin, camera and `ARSession` objects and creates new ones; with XR running, the compositor keeps showing the last submitted frame until the new scene renders (inference, UNVERIFIED), so a hitch, not a black frame, is the expected symptom, but only the headset can confirm.
- **Persistent rig vs per scene:** AR Foundation says "an `ARSession` in every scene" is how its templates work and that each AR scene needs both objects ([scene setup](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/project-setup/scene-setup.html), [ARSession 6.1](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html)). No primary source covers DontDestroyOnLoad or a bootstrap scene for this. UNVERIFIED either way. The "adding multiple instances of the same type of manager component to a scene can cause conflicts" warning (same page) is the only duplicate-avoidance rule found.
- **Is the tracking space preserved across loads?** The runtime owns the reference space; a scene load does not by itself recenter. Not stated in any primary source I read. But for the OVR path Meta documents that "Allow Recenter" / "Reset Tracker on Load" exist as options, which hints that load-time behaviour can differ by path (search summary). For Unity OpenXR: UNVERIFIED. The XROrigin of each scene requests its mode on enable, so a mismatch between the two scenes' `RequestedTrackingOriginMode` would shift the origin at load (inference from the XROrigin API plus [TrySetTrackingOriginMode](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/xr/xrinputsubsystem)). Use the same mode and the same CameraYOffset in both scenes.
- **ARSession.Reset:** "Resetting the session destroys all trackables and resets device tracking" ([ARSession API](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/api/UnityEngine.XR.ARFoundation.ARSession.html)). On OpenXR the effect of "resets device tracking" on a Quest is not documented: UNVERIFIED. Do not call `Reset` in a flow that can run while Engaged.
- **Black frame / camera jump at load:** no primary source. Mitigation ideas are in the Recommendations and are inference.

### Q4. Anchors

- AR Foundation's `ARAnchorManager` has `TrySaveAnchorAsync`, `TryLoadAnchorAsync`, `TryEraseAnchorAsync` and `TryGetSavedAnchorIdsAsync`; saving returns a GUID needed to load later; save/erase only change persistent storage, not the live anchor; "persist the state of your app across multiple sessions in the same physical space"; cross-platform load is not supported; GUIDs in `persistentDataPath` are lost on uninstall ([Persistent anchors 6.1](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/anchors/persistent-anchors.html)).
- Meta OpenXR 2.7 implements Save, Load and Erase Anchor (not marked: Trackable Attachment, Synchronous Add, Get Saved Anchor Ids, Async Cancellation); it also has shared anchors ([platform support](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/anchors/platform-support.html)). Saves and erases are batch all-or-nothing ([anchors feature](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/anchors/anchors-feature.html)).
- Meta (OVR) spatial anchors: destroying the runtime object does not remove the persistent anchor; it can be reloaded by UUID; anchors "may drift slightly over time"; "localization may fail if the spatial anchor is in a part of the environment that is not perceived or is poorly mapped"; permission `com.oculus.permission.USE_ANCHOR_API` ([Meta persist content](https://developers.meta.com/horizon/documentation/unity/unity-spatial-anchors-persist-content/)). That page is the OVR SDK, not the Unity OpenXR path.
- Across scene loads: the live anchor GameObject is destroyed with the scene (inference); the saved anchor persists in storage and can be loaded in the next scene, which is the documented pattern ([Meta persist content](https://developers.meta.com/horizon/documentation/unity/unity-spatial-anchors-persist-content/)).
- Over Link: the Unity Link page lists passthrough and "spatial data" as developer features and does not mention anchors ([Link page](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/link.html)); Meta's anchors page does not mention Link either. Anchors over Link: UNVERIFIED.
- Would anchors keep a robot workspace reference stable? They could place a virtual MG400 model at a fixed real spot and re-find it after recenter (Meta recommends Floor Level plus Spatial Anchors to synchronise the tracking space for MR, [source](https://developers.meta.com/horizon/documentation/unity/unity-ovrcamerarig/)). That fixes visuals, not the safety problem: the Controller delta is computed in tracking space, and the robot does not care where the headset thinks the table is. Under ADR-0017 there is deliberately no headset-to-table calibration. Anchors would only matter if the project later adopts an absolute mapping.

## Recommendations for this app

Prioritised. Tags: **code**, **Editor**, **headset test**.

1. **End Engage on any origin change (code).** Subscribe to `XRInputSubsystem.trackingOriginUpdated` (and `boundaryChanged`) in `MG400Teleop`/`TeleopSession`; while Engaged, treat any callback as the existing tracking-loss end: send `pump off`, then `release`, as ADR-0026 specifies, and require a new A press. Do not wait for the "stabilisation period" before ending, because a late duplicate event can arrive after the first step; use the stabilisation idea only to decide when the operator may Engage again (e.g. ignore A for about 0.5 s). Sources: [Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html), [spec](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrEventDataReferenceSpaceChangePending.html).
2. **Add an own jump guard (code).** The event's order relative to the stepped pose is undocumented, so also compare consecutive Controller poses (in tracking space, rig-local): end Engage if one frame moves more than a speed limit that a hand cannot do (tune on the headset; start from the bridge's own limits). Also compare the head position the same way, since a recenter moves both. Tag as the safety net, not the primary path.
3. **Tracking-state gating (code).** Already in ADR-0026 (a few untracked frames). Read `InputTrackingState` Position and Rotation bits (not only `isTracked`) before using a pose, and also block Engage start unless both are set. Treat `ARSession.state` != `SessionTracking` as a hint only (on Quest the session is not Unity's to stop).
4. **Never carry Engage across a scene change (code).** Already true. Keep it a tested invariant: the scene-switch path must send `pump off` and `release` while Engaged, before `LoadScene` (existing behaviour; add a test that `LoadScene` is not called while `Engaged`).
5. **Make both scenes use the same tracking setup (Editor).** Same `RequestedTrackingOriginMode` (Floor, so the camera height comes from the floor and not a typed offset) and no mode switching at runtime; the same `CameraYOffset` if Device is chosen. Do not enable `AllowRecentering = false`/Stage unless a headset test shows it is wanted: Meta says Stage does not respond to recentering and is "not recommended for any application". Sources: [XROrigin](https://docs.unity3d.com/Packages/com.unity.xr.core-utils@2.5/api/Unity.XR.CoreUtils.XROrigin.html), [Meta](https://developers.meta.com/horizon/documentation/unity/unity-ovrcamerarig/).
6. **One XR Origin and one `ARSession` per scene, none persistent for now (Editor).** AR Foundation's own model is one of each in every scene; no source supports DontDestroyOnLoad. A persistent rig would also hold a camera that has to switch from opaque (Storefront) to a transparent background (Teleop). Re-evaluate only if the headset test shows a visible hitch or a pose shift at load. Storefront should have no `ARCameraManager` (existing passthrough note).
7. **After a load, ignore input for a short settle window (code).** For the first N frames of Teleop (suggest 0.5 s, tune) after load or after resume from focus loss, block A/Engage and do not send poses. The relative mapping makes a stable origin after load irrelevant, but the Controller pose can briefly be invalid or stepped while the new rig finds its first pose.
8. **No `ARSession.Reset` and no `TrySetTrackingOriginMode` while Engaged (code).** Both are documented to reset device tracking or change the reported origin.
9. **Anchors: not needed now (decision).** Skip. If the team wants the virtual MG400 drawn over the real arm, test `ARAnchorManager` on the headset first, since Link support is undocumented. Tag: headset test, low priority.
10. **Headset tests to run (headset test):**
    - Hold the Oculus button during Engage (with a Controller still on the table). Expect `trackingOriginUpdated` count, order against the first stepped pose, and that Engage ends before any wrong `move` leaves the PC (watch the Bridge log).
    - Walk out of the boundary and back during Engage (over Link and in an APK).
    - Cover the Controller or turn it off (tracking loss) and compare with ADR-0026's frame count.
    - Switch Teleop to Storefront and back 10 times: check the camera does not shift or tilt, the head height is the same, passthrough appears with no black frame, and `trackingOriginUpdated` does or does not fire at load.
    - Take the headset off and on (proximity sensor), and open the Quest system menu (focus loss).
    - Change the boundary in Quest settings with the app open.
    - Check whether Link passthrough is lost for a few seconds after a boundary break (Core SDK 68.0 note).

## Open / unverified points

- Whether a full scene load restarts the XR loader or the OpenXR session: no primary source; inferred "no" from the XR Management lifecycle. Headset test.
- Whether the tracking space (LOCAL/STAGE/LOCAL_FLOOR) is the same across two scene loads on Quest over Link: not stated. Headset test.
- Whether `trackingOriginUpdated` fires before, with, or after the first stepped pose; whether it fires on a scene load; how often per recenter on Quest.
- Whether `OpenXRSettings.SetAllowRecentering(false)` blocks the Oculus-button recenter on Quest.
- Behaviour of `XROrigin` Floor mode and `CameraYOffset` in Floor mode; when `XROrigin` applies its requested mode.
- The pose reported on tracking recovery after loss (step vs smooth).
- `ARSession.Reset` effect on OpenXR/Quest; `ARSession.notTrackingReason` values on Quest.
- Anchors over Link; anchor persistence behaviour with `com.unity.xr.meta-openxr` 2.7 (permission, limits). The Meta pages I read describe the OVR SDK, not the Unity OpenXR path.
- Black frame at load: no source.
- Several Meta claims (OVRManager `TrackingOriginChangePending`/`TrackingLost`, "Reset Tracker on Load", Core SDK 68.0 Link boundary issue, recenter only by system) were read only from search-result summaries, not full pages. The Meta pages for native mobile recenter returned 404. The full OpenXR spec page was too large to fetch, so the man pages for the event and the space types were used.
- Unity docs pages returned 404 for: AR Foundation 6.1 anchor-manager page and Input System 1.14 `InputTrackingState` page; their content is from search summaries.

## Sources

- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/project-setup/scene-setup.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/features/session/arsession.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/api/UnityEngine.XR.ARFoundation.ARSession.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/anchors/persistent-anchors.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/scene-setup.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/link.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/session.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/anchors/platform-support.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/anchors/anchors-feature.html
- https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html
- https://docs.unity3d.com/Packages/com.unity.xr.core-utils@2.5/api/Unity.XR.CoreUtils.XROrigin.html
- https://docs.unity3d.com/Packages/com.unity.xr.management@4.5/manual/EndUser.html
- https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/xr/xrinputsubsystem
- https://docs.unity3d.com/ScriptReference/XR.InputTrackingState.html (via search)
- https://docs.unity3d.com/Packages/com.unity.inputsystem@1.16/manual/TrackedInputDevices.html (via search)
- https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrEventDataReferenceSpaceChangePending.html
- https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrReferenceSpaceType.html
- https://developers.meta.com/horizon/documentation/unity/unity-ovrcamerarig/
- https://developers.meta.com/horizon/documentation/unity/unity-spatial-anchors-persist-content/
- https://developers.meta.com/vr/reference/unity/v205/class_o_v_r_manager/ (via search)
- https://developers.meta.com/vr/downloads/package/meta-xr-core-sdk/68.0/ (via search)
- Repo: Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md, Docs/adr/0017-teleop-udp-bridge-relative-mapping.md, Docs/research/quest-passthrough-per-scene.md (branch `feat/240-passthrough-ar-mode`)
