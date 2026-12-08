# VR Diamond Store: Diamond Specification UI Design

> This document summarizes the design work on the canvas: the diamond spec panel (English), the diamond spec panel (Thai), and the 9-shape diamond selector.
> All diamond data is **sample data** for design illustration. Unknown values use placeholders such as `[STOCK NO.]`, `[PRICE]`, `[REPORT NO.]`.

---

## 1. Overview

| Item | Detail |
|---|---|
| Product | Simulated diamond store in VR |
| Screens designed | (1) Diamond specification panel (2) Diamond shape selector |
| Artboard size | 1600 × 900 px each |
| Languages | English and Thai (the shape selector is Thai only) |
| Visual style | Dark showroom scene, floating glass panels, ice-blue highlights |
| Deliverable type | Static visual mockups, not a working prototype |

The goal is to let a customer in VR see a large stone at the center of their view and read the full specification without leaving the scene or opening another page.

---

## 2. Screen 1: Diamond Specification Panel

The layout has two halves: the stone scene on the left and a floating information panel on the right.

### 2.1 Left half: the stone scene

- **Stone:** top view of a round brilliant diamond on a glowing pedestal.
- **Gaze reticle:** a dotted ring around the stone showing it is the focused object.
- **Five reference pins:** numbered to match the side profile in the panel.

| No. | Part | Sample value |
|---|---|---|
| 1 | Table | 57% of diameter |
| 2 | Crown | Angle 34.5° · Height 14.6% |
| 3 | Girdle | Medium to Slightly Thick, faceted |
| 4 | Pavilion | Angle 40.8° · Depth 43.1% |
| 5 | Culet | None (pointed) |

- **Tool dock:** six circular 56 px buttons: Rotate stone, 10× loupe, Lighting, Cross-section, Compare size on hand, Save to showcase.
- **Controller hint:** Trigger = select and hold stone · Thumbstick = rotate.

### 2.2 Right half: the information panel

1. **Header:** stock number, title "1.52 ct Round Brilliant", a one-line grade summary, and price.
2. **Tabs:** Overview · The 4Cs · Proportions · Certificate · Compare (only Overview is drawn).
3. **4C cards:** each has a segmented scale highlighting the stone's position.

| Card | Sample value | Scale shown |
|---|---|---|
| Cut | Excellent | Poor to Excellent (5 segments) |
| Color | F · Colorless | D to K (8 segments) |
| Clarity | VS1 | FL to SI2 (8 segments) |
| Carat | 1.52 ct | 7.43 – 7.46 × 4.60 mm · L/W 1.00 |

4. **Measurements:** total depth 61.8% · table 57% · crown angle 34.5° · pavilion angle 40.8° · polish Excellent · symmetry Excellent · certificate `[REPORT NO.]`.
5. **Side profile:** shows table, crown, girdle and pavilion with pins 1–5.
6. **Light return (simulated):** Brilliance, Fire and Scintillation bars. These are illustrative, not measured values.
7. **Action buttons:** Compare with another stone · View certificate · **Place on ring setting** (primary), with a ray-pointer dot from the controller hovering over it.

> The sample numbers are consistent with each other: a 7.45 mm diameter × 61.8% depth ≈ 4.60 mm.

---

## 3. Screen 2: Diamond Shape Selector (9 Shapes)

A 3 × 3 grid of cards, one shape per card. Each shape is drawn as a top-view vector with its own outline, table and facet lines.

