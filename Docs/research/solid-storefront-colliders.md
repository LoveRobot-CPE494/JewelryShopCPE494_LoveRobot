# Solid Storefront: what a held Gem Model can still pass through (ticket #410, spec #374)

## Question

Which reachable objects in the Storefront have no sound collider, why a held Gem Model can be dragged through a screen, what collider and layer to give each, and how to do it without blocking the teleport ray, UI rays, the Customer's walking, or being pushed by the Staff avatar. Stack: Unity 6000.6.5f1, XRI 3.6.1, Quest 3. Builds on [held-object-wall-collision.md](held-object-wall-collision.md) (Velocity Tracking, CCD, `maxLinearVelocityDelta`).

**Evidence marks:** **[C]** read in our own scene, prefab, settings or source (Storefront scene opened read-only in the Editor on 2026-12-06, branch `feat/410-solid-storefront`); **[T]** observed in a test run in the Editor; **[J]** our judgement, for the headset to confirm. No outside source was needed beyond the earlier note.

Scope fixed with the user: the Display Case glass sides stay open (#376 decides); the Loupe and Payment Card are #379, but the fix is by layer, so it holds for any held object; the Gem Details Panel and Loupe View are not solids (below).

## Short answer

1. **The cause of "through the screen" is most likely a missing collider, not Velocity Tracking.** Three fixed world-space panels have no collider at all: Order Panel, Staff Call Panel, Network Settings [C]. `TaxiShop/Screen_Blue` and `POS_Body` are already covered since commit 668fde9 [C]. A held Gem Model passes a panel with no collider, or a trigger-only one, and stops at a 4 cm solid box at all three push speeds tried [T]. The human confirms which panel in the headset.
2. **Most of the room is already solid** after #382 and 668fde9 (walls, counter, desk, sofa, case base, paintings, pots, shelves, POS). A part-by-part check finds reachable pieces still open (table below), which the tool covers with 32 box proxies.
3. **Approach: simple `BoxCollider` proxies on a new layer `SolidProxy`.** The layer collides with `Default` (where held Gem Models live) and with nothing else. It is outside every XRI ray mask and ignores the Customer's `CharacterController`, so rays, teleport and walking behave as before.
4. **Staff avatar:** keep the one capsule on the `Root` bone, move it to `SolidProxy`, and give it a kinematic `Rigidbody`. The layer stops it pushing the Customer; the Rigidbody makes it a proper moving body.
5. **Editor pen:** the layer, the matrix and the run of the tool (`JewelryShop > Add Solid Proxies (Storefront)`) belong to the main session or a human. Wiring list at the end.

## Findings

### 1. Reachable objects without a sound collider

"Reachable" is what a Customer's hand can touch: the shop interior and the doorstep street, up to 2.5 m high (eye 1.7 m plus arm), because the Customer can walk or teleport through the door (Floor, Street Road, Walkway and Curb Ramp are Teleportation Areas) [C]. Garden behind and beside the shop is outside this scope [J].

**How it was checked.** The TaxiShop meshes are merged by material, so a renderer says nothing (`Gold` is 113 separate pieces [C]). The check cuts every mesh into connected pieces (vertices welded at 1 mm), takes each piece's world bounds, and calls it covered when a non-trigger collider's box, grown by 4 cm each side, holds at least half its volume (thin pieces counted as 2 cm), or when the renderer has its own non-trigger MeshCollider. Pieces under 8 cm (cannot hold a 5 cm Gem Model) and above 2.5 m are ignored. The same code runs as the EditMode test (`SolidCoverage`).

Why 4 cm: a Gem Model's box is 5 cm wide, so decor that stands out of a collider by less than that cannot be touched before the collider is.

Already solid (no change): walls, ceiling, shop floor, `Case_Base`, counter, desk, sofa (seat, back, arms), coffee table top, pillars, the two paintings' boxes, `Painting_Red` and `Pot_White` (non-convex mesh colliders), `POS_Body` (screen box 1.00 x 0.62 x 0.05 m plus stand), shelves, cushions, Music Player, Card Terminal, doors, Street planters, the 8 Gem Model slots. Detail is in `StorefrontSceneSmokeTests` and the scene.

Open before this ticket, and the proxy that covers each (all `BoxCollider`, `SolidProxy` layer, sizes in `SolidProxies.cs`):

| Object (renderer, piece) | Why it is open | Proxy |
|---|---|---|
| Chandelier (`Chandelier_Bulb`, `Crystal_Clear`, `Deco_Gold`) | no collider; lowest crystals at 2.31 m | `Chandelier Proxy` |
| Plants (`Leaf_Green`, `Leaf_Green_Light`, `Soil`), two | pots solid, foliage not | `Plant Left/Right Proxy` |
| Vase on the coffee table (`Vase_Blue`) | table top solid, vase not | `Table Vase Proxy` |
| Wall sconces: 2 `Crystal_Clear`, 4 `Vase_Blue` on the two side shelves | 10 x 14 x 10 cm, 5 to 15 cm off the wall | `Sconce ... Proxy` (6) |
| Sign above the counter (`Gold` letters and pole) | hangs free | `Counter Sign Proxy`, `Counter Sign Pole Proxy` |
| Sign on the back wall (`Gold` letters) | 7 cm off the wall | `Back Wall Sign Top/Bottom Proxy` |
| Order Panel, Staff Call Panel, Network Settings (world-space canvases) | no collider on the canvas or children [C] | `Panel Proxy` under each canvas (4 cm deep) |
| Shop front: two corner pillars, two plinths (`Facade_Stone`) | no collider | `Pillar Front ...`, `Plinth Front ...` |
| Street lamps (6), gate posts (2), gate arch and sign board, two flower beds | no collider | `Lamp n`, `Gate Post ...`, `Gate Arch`, `Flower Bed ...` |

Left open on purpose, and excluded in `SolidCoverage` with the reason:

- **Display Case glass and its four corner posts** (`Glass`, `Gold`): #376 decides, because a ray grab must pull a Gem Model out through them.
- **Front doorway trim** (`Facade_Gold` ring): an opening that must stay open.
- **Staff Spot placeholder plate** (`StaffSpot/Greybox`, 2 cm): its collider is off on purpose; the Staff avatar's capsule stands there.
- **Room shell** (`Wall_Cream`): hollow; the ten-centimeter Wall boxes stop a Gem Model at it.
- **Gem Details Panel and Loupe View:** placed beside the held Gem Model on purpose (`0562097`); a solid one would trap its own Gem Model. A Gem Model passing through them is expected.
- **Held and pocket things** (Gem Models, Payment Card, Music Player): they have their own colliders.
- Pieces under 8 cm (letters' serifs, sofa feet, the Card Terminal's spinner).
- Plant pots' disabled `Plant0/1_Pot Collider` boxes were left as found (the pots are covered by `Pot_White`'s mesh collider); the foliage proxies sit above them [C].

