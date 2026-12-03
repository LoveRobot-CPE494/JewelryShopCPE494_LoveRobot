---
status: accepted
---

# The Loupe View is an enlarged copy of the held Gem with generated Inclusions

Amended by [ADR-0032](0032-hand-held-loupe-in-the-loupe-pocket.md): the Loupe is now hand-held, and the Loupe View appears behind it instead of beside the Gem Details Panel; the "hand-held loupe" option below is no longer rejected.

Decided (grill, 2026-12-02). The Gem Details Panel ([ADR-0013](0013-gem-details-extra-feature.md)) showed Clarity as a bare grade and no Color Grade, and the Customer could not look inside a Gem. While the panel is open, a **Loupe View** now floats beside it: a copy of the held Gem about 20 cm wide that turns with it, with its **Inclusions** inside.

Decided:

- **An enlarged copy, not a lens.** It opens and closes with the panel (A, or F in the Simulator), so it adds no key or button ([ADR-0028](0028-single-shortcut-config.md)). It is for looking only: it cannot be grabbed or added to the Order.
- **Inclusions are simple meshes placed by code** from the catalog entry (kind, count, seed), the same every time, and only in the copy. The Gem materials are already transparent, so no custom shader is planned; whether the Inclusions read well through them is checked in ticket 023-03.
- **They agree with the Clarity on the panel**, and a legend line names their kinds.
- **The grading system fits the Gem.** Only the Diamond (the Clear Round Gem) has a Color Grade (D–Z, shown on a scale strip) and a Cut Grade. The others have a plain description of their color.
- **All values are the shop's own catalog values.** Nothing claims a laboratory certificate.

## Considered Options

- **A hand-held loupe with a second camera:** closer to a real shop, but renders the scene again per frame on the Quest and needs two hands, which is awkward in the Simulator.
- **True 10x:** the Gem fills the view. The size is a tunable instead, and no magnification is written on it.
- **Refraction by screen-space shader:** needs the Opaque Texture, which the mobile render pipeline asset has off.
- **Inclusions sculpted in Blender or put in every Gem Model:** more art work, and they cannot be seen at real size.

## Consequences

- ADR-0013's "adds no data of its own" still holds for the panel, but the catalog entries gain quality fields.
- An Inspector toggle turns the Loupe View off if the headset cannot hold its frame rate; the panel then works in full.