| # | Shape | Thai name | Cutting style | Typical L/W ratio | Character |
|---|---|---|---|---|---|
| 1 | Round | กลม | Brilliant | 1.00 | Maximum sparkle, the most popular shape |
| 2 | Princess | เจ้าหญิง | Modified brilliant | 1.00 | Square with sharp corners |
| 3 | Emerald | เอมเมอรัลด์ | Step cut | 1.30 – 1.50 | Stepped facets, shows clarity clearly |
| 4 | Asscher | แอสเชอร์ | Step cut | 1.00 | Square with cut corners, deep stepped look |
| 5 | Cushion | คุชชั่น | Modified brilliant | 1.00 – 1.10 | Rounded corners, soft look |
| 6 | Oval | วงรี | Brilliant | 1.30 – 1.50 | Elongated, stands out on the finger |
| 7 | Pear | หยดน้ำ | Brilliant | 1.45 – 1.75 | One pointed end, one rounded end |
| 8 | Marquise | มาร์คีส์ | Brilliant | 1.75 – 2.15 | Boat shape with two pointed ends |
| 9 | Heart | หัวใจ | Brilliant | 1.00 | Heart shape with a central cleft |

- The currently selected shape (Round) has a glowing blue border and a "Currently selected" button.
- Other shapes have a "View this shape" button.
- The ratio ranges are commonly used ranges; treat them as sample data.
- Radiant is not among the nine; it can be swapped in for any of them.

**About real photos:** the artboard uses vector illustrations, not photographs. If you have your own diamond photos, upload them and they can replace the illustration in each card's circle.

---

## 4. Design System

### 4.1 Color

| Role | Value |
|---|---|
| Scene background | Gradient from `#1B2A44` to `#0B1222` and `#05080F` |
| Glass panel | `rgba(14,21,36,.86)`, border `rgba(170,200,240,.3)` |
| Accent (ice blue) | `#8FD3FF` |
| Primary button | Fill `#1D6FB8`, border `#8FD3FF` |
| Girdle highlight (ice blue, a Cut part) | `#8FD3FF` |
| Inclusion (amber) | `#F2B54A` |
| All text | `#FFFFFF` |

One color, one meaning across the shop ([ADR-0043](../adr/0043-loupe-view-halo-ring-depth-stages-facing-arc.md)): ice blue marks Cut parts (the Girdle included) and amber marks Inclusions, so neither is used for anything else.

All text was set to white as requested. The primary button therefore uses a deeper blue (`#1D6FB8`) so its white label stays readable. Reference pins are dark circles with a white ring so they do not blend into the pale stone.

### 4.2 Typography

| Use | Typeface | Size / weight |
|---|---|---|
| Panel text | Inter (English), Noto Sans Thai (Thai) | 400 / 500 / 600 |
| Headings in English version | Space Grotesk | 600 |
| Selector title | Noto Sans Thai | 36 px / 600 |
| Stone title in panel | Space Grotesk / Noto Sans Thai | 34 px (32 px Thai) / 600 |
| Shape name in cards | Noto Sans Thai | 24 px / 600 |
| Body text | Inter / Noto Sans Thai | 13 – 15 px |

Thai text uses a line-height of at least 1.35 so vowels and tone marks do not collide, and no uppercase or letter-spacing is applied to Thai.

### 4.3 Touch Targets

- Tool dock buttons: 56 px.
- Tabs and standard buttons: at least 44 px tall.
- Primary button: 56 px tall.

---

## 5. Accessibility and Legibility

- White text on the dark panel gives high contrast.
- All buttons are real buttons; icon-only buttons have an `aria-label`.
- Meaningful SVGs have an `aria-label`; decorative ones are hidden from screen readers.
- Items that must be told apart, such as the highlighted segment on a scale, differ by brightness and glow, not by color alone.

---

## 6. Assumptions and Open Items

- Diamond data and ratio ranges are samples. Price, stock number and certificate number are placeholders.
- Light return values are simulated.
- Thai text is the designer's own translation; store staff should check terms such as ความสะอาด (clarity) and ประกายรุ้ง (fire).
- The artboards have not been visually checked after the last edits. The pin label cards are 150 px wide, and long Thai phrases may wrap to three lines.
- Not yet designed: the 4Cs / Proportions / Certificate / Compare tabs, the cross-section view, the loupe view with inclusion map, and a hand-tracking pinch-to-select state.

## 7. Suggested Next Steps

1. Choose which tab to design next.
2. Upload real diamond photos to replace the illustrations.
3. Build an English version of the shape selector.
4. Have store staff review the Thai terminology.
