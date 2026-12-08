---
status: accepted
---

# The Payment Card stays where it fell; the Staff return it and present the Certificate

Amended by [ADR-0044](0044-customers-belongings-receipt-pocket-belongings-menu.md): the Payment Card is also in the Belongings Menu, but only while it is in the Card Pocket.

Decided (grill, 2026-12-03). The Payment Card leaves the Checkout Counter and rides in the Customer's **Card Pocket** (right hip). When let go it does **not** fly back: it stays where it fell, on purpose, so that finding it is something the Staff help with during a Staff Call. The Staff can also present a **Certificate** for the Gem Model the Customer holds.

Decided:

- **Only while Serving**, the Staff Console shows a marker where the Payment Card lies, and a Return Card key sends it back to the Card Pocket over the Staff Link, wherever it is.
- **With no Staff Link connected**, a Payment Card that leaves the playable area returns to the Card Pocket by itself, so a solo run can always pay. A Payment Card simply let go still stays where it fell.
- **The Certificate key** (Serving only) plays a "present" gesture and shows a hologram Certificate at the Staff Avatar's hand that turns to face the Customer, with the shop's grading of the held Gem Model. Holding nothing, the key does nothing and the Staff Console says why. The Customer does not take it.
- **The Certificate is a joke from a made-up institute** ("LoveRobot Gemological Institute of Vibes, certified by the Gem Gods"). It names no real laboratory, logo or report number, so [ADR-0029](0029-loupe-view-enlarged-gem-with-generated-inclusions.md)'s "nothing claims a laboratory certificate" holds.
- **Dev keys in the Storefront** do Return Card and Certificate locally, without the Serving check, in the Editor and Development builds only.

## Considered Options

- **The Payment Card flies back to its pocket when let go:** never lost, but no reason for the Staff to help.
- **The Payment Card stays on the Checkout Counter:** a dropped Payment Card is lost for good.
- **The Customer takes the Certificate:** both hands are already busy, and handing an object over the Staff Link costs most.
- **A real lab's look:** would impersonate a real organization.

## Consequences

- Three new Staff Call messages (Return Card, Show Certificate, and a "no Gem held" reply) and a Payment Card position the Staff Console can read.
- If time runs short before 9 Dec, this work is the first to be cut.
