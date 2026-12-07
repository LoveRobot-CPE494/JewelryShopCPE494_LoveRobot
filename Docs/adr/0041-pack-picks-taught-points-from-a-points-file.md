---
status: accepted
---

# Pack: the Bridge picks Gem Pieces and a Bow Rod from taught points in a CSV file

Amends [ADR-0016](0016-mg400-io-runs-conveyor-uno-only-bag-closer.md) (no UNO) and [ADR-0005](0005-paper-gift-bag.md) (the arm adds a Bow; the ribbon stays a hand step), answering [Q-01 #15](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/15) again.

The real Gem Stock (2026-12-06) is a **Gem Tray** with 12 **Tray Holes**, one Gem Piece in each. Four **Bow Spots** each hold a **Bow Rod**: a rod with a rabbit bow held on it by a magnet. A magnet on the Gift Bag pulls the Bow off the rod, and the empty rod goes into the **Rod Bin**. The arm must lift each piece straight up 5 cm before moving sideways, and drop it at the same point every time.

Decided:

- **`pack` is a Bridge command**, next to `move_path` and Preset Actions ([ADR-0024](0024-robot-panel-presets-and-robot-status.md), [ADR-0038](0038-move-path-runs-a-checked-row-without-stopping.md)). It gets Stop and Resume, the Workspace Map checks, Robot Status and the one link to the MG400 for free. It runs only when a Preset could, at the same 30 % speed cap, with the same pump interlock (suck and blow are never on together). A refused `pack` or `refill` shows its reason in Robot Status.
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
