## Parent

#64 (003 spec: Staff Call). Follow-up to #69 (Customer Avatar on the Staff Console).

## What to build

Polish how Alice (the Customer Avatar) animates, judged from the Staff's view on the Staff Console, as Cheryll's player sees her. #69 gave Alice Cheryll's idle/walk Animator parameters (`IsMoving`, `WalkForward`, `WalkHorizontal`) and a right-hand Humanoid IK, but it was only compile- and unit-tested, never checked in Play Mode.

Check and fix, on the Staff Console with the Quest connected (or the XR Interaction Simulator):

- Alice keeps her Idle and uses the four directional walk clips from Cheryll through a Blend Tree in Alice.controller. Keep IK Pass enabled so her right hand follows the Controller while she stands or walks.
- The walk starts and stops cleanly when the Customer moves, with no flicker from small head sway, and no walk clip on a teleport snap.
- The right hand reaches the Customer's right controller without twisting the arm or body.
- The held Gem Model is visible in Alice's right hand, at a sensible position, rotation and size (tune `_gemOffsetEulerDegrees` if needed), and clears on release.
- Alice looks natural next to Cheryll (same idle feel, facing, foot placement on the floor).

## Acceptance criteria

- [ ] Alice plays her Idle and Cheryll's four-direction walk clips through her own Animator Controller with IK Pass enabled, and her feet visibly step when she moves
- [ ] Walk starts/stops without flicker; a teleport snap plays no walk clip
- [ ] Right hand IK reaches the controller naturally
- [ ] The held Gem Model is visible and sensibly placed in her right hand, and clears on release
- [ ] Human: checked in Play Mode on the Staff Console with a Quest (or XR Interaction Simulator)

## Notes

- Hand this to Codex (human-side Editor work: Animator controller, IK Pass, prefab tuning).
- Code in `CustomerAvatarDriver`, `CustomerGait` and `CustomerPoseSource` landed in the #69 PR; tune values rather than redesign.
- Research and headset checks are in #362. Head and both-hand tracking are tracked in #363.
