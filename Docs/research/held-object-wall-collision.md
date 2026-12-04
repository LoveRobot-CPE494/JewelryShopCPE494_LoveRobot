# Held objects: walls and far-grab drift in the Storefront (spec #374)

## Question

How do well-regarded VR games and the platform and toolkit vendors stop held objects from passing through walls and other solid geometry? How do they keep held objects from shaking or drifting away from the hand? What should the Storefront do? Stack: Unity 6000.6.5f1, XRI 3.6.1, OpenXR, Quest 3. The Customer grabs by near touch and by the Near-Far Interactor ray (XRI Starter Assets).

Reported symptoms, as narrowed by the user on 2026-12-04:

1. A held Gem Model passes through walls when pushed into them.
2. Held objects do **not** shake on their own. "Shaking" meant the Customer shaking the Controller.
3. When the Customer shakes a held object, it drifts further from the Controller. This happens **only when the object is held by the ray from a distance (far grab)**, never when held at the Controller by a near grab.

**Decided (user, 2026-12-04):** when the Controller goes inside a wall, the object stays held. It returns to the Controller when the Controller is pulled back.

**Evidence marks used below**

- **[R]** page, doc or source file fetched and read. Web pages were read through a summarizing fetch tool, so short quotes are as that tool returned them.
- **[S]** seen only as a search snippet, or claims about a game's internals that come only from a third-party article, forum or fan source. Not confirmed at its owner.
- **[C]** read in our own files (package source, prefab, scene or settings YAML).
- **[J]** our judgement, to test in the Simulator and on the headset.
- **[R, internals S]** the article was read at its source, but it is a third-party article, so what it says about a game's internals counts as [S].

`XRI/` below means `Unity/JewelryShop/Library/PackageCache/com.unity.xr.interaction.toolkit@530ce2e6c59e/Runtime/`. `Starter/` means `Unity/JewelryShop/Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/`. `Library/` is not in git; line numbers are for 3.6.1. Our files were checked on `origin/main` (4cce43f) and the open branches `feat/343-loupe-opens-by-loupe` and `feat/345-card-pocket` on 2026-12-04. Line numbers drift.

"Hand" below means a hand in other games or toolkits. In our project it is the Controller.

## Short answer

1. **Walls: switch the Gem Model, Loupe and Payment Card to `Velocity Tracking`.** Today the Gem Model and Payment Card use `Instantaneous` [C]. Unity's docs say Instantaneous and Kinematic move through colliders, and only Velocity Tracking does not [R]. This is the standard fix: Meta's interaction blog recommends it ("position matching"), and Valve's SteamVR plugin offers it (`VelocityMovement`) [R]. The physics-hand toolkits build on the same idea [R].
2. **Our "stays held, returns when pulled back" decision is what Velocity Tracking does by default.** XRI has no break distance, so the object waits at the wall surface and flies back when the Controller leaves the wall [C]. Add one safety net [J]: if the object is still far from the Controller after about 1 s (for example after a teleport put a wall between them), snap it to the Controller.
3. **Far-grab drift: the most likely cause is "distance-based velocity scaling" in the Interaction Attach Controller on both Starter Assets Near-Far Interactors** [C, cause not yet reproduced]. It is on by default. It amplifies Controller motion along the ray and pushes harder than it pulls (Push Velocity Bias 1.25 vs Pull 1.0). Momentum adds to each stroke. So a back-and-forth shake nets an outward move. It only acts while the grab has an offset, which explains why near grabs never drift. A second, smaller cause: the thumbstick pushes and pulls the far-held object along the ray at 1 m/s [C].
4. **Drift fix: set `Far Attach Mode` to `Near` on the Gem Model, Loupe and Payment Card** [C, J]. A far grab then pulls the object to the Controller, so no offset exists and none of the scaling, momentum or thumbstick translation runs. All three are small objects that the Customer looks at from close up, so this also fits the use. This is the fix spec #374 chose. The alternative is to keep far holding and switch off `Use Distance Based Velocity Scaling` (and maybe `Use Manipulation Input`) on both Interaction Attach Controllers.
5. **Velocity Tracking adds its own stutter unless set up** [R, C, J]. Physics runs at 50 Hz (`Fixed Timestep 0.02`); the Quest 3 draws at 72 Hz or more. Wire the Gem Model's `Greybox` child as the `Predicted Visuals Transform`. Set the Rigidbody to `Interpolate`, which XRI uses only while the object touches something. Turn on `Limit Linear Velocity` and `Limit Angular Velocity`. Leave `Smooth Position` and `Smooth Rotation` off: there is no jitter to fix.
6. **Side effects to handle [J]:** a held Gem Model will now shove other Gem Models in the Display Case, and the Loupe will bump the Gem Model it looks at. Put them on layers that do not collide with each other while held. Check that the Display Case has no glass collider that would trap a Gem Model being pulled to the Controller.

