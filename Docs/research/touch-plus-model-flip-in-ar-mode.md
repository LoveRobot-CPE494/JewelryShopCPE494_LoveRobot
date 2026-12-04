# Touch Plus model flipped in AR Mode (#358)

## Question

In the Teleop scene (AR Mode), the Touch Plus model on each Controller does not line up with the real Meta Quest Touch Plus Controller seen in passthrough. The user (2026-12-04) describes it as a pure left-right mirror image on both Controllers: no 180° turn, not upside down, hands not swapped. Branch `feat/358-teleop-touch-plus-models`, commits `63695f0` (Touch Plus model at the grip pose) and `930e02a` (Touch Plus model scaled -1 on X). Why, and what is the fix?

**Evidence marks used below**

- **[R]** spec or doc page fetched and read (through a summarizing fetch tool, so quotes are as that tool returned them).
- **[C]** read in our own files (scene, prefab, script, model YAML) on this branch at `930e02a`.
- **[J]** our judgement; needs the headset to confirm.

**Status:** the recommended fix is applied on this branch in the commit after `930e02a`; "now" below means the state at `930e02a`, before that fix.

`Starter/` means `Unity/JewelryShop/Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/`. `Scenes/` means `Unity/JewelryShop/Assets/Scenes/`. Line numbers drift.

## Short answer

