---
status: accepted
---

# The Loupe View lays its Callouts on a Halo Ring, by Depth Stage and Facing Arc

Amends [ADR-0032](0032-hand-held-loupe-in-the-loupe-pocket.md): the enlarged copy is now 90% to 150% of the lens (was 60%, capped at 75%), and its Callouts no longer fan out up to six at once.

Decided (grill, 2026-12-08). The Loupe View worked, but its Callouts crowded the view and the copy felt small. Five layouts were drawn as an interactive mock-up ([Loupe View UI concepts](https://claude.ai/artifact/R22rE8hv7u7bcXZG9zdjGe)); three were picked and combined.

Decided:

- **Copy size.** The copy is 90% of the lens diameter with the held Gem 30 cm behind the lens, growing to 150% at 4 cm. Past the rim it covers the scene around the Loupe; the dark disk stays inside the rim.
- **Halo Ring.** Every Callout label sits on one ring just outside the copy or the rim, whichever is bigger, at the angle of its point, with a short straight line ending on the real Cut part or Inclusion. The ring grows with the copy.
- **Depth Stages** by Gem distance behind the lens: **Far** (over 20 cm) shows the legend only; **Middle** (10 to 20 cm) the Cut-part Callouts; **Close** (under 10 cm) Callouts inside the Facing Arc. Edges switch with 1 cm of hysteresis (enter Close at 10 cm, leave it at 11 cm). Edges and hysteresis are Inspector values.
- **Facing Arc.** In the Close stage only points within about ±70° of the side facing the eye get a label, nearest first, at most 3. Each hidden Callout shows a small diamond on the arc, and a hint ("Turn the Gem: N more around the Gem") shows while at least one is hidden. Arc width and the maximum are Inspector values.
- **At most three labels at once**, in every stage.
- **One meaning per color, not color alone, in a complementary navy + amber palette.** A cool navy ground (`#0B1424`, scene `#14233A` to `#0B1424`) recedes. Ice blue (`#8FD3FF`) marks a Cut part and amber (`#F2B54A`) an Inclusion, opposite on the color wheel so the two never blur. Labels are navy glass (`rgba(15,26,44,.9)`, border `rgba(169,182,200,.3)`) with white text (`#FFFFFF`) and slate secondary text (`#A9B6C8`). Measured on the label over the scene and over the pale Gem, every pair is at least 6.4:1. Ring, Facing Arc, ruler and hint use slate and white, so neither blue nor amber is borrowed for chrome. Each label also names its kind with an icon and the words "Cut part" or "Inclusion", and point markers differ by shape (ring for Cut, filled dot for Inclusion). The legend is a chip row under the rim.
- **Passive cues only**: Gem distance and rotation. No new button or key ([ADR-0028](0028-single-shortcut-config.md)), so it works in the Simulator.
- Unchanged from ADR-0032: the view shows only while the held Gem is behind the lens and hides when it leaves; the copy and labels render above scene depth and world-space UI; no second camera; the Inspector toggle turns the view off.

## Considered Options

- **Grading Card** (numbered pins plus one list card): least clutter, but matching numbers to pins costs glances back and forth.
- **Side Rail** (one column of labels): closest to the old code, but lines from the far side cross the Gem.
- **Halo Ring, Turn to Reveal or Depth Focus alone:** each fixed one problem; Halo still showed six labels at 150%, Turn to Reveal hid four of six from a Customer who holds still, Depth Focus showed all six in its close stage.
- **Copy up to 120% or with no limit:** 150% was chosen for a strong sense of magnification while labels still fit outside it.

## Consequences

- `LoupeView` needs a Depth Stage with hysteresis, a facing test against the head, and a ring layout in place of the two-sided fan; the `_imageSizeFraction` and zoom range change.
- Callout styling moves to the measured tokens above; the per-Cut Callout data is unchanged.
- The diamond spec panel's Girdle highlight changes from gold to ice blue, and amber (`#F2B54A`) means Inclusion everywhere in the shop.
