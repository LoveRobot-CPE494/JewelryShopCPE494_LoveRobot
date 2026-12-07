## Summary

Customer headset and two grip poses → Staff Link → Alice on the Staff Console.

The research compares VRChat's three-point tracking, Unity IK, and Meta NorthStar. It recommends reusing Cheryll's directional walk clips in Alice's Animator, keeping her hand IK, and separating head movement from body facing.

The first-person Storefront section covers rendering Alice hands at the existing grip anchors while keeping the XRI controls, aim ray, and Gem attachment. It describes the mesh work required for Alice and how to verify the result on Quest Link.

Walk animation is tracked in #185. Three-point tracking is tracked in #363, which follows up on #186.

## Evidence

- Before this PR, the repo had the right-hand pose path and the Alice Animator assets without a research note connecting them.
- The note records the checked-in pose and Animator wiring, links to primary sources, and includes headset acceptance cases. All 39 local references resolve, and the staged diff passes the whitespace check.

## Merge Danger

**Door** Two-way

**Blast radius** Documentation