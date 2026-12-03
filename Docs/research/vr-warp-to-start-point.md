# Warp the Customer back to the start point (ticket #241)

## Question

In the Storefront scene (Unity 6000.6.5f1, XRI 3.6.1, XR Origin from Starter Assets, CharacterController on the origin, TunnelingVignette), a left-thumbstick click must instantly move the player to a fixed start Transform (position and facing) without a fade-induced freeze. Walking and right-stick teleport must stay unchanged. Which API, what call sequence, and how to keep it testable?

Method note: the package source is not in the project (`Library/PackageCache` does not exist; Library is not checked in), so XRI claims come from the 3.0 API/manual pages on docs.unity3d.com (the 3.6 pages were not fetched; the 3.x API is assumed stable, UNVERIFIED for 3.6.1 specifics). Project facts come from the scene and sample files, read-only.

## Short answer

- Use an instant cut (no fade) for a deliberate, user-initiated reset. Meta's pages fetched say nothing specific about reset-to-spawn or fade length; they only list "position warps" among reorientation techniques and favour teleport/snap turn over sudden camera movement. Recommended fade length: not stated by Meta (UNVERIFIED).
- Preferred mechanism: `TeleportationProvider.QueueTeleportRequest` with `MatchOrientation.TargetUpAndForward`, called from code (no interactor needed, per the API shape). It goes through the LocomotionMediator and XRBodyTransformer, which already handle the CharacterController.
- In this scene the tunneling vignette is wired to the move provider only (list size 1), so a teleport does not drive the vignette. The only stall risk from XRI is `TeleportationProvider.delayTime`, which is 0 in the sample prefab; do not change it (shared with right-stick teleport).
- Fallback if the queued request is refused or behaves badly: `XROrigin.MoveCameraToWorldLocation` + `MatchOriginUpCameraForward(Vector3.up, flatForward)`, wrapped in a CharacterController disable/enable and `Physics.SyncTransforms()`.
- Keep the trigger as a pure decision function (EditMode-testable); the Editor wiring and headset feel are human steps.

## Findings

### 1. Reset/warp comfort guidance (Meta)

- Meta lists "blinks, snap turns, quick turns, smooth turns, position warps, and teleports" as techniques that "help users reorient". Source: https://developers.meta.com/horizon/design/locomotion-best-practices/ (section "Improved turns and teleports"). So an instant "position warp" is an accepted technique.
- Meta's comfort page says to favour "teleportation and snap turning" and avoid "sudden acceleration, rapid direction changes, and unnatural camera movements". Source: https://developers.meta.com/horizon/design/comfort/. A single discrete jump is a teleport-class move, not continuous motion.
- Meta's research blog (as summarised by search; page not fetched): a fade to black leaves "the brain without a stable reference". Source: https://developers.meta.com/horizon/blog/research-into-comfortable-locomotion/ (UNVERIFIED, secondary summary).
- Not found in any fetched Meta page: a recommended fade/blink length, or rules for rotating to a target yaw on reset. Meta's comfort page mentions recentering via the Meta button hold (system level, not app level). Those points are UNVERIFIED.
- Yaw/pitch handling is therefore an engineering choice: snap only the yaw (heading), never touch head pitch/roll, because the headset's own tracking owns those (see Q4: `MatchOriginUpCameraForward` leaves the camera's up vector alone).

### 2. `TeleportationProvider.QueueTeleportRequest`

Source: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider.html

- Signature: `public virtual bool QueueTeleportRequest(TeleportRequest teleportRequest)`; returns true if queued, false otherwise. It is a plain public method, so it can be called from any script that has a reference to the provider; no teleport interactor is required by the API shape. Behaviour of failures (why false): UNVERIFIED.
- `delayTime` (float, seconds): "The time (in seconds) to delay the teleportation once it is activated." The manual says it can be used to give time for a comfort effect such as a tunneling vignette: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/teleportation-provider.html. It is a provider property, not per request. In the sample prefab `m_DelayTime: 0` (two components) in `Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab` (lines 800, 1102; I did not map which component is which).
- `TeleportRequest` struct fields: `destinationPosition` (Vector3, world), `destinationRotation` (Quaternion, world), `matchOrientation`, `requestTime` (float). Source: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportRequest.html
- `MatchOrientation` values (https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.MatchOrientation.html):
  - `None`: "will not attempt to match any orientation".
  - `TargetUp`: origin up matches target up.
  - `TargetUpAndForward`: origin up and forward match the target's up and forward.
  - `WorldSpaceUp`: origin up matches world-space up.
