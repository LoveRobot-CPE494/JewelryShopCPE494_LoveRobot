---
status: accepted
---

# The Viewing Zone opens the Gem Details Panel, not A

Decided (grill, 2026-12-03). [ADR-0013](0013-gem-details-extra-feature.md) opened the Gem Details Panel with A on a held Gem Model. Now the Customer brings the held Gem Model up in front of their eyes, into the **Viewing Zone**, and the panel opens by itself. Bringing a Gem close to look at it is a gesture the examiners do without being told, so the 4a.iv feature is harder to miss than a button.

Decided:

- **The zone moves with the head.** A held Gem Model opens the panel at about eye level, 20–45 cm away in front or to either side. Only the held Gem Model counts.
- **The panel stays open through a head turn.** Once open, it stays up while the Gem Model is still near eye level and within the larger outer zone, in any direction. Moving the Gem Model away, lowering it or letting it go closes the panel.
- **The panel stays beside the Gem Model.** It picks a side when it opens. While the Hand Menu is closed, a left or right flick of the right stick selects a side, and the stick must return to centre between flicks. The panel fades out, changes sides, and fades in. Its offset accounts for the panel width and leaves room for the Gem.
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