1. **Root cause: Teleop keeps the XRI starter asset's 180° Y turn and -5 cm Z offset on both `Controller Visual` objects. The Storefront zeroes them.** Commit `63695f0` copied the Storefront's `Grip Model` under each `Controller Visual` and copied only the Right Visual's `scale.x = 1` override. It did not copy the Storefront's position and rotation overrides on both Visuals [C]. `ControllerGripModel` writes the grip pose as a *local* pose relative to the aim Controller, so any transform between the aim Controller and `Grip Model` is applied on top of the grip pose [C]. The model is therefore turned 180° about the aim pose's Y axis and shifted, on both hands.
2. **`930e02a` added a real mirror on top.** The -1 X scale on `TouchPlus_<Hand>` is one reflection. With no other negative scale left in the chain, the model has the wrong handedness (a true mirror image) since `930e02a`. It still carries the 180° turn [C].
3. **The Storefront's chain is the device-verified reference.** It has no extra turn and no negative scale, and the human reported it correct on the headset in PR #317 [C]. Teleop should match it exactly.
4. **Fix (same whatever state the user looked at):** in `Teleop.unity`, set both `Left Controller Visual` and `Right Controller Visual` to local position (0, 0, 0), rotation (0, 0, 0) and scale (1, 1, 1). Set both `TouchPlus_Left` and `TouchPlus_Right` back to scale (1, 1, 1), keeping their rotation (0, 180, 0). Revert the `930e02a` test assertion and add one for the Visual pose. Details in [Recommended fix](#recommended-fix).
5. **Uncertainty [J]:** pure transform math says the state before `930e02a` was a 180° turn, not a reflection. After `930e02a` it was a reflection plus a turn. Neither is a *pure* left-right mirror. With the handle of a Touch Plus nearly vertical in the hand, a 180° turn about the vertical swaps the thumbstick/button side and the trigger side. That reads as "mirrored" at a glance. Only the headset can confirm this. If the model still looks mirrored after the fix while the Storefront looks right, the two scenes no longer differ in this chain and something else is at play (see [If the fix is not enough](#if-the-fix-is-not-enough)).

## Findings

### 1. Pose conventions

- **OpenXR grip pose** [R]: origin "a fixed position within the controller that generally lines up with the palm centroid". +X is "the ray that is normal to the user's palm (away from the palm in the left hand, into the palm in the right hand)". -Z is "the ray that goes through the center of the tube formed by your non-thumb fingers, in the direction of little finger to thumb". +Y follows from the right-hand rule. The aim pose is a separate ray, "+Y up, +X to the right, and -Z forward". ([OpenXR semantic paths, standard pose identifiers](https://github.com/KhronosGroup/OpenXR-Docs/blob/main/specification/sources/chapters/semantic_paths.adoc))
- **WebXR `gripSpace`** [R] has the same axes: -Z "along the length of the rod towards their thumb", the back of the right hand towards +X and of the left hand towards -X. Its origin is "the centroid of their curled fingers". ([WebXR Device API, `XRInputSource.gripSpace`](https://www.w3.org/TR/webxr/#dom-xrinputsource-gripspace))
- **glTF** [R] is right-handed: "+Y as up, +Z as forward, and -X as right". ([glTF 2.0 §3.4](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#coordinate-system-and-units))
- Unity is left-handed. Any right-handed model needs exactly one axis reflection on import, and the OpenXR plugin converts tracked poses to Unity in its native code. The installed `com.unity.xr.openxr` C# source does not show which axis it flips [C: no match in `Library/PackageCache/com.unity.xr.openxr@55edf9b26dd2`]. This document does not depend on it: the Storefront chain below is checked on the device.

### 2. The model asset

- `Unity/JewelryShop/Assets/ThirdParty/QuestTouchPlus/TouchPlus_Left.obj` and `TouchPlus_Right.obj` come from `@webxr-input-profiles/assets` `meta-quest-touch-plus` (`left.glb`, `right.glb`), "baked to OBJ" (`LICENSE.txt:1`) [C]. Each file's header says "Origin = OpenXR grip pose" (`TouchPlus_Right.obj:1`) [C].
- The two meshes are mirror images of each other in X: right X range -0.0378 … +0.0300, left X range -0.0300 … +0.0378; Y and Z ranges match [C, computed from the `v` lines]. **So "both Controllers mirrored" and "left and right models swapped" look the same.** The wiring rules out a swap: `TouchPlus_Left` sits under the `Grip Model` with `_isLeftHand: 1` under `Left Controller Visual` (`Scenes/Teleop.unity:1718`, `:1835`, `:1849`). `TouchPlus_Right` sits under the one with `_isLeftHand: 0` under `Right Controller Visual` (`:1792`, `:797`, `:811`) [C].
- Import settings are the defaults for an OBJ: `globalScale: 1`, `useFileScale: 1`, `bakeAxisConversion: 0` (`TouchPlus_Right.obj.meta`) [C]. Nothing in the importer was changed for either hand, so both import the same way.

### 3. The transform chains

From the tracking space (`XR Origin (XR Rig)/Camera Offset`) down to the mesh. "Turn" = proper rotation, "mirror" = negative scale.

| Link | Storefront (verified on headset) | Teleop at `63695f0` | Teleop at `930e02a` (now) |
|---|---|---|---|
| `Left/Right Controller` (aim pose, Tracked Pose Driver) | identity in prefab | same | same |
| `Left/Right Controller Visual` | **pos (0,0,0), rot identity**, Right scale.x overridden 1 (`Scenes/Storefront.unity:7030-7051`, Left `:7110-7131`) | **pos (0,0,-0.05), rot (0,180,0)** from the starter asset; Right scale.x overridden 1 (`Scenes/Teleop.unity:1421-1424`) | same as `63695f0` |
| `Grip Model` (`ControllerGripModel`, local pose = grip seen from aim) | under the Visual, scale 1 | under the Visual, scale 1 (`Scenes/Teleop.unity:777-797`, `:1815-1835`) | same |
| `TouchPlus_<Hand>` (model prefab root) | rot (0,180,0), scale 1 (`Scenes/Storefront.unity:6279-6329`) | rot (0,180,0), scale 1 (`Scenes/Teleop.unity:1689`, `:1763`) | rot (0,180,0), **scale (-1,1,1)** (`Scenes/Teleop.unity:1665`, `:1739`) |
| Extra turn vs Storefront | none | 180° about aim Y + 5 cm shift | 180° about aim Y + 5 cm shift |
| Extra mirrors vs Storefront | 0 | 0 | **1** |

Sources for the starter asset values: both Visuals are placed by the XR Origin prefab at position z -0.05 and rotation (0,1,0,0), i.e. 180° about Y (`Starter/XR Origin (XR Rig).prefab:1817-1870` for Left, `:2699-2760` for Right). The Right Controller prefab root also has scale (-1,1,1) (`Starter/Controllers/XR Controller Right.prefab:432-434`); the Left one has (1,1,1) (`Starter/Controllers/XR Controller Left.prefab:847-849`) [C]. That 180°, -5 cm and -1 exist to fit XRI's generic `UniversalController.fbx` to the aim pose. They have nothing to do with the Touch Plus model.

The Right Visual's -1 X is already cancelled in both scenes by the `scale.x = 1` override, so it adds no mirror. There is no double mirroring left in Teleop for it to cancel.

### 4. Why the Visual's turn lands on the model

`ControllerGripModel.Update` computes `GripInAim(aim, grip)` and calls `transform.SetLocalPositionAndRotation` with it (`Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/ControllerGripModel.cs:25-29`, `:67-75`) [C]. That result is the grip pose relative to the aim Controller. It is only the true grip pose when the `Grip Model`'s parent sits exactly on the aim Controller, with no extra offset. In the Storefront the parent is a Visual with an identity pose, so it does. In Teleop the parent is a Visual turned 180° about Y and moved 5 cm, so the model is drawn at `aim × Visual × gripInAim` instead of `aim × gripInAim`.

The existing smoke tests check `Grip Model.lossyScale == (1,1,1)` (`Unity/JewelryShop/Assets/Scripts/JewelryShop/Tests/EditMode/TeleopSceneSmokeTests.cs:51`; `StorefrontSceneSmokeTests.cs:139`). A rotation does not change `lossyScale`, so the test does not catch the turned Visual.

### 5. What `930e02a` changed, and what it did to handedness

`930e02a` added `m_LocalScale.x = -1` to both Touch Plus prefab instances and a test that requires it (`TeleopSceneSmokeTests.cs:52-56`) [C]. The commit message says both models looked like mirror images on the Quest 3S, and the Storefront was left as is.

- The Storefront chain (rot 180 on `TouchPlus_<Hand>`, no negative scale) was checked on the headset and reported correct (PR #317 body: "The Touch Plus model sits at the grip pose. The human tested it on the headset and reported that it works correctly.") [C]. The same model, importer settings and `TouchPlus_<Hand>` rotation therefore give the right handedness when nothing else is in the way.
- Before `930e02a`, Teleop differed from the Storefront only by the Visual's turn and shift. A turn cannot change handedness, so the model had the right handedness but faced the wrong way [C, math].
- After `930e02a`, the -1 X makes the total number of reflections in the chain odd compared with the Storefront. The model is now a true mirror image, and it still carries the turn [C, math].

So `930e02a` treated the symptom of the turn with a reflection. It cannot work: no reflection turns a 180°-yawed object back to the right pose.

### 6. How each state probably looks on the headset [J]

The Touch Plus handle (the grip pose -Z axis) runs from little finger to thumb, which is close to vertical when the Controller is held [R, OpenXR grip pose above].

- **Before `930e02a`:** a 180° turn about the aim pose's up axis swaps the trigger side and the back, and swaps the thumbstick side and the button side of the top plate. Seen from above, a near-vertical object turned 180° looks very like its mirror image. The 5 cm shift also moves it off the real Controller. This is the most likely reason the user saw "mirror images" on both hands.
- **After `930e02a`:** turn plus one reflection is a front-to-back reflection in the grip frame. The top plate's left-right order is then right, but the model is a mirror image overall. It again reads as "still mirrored".

Neither state is exactly a pure left-right mirror. If the user's description is exact, see [If the fix is not enough](#if-the-fix-is-not-enough).

## Recommended fix

The same fix applies whether the user's latest look was before or after `930e02a`: make Teleop's chain identical to the Storefront's.

**Scene `Assets/Scenes/Teleop.unity`** (Editor pen: through Unity MCP when the user says to use MCP, else a human task; save the scene):

| Object | Field | Value now | Set to |
|---|---|---|---|
| `XR Origin (XR Rig)/Camera Offset/Left Controller/Left Controller Visual` | Local Position | (0, 0, -0.05) | **(0, 0, 0)** |
| same | Local Rotation | (0, 180, 0) | **(0, 0, 0)** |
| same | Local Scale | (1, 1, 1) | (1, 1, 1), unchanged |
| `XR Origin (XR Rig)/Camera Offset/Right Controller/Right Controller Visual` | Local Position | (0, 0, -0.05) | **(0, 0, 0)** |
| same | Local Rotation | (0, 180, 0) | **(0, 0, 0)** |
| same | Local Scale | (1, 1, 1) (override of the prefab's -1) | (1, 1, 1), keep the override |
| `…/Left Controller Visual/Grip Model/TouchPlus_Left` | Local Scale | (-1, 1, 1) | **(1, 1, 1)** (remove the `930e02a` override) |
| same | Local Rotation | (0, 180, 0) | (0, 180, 0), unchanged |
| `…/Right Controller Visual/Grip Model/TouchPlus_Right` | Local Scale | (-1, 1, 1) | **(1, 1, 1)** (remove the `930e02a` override) |
| same | Local Rotation | (0, 180, 0) | (0, 180, 0), unchanged |

Do not change the Storefront. Do not change the `.obj` import settings.

Before the Visuals are zeroed, check that nothing in Teleop relies on their old pose. In the Storefront, `GemModelKeyRotator` takes the Visual as `_controllerVisual` (`Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/GemModelKeyRotator.cs:16`). No Teleop script references a `Controller Visual` by name [C: grep of `Assets/Scripts` excluding tests], and `UniversalController` under it is already hidden in Teleop.

**Test `TeleopSceneSmokeTests.Controller_HasGripModelWiredToItsOwnHand`** (code, any Role):

- Replace the `930e02a` assertion `touchPlus.localScale == (-1, 1, 1)` with `touchPlus.localScale == Vector3.one`, message "Touch Plus model not mirrored (#358)".
- Add, for the Visual (`model.transform.parent`): `localPosition == Vector3.zero` and `Quaternion.Angle(localRotation, Quaternion.identity) < 0.1f`, message "Controller Visual on the aim pose, as in the Storefront (#358)". This is the check that would have caught the bug; `lossyScale` alone cannot see a rotation.
- Optional: the same Visual-pose assertion in `StorefrontSceneSmokeTests` so the two scenes cannot drift apart again.

### How a human verifies on the Quest 3S

1. Build or Link into Teleop (AR Mode, passthrough on). Hold each Controller in front of the face, top plate up.
2. **Pointing:** the model's top plate and ring end points the same way as the real one, not back at the wrist.
3. **Handedness, right hand:** the A and B buttons and the thumbstick are on the same sides as on the real Controller; the trigger is under the index finger. Same check with X/Y on the left.
4. **Position:** the model's handle overlaps the real handle with no 5 cm forward or backward gap.
5. Turn the wrist slowly through 180° and back; the model stays on the real Controller. Repeat at arm's length and near the face (the #358 acceptance criteria).
6. Open the Storefront on the same build and compare: both scenes should look identical.

## If the fix is not enough

Possible only on the device [J]:

- **The Storefront looks mirrored too.** Then the PR #317 check missed handedness, and the model itself needs one reflection in both scenes. Set `TouchPlus_<Hand>` scale to (-1, 1, 1) **and** rotation to (0, 0, 0) instead of (0, 180, 0) in both scenes, then check again. (A -1 X scale combined with a 180° Y turn is the same as a -1 Z scale with no turn, so this is a different result from `930e02a`.)
- **Teleop and Storefront look different after the fix.** Then something else moves the Visual or the `Grip Model` at runtime in one scene. Compare the two in Play mode with the Simulator off, reading `Grip Model` world poses.
- **The model is right but offset by a few cm.** The WebXR grip origin is the centroid of the curled fingers; OpenXR's is "generally lines up with the palm centroid" [R]. A small fixed offset is expected and is not part of this bug.

## Confidence

- Teleop's Visuals keep the starter asset's 180° turn and -5 cm shift, and the Storefront zeroes them: **high** (read in the YAML).
- That turn is applied to the Touch Plus model because `ControllerGripModel` writes a pose relative to the aim Controller: **high** (read in the script).
- `930e02a` added one reflection, so the model has been a true mirror image since then: **high** (math, given the Storefront is correct as reported).
- The user's "mirror image" was this 180° turn (before `930e02a`) or turn plus reflection (after): **medium**; perception needs the headset.
- The recommended values give the right result on the headset: **medium-high**; they make Teleop identical to the Storefront chain, which was reported correct on the headset.
