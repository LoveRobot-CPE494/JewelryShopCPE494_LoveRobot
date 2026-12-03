---
status: accepted
---

# The Viewing Zone opens the Gem Details Panel, not A

Decided (grill, 2026-12-03). [ADR-0013](0013-gem-details-extra-feature.md) opened the Gem Details Panel with A on a held Gem Model. Now the Customer brings the held Gem Model up in front of their eyes, into the **Viewing Zone**, and the panel opens by itself. Bringing a Gem close to look at it is a gesture the examiners do without being told, so the 4a.iv feature is harder to miss than a button.

Decided:

- **The zone moves with the head**, about 20–45 cm in front of the eyes. Only the held Gem Model counts: leaning over the Display Case opens nothing.
- **Two zones, no timer.** The inner zone opens the panel; a larger outer zone (about 1.5×, tunable) closes it when the Gem Model leaves. Letting go closes it at once.
- **The panel takes the empty side.** The inner zone has a left and a right half; the panel sits on the side opposite the Gem Model and keeps its side until the Gem Model is a few cm into the other half, then slides over.
- **A is free again.** F stays as a stand-in in the Simulator only ([ADR-0028](0028-single-shortcut-config.md)).
- **The Loupe View no longer opens with the panel**; it belongs to the hand-held Loupe ([ADR-0032](0032-hand-held-loupe-in-the-loupe-pocket.md)).

## Considered Options

- **Keep A** (ADR-0013): proven, but a button the examiners must be told about.
- **Open on grab** (rejected in ADR-0013): the panel covers the Gem while the Customer rotates it. The zone opens only when the Customer has chosen to look closely.
- **A fixed zone in the room**, such as above the counter: works only in one place.
- **A timer to stop flicker at the edge:** slower to close than a second, larger zone.

## Consequences

- The panel's restyle after the team's mockup is limited to the headline, the summary line, the Price and the four 4C tiles, with readability limits; tabs and buttons need a free hand the Customer does not have.
- [Spec #300](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/300)'s promise that the panel opens "as before" is amended.
- The demo script tells the examiners to bring a Gem up to their eyes, not to press A.
