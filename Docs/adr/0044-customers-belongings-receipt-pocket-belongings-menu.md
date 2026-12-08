---
status: accepted
---

# The Customer's Belongings: a Receipt Pocket, a Belongings Menu on left X, no hand-to-hand taking

Decided (grill, 2026-12-08). The Receipt was a flat panel that slid out of the Card Terminal and hid after five seconds; the Customer could not take or keep it. The Loupe could be pulled out of the left hand by the right one. The Customer now carries **the Customer's Belongings**: the Loupe, the Payment Card, every Receipt and every virtual Gift Bag.

Amends [ADR-0026](0026-teleop-controls-engage-toggle-pump-hand-menus.md) (the left Controller in Game Mode), [ADR-0032](0032-hand-held-loupe-in-the-loupe-pocket.md) (the Loupe cannot be taken by the other hand) and [ADR-0033](0033-card-stays-where-it-fell-staff-help-and-certificate.md) (the Payment Card is in the Belongings Menu only while in its pocket).

Decided:

- **A belonging held in one hand cannot be taken by the other hand.** The same holds for the Gem Model. To change hands, let go first. Either hand may take the Loupe out of the Loupe Pocket.
- **The Receipt is a paper slip the Customer takes.** After Approved it sticks out of the Card Terminal until the Customer pulls it, or until the next Checkout begins, which replaces it. It reads like a thermal receipt, about 9 cm wide so it is readable on the Quest: "LoveRobot Jewelry", date and time, an Order number counted from #0001 each time the Storefront starts (local only, not sent to the Hub), one line per Gem with its Price, the total, and "APPROVED CARD •••• 0494".
- **Receipts ride in the Receipt Pocket** (right shirt pocket), newest on top, the top edge showing. A Receipt let go flies back at once, to the bottom of the stack, so taking again cycles through older ones; a small "2/3" on the slip shows which. With no Receipt yet the pocket shows nothing and cannot be grabbed.
- **The Belongings Menu** is a radial menu at the left Controller in Game Mode, opened and closed by X (unused until now), labelled "Bag", with the Hand Menu mechanics of ADR-0026. While it is open the left stick picks slots instead of walking. Slots: Loupe, Payment Card, Receipts ▸, Gift Bags ▸, Back. Receipts and Gift Bags are listed newest first by Order number and total. A chosen belonging goes into a free hand, the right one first; with both hands full the slot is greyed "Hands full". A belonging already in a hand is greyed "In hand". A Payment Card not in the Card Pocket is greyed "Dropped – ask Staff": the menu takes only from a pocket, never from the floor, so ADR-0033 holds.
- **The virtual Gift Bag becomes a belonging once picked up** from the Checkout Counter after packing (#522). It has no pocket: let go, it fades back into the Bag. A bag left on the counter goes into the Bag when the next Checkout begins. Its open top shows one Gem copy per Order line, matching the Receipt; the copies cannot be taken out and the Loupe does not see them.
- **The Gift Bag Contents Panel** opens when a held Gift Bag is raised into the Viewing Zone, as for a Gem Model. It names each Gem inside with its Gem Details and Price, with a line to its copy.
- **The Card Terminal and Payment Card get a new look**, built by Claude through MCP and checked by a human in the Editor: a graphite terminal with gold trim, black glass screen showing the total, "Tap card", "Processing…", a green ✓ APPROVED or red ✗, an LED and a beep, and a slot the Receipt comes out of; a navy-to-rose-gold "LoveRobot Pay" card with a gold chip, a contactless mark, `•••• •••• •••• 0494` and "VR CUSTOMER". No real bank or card network brand. The tap-only Checkout is unchanged.

## Considered Options

- **A grid Inventory panel holding everything:** one place for all belongings, but it drops the pockets ADR-0032 and ADR-0033 built; the menu sits on top of the pockets instead.
- **The Belongings Menu as a slot in the right Hand Menu:** no new button, but the right stick is busy and the left X was free.
- **Only the latest Receipt kept:** simplest, but the Customer asked to see older ones.
- **Handing a belonging between hands:** natural in real life, but it was the cause of the Loupe being pulled from the left hand by mistake.
- **A tag on each Gem in the Gift Bag, or a ray on each Gem:** tags are unreadable with many Gems; one panel explains them all at once and reuses Gem Details.

## Consequences

- Order of work for the 9 Dec demo, cut from the bottom: no hand-to-hand taking; the paper Receipt and Receipt Pocket; the Card Terminal and Payment Card look; the Belongings Menu; the Gift Bag pickup and Contents Panel (blocked by #522).
- "Inventory" and "Pack" are not used for any of this: Gem Stock is the robot's storage and Pack is a Teleop Bridge command.
