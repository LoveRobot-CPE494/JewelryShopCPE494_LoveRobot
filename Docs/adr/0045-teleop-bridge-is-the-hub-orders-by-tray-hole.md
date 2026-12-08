---
status: accepted
---

# The Teleop Bridge is the Hub: Orders arrive as Tray Holes over its UDP link and pack themselves

Decided (grill, 2026-12-09), answering [Q-02 #75](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/75). A paid Order must become a packed Gift Bag with a Bow on it, closed by the conveyor. Every part of that already lives in the Teleop Bridge: `pack` ([ADR-0041](0041-pack-picks-taught-points-from-a-points-file.md)), the conveyor on DO2, Stop, Robot Status and the only link to the MG400. So the Bridge plays the Hub. There is no separate Hub program.

Amends [ADR-0001](0001-pc-orchestrator-hub.md) and [ADR-0027](0027-three-pcs-quest-staff-robot.md) (the Hub is the Teleop Bridge; Orders go over UDP 9000, not WebSocket/MQTT). Supersedes [ADR-0011](0011-staff-entered-stock-count.md) (the Stock Count is no longer entered by people). Drops the Bag Sensor from [ADR-0016](0016-mg400-io-runs-conveyor-uno-only-bag-closer.md)/[ADR-0027](0027-three-pcs-quest-staff-robot.md).

Decided:

- **The Order message.** The Storefront sends `{"type": "order", "order_id": …, "gems": [3, 7, …]}` to the Robot Address on UDP 9000. `gems` are Tray Hole ids. The Quest resends until it sees the answer for its `order_id` in Robot Status (UDP 9001). If no answer arrives within 5 s, Checkout shows the ADR-0012 decline ("terminal offline"). The Bridge answers a repeated `order_id` with its first answer and never packs it twice.
- **The Storefront maps Gem to Tray Hole.** Each Gem (Cut + Color) in the catalog lists one or more Tray Hole ids. An Order line takes the first of its holes that is still full. The Bridge knows nothing about Cut or Color. People fill in the pairing later, once the real Cuts and Colors are settled.
- **One Order is one Packing Sequence**: one `pack` with every hole of the Order and its Bow, then the conveyor for the **Exit Time** (a Bridge setting, 10 s until measured, under the 30 s conveyor cap). This carries the Gift Bag through the Bag Closer to the end of the conveyor. A person sets each Gift Bag, ribbon already on, at a marked spot under the Drop Point before the Order. A person takes the bag off at the end. Nothing senses the bag: the Bridge trusts that it is there.
- **Accepted means the arm is about to move.** The Bridge accepts an Order only when it is idle (nothing running, not Engaged, Stop not latched), every hole named is full, and `pack`'s whole-run check passes. Otherwise it declines with the reason. There is no queue. On accept, packing starts at once with no button pressed. Stop on the Robot Panel stays available throughout.
- **Robot Status carries the Order and the holes**: `order: {id, state, reason}` with state `packing`, `closing` (the conveyor is running), `done` or `failed`, and `holes: {id: full}` for every Tray Hole.
- **The Stock Count comes from the holes.** In the Storefront, a Gem's Stock Count is the number of its Tray Holes that Robot Status reports full. A Gem with no hole has a Stock Count of 0. Until the first Robot Status arrives, the Storefront uses the catalog's stored number, so it can still be demoed alone. `refill` restores the count.
- **A failure after Approved is the Staff's to fix.** A missed pick, Stop, or an error leaves `state: failed` with a reason. Nothing resumes on its own ([ADR-0041](0041-pack-picks-taught-points-from-a-points-file.md)). The Customer's side does not change. Showing packing progress in the Storefront is left to a later spec.

## Amendment (grill, 2026-12-09): the Points File pairs Gems with Tray Holes

The real Gem Pieces are now settled: Round and Emerald, each in Red, Blue and Green, two of each in the 12 Tray Holes. The reason for keeping Cut and Color out of the Points File is gone. The team also cannot rely on remembering which hole holds which piece, so the pairing must be editable without building a new APK.

- **The Points File names each hole's Gem.** The `name` column of each `gem` row holds its Cut and Color, such as `Round Red` or `Emerald Blue`. People fix a wrong pairing by editing the file and restarting the Bridge.
- **Robot Status carries each hole's Gem** next to its `full` flag. The Storefront builds the Gem-to-Tray-Hole pairing from it. Until the first Robot Status arrives, it falls back to the catalog's own Tray Hole ids.
- **The Order still sends Tray Hole ids**, and the Bridge still knows nothing about Cut or Color beyond passing the names on. `pack` is unchanged.
- **The Display Case shows nine Gem Models of the six real Gems** (three Gems twice), meeting the brief's "9 pieces, mixed Round and Emerald" while every Gem the Customer can buy has Gem Pieces (brief 5b). The case of nine different Gems stays in the Storefront switched off, as the Backup Display Case.
- **The Customer sees the Stock Count** as an "In stock" line in the Gem Details Panel, not over each Gem Model, since two Gem Models of one Gem would each show the shared count.

Rejected: sending Cut + Color in the Order (more protocol change on demo day), and keeping the pairing only in the catalog assets (every fix needs a new APK).

## Considered Options

- **A separate Hub program (ADR-0001's picture):** it would fight the Bridge for the one MG400 link and duplicate Stop and Robot Status.
- **Cut and Color columns in the Points File, with the Order sending Cut + Color:** this keeps one table on the Robot PC. It was rejected for now because the real Cuts and Colors are not settled. Sending hole ids lets `pack` take the Order unchanged.
- **Keep the Staff-entered Stock Count (ADR-0011):** that ADR rejected Hub-tracked stock because of the extra protocol and reset step it would need. The Points File's `full` flags and `refill` now exist anyway, and a typed-in count would drift away from them.
- **Bring the bag in on the conveyor and stop it at the Bag Sensor:** there is no working sensor, so a person places the bag instead.

## Consequences

- `LocalOrderSubmitter` stays as the stand-in when there is no Robot PC. A UDP Order submitter replaces it in the Storefront.
- Robot Status still goes to whoever sent last. The Storefront must keep sending so that it receives the answer and the holes.
- If the bag is missing or out of place, the gems fall onto the conveyor. The marked spot is the only guard.
- The real-arm run is a human task (Robot pen): pair Gems to holes, measure the Exit Time, then buy from the Quest and follow the bag off the end of the conveyor.