- The provider exposes three body transformations: `positionTransformation` (`XRBodyGroundPosition`), `upTransformation` (`XROriginUpAlignment`), `forwardTransformation` (`XRCameraForwardXZAlignment`) (same TeleportationProvider page). The "CameraForwardXZ" name indicates the heading is aligned on the horizontal plane using the camera forward, i.e. yaw only with head pitch untouched, and "GroundPosition" indicates the body (camera-under-feet) position, not the origin pivot, lands at the destination. This is inferred from the class names; exact math UNVERIFIED without the source.
- Pipeline: LocomotionMediator tracks each provider's state and grants access to the XRBodyTransformer; a provider queues `IXRBodyTransformation`s and the transformer applies them "on the next `Update`", sorted by priority, then removes them. Source: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/locomotion.html and https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.XRBodyTransformer.html
- CharacterController: `XRBodyTransformer.useCharacterControllerIfExists` (true in the sample: `m_UseCharacterControllerIfExists: 1`, prefab line 1584) auto-assigns a `CharacterControllerBodyManipulator` when the origin has a CharacterController; "constrained movement uses the Character Controller" (XRBodyTransformer page). Whether the teleport transformations go through the constrained manipulator or set the transform directly: UNVERIFIED.
- State machine and refusals (https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider.html): `TryPrepareLocomotion` is refused if the provider is already active; `TryStartLocomotionImmediately` bypasses `canStartMoving`; transformations can be queued only while the provider is Moving; `locomotionStarted` fires on entering Moving, `locomotionEnded` on entering Ended.
- Same-frame conflict with ContinuousMoveProvider: the docs say transformations "are applied sequentially based on ascending priority" and same-priority ones in queue order, and that the mediator "checks whether a request is possible at the current time". The manual does not address two providers wanting access at once (explicitly not covered in the page I fetched). Treat as UNVERIFIED; the move provider only queues a transformation while the stick has input, and a click-triggered warp with the stick near neutral is the common case. If the request is refused (returns false or never applies), retry next frame.

### 3. TunnelingVignetteController and teleport

- Default behaviour: "the LocomotionProvider classes use their LocomotionState to trigger the EaseState of the tunneling vignette"; a provider only triggers it if it is in the controller's `Locomotion Vignette Providers` list and its `enabled` is true. Sources: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/tunneling-vignette-controller.html and https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.LocomotionVignetteProvider.html
- Ease in/out times, delay and "Ease In Time Lock" are VignetteParameters; the manual notes the lock "can be useful for instant changes, such as snap turn and teleportation, to trigger the full tunneling effect" (so instant moves still run the full ease-in, i.e. they can look like a blink/stall).
- Multiple providers: the smallest aperture wins (`TunnelingVignetteController` API page: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController.html).
- Exclude a provider: remove it from `locomotionVignetteProviders` or untick its `enabled` (the manual has no "Ignore" option; per-provider `overrideDefaultParameters` only changes parameters).
- This project: `Assets/Scenes/Storefront.unity` overrides the TunnelingVignette prefab instance with `m_LocomotionVignetteProviders.Array.size: 1`, `m_Enabled: 1`, provider fileID 1432497183 which resolves to the `DynamicMoveProvider` script (guid 9b1e8c99..., Starter Assets `Scripts/DynamicMoveProvider.cs`), ease in/out 0.3 s, aperture 0.7. So only continuous move triggers the vignette; a TeleportationProvider warp does not. The `m_FadeDuration: 0.08` entries in the scene (lines 2169, 3618, 4284) are interactable affordance fades, not the vignette (the task text attributed 0.08 to the vignette; the file does not support that).
- Possible stall: if a warp is queued while a vignette ease is running (walking at the moment of click), the move vignette is still easing out (0.3 s) from the walk, which is what the user sees, not a teleport freeze. If that matters, call nothing special: the vignette is tied to the move provider's own state.

### 4. Direct alternative: XROrigin and CharacterController

