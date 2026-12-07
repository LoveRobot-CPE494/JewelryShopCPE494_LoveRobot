## Outcome

Staff can see the Customer look down at a Gem Model, point with either Controller, and hold a Gem Model in the correct hand on Alice. This applies three-point tracking to the Customer Avatar on the Staff Console.

Parent spec #64. Research #362. This implements option (c) from #186. Alice's four-direction walk animation is tracked in #185.

## What to build

- Extend the Customer Pose to carry headset position and rotation, both Controller grip poses, and independent tracking validity. Sample in the same Storefront space. Reuse the existing grip bindings. Storefront rays continue using their aim poses.
- Send the Gem Model code and the hand holding it through Staff Link. Keep the existing one-Gem rule. A hand change must propagate even when the Gem code stays the same.
- Apply head rotation separately from body facing. Drive both hands through Humanoid IK with per-hand offsets and elbow hints. Blend the affected arm when its Controller loses and regains tracking.
- Reset pose smoothing and gait together after teleport, warp, and recenter. Test both endpoints from the same build.

## Acceptance criteria

- [ ] On Staff Console, Alice looks down and turns her head without a small glance or lean dragging the feet.
- [ ] Both wrists follow grip pose. A Gem Model appears in the correct hand and clears on release. Picking up the same Gem Model with the other hand moves the visual to that hand.
- [ ] One Controller losing and regaining tracking affects its arm. The head and other hand continue responding.
- [ ] Short and long teleports and warp place Alice at the new pose without an intervening walk animation. Recenter and Staff Link reconnect clear the previous pose state.
- [ ] Verify pose, hand changes and reset behavior in EditMode where practical. Verify Animator and interaction wiring with Quest 3 over Quest Link and Staff Console on LAN.