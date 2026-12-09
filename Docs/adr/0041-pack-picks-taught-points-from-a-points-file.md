---
status: accepted
---

# Pack: the Bridge picks Gem Pieces and a Bow Rod from taught points in a CSV file

Amended (grill, 2026-12-08, [#518](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/518)): **`pack` no longer uses one Transit Z.** With the real Gem Tray and Drop Point no single height works: the far tray corner, 442 mm from the base, allows about 21 mm under the Reach Ceiling, while the Drop Point is taught at z +138, so its hover would pass Z_MAX. The tray and the Drop Point cannot move, so the way `pack` travels changes:

- **Picks stay vertical.** A gem is reached straight down into its hole and lifted straight back up to its **lift height** (the hover, 50 mm above it, is the lowest that may be), at its taught R. Two edge cases are accepted: where a gem's lift height is below Travel Height (the Reach Ceiling refuses anything higher there), the carrying Planned Path starts from the lift height; where the Drop Point is lower than a gem's hover, the lift height is the hover (never below it), above Travel Height.
- **Between points the arm takes Planned Paths** ([ADR-0040](0040-planned-path-over-the-workspace-map.md)) at **Travel Height**, the Drop Point's own taught z (no setting; `--transit-z` is removed from the Bridge, the grid sweep keeps its own), with a clearance over the Floor Surface: **30 mm while it carries a gem** (the gem hangs below the tip), **10 mm when empty**. **Go up first, slide only high** (amended after the first real-arm run, 2026-12-08: the low carrying path slid the gem into the tray's posts, which the map holds only as a surface). After the pick the gem goes **straight up** from its hole to its **lift height**: the highest z straight above the hole that passes the pack checks (Workspace Map with the Reach Ceiling and its margin, Z_MAX, R, the solver), at most Travel Height and never under the 50 mm hover. The empty arm arrives the same way in reverse: at Travel Height above the hole, straight down to the lift height and into the hole.
- **No hover over the Drop Point.** The carrying path goes straight to the Drop Point itself and leaves it the same way; the drop is no longer vertical.
- **Pulled-in point.** A gem farther from the base than the Drop Point is reached and left through a point on its own angle at the Drop Point's distance: empty, the Planned Path goes to that point at Travel Height, straight down to the gem's lift height, straight out above the hole (push-out, 10 mm clearance) and down into it; carrying, straight up to the lift height, straight back in (pull-in, 30 mm), straight up to Travel Height, then the Planned Path to the Drop Point. A path that swings round the base while stretched out would otherwise leave the Reach Edge, and the far corner of the tray cannot reach Travel Height under the Reach Ceiling.
- **R:** every point is reached at exactly its taught R; along a path R turns linearly, so the arm arrives already lined up over the bag.
- **Checked whole before any motion**, as before: every point, hover, vertical leg, climb, descent, push-out, pull-in and Planned Path leg of the run, against the Workspace Map, Reach Edge, Reach Ceiling, Z_MAX and the arm's own solver. One failure refuses the run, naming the row and the leg. Nothing is clamped.
- **Bows (#456) follow the same rule** with a 50 mm carrying clearance (the bow is about 30 mm tall); the Bow Standby to Bow Point line, the hook and the line back out stay straight at the Bow Point's R.
- **Consequence:** the carrying path clears what the map knows. A Gift Bag that was not on the conveyor when the map was recorded is not in it: record its rim into the map, or keep the Drop Point high enough above it.

The bullets below that mention Transit Z, the hover over the Drop Point and "every drop is vertical" are replaced by this amendment.

Amended (grill for [#456](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/456), 2026-12-08, after a real-arm bow test on the new bow display): **the bow is carried like a gem.**

- **Suction:** the arm sucks for the **bow suck wait** (a Bridge setting, default 1000 ms; gems keep their 750 ms), then turns the pump off and the vacuum holds the Bow Rod, as it holds a gem. It blows at the Rod Bin. Suction does not stay on from the pick to the Rod Bin.
- **Rod Bin:** the arm blows at the taught Rod Bin point itself, like the Drop Point, not from a hover above it. Teach the point high enough for the rod to fall in.
- **Bow wait:** the 500 ms wait at the Bow Point stays, as a Bridge setting.
- **Clearance:** the Planned Paths to Bow Standby and to the Rod Bin keep 50 mm over the Floor Surface. The straight lines Bow Standby ⇄ Bow Point get no extra clearance, like a gem's descent into its hole: they end at the magnet on the Gift Bag, whose stand the map holds about 36 mm under the Bow Point, so 50 mm could never hold there. They are still checked against the map, Reach Edge, Reach Ceiling, Z_MAX and the solver.
- **Unflown hovers:** like the Drop Point, the Rod Bin, Bow Standby and Bow Point rows get no 50 mm hover check, because the arm never flies those hovers. Each point, and every leg actually flown, is still checked.
- **Rod sideways reach:** there is no separate check of the ~55 mm rod's sideways reach. The 50 mm carrying clearance covers it, and the real-arm runs of 2026-12-08 met nothing. If the bow display gains tall posts, record them into the map.
- **Bow Spots:** the new display has 3; `pack` takes the lowest-numbered full one and assumes no count. The `bow` field may also name one Bow Spot, by id or name, the way gems are named: `pack` then takes exactly that spot, and refuses the run if it is empty or unknown.
- **Pick height:** driving to the exact height taught by hand put the arm into an error state (it pressed into the bow), so the bow rows in the Points File are taught z + 1.5 mm. This is data, not a `pack` offset.

The suction bullet below ("Suction stays on from picking up the Bow Rod until the Rod Bin") and the Rod Bin hover are replaced by this amendment.

Amends [ADR-0016](0016-mg400-io-runs-conveyor-uno-only-bag-closer.md) (no UNO) and [ADR-0005](0005-paper-gift-bag.md) (the arm adds a Bow; the ribbon stays a hand step), answering [Q-01 #15](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/15) again.

The real Gem Stock (2026-12-06) is a **Gem Tray** with 12 **Tray Holes**, one Gem Piece in each. Four **Bow Spots** each hold a **Bow Rod**: a rod with a rabbit bow held on it by a magnet. A magnet on the Gift Bag pulls the Bow off the rod, and the empty rod goes into the **Rod Bin**. The arm must lift each piece straight up 5 cm before moving sideways, and drop it at the same point every time.

Decided:

- **`pack` is a Bridge command**, next to `move_path` and Preset Actions ([ADR-0024](0024-robot-panel-presets-and-robot-status.md), [ADR-0038](0038-move-path-runs-a-checked-row-without-stopping.md)). It gets Stop and Resume, the Workspace Map checks, Robot Status and the one link to the MG400 for free. It runs only when a Preset could, at its own speed cap (amended 2026-12-09, demo day: 50 % for every gem and the bow, `PACK_MAX_SPEED_PCT`; it was the Preset's 30 %, which made a whole pack too slow to show. Presets stay at 30 %. This loosens a speed limit: a gem or bow is carried with the pump off, held by vacuum only, so a faster carry can drop it, and the cap is checked on the real arm with a person at the E-stop), with the same pump interlock (suck and blow are never on together). A refused `pack` or `refill` shows its reason in Robot Status.
- **One `pack` is the arm's part of one Packing Sequence.** It takes a list of Tray Holes, by id or name. For each one, the arm picks the piece and drops it at the **Drop Point**. Then it picks the next full Bow Rod, moves it to **Bow Standby**, then in a straight line into the **Bow Point**, waits for the magnet, and comes straight back out to Bow Standby. It releases the rod over the Rod Bin and goes Home. `"bow": false` in the message skips the bow, for tests.
- **Every pick and every drop is vertical.** The arm hovers 50 mm above the point, goes straight down, and goes straight back up 50 mm. Between points it rises further to one **Transit Z** (a Bridge setting), travels, then comes straight down. The Rod Bin is the exception: the arm blows from the hover, without going down. The legs at Transit Z run as Planned Paths ([ADR-0040](0040-planned-path-over-the-workspace-map.md)) and may lift over a raised Floor Surface. The vertical legs and the Bow Standby to Bow Point line must stay straight, so `pack` refuses the run if the Floor Surface plus its clearance is above any of them.
- **Suction:** suck and wait 300 ms before lifting. At the Drop Point, blow for 300 ms and then turn the pump off. Suction stays on from picking up the Bow Rod until the Rod Bin, through a 500 ms wait at the Bow Point. These timings are Bridge settings.
- **The points live in a CSV file on the Robot PC that people can edit**: `kind,id,name,x,y,z,r,full`, where kind is `gem`, `bow`, `drop`, `standby`, `bowpoint` or `bin`. You rename and renumber in Excel or Notepad. The file is read again at the start of every `pack` and checked whole before any motion: ids and names are unique within a kind, no name is all digits (so it can't be mistaken for an id), every point it uses is present, and every point, hover and Transit Z leg is inside the Workspace Map, the Reach Edge and the Reach Ceiling. One bad row refuses the run. Nothing is clamped, as with Presets.
- **The file tracks which spots are full.** A Tray Hole or Bow Spot is marked empty as soon as the arm lifts from it, whether or not the piece came up, because the Suction Cup cannot sense a miss ([Q-15 #360](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/360)). `pack` refuses before any motion when it names an empty hole, or needs a bow and none is full. A `refill` command marks every spot full again. After Stop or an error nothing resumes; people fix the file.
- **Points are taught by hand with the Workspace Map recorder's method** ([ADR-0034](0034-measured-workspace-map-replaces-estimated-clamps.md)). D turns drag on and off. Space marks the current pose: 5 readings, kept only when they agree within 0.5 mm, and the mean is saved with its R. The order is guided: gems 1–12, bows 1–4, Drop Point, Bow Standby, Bow Point, Rod Bin. B goes back, S skips, and one point can be taught again alone. The file is saved after every mark, and teaching again keeps the point's name and `full`.
- **Robot Status shows `pack` progress** (gem n of m, bow, rod), so the Storefront can show it later.
- **The Gift Bag is closed by the conveyor carrying it through a squeezer.** The UNO is no longer used.

## Considered Options

- **Preset Actions for each hole:** 12 + 4 Presets with copied hover and Transit Z steps, no full/empty tracking, and no way to run a whole Order.
- **A separate script:** it would fight the Bridge for the MG400 link and would have no Stop latch.
- **Straight from hover to hover, with no Transit Z:** faster, but the piece or the arm could clip the bag rim.

## Consequences

- The game's Stock Slots and Stock Count stay as they are. Linking an Order's Cut + Color to Tray Holes waits for [Q-02 #75](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/75).
- The conveyor, the Bag Sensor and the squeezer are a separate spec. `pack` assumes a bag already stands in front of the arm.
- The UNO is no longer needed for the product. Removing the `UNO/` folder and its Role is separate work.
- A Tray Hole marked empty after a missed pick needs a person to set `full` back.
- `pack` refuses a taught point below the Floor Surface. If the Gem Tray or the bag stand was recorded into the Workspace Map higher than a pick point, record that area again before teaching.