- `XROrigin` (Unity.XR.CoreUtils) methods (https://docs.unity3d.com/Packages/com.unity.xr.core-utils@2.5/api/Unity.XR.CoreUtils.XROrigin.html):
  - `bool MoveCameraToWorldLocation(Vector3)`: moves the origin so the camera ends at that world position.
  - `bool MatchOriginUpCameraForward(Vector3 up, Vector3 forward)`: rotates the origin around the camera so origin up = `up` and the camera forward projected onto the plane of `up` points along `forward`; the camera's own up cannot be changed.
  - `bool RotateAroundCameraUsingOriginUp(float angleDegrees)`: yaw rotation about the camera using only origin up.
- Sequence: rotate first (about the camera, camera position unchanged), then `MoveCameraToWorldLocation`. Camera height is not set by `MoveCameraToWorldLocation` beyond the supplied Y; use the start point's XZ with the camera's current Y (floor offset) or the start point's Y per rig mode (floor vs. device). Height handling UNVERIFIED.
- CharacterController: Unity's `SyncTransforms` page says Transform changes to a Collider/Rigidbody may need flushing and gives `transform.position = ...; Physics.SyncTransforms();` https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/physics/synctransforms. The CharacterController page says it "will only move when you call ... Move" (https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/charactercontroller). The well-known pitfall that a direct transform write is overridden by the controller's cached position, and the disable/enable workaround, is NOT stated on these pages: UNVERIFIED from primary docs; treat as standard practice to confirm on the headset.
- XRI 3 conflict: XRBodyTransformer applies queued transformations in its own `Update`; a direct write in the same frame may be overwritten or double-applied by a concurrent move transformation (UNVERIFIED). Prefer the provider route so everything is serialized.

## Recommendation

Primary: queue a teleport request through the existing TeleportationProvider.

Components:
1. `WarpToStartTrigger` (pure C#, no UnityEngine): `bool ShouldWarp(bool pressedThisFrame, bool wasPressed, bool warpEnabled)` returning true on the rising edge. EditMode tests: rising edge fires once, held does not repeat, disabled never fires, release then press fires again.
2. `WarpToStart : MonoBehaviour` (thin seam, Editor wiring): serialized `InputActionReference leftStickClick` (the left-hand thumbstick-click action in the Starter Assets input actions; confirm the action name in the Editor), `TeleportationProvider provider`, `Transform startPoint`. Fails safe (logs once, does nothing) if any reference is null.
3. Request builder (pure static, testable): `TeleportRequest Build(Vector3 pos, Quaternion rot)` using flattened yaw.

Pseudocode:

```
Update():
  pressed = leftStickClick.action.IsPressed()
  if (trigger.ShouldWarp(pressed, wasPressed, enabled)) Warp()
  wasPressed = pressed

Warp():
  if (provider == null || startPoint == null) return
  fwd = Vector3.ProjectOnPlane(startPoint.forward, Vector3.up)
  if (fwd.sqrMagnitude < 1e-4) fwd = Vector3.forward        // start point looking straight up/down
  rot = Quaternion.LookRotation(fwd.normalized, Vector3.up)  // yaw only
  req = new TeleportRequest {
      destinationPosition = startPoint.position,
      destinationRotation = rot,
      matchOrientation    = MatchOrientation.TargetUpAndForward }
  if (!provider.QueueTeleportRequest(req)) retryNextFrame = true
```

Why this shape: `TargetUpAndForward` plus the camera-forward XZ alignment gives yaw-only heading with head pitch untouched; building the rotation from the projected forward means a tilted start Transform cannot tilt the rig. `delayTime` stays 0 (do not set it from this script, it would slow right-stick teleport). The vignette list already excludes teleport, so no vignette edits are needed.

Fallback (if the queued request is refused or the heading/height is wrong on device):

```
cc.enabled = false                                   // avoid controller overriding the write
origin.MatchOriginUpCameraForward(Vector3.up, fwd.normalized)   // rotate about the camera
origin.MoveCameraToWorldLocation(new Vector3(sp.x, camera.y_or_sp.y, sp.z))
Physics.SyncTransforms()
cc.enabled = true
```

Also: bind left-stick click to the warp only; confirm in the Editor that the Starter Assets left-stick-click is not already used by another action (e.g. the Dynamic Move Provider sprint or UI actions) - UNVERIFIED, check the input action asset.

## Open / unverified points

1. XRI 3.6.1 source not inspected; all XRI behaviour is from 3.0 docs. If you want certainty, open the package source from the Editor (Packages/XR Interaction Toolkit/Runtime/Locomotion/Teleportation).
2. Meta: no primary guidance found on fade length for reset warps, or yaw handling. Instant cut is a judgement from "position warps" being a listed technique.
3. Exact semantics of `XRBodyGroundPosition`/`XRCameraForwardXZAlignment` (where the camera lands relative to the destination, height).
4. Same-frame behaviour when the move provider holds the transformer; whether `QueueTeleportRequest` returns false then.
5. Whether the teleport path uses the CharacterControllerBodyManipulator (collision-constrained) or writes the transform directly; a start point inside collider geometry would matter.
6. CharacterController direct-write pitfall is standard practice, not confirmed on the fetched pages.
7. Headset checks: no visible hitch or double-image, heading correct, height correct (floor vs. device tracking mode), no drift after warp while a stick is held.
8. Editor wiring (human): add the component, assign the TeleportationProvider, the start Transform and the left-stick-click action, and save the scene.

## Sources

- https://developers.meta.com/horizon/design/locomotion-best-practices/
- https://developers.meta.com/horizon/design/comfort/
- https://developers.meta.com/horizon/blog/research-into-comfortable-locomotion/ (search summary only)
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportRequest.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.MatchOrientation.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.XRBodyTransformer.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionMediator.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/locomotion.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/teleportation-provider.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/tunneling-vignette-controller.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController.html
- https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/api/UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.LocomotionVignetteProvider.html
- https://docs.unity3d.com/Packages/com.unity.xr.core-utils@2.5/api/Unity.XR.CoreUtils.XROrigin.html
- https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/physics/synctransforms
- https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/charactercontroller
- Project files (read-only): `Unity/JewelryShop/Assets/Scenes/Storefront.unity`, `Unity/JewelryShop/Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab`, `.../Starter Assets/Scripts/DynamicMoveProvider.cs.meta`