## Findings

### 1. What shipped games and vendors do

| Technique | What it does | Trade-offs | Who, source |
|---|---|---|---|
| **Teleport or kinematic follow** (set the pose every frame, or parent to the hand) | The object matches the hand exactly | Passes through walls; has no velocity, so it shoves dynamic bodies into bad places | Meta: "It's possible to push objects through walls or release objects while embedded within other objects" ([Object Interaction Part 2](https://developers.meta.com/vr/blog/object-interaction-part-2-locomotion-and-held-objects/), Eric Cosky, 2017 [R]). Meta calls this "Kinematic (1:1)", "standard for UI panels and simple tools" ([Grab usage](https://developers.meta.com/horizon/design/grab_usage/) [R]). Valve's `Throwable` defaults to `ParentToHand | DetachFromOtherHand | TurnOnKinematic` ([Throwable.cs](https://github.com/ValveSoftware/steamvr_unity_plugin/blob/master/Assets/SteamVR/InteractionSystem/Core/Scripts/Throwable.cs) [R]) |
| **Velocity tracking / position matching** | Each physics step, set velocity and angular velocity so the object reaches the hand pose | Respects walls. Lags slightly, can feel "heavy", and can stutter at the physics rate | Meta recommends it: it "calculate[s] linear and angular velocities to ensure that the object reaches the desired position" and still collides ([Part 2](https://developers.meta.com/vr/blog/object-interaction-part-2-locomotion-and-held-objects/) [R]). Meta's design page: physics grab "can collide with the environment and may feel 'heavy'" ([Grab usage](https://developers.meta.com/horizon/design/grab_usage/) [R]). Valve's `Hand.cs` has `VelocityMovement` with `MaxVelocityChange = 10`, `MaxAngularVelocityChange = 20` applied via `MoveTowards` ([Hand.cs](https://github.com/ValveSoftware/steamvr_unity_plugin/blob/master/Assets/SteamVR/InteractionSystem/Core/Scripts/Hand.cs) [R]) |
| **Joints** | A physics joint ties object to hand | Can force objects through fixed geometry; "If the breaking force is too small, the object will routinely detach from the hand" | Meta ([Part 2](https://developers.meta.com/vr/blog/object-interaction-part-2-locomotion-and-held-objects/) [R]). Meta's Interaction SDK offers `OneGrabPhysicsJointTransformer` for objects that "need to keep colliding" while held ([Using with physics](https://developers.meta.com/horizon/documentation/unity/unity-isdk-using-with-physics/) [R]) |
| **Physics hand vs tracked (ghost) hand** | A simulated hand chases the tracked hand with a PD/PID controller and holds the object; the tracked hand is invisible or ghosted | Hands and objects stop at walls. Hands lag under load; needs tuning per object weight | Hurricane VR: "The hands are driven using a joint based PD controller" ([Physics hands](https://cloudwalker2020.github.io/HurricaneVR-Docs/manual/rig/physicshands.html) [R]). Auto Hand: the hand matches the target "using rigidbody forces" ([Hand](https://earnest-robot.gitbook.io/auto-hand-docs/auto-hand/hand) [R]). Blade & Sorcery: physical hand and VR hand linked by a spring and damper (Steam forum [S]). The Walking Dead: Saints & Sinners: PID controllers scaled by the held object's inertia (Unreal tech blog, snippet only; the page refused fetch [S]). Boneworks / Bonelab: full simulated body; no primary statement found on wall behavior ([Game Developer interview](https://gamedeveloper.com/design/how-classical-game-mechanics-and-physics-converge-in-vr-hit-i-boneworks-i-) snippet [S]) |
| **Ghost of the real hand** | Draw a faint hand where the real hand is | Tells the player why the object stopped | Meta: "it can be useful to render a ghosted version of the player's hand, wherever it may be" (for two-handed weapons, [Part 2](https://developers.meta.com/vr/blog/object-interaction-part-2-locomotion-and-held-objects/) [R]). Meta's hand-grab spec draws a "translucent hand" at the object on select ([Grab specs](https://developers.meta.com/vr/design/grab_specs/) [R]) |
| **Hide the hand while holding** | Only the held object is drawn | Presence moves to the object ("tomato presence") | Owlchemy Labs, Job Simulator: "it felt better to make your hands disappear when you're holding an object" ([Road to VR, 2016](https://roadtovr.com/job-simulator-magic-hand-presence/) [R], third-party report of the studio's words) |
| **Break the grip at a distance** | Release when hand and object are too far apart | Keeps collision rules strict; but the object drops unexpectedly | Meta: "the system should automatically release the object once it reaches the breaking distance or orientation limits" ([Part 3](https://developers.meta.com/vr/blog/object-interaction-part-3-releasing-objects/) [R]). Meta ISDK `GrabInteractable.ReleaseDistance`: "the distance at which the object will automatically be released" ([API v207](https://developers.meta.com/vr/reference/interaction/v207/class_oculus_interaction_grab_interactable) [R]). Hurricane VR `MaxDistanceBehaviour`: `GrabbablePrevents` (nothing happens), `GrabbableDrops` (release, hand "smoothly returns to the controller"), `HandSweep` ([Physics hands](https://cloudwalker2020.github.io/HurricaneVR-Docs/manual/rig/physicshands.html) [R]) |
| **Snap back to the hand** | Teleport the hand, and optionally the object, when too far | Fixes stuck states, e.g. after teleport | Auto Hand teleports the hand past a max follow distance and "will release or bring the held object based on the grabbable's 'parent on grab' value" ([Hand](https://earnest-robot.gitbook.io/auto-hand-docs/auto-hand/hand) [R]). Hurricane VR: if a hand cannot reach the pose "the hand will go to retrieve the object after a customizable Timeout" (docs snippet [S]). Meta warns teleports and snap turns can leave held objects in invalid positions ([Part 3](https://developers.meta.com/vr/blog/object-interaction-part-3-releasing-objects/) [R]) |
| **Let objects pass through, but show it** | Held object ignores the environment, a shader shows the overlap | Hands stay in sync with the real hand; no physical blocking | BeeBeeQ (Mark Hogan): moves held colliders to a layer that ignores the environment and uses a two-pass Fresnel "ghosting" shader ([Game Developer](https://www.gamedeveloper.com/design/keeping-vr-physics-fun-and-fair-for-asymmetrical-multiplayer) [R]) |
| **Ignore collision with the player's own body** | Held object never hits the player's capsule | Standard; avoids being pushed by your own item | XRI does this automatically with the `CharacterController` (`XRI/Interaction/Interactables/XRGrabInteractable.cs` 2266-2274, 2821 [C]). Hurricane VR `DisableHandCollision` on `HVRGrabbable` (snippet [S]) |
| **Haptic feedback on contact** | Buzz the controller on collision | Cheap cue | Auto Hand "Hand Collision Haptics" component ([Hand](https://earnest-robot.gitbook.io/auto-hand-docs/auto-hand/hand) [R]) |

- **Half-Life: Alyx:** no Valve primary source on held objects and walls was found. A Road to VR design article says "almost anything you can touch with your hand you can also touch with your weapons", in contrast to weapons that "clip through objects and walls" ([Road to VR](https://www.roadtovr.com/these-details-make-half-life-alyx-unlike-any-other-vr-game-inside-xr-design/2/) [R], third-party, so the internals are [S]).
- **Meta's Interaction SDK** by default makes a grabbed rigidbody kinematic (`PhysicsGrabbable` "makes the GameObject it's attached to kinematic during a grab"), so it passes through walls unless you use the joint transformer ([Using with physics](https://developers.meta.com/horizon/documentation/unity/unity-isdk-using-with-physics/) [R]). A 2026 Meta forum thread reports held items still clipping and stuttering after changing that setting (snippet [S]).

#### 1.1 Clamping with sweeps and depenetration (alternative techniques)

Instead of letting physics push back, code can test the move first and clamp it. Unity offers three tools:

| Tool | What it does | Trade-offs | Source |
|---|---|---|---|
| **`Rigidbody.SweepTest`** (cast-ahead) | "Tests if a rigidbody would collide with anything, if it was moved through the Scene"; returns the closest hit | Lets a kinematic or Instantaneous object stop at the hit point (clamp the move to `hit.distance`). Only works with primitive or convex mesh colliders on the moving body. One sweep per frame per object; rotation is not swept, so a turning object can still poke in | [Rigidbody.SweepTest](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/rigidbody/sweeptest) [R] |
| **`Physics.ComputePenetration`** (depenetration) | "Compute the minimal translation required to separate the given colliders apart at specified poses"; "useful to write custom depenetration functions" after `OverlapSphere` | Pushes an object back out after it got in. One collider must be a box, sphere, capsule or convex mesh. Ignores backfaces. It fixes overlap after the fact, so a fast move can still end on the far side of a thin wall | [Physics.ComputePenetration](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/physics/computepenetration) [R] |
| **Continuous collision detection (CCD)** | Sweep-based (`Continuous`, `Continuous Dynamic`) or speculative (`Continuous Speculative`) checks between physics steps | Stops fast, thin objects tunneling. Costs more CPU. Only box, sphere and capsule colliders are supported, and it "does not always deliver physically accurate collision results" | [Continuous collision detection](https://docs.unity.com/en-us/engine/current/manual/physics-section/physics-overview/collision-section/collision-detection/continuous) [R] |

[J] Sweep-and-clamp suits a kinematic hold where the code owns every move. It means writing our own grab transformer, and it still needs a rule for rotation and for a wall appearing between object and Controller. Velocity Tracking gets the same result from the physics engine with settings only, so we use it, plus CCD on the thin Payment Card.

### 2. XRI 3.6 specifics

#### 2.1 Movement types

| Type | How it moves | Walls | Source |
|---|---|---|---|
| Velocity Tracking (0) | Sets Rigidbody velocity and angular velocity in FixedUpdate | **Blocked** by colliders | Docs: "Use this if you don't want the object to be able to move through other Colliders without a Rigidbody" ([XR Grab Interactable 3.0](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/xr-grab-interactable.html) [R]); `XRI/Interaction/Interactables/XRGrabInteractable.cs` `PerformVelocityTrackingUpdate` 1910 [C] |
| Kinematic (1) | `Rigidbody.MovePosition` / `MoveRotation` in FixedUpdate | Passes through | same page [R]; `PerformKinematicUpdate` 1897 [C] |
| Instantaneous (2) | Sets the Transform every frame | Passes through | same page [R]; `PerformInstantaneousUpdate` 1883 [C] |

- On grab, XRI saves the Rigidbody state, makes it kinematic only for Kinematic and Instantaneous, turns gravity off and zeroes damping. On drop it restores them (`SetupRigidbodyGrab` 2653 [C]). So a kinematic-at-rest object (the Loupe and Payment Card in their pockets) becomes dynamic while held under Velocity Tracking and kinematic again on release.
- Velocity Tracking formula: `target = current * (1 - Velocity Damping) + delta / fixedDeltaTime * Velocity Scale` (1910-1960 [C]). With damping 1 and scale 1 (our values and the defaults) it aims to arrive in exactly one physics step.
- **Limit Linear Velocity / Max Linear Velocity Delta (default 10), Limit Angular Velocity / Max Angular Velocity Delta (default 20):** added in 3.2 to "keep the object from moving too fast and stabilize it, especially when a user pushes it into static geometry" ([What's new in 3.2](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.2/manual/whats-new-3.2.html) [R]; defaults at `XRGrabInteractable.cs` 93-94 [C]). Despite the doc wording, it is **not a speed cap**. The source applies it as `Vector3.MoveTowards(currentVelocity, targetVelocity, delta)`, so it limits how much the velocity may **change in one physics step** (linear in m/s per step, angular in rad/s per step) (`PerformVelocityTrackingUpdate` 2000-2011 [C]). On release it does clamp the throw velocity to the same value (`Detach` 2626 [C]).
- **Stutter from the physics rate:** non-Instantaneous types "only move after FixedUpdate". Rigidbody interpolation smooths this but makes the object "appear to move slightly behind where it should be". The **Predicted Visuals Transform** moves a visuals-only child every frame "while the Rigidbody is not colliding with anything"; the visuals must have no colliders and zero offset ([XR Grab Interactable 3.5](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.5/manual/xr-grab-interactable.html) [R]). While colliding or asleep, XRI restores the Rigidbody's own interpolation setting, "This allows the user to configure the Rigidbody to Interpolate while colliding" (`PerformVelocityVisualsUpdate` 1961-1990 [C]).
- Valve does the same trade: `Throwable` turns Rigidbody interpolation off on attach and restores it on detach ([Throwable.cs](https://github.com/ValveSoftware/steamvr_unity_plugin/blob/master/Assets/SteamVR/InteractionSystem/Core/Scripts/Throwable.cs) [R]).

#### 2.2 Smoothing, tighten, ease-in, dynamic attach

- **Smooth Position / Rotation** lerp the target by `amount * deltaTime`, then `Tighten` lerps it back toward the raw target by a fixed fraction (`StepSmoothingBurst` [C], doc rows [R]). Off by default. It trades lag for less Controller tremor. It does not touch the far offset.
- **Attach Ease In Time** (default 0.15 s) eases from the grab pose to the Controller's attach pose during the first 0.15 s only (`EaseAttachBurst` [C]).
- **Use Dynamic Attach** keeps the grab point where the Controller touched the object; **Snap To Collider Volume** keeps it on or inside the colliders ([doc](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/xr-grab-interactable.html) [R]). It is recomputed only when the grab count changes (`UpdateTarget` 1777 [C]). Neither changes over time, so neither explains a slow drift.

#### 2.3 Far grab: Far Attach Mode and the Interaction Attach Controller

- **Far Attach Mode** on the Near-Far Interactor: `Near` or `Far` (default `Far`): whether the object "stays distant at the far hit point or moves to the near hand" (`XRI/Interaction/Interactors/NearFarInteractor.cs` 184-195 [C]). On the interactable: `DeferToInteractor` (0), `Near` (1), `Far` (2) (`XRI/Interaction/Attachment/IFarAttachProvider.cs` [C]). On a far select, `Far` calls `interactionAttachController.MoveTo(endPoint)`, otherwise `ResetOffset()` (`NearFarInteractor.cs` 776-800 [C]).
- **Interaction Attach Controller** moves the far attach point. Its docs say stabilization and smoothing "are configured by default to only affect objects that are grabbed at a distance" ([Interaction Attach Controller](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/interaction-attach-controller.html) [R]). The changelog calls it "a simple template ... to move distant objects closer with ease using a pulling gesture" (`CHANGELOG.md` 704 [C]).
- In the source, with no offset (near grab, or far grab with `Near`), `DoUpdate` returns before any velocity scaling (`InteractionAttachController.cs` 656 [C]).
- **Distance-based velocity scaling** (default on, 140 [C]):
  - Only Controller velocity within 30 degrees of the ray counts (`0.866`, 807 [C]).
  - Below 0.3 m/s along the ray (`Z Velocity Ramp Threshold`, 191) there is little amplification; above it, motion is multiplied by `1 + movementScale` (830-845 [C]).
  - `movementScale` uses `t = distanceRatio * (isMovingAway ? pushBias : pullBias)` (832 [C]). Defaults: pull 1.0 (204 [C]), push 1.25 (220 [C]). **Pushing out is amplified more than pulling in. This uneven bias is the main reason a symmetric shake nets an outward move.**
  - `pivot` scales both scalars. While the offset is longer than its start length, `pivot` simply equals the current length, up or down (888-891 [C]). Only below the start length does it lerp, by `deltaTime * movementScale`. So the pivot adds at most a small lag near the start length; it is not a ratchet.
  - **Momentum** (default on, 152 [C]) keeps adding movement after the stroke and decays at `Momentum Decay Scale` 1.25 per second.
  - If the offset reaches the Controller (`newOffsetDot < 0.05`), it resets to zero and the object sits at the Controller (744 [C]).
- **Thumbstick translation:** `Use Manipulation Input` with the Y axis on `Translate` moves the anchor along the ray at `Manipulation Translate Speed` 1 m/s (327, `DoPositionUpdate` 691 [C]). The Starter Assets bind it to `Primary2DAxis` of each Controller (`Starter/XRI Default Input Actions.inputactions`, action `Translate Manipulation` [C]). During a far hold, `ControllerInputActionManager` disables locomotion so the stick drives the object instead (`Starter/Scripts/ControllerInputActionManager.cs` 299-340 [C]).
- **Known XRI issues:**
  - XRIT-195, "Interactable moves further away or closer depending on the turning direction when UseDistanceBasedVelocityScaling is enabled", fixed in 3.0.7 ([Issue tracker](https://issuetracker.unity.com/issues/12354/interactable-moves-further-away-or-closer-depending-on-the-turning-direction-when-usedistancebasedvelocityscaling-is-enabled) [R]). Our 3.6.1 includes it.
  - 3.4.0: distance-based scaling now accounts for camera velocity, so physical walking no longer pushes the held object (`CHANGELOG.md` 167 [C]).
  - A 2024 forum thread reports a far-grabbed object that "drifted away from the hand at an increasing speed". Unity staff said push/pull motion follows "an accelerated curve tied to how fast the user moves". The suggested fixes were to change **far attach mode** or **disable distance-based velocity scaling** ([Unity Discussions](https://discussions.unity.com/t/distance-grab-with-unity-interaction-toolkit-3-0-5/1510977) [R]).

### 3. Our current setup

| Setting | Gem Model | Payment Card | Loupe |
|---|---|---|---|
| Where | `Assets/Prefabs/GemModel.prefab` [C] | `Assets/Scenes/Storefront.unity`, object `PaymentCard` [C] | Not in any scene or prefab on `origin/main` or `feat/343` (only `Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/PocketItem.cs`) [C] |
| Movement Type | 2 Instantaneous | 2 Instantaneous | n/a |
| Rigidbody | dynamic, gravity, mass 0.05, Interpolate None, Continuous Dynamic | kinematic, no gravity, Interpolate None, Discrete | code forces kinematic, no gravity (`PocketItem.Awake`) |
| Dynamic attach / snap to volume | on / on | off / on | n/a |
| Ease-in / smoothing | 0.15 s / off (tighten 0.1) | 0.15 s / off | n/a |
| Far Attach Mode | 0 DeferToInteractor | 0 DeferToInteractor | n/a |
| Throw on detach | on (scale 1.5) | off (and `feat/345` forces it off in code) | n/a |
| Collider | 5 cm box on the root; visuals on child `Greybox`, zero offset | | |

- Near-Far Interactors (Starter Assets, no scene overrides found): `Far Attach Mode` Far (1), `Use Distance Based Velocity Scaling` on, `Use Momentum` on, push bias 1.25, pull bias 1.0, ramp 0.3, `Use Manipulation Input` on with Y = Translate, motion stabilization on (`Starter/Prefabs/Interactors/Left_NearFarInteractor.prefab` 559-664; `Right_` is a variant with no overrides of these [C]).
- So a far-grabbed Gem Model or Payment Card **stays at the ray hit point and runs the full scaling path**; a near grab does not. This matches the report that only far grabs drift.
- Physics: `Fixed Timestep 0.02` (50 Hz) (`ProjectSettings/TimeManager.asset` [C]).
- `feat/345-card-pocket`: `PaymentCard` sets `isKinematic` itself when carried or flying, and drops it for real after XRI restores the pocket's kinematic body [C]. `feat/343`: the Loupe View shows when the Loupe is within 0.10 m of the held Gem Model, hides past 0.15 m (`Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/LoupeOnGem.cs` [C]).

### 4. Recommendation for the Storefront [J]

#### 4.1 Settings

| Setting | Gem Model | Loupe | Payment Card |
|---|---|---|---|
| Movement Type | **Velocity Tracking** | **Velocity Tracking** | **Velocity Tracking** |
| Velocity Damping / Scale | 1 / 1 (keep) | 1 / 1 | 1 / 1 |
| Angular Damping / Scale | 1 / 1 (keep) | 1 / 1 | 1 / 1 |
| Limit Linear / Angular Velocity | **on / on**, Max Delta 10 / 20 (defaults; a cap on velocity change per physics step, not on speed, Finding 2.1) | on / on | on / on |
| Predicted Visuals Transform | **`Greybox`** child (check it has no collider) | its mesh child, if split from the collider | its mesh child, if split |
| Rigidbody Interpolate | **Interpolate** (only used while touching a wall) | Interpolate | Interpolate |
| Collision Detection | Continuous Dynamic (keep) | Continuous Dynamic | **Continuous Dynamic** (thin; Discrete today) |
| Smooth Position / Rotation | off (keep) | off | off |
| Attach Ease In | 0.15 s (keep) | 0.15 s | 0.15 s |
| Far Attach Mode | **Near** | **Near** | **Near** |
| Throw On Detach | on (keep) | **off** (kinematic again on release; XRI warns on throwing a kinematic body, `Detach` 2611 [C]) | off (keep) |
| Break distance | none (the decision) | none | none |

- Why Predicted Visuals plus Interpolate: Velocity Tracking at 50 Hz would otherwise show stutter on a 72-90 Hz display. This is the only new jitter source the change brings. Raising the fixed rate to match the display is an alternative but costs CPU for the whole scene.
- Why not Kinematic: it also passes through walls (Finding 2.1).
- Spec #374 asks only for "a linear speed limit". We still recommend both the linear and the angular limit: the angular one stops a held object from spinning violently when its corner catches a wall. Note that neither is a true speed limit (Finding 2.1); if #374 needs a real top speed, set `Rigidbody.maxLinearVelocity` as well.
- Layer collision [J]: put held Gem Models, the Loupe and the Payment Card on a layer that does not collide with the Gem Models resting in the Display Case or with each other. Otherwise a held Gem Model shoves its neighbors, and the Loupe bumps the Gem Model inside the 0.10 m show distance. They still collide with walls, counters and the floor.
- Display Case [J]: with `Near`, a far grab pulls the Gem Model to the Controller by physics. If the Display Case has a glass or lid collider, it would block that pull. Check and, if needed, exclude the case glass from that layer.

#### 4.2 Controller inside a wall

- With Velocity Tracking the object stops at the wall surface and stays held. When the Controller comes back out, the object flies back to it. This matches the decision with no code.
- Safety net [J]: if the object is more than about 0.5 m from its Controller for more than about 1 s, set it to the Controller pose (one Instantaneous jump). This covers a teleport or snap turn that leaves a wall between them (Meta's warning in [Part 3](https://developers.meta.com/vr/blog/object-interaction-part-3-releasing-objects/) [R]). Hurricane VR and Auto Hand do the same kind of retrieve.
- Measure from the Controller, as spec #374 says, not from the attach target. With dynamic attach the attach target sits a few centimeters off the Controller, but the 0.5 m threshold dwarfs that offset, and the Controller pose is what XRI exposes without reaching into its private target pose.
- Feedback [J], **deferred**: a short haptic pulse on the holding Controller when the held object first touches a wall, or a faint ghost of the Controller model at its real pose while separated by more than about 5 cm (the Meta and BeeBeeQ ideas above). Spec #374 puts haptics and visual effects for a blocked object out of scope.

#### 4.3 Diagnosing and fixing the far-grab drift

**Most likely cause:** distance-based velocity scaling, as explained in Finding 2.3. **Second:** thumbstick translation (also Finding 2.3). **Ruled out:** smoothing (off), ease-in (first 0.15 s only), dynamic attach (fixed after grab), XRIT-195 (fixed in 3.0.7).

Confirm in the XR Interaction Simulator, without code changes:

1. Play `Storefront`. Far-grab a Gem Model with the right Controller ray. Do not touch the thumbstick.
2. In the Hierarchy, select `Right_NearFarInteractor` (under the XR Origin) and turn on `Enable Debug Lines` on its Interaction Attach Controller. Red is the velocity, blue the start offset, magenta the new offset.
3. Move the simulated Controller quickly forward and back along the ray 10 times. Watch the magenta line, or the local Z of the `Attach Child` object XRI creates under the XR Origin. Expected if this is the cause: it grows.
4. Repeat with a sideways shake. Expected: little or no growth, because only motion within 30 degrees of the ray counts.
5. Uncheck `Use Distance Based Velocity Scaling` in Play mode and repeat step 3. Expected: no growth. That confirms the cause.
6. Recheck `Use Distance Based Velocity Scaling` and uncheck `Use Manipulation Input`, then shake while nudging the stick forward. If the object still moves, the stick was a contributor.

Fix (choose one, after confirming):

- **A (recommended; spec #374 chose this):** set `Far Attach Mode = Near` on the Gem Model, Loupe and Payment Card. No offset, no scaling, no stick translation, no stabilization lag.
- **B (alternative):** keep far holding, and on the scene's XR Origin instance (not the Samples prefab) uncheck `Use Distance Based Velocity Scaling` on both Interaction Attach Controllers. Optionally also `Use Manipulation Input`.

#### 4.4 Test checklist

Simulator:

- [ ] Far-grab a Gem Model; shake along the ray 10 times; it stays at the same distance (A: it sits at the Controller).
- [ ] Near-grab a Gem Model and push it into a wall: it stops at the surface, stays held, and returns when pulled back.
- [ ] Push a held Gem Model into the Display Case and a counter: it stops; neighbor Gem Models do not move (layer rule).
- [ ] Far-grab a Gem Model inside the Display Case: it reaches the Controller without getting stuck.
- [ ] Release a Gem Model against a wall: it falls or is thrown, and is never left inside the wall.
- [ ] Take the Loupe and Payment Card from their pockets, push them into a wall, release: they still fly back to the pocket (kinematic restored).
- [ ] Teleport while holding an object against a wall: the safety net brings it to the Controller.
- [ ] Console: no "Cannot throw a kinematic Rigidbody" warning.

Headset:

- [ ] Move a held Gem Model fast in free air: no stutter or ghosting (Predicted Visuals working).
- [ ] Slide a held Gem Model along a wall: smooth, no buzzing (Interpolate and velocity limit working).
- [ ] Hold the Loupe close to a held Gem Model: the Loupe View opens and the two do not knock each other.
- [ ] Tap the Payment Card on the Card Terminal: the tap still registers.
- [ ] Ask a first-time Customer to pick up a Gem Model from afar and shake it: no drift.

## Unverified and gaps

- **Half-Life: Alyx, Boneworks/Bonelab, Blade & Sorcery, Lone Echo:** no primary developer source on held objects and walls was found. Alyx and Blade & Sorcery claims above are third-party [S]. Boneworks has only a snippet. Lone Echo was not covered.
- **The Walking Dead: Saints & Sinners** PID claim: the Unreal blog returned 403, so it is snippet-only [S].
- **Hurricane VR** `DisableHandCollision`, the retrieve "Timeout" and `HVRTeleportCollisonHandler` came from search snippets [S]. The PD controller and `MaxDistanceBehaviour` were read [R].
- **Owlchemy:** the hand-hiding quote is from a Road to VR write-up of a podcast, not the studio's own text. No Owlchemy source on walls was found.
- **Meta ISDK `ReleaseDistance`** default value was not stated on the page.
- The **drift mechanism** is read from source, not yet reproduced in our scene. Steps in 4.3 confirm it.
- The **Display Case glass collider**, the wall colliders (we assumed static colliders exist on the walls) and the Payment Card's collider shape were not checked in the scene.
- The Loupe has no scene object or prefab on `origin/main` or `feat/343` yet; its row is a target, not a reading.
- Frame rate on our Quest Link setup was not measured, so the size of the 50 Hz stutter is a prediction.

## Sources

Vendor docs and source:

- Unity, XR Grab Interactable 3.0 manual: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/xr-grab-interactable.html [R]
- Unity, XR Grab Interactable 3.5 manual ("Reducing stutter from physics update rate"): https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.5/manual/xr-grab-interactable.html [R]
- Unity, What's new in XRI 3.2: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.2/manual/whats-new-3.2.html [R]
- Unity, Interaction Attach Controller 3.0 manual: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/interaction-attach-controller.html [R]
- Unity Issue Tracker, XRIT-195: https://issuetracker.unity.com/issues/12354/interactable-moves-further-away-or-closer-depending-on-the-turning-direction-when-usedistancebasedvelocityscaling-is-enabled [R]
- Unity Discussions, "Distance grab with unity interaction toolkit 3.0.5": https://discussions.unity.com/t/distance-grab-with-unity-interaction-toolkit-3-0-5/1510977 [R]
- XRI 3.6.1 package source and changelog under `Unity/JewelryShop/Library/PackageCache/com.unity.xr.interaction.toolkit@530ce2e6c59e/` [C]
- Valve, SteamVR Unity plugin `Hand.cs`: https://github.com/ValveSoftware/steamvr_unity_plugin/blob/master/Assets/SteamVR/InteractionSystem/Core/Scripts/Hand.cs [R]
- Valve, SteamVR Unity plugin `Throwable.cs`: https://github.com/ValveSoftware/steamvr_unity_plugin/blob/master/Assets/SteamVR/InteractionSystem/Core/Scripts/Throwable.cs [R]
- Meta, Object Interaction Part 2 (Eric Cosky, 2017): https://developers.meta.com/vr/blog/object-interaction-part-2-locomotion-and-held-objects/ [R]
- Meta, Object Interaction Part 3: https://developers.meta.com/vr/blog/object-interaction-part-3-releasing-objects/ [R]
- Meta, Grab usage: https://developers.meta.com/horizon/design/grab_usage/ [R]
- Meta, Grab specs: https://developers.meta.com/vr/design/grab_specs/ [R]
- Meta, Interaction SDK using with physics: https://developers.meta.com/horizon/documentation/unity/unity-isdk-using-with-physics/ [R]
- Meta, Interaction SDK Touch Hand Grab: https://developers.meta.com/vr/documentation/unity/unity-isdk-touch-hand-grab-interaction/ [R] (finger conforming only; nothing on wall penetration)
- Meta, ISDK `GrabInteractable` API v207: https://developers.meta.com/vr/reference/interaction/v207/class_oculus_interaction_grab_interactable [R]
- Hurricane VR, Physics hands: https://cloudwalker2020.github.io/HurricaneVR-Docs/manual/rig/physicshands.html [R]
- Auto Hand, Hand: https://earnest-robot.gitbook.io/auto-hand-docs/auto-hand/hand [R]

Studios and press:

- Mark Hogan, "Keeping VR Physics Fun and Fair for Asymmetrical Multiplayer" (BeeBeeQ), Game Developer: https://www.gamedeveloper.com/design/keeping-vr-physics-fun-and-fair-for-asymmetrical-multiplayer [R]
- Road to VR, "Job Simulator and the Magic of Hand Presence" (2016): https://roadtovr.com/job-simulator-magic-hand-presence/ [R]
- Road to VR, Half-Life: Alyx design details (Ben Lang): https://www.roadtovr.com/these-details-make-half-life-alyx-unlike-any-other-vr-game-inside-xr-design/2/ [R, internals S]
- Unreal Engine tech blog, Skydance, The Walking Dead: Saints & Sinners: https://www.unrealengine.com/tech-blog/skydance-interactive-shows-how-it-injected-vr-physicality-and-melee-combat-in-the-walking-dead-saints-sinners [S, fetch refused]
- Game Developer, Boneworks interview: https://gamedeveloper.com/design/how-classical-game-mechanics-and-physics-converge-in-vr-hit-i-boneworks-i- [S]
- Steam community, Blade & Sorcery physics hand thread: https://steamcommunity.com/app/629730/discussions/0/4407417406445050782 [S]
- Meta community forum, Interaction SDK items going through objects: https://communityforums.atmeta.com/questions-and-discussions-26/meta-interaction-sdk-picked-up-items-going-through-objects-with-collision-177372 [S]
