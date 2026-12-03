---
status: accepted
---

# The Loupe is hand-held and rides in the Loupe Pocket

Decided (grill, 2026-12-03). [ADR-0029](0029-loupe-view-enlarged-gem-with-generated-inclusions.md) rejected a hand-held loupe because it needed a second camera and two hands. Both Controllers now work ([ADR-0021](0021-two-controllers-in-the-storefront.md)), and the Loupe View needs no camera: it stays an enlarged copy. So the **Loupe** is now an object the Customer carries in the **Loupe Pocket** (left shirt pocket), like a tool pulled from the body in Half-Life: Alyx: Gem Model in the right hand, Loupe in the left.

Decided:

- **Holding the Loupe up to a held Gem Model** shows the Loupe View (about 20 cm) just behind the Loupe, as if seen through it, and hides it when the Loupe moves away. It no longer opens with the Gem Details Panel.
- **Callouts spread out from the copy**, at most about six: the parts of the Cut, and one per Inclusion kind pointing at a real Inclusion. Their text comes from data per Cut; an empty entry shows no callout.
- **The Loupe goes back to the Loupe Pocket when let go.** It is never part of an Order and is not the held Gem Model.
- **The Controller buzzes** on touching anything grabbable, a little more on grab, and on reaching a pocket.

## Considered Options

- **Loupe View inside the lens:** about 3 cm wide, too small to read.
- **A real lens with a render-texture camera:** still rejected, for frame rate on the Quest.
- **Loupe resting on the counter:** it gets left behind; a pocket keeps it at hand anywhere in the Storefront.

## Consequences

- ADR-0029 is superseded in the part that put the Loupe View beside the panel and rejected a hand-held loupe; its generated Inclusions and catalog values still hold.
