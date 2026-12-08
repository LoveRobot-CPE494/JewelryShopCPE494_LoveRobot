---
status: accepted
---

# The Loupe is hand-held and rides in the Loupe Pocket

Amended by [ADR-0044](0044-customers-belongings-receipt-pocket-belongings-menu.md): a Loupe held in one hand cannot be taken by the other, and it is also in the Belongings Menu.

Amended by [ADR-0043](0043-loupe-view-halo-ring-depth-stages-facing-arc.md): the copy is now 90% to 150% of the lens, and Callouts sit on a Halo Ring by Depth Stage and Facing Arc, at most three at once, instead of fanning out up to six.

Decided (grill, 2026-12-03; amended 2026-12-05). [ADR-0029](0029-loupe-view-enlarged-gem-with-generated-inclusions.md) rejected a hand-held loupe because it needed a second camera and two hands. Both Controllers now work ([ADR-0021](0021-two-controllers-in-the-storefront.md)), and the Loupe View needs no camera: it stays an enlarged copy. So the **Loupe** is now an object the Customer carries in the **Loupe Pocket** (left shirt pocket), like a tool pulled from the body in Half-Life: Alyx: Gem Model in the right hand, Loupe in the left.

Decided:

- **Looking at a held Gem Model through the Loupe** shows the Loupe View inside the lens: the hand magnifier has an 8 cm lens and an 8 cm handle. While the held Gem sits behind the lens (up to 30 cm away, projected within 75% of the lens radius), a dark disk fills the lens and the enlarged copy, sized to 60% of the lens diameter, sits 3 cm toward the eye. The copy and dark disk render above the scene depth and world-space UI, so neither the real Gem nor UI covers the view. The Inclusion legend sits under the rim, facing the eye. Moving the Gem Model out of the lens hides the view. It no longer opens with the Gem Details Panel. (Amended 2026-12-05 after a grill: the earlier 30 cm-behind copy was blocked by the hand and the real Gem Model.)
- **Callouts spread out from the copy**, at most about six: the parts of the Cut, and one per Inclusion kind pointing at a real Inclusion. Their text comes from data per Cut; an empty entry shows no callout.
- **The Loupe goes back to the Loupe Pocket as soon as it is let go** (no wait, unlike a Gem Model). It is never part of an Order and is not the held Gem Model.
- **The Controller buzzes** on touching anything grabbable, a little more on grab, and on reaching a pocket.

## Considered Options

- **Loupe View inside a jeweller's loupe lens:** about 3 cm wide, too small to read; hence the 8 cm hand magnifier.
- **Loupe View floating in front of the face:** never blocked, but no longer feels like looking through the Loupe.
- **A second render-texture camera for the lens:** gives a conventional optical view, but adds per-frame rendering cost on Quest. A bounded enlarged copy and depth-ignoring overlay material keep the view inside the lens and above UI without a second camera.
- **A real lens with a render-texture camera:** still rejected, for frame rate on the Quest.
- **Loupe resting on the counter:** it gets left behind; a pocket keeps it at hand anywhere in the Storefront.

## Consequences

- ADR-0029 is superseded in the part that put the Loupe View beside the panel and rejected a hand-held loupe; its generated Inclusions and catalog values still hold.