Run-time spawned, and what they have [C]:

| Spawned | Collider today | Needs |
|---|---|---|
| Staff avatar (`CheryllNetworked`) | capsule on `Root`, `Default` layer, no Rigidbody; the host's replica turns colliders off (`CheryllNetworkAvatar` 72) | layer and kinematic body (finding 5) |
| Order Token (`OrderTray` 128) | adds a `BoxCollider` and a `Rigidbody` itself | nothing; it is dynamic, rests on the tray base and counter |
| Receipt Slip (`ReceiptSlip`) | none; stays inside the Card Terminal box | nothing (7 x 14 cm, inside the terminal's bounds) |
| Gem Models, Payment Card | own boxes | nothing |
| Loupe (#379), not in a scene yet | n/a | none: it is on `Default`, so `SolidProxy` already stops it |

### 2. Why a held Gem Model passes through a screen

What is **ruled out** from the scene and settings [C]:

- **Layer or matrix:** every `Default` pair is enabled (no ignored layer pair in row 0), the Gem Models are on `Default`, and the CharacterController is on layer 2 (Ignore Raycast).
- **Trigger colliders:** the only triggers are `TapZone`, `OrderTray` and the Gem pickup spheres; none sits on a panel.
- **Thin MeshCollider:** none of the three open panels has one. The two non-convex mesh colliders (`Painting_Red`, `Pot_White`) are shells with no inside; a Gem Model pushed in by a teleport is not pushed out [J].
- **Velocity Tracking:** Gem Model settings are Velocity Tracking, limit on, `maxLinearVelocityDelta` 10 m/s **per step** (not a top speed), 20 rad/s angular, mass 0.05, Continuous Dynamic, 50 Hz; `DefaultMaxDepenetrationVelocity` 10 m/s, 6 solver iterations [C]. A pushed-back Gem Model asks for more and more speed (the target is the distance to the Controller divided by 0.02 s), and the limit lets its speed grow 10 m/s each step. That is where tunneling would show first.

What the test shows [T]: `SolidProxyHeldTests` holds a real Gem Model (Velocity Tracking, Continuous Dynamic, 5 cm box) and moves the Controller from 0 to 2 m toward a panel at 1 m.

| Panel | Controller step per frame | Result |
|---|---|---|
| none | 5 cm | Gem Model goes through |
| trigger box only | 5 cm | goes through |
| solid 4 cm box | 5 cm, 30 cm, 100 cm | stops in front of it |
| kinematic capsule (Staff stand-in) | 30 cm | stops in front of it |

So Velocity Tracking, the per-step limit and a 4 cm thickness are not the cause; a missing collider is. **Most likely** the headset tester dragged a Gem Model through the Staff Call Panel or Network Settings: 0.8 x 0.6 m and 0.84 x 0.71 m, at 1.3 m height, on the walking path to the desk, with no collider [C]. The Order Panel (0.6 x 0.6 m, 1.79 m, above the counter) is the second candidate. **The human confirms in the headset**; the fix covers all three either way.

The proxies are 4 cm deep (the panel's own depth is nil). A Gem Model is 5 cm and Continuous Dynamic, and it stopped at all three speeds above, so 4 cm is enough [T]; the margin is untested above 100 cm per frame, which no Controller reaches except by teleport (the leash then snaps it back, `HeldObjectLeash`).

### 3. Which collider per object type

| Object | Collider | Why |
|---|---|---|
| Merged-by-material meshes (`Gold`, `Facade_*`, `Leaf_*`, ...) | one `BoxCollider` per physical piece or group of pieces | A MeshCollider on a merged mesh is one thin shell for 113 pieces; non-convex ones have no inside. A convex one fills the room between pieces (a 6.5 m hull). A box per piece is cheap and exact enough. |
| Flat things (panels, signs, paintings) | `BoxCollider` 4 cm deep | Continuous Dynamic works on boxes, spheres and capsules ([earlier note](held-object-wall-collision.md) 1.1); a 4 cm box does not leak [T]. |
| Tiny wall objects (sconces) | one `BoxCollider` each | They are 10 cm; one box is the shape. |
| Round or organic (plants, chandelier) | one box around the whole | Simple, and a 5 cm Gem Model cannot tell the difference. |
| Moving bodies (Staff avatar) | capsule + kinematic `Rigidbody` | finding 5 |

**Simple boxes on a dedicated layer: yes.** The reasons are the layer matrix and rays (finding 4). A proxy is a child GameObject named `... Proxy` under the object it stands for (under a world-space panel, so it turns with it), at world scale 1 whatever the parent's scale, so sizes in the list are meters.

### 4. Layer and collision matrix

What reads physics layers today [C]:

| Reader | Setting | Effect of `SolidProxy` |
|---|---|---|
| Near-Far Interactor ray (both hands) | `RaycastMask` `0x80000021` = layers 0, 5, 31; triggers ignored; snap volumes collide | not in mask: rays pass through proxies |
| Near-Far near caster, Direct Interactor | `PhysicsLayerMask` 1 = `Default` | not hit |
| Teleport Interactor | `RaycastMask` `0x80000021` | not hit |
| Blocking Teleport Reticle | the Teleport Interactor's blocked reticle, shown only when its ray hits a collider in that mask that is not a teleport target | never shown for proxies |
| Poke Interactor | `PhysicsLayerMask` all layers | it looks for pokeable interactables; a proxy is none [J] |
| UI rays | `TrackedDeviceGraphicRaycaster`, `CheckFor3DOcclusion` off (Staff Call Panel, Network Settings); plain `GraphicRaycaster` on others | no 3D occlusion by a proxy |
| Customer `CharacterController` | on layer 2; radius 0.1, height 1.36 | matrix pair `SolidProxy` x layer 2 is off: never blocked or pushed |
| Gem Models, Payment Card, Loupe | `Default` | pair `SolidProxy` x `Default` is on: stopped |

Leave the existing `Default` colliders alone. Moving the walls to the new layer would let the teleport ray pass through walls onto the street Teleportation Areas [J].

Matrix for `SolidProxy` (index preference **8**; layers 3 and 7+ are free in `TagManager` [C]): collide with `Default` only; off with every other layer, in particular layer 2.

### 5. Staff avatar capsule

State [C]: one `CapsuleCollider` (1.66 m, r 0.22 m, center 0.83 up and 0.03 back) on the `Root` bone, layer `Default`, **no Rigidbody**. The avatar moves by transform (`CheryllNetworkAvatar` sets its pose; the Staff walks), so it is a static collider that is moved. It collides with the Customer's CharacterController today (layer 0 with layer 2), which is the "pushes the Customer" risk, and it blocks both XRI rays and the teleport ray [J].

Choice:

- **Layer `SolidProxy`:** the Customer's body ignores it; rays pass through it. The held Gem Model still stops.
- **Kinematic `Rigidbody` on `Root`:** Unity treats a collider with no Rigidbody as static; moving it by transform makes the engine rebuild it each time, and it cannot be swept against by a fast mover. A kinematic body is the documented way to move a collider by transform [J, from Unity's collider-types manual, not re-read here]. No gravity, no forces; it only follows.
- **One capsule, not several on bones:** the Staff stands behind the counter and gestures with the arms near the body; the capsule's 0.22 m radius covers torso and relaxed arms [J]. Several capsules on bones would follow animation better but cost setup and a Rigidbody per bone. The human checks in the headset that a raised arm or a walk is covered; if not, add capsules on `UpperArm` bones as the next step.
- **Does it follow animation?** The capsule is on `Root`, not `Hips`. If a clip moves `Hips` away from `Root` (a dance), the capsule lags [J]; the headset check covers it.
- **The host copy:** `CheryllNetworkAvatar` turns every collider off on the host replica, so the Staff's own PC is unaffected [C].

Tested [T]: a Gem Model pushed 30 cm and 2 m per frame into the capsule stops in front of it with no Rigidbody, and with a kinematic one (Discrete, Continuous Dynamic or Speculative). So the Rigidbody is not needed to stop the Gem Model; it is kept so the moved capsule is a proper body [J]. A first full-suite run failed this test only because the 1 s leash snapped the stuck Gem Model to the Controller after slow frames; the test now turns the leash off.

## What the tool does

`JewelryShop > Add Solid Proxies (Storefront)` (`Assets/Scripts/JewelryShop/Editor/SolidProxies.cs`):

1. Needs the layer `SolidProxy` and `Assets/Scenes/Storefront.unity` loaded; otherwise logs an error and changes nothing.
2. Adds each box of the list as a child under its parent; a box that exists but differs from the list is corrected. Running it twice changes nothing (`Added 0, Updated 0`). It marks the scene dirty and **does not save**.
3. Sets the Staff avatar capsule on `CheryllNetworked.prefab` (`Root`) to `SolidProxy` and adds a kinematic Rigidbody; saves that prefab asset.
4. Logs what it added, updated, left unchanged and any parent it could not find.

Tests: `SolidProxiesTests` (EditMode, builder on a throwaway hierarchy; the list applied to a copy of the scene leaves no reachable piece uncovered; wiring and saved-scene checks that **fail until the tool has run and the layer and matrix are set**) and `SolidProxyHeldTests` (PlayMode, table above).

## Wiring list (main session, through Unity MCP)

In order:

1. **Create layer `SolidProxy`** in `ProjectSettings/TagManager.asset`, user layer index 8 (any free one; 3 and 8 to 31 are free). Nothing else in `TagManager` changes.
2. **Collision matrix** (`Edit > Project Settings > Physics`): for `SolidProxy` untick every layer except `Default`. In particular `SolidProxy` x `Ignore Raycast` (the XR Origin's CharacterController) must be off. Leave every other pair as it is.
3. **Open `Assets/Scenes/Storefront.unity`.** (Do not leave the Editor on StaffConsole: the menu needs Storefront loaded.)
4. **Run the menu `JewelryShop > Add Solid Proxies (Storefront)`.** Expect `scene: 32 added, 0 updated, 0 unchanged, 0 parents missing` and `CheryllNetworked.prefab: layer + Rigidbody + kinematic set on Root`. Run it a second time and expect `0 added, 0 updated, 32 unchanged` and `unchanged` for the prefab.
5. **Save the Storefront scene** and the prefab (the tool saves the prefab; the scene is saved by the main session). If the scene had unsaved edits before, ask first. After the save, check the scene diff for stray changes such as an orphan Animator.
6. **No manual reference to set.** Run the EditMode `SolidProxiesTests` and the PlayMode suite; all must pass.

Not needed: nothing in `StaffConsole.unity`; the Staff Console does not use these proxies. The `StaffConsole` scene uses the avatar prefab only through `CheryllNetworked` on the Quest side [J, not opened].

## Headset check (humans)

Drag a held Gem Model slowly, then fast, into: each painting, the POS screen, Staff Call Panel, Network Settings, Order Panel, sofa, cabinets, the two plants, the chandelier (arm raised), the wall sconces, the counter sign, the street lamps and gate. It must stop at each. Then:

- Walk and teleport at every spot above: no new blocked place, no "blocked" reticle where there was none.
- Ray-grab a Gem Model from the case: it still comes to the hand.
- Stand next to the Staff avatar while it moves and gestures: you are never pushed; a held Gem Model stops at the body, including at a raised arm (the open question under finding 5).
- Confirm which panel the original "through the screen" was.

## Unverified and gaps

- The cause of the original headset report is read from the scene and reproduced in a test, not seen on the headset.
- The Poke Interactor's treatment of non-interactable colliders is by reasoning, not tested [J].
- The static-versus-kinematic rule for moved colliders is from memory of Unity's manual, not re-read here [J].
- Pieces between 5 and 8 cm, the garden, and anything above 2.5 m are not covered.
- A proxy under the Order Panel turns with `PanelFacer`; a collider that turns every frame is a moved static until it has a Rigidbody. It is thin and slow, so it was left as is.
