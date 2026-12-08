# JewelryShop

A virtual jewelry store on Meta Quest 3, paired with an automated gift-packing station (MG400 + conveyor), per the CPE494 brief.

## Language

### Storefront

**Storefront**:
The jewelry store in the virtual world where a Customer browses and buys through Meta Quest 3
_Avoid_: AR shop, shop scene, AR storefront

**Controller**:
The Quest 3's hand controllers, left and right (the team first thought it had only a right one), used as the "hands" of the Customer. The right Controller is also the Maintenance Operator's hand that drives the arm in Teleop; the left plays no part in driving the arm, but opens the Robot Panel in AR Mode and marks points for the Room Map ([ADR-0021](Docs/adr/0021-two-controllers-in-the-storefront.md), [ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md), [ADR-0035](Docs/adr/0035-controller-room-map-for-layout-planning.md))
_Avoid_: gripper (that word means the arm's end effector, see Suction Cup), joystick, hand

**Customer**:
The person who wears the Quest into the Storefront to browse and buy Gems
_Avoid_: buyer, user

**Gem**:
One gem, identified by its Cut and Color
_Avoid_: jewel, jewelry, stone, item

**Cut**:
The shape of a Gem. There are only two: Round and Emerald
_Avoid_: shape, type

**Color**:
The color of a Gem. The colors that really exist depend on the Gem Pieces available: Red, Blue and Green, in both Cuts (grill 2026-12-09)
_Avoid_: colour, variant

**Display Case**:
The case in the Storefront holding nine Gem Models of mixed Cut and Color for the Customer to pick up and examine. The nine show the six Gems that have Gem Pieces, so three Gems appear twice ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md), amended 2026-12-09). The older case of nine different Gems is kept switched off as the **Backup Display Case**
_Avoid_: showcase, shelf

**Backup Display Case**:
The earlier Display Case of nine different Gems, five of them with no Gem Pieces, kept switched off in the Storefront so the team can bring it back in an emergency. Its Gems with no Tray Hole show Sold out
_Avoid_: old case, 9-gem case

**Gem Model**:
The 3D model of a Gem in the Display Case. It is a catalog entry: buying it does not remove it from the case. Two Gem Models of the same Gem share one Price and one Stock Count
_Avoid_: virtual gem, 3D gem, display item

**Order**:
The list of Gems (each with its Cut + Color, repeats allowed) that a Customer pays for in one payment. Every Gem in an Order goes into the same Gift Bag
_Avoid_: purchase, cart

**Order Tray**:
The tray on the Checkout Counter that holds the Gems the Customer has added to the Order
_Avoid_: basket, cart, drop zone

**Order Panel**:
The panel that shows the Order: each Gem with its Price, and the total. The Customer's Order Panel floats above the Order Tray; the Staff Console has a read-only one
_Avoid_: order screen, order display, cart panel

**Gem Details**:
The catalog facts of one Cut + Color, such as its name, carat and clarity, shown to the Customer
_Avoid_: gem info, spec sheet, stats

**Gem Details Panel**:
The floating panel beside the held Gem Model that shows its Gem Details
_Avoid_: info card, card (that is the Payment Card), popup, tooltip

**Viewing Zone**:
The space in front of and beside the Customer's head where raising a held Gem Model opens the Gem Details Panel. Once open, the panel stays open as the Customer turns their head while the Gem Model is still nearby
_Avoid_: hitbox, trigger, look zone

**Grade Tag**:
The label pinned over the Gem's step on a grade scale in the Gem Details Panel
_Avoid_: badge, tooltip, marker

**Grade Sentence**:
The plain-words line for a grade in the Gem Details Panel, taken from a fixed table keyed by grade
_Avoid_: description, caption

**Clarity**:
How free a Gem is of Inclusions, as a catalog grade such as VS1 or Eye-clean
_Avoid_: purity, cleanliness

**Color Grade**:
How close to colorless a diamond is, from D (colorless) to Z (Thai: น้ำเพชร). Only the Diamond (the Clear Round Gem) has one; it is not the Color that identifies a Gem
_Avoid_: water, color (that is the Gem's identity)

**Cut Grade**:
How well a round diamond is cut, such as Excellent. Only the Diamond has one; it is not the Cut that identifies a Gem
_Avoid_: cut quality, cut (that is the Gem's identity)

**Inclusion**:
A natural mark inside a Gem, such as a pinpoint or needle, visible in the Loupe View
_Avoid_: flaw, defect, blemish (that is on the surface)

**Loupe View**:
The enlarged copy of the held Gem Model, with its Inclusions, shown inside the Loupe's lens while the Loupe is held up to the Gem Model, with its Callouts. See [ADR-0029](Docs/adr/0029-loupe-view-enlarged-gem-with-generated-inclusions.md), [ADR-0032](Docs/adr/0032-hand-held-loupe-in-the-loupe-pocket.md), [ADR-0043](Docs/adr/0043-loupe-view-halo-ring-depth-stages-facing-arc.md)
_Avoid_: magnifier, zoom, 10x view

**Callout**:
A label in the Loupe View naming one Cut part or one Inclusion kind, with a line to a real point on the copy
_Avoid_: tooltip, annotation, tag

**Halo Ring**:
The ring just outside the Loupe View's copy or the Loupe's rim, whichever is bigger, on which every Callout label sits. See [ADR-0043](Docs/adr/0043-loupe-view-halo-ring-depth-stages-facing-arc.md)
_Avoid_: label circle, orbit

**Depth Stage**:
How much the Loupe View labels, set by how far the held Gem Model is behind the lens: Far (legend only), Middle (Cut parts), Close (Callouts inside the Facing Arc)
_Avoid_: zoom level, LOD

**Facing Arc**:
The part of the Halo Ring on the side of the Gem facing the eye; in the Close Depth Stage only Callouts there are labelled, and the rest show as diamonds on it
_Avoid_: front sector, view cone

**Loupe**:
The jeweler's small hand-held tool for seeing a Gem enlarged, carried by the Customer in the Loupe Pocket
_Avoid_: magnifier, magnifying glass, lens

**Loupe Pocket**:
The Customer's left shirt pocket, where the Loupe rides
_Avoid_: holster, tool slot

**Card Pocket**:
The Customer's right hip pocket, where the Payment Card rides until it is taken out
_Avoid_: wallet, holster, card slot

**Certificate**:
The shop's own, tongue-in-cheek grading document for one Gem, which the Staff present to the Customer. It names no real laboratory
_Avoid_: grading report, GIA report, grading card

**Checkout**:
The step where the Customer pays for an Order by tapping the Payment Card on the Card Terminal. It is approved only once the Hub has accepted the Order
_Avoid_: payment, paying

**Checkout Counter**:
The spot in the Storefront where the Checkout takes place
_Avoid_: payment area, cashier

**Price**:
The fixed amount in baht of one Gem of a given Cut + Color. An Order's total is the sum of the Prices of its Gems
_Avoid_: cost, value

**Payment Card**:
The virtual card the Customer carries in the Card Pocket and taps on the Card Terminal to pay. It is never declined for its amount
_Avoid_: credit card, card (alone), wallet

**Card Terminal**:
The virtual device on the Checkout Counter that shows the Order's total and takes the tap of the Payment Card
_Avoid_: POS, reader, payment machine, EDC

**Receipt**:
The paper slip the Card Terminal prints after an approved Checkout, which the Customer takes and can read. It lists the Order's Gems, their Prices and its total
_Avoid_: bill, invoice, slip

**Customer's Belongings**:
The things the Customer carries: the Loupe, the Payment Card and the Receipts, each in its own pocket, and the Gift Bags. A belonging held in one hand cannot be taken by the other hand ([ADR-0044](Docs/adr/0044-customers-belongings-receipt-pocket-belongings-menu.md))
_Avoid_: inventory (the robot's storage is the Gem Stock), items, Pack (that is the Teleop Bridge command)

**Receipt Pocket**:
The Customer's right shirt pocket, where the Receipts ride, newest on top
_Avoid_: receipt slot, wallet

**Belongings Menu**:
The radial menu at the left Controller in Game Mode, labelled "Bag", from which the Customer takes any of the Customer's Belongings into a free hand
_Avoid_: inventory, backpack, Pack

**Gift Bag Contents Panel**:
The floating panel beside a held virtual Gift Bag that names each Gem inside with its Gem Details and Price
_Avoid_: bag info, contents list

**Staff**:
The real person who serves the Customer live from the Staff Console, appearing in the Storefront as the Staff Avatar. Does not control the robot arm
_Avoid_: salesperson, employee (ambiguous with Maintenance Operator)

**Staff Avatar**:
The 3D figure in the Storefront that the Staff speaks and acts through
_Avoid_: NPC, bot, character

**Staff Console**:
The Staff's workstation outside the Storefront, on the Staff PC, from which they serve a Customer live
_Avoid_: staff app, admin panel, dashboard

**Console Panel**:
A Staff Console panel the Staff can hide or show on its own: the Header, the Order Panel or the Operator Panel
_Avoid_: HUD, window, menu

**Call Panel**:
The Staff Console area with the Staff Call status, Answer and Hang Up. Not a Console Panel: it hides only together with everything else
_Avoid_: phone panel, call popup

**Idle Lock**:
A Staff Console toggle (key 7, OFF at every start) that keeps the Staff Avatar in the plain standing pose instead of playing random Standby fidgets
_Avoid_: freeze, pause pose

**Expression**:
A facial look (a VRM preset such as happy, relaxed or sad) the Staff Avatar shows with each gesture, then holds briefly and fades. Without a gesture it keeps a light smile, and the same driver blinks on its own in every state. See [ADR-0019](Docs/adr/0019-staff-avatar-gesture-expressions.md)
_Avoid_: emote, face animation, blendshape (that is the mesh mechanism, not the term)

**Look-At**:
A Staff Console toggle (key 8, OFF by default, remembered between runs) that makes the Staff Avatar's head and eyes follow a target within fixed angle limits. See [ADR-0020](Docs/adr/0020-staff-avatar-look-at.md)
_Avoid_: gaze, head tracking

**Focus**:
A Staff Console toggle (key F, OFF at every start) that aims at a nearby Customer Avatar or an Interest Target. It operates independently of key 8. See [ADR-0020](Docs/adr/0020-staff-avatar-look-at.md)
_Avoid_: lock-on, glance

**Object Look**:
A Staff Console toggle (key E, OFF at every start) that lets Focus aim at an Interest Target as well as the Customer Avatar. When OFF, Focus aims only at the Customer Avatar. See [ADR-0020](Docs/adr/0020-staff-avatar-look-at.md)
_Avoid_: object focus, look at objects

**Reset Look**:
A Staff Console one-shot command (key R) that steps the Staff Avatar back toward the Staff Console camera heading. The same turn plays after a gesture. See [ADR-0020](Docs/adr/0020-staff-avatar-look-at.md)
_Avoid_: recenter, reset pose

**Interest Target**:
An object Focus can aim at. Assign it in the Inspector or aim the camera at a collidable surface and press F. See [ADR-0020](Docs/adr/0020-staff-avatar-look-at.md)
_Avoid_: look target, aim point

**Staff Config**:
A data-only ScriptableObject asset holding the Staff Console's tuning values (movement or camera), with plain-C# validation in the Core assembly. See [ADR-0018](Docs/adr/0018-staff-config-data-only-scriptable-objects.md)
_Avoid_: settings file, event channel

**Camera View**:
How the Staff Console camera sits on the Staff Avatar: Third-Person View, First-Person View, Left Shoulder View or Right Shoulder View. The Camera cut key (V) cycles them in that order and the Staff Console starts in Third-Person View. See [ADR-0018](Docs/adr/0018-staff-config-data-only-scriptable-objects.md)
_Avoid_: camera mode, camera angle

**Shoulder View**:
A Camera View behind one side of the Staff Avatar, level at zero pitch, following the camera heading and orbiting the eye pivot with the mouse. The Staff Config sets its side, back and height distances, the same for both sides. See [ADR-0018](Docs/adr/0018-staff-config-data-only-scriptable-objects.md)
_Avoid_: over-the-shoulder camera

**Shortcut Config**:
The one Input System asset that defines every key, mouse input and Controller button in every scene, with one action map per scene, plus the copied XRI maps and one for the Controller model. Each action has a keyboard or mouse binding, and an XR binding when it is used in the headset. See [ADR-0028](Docs/adr/0028-single-shortcut-config.md)
_Avoid_: keymap, hotkeys file, key bindings

**Staff Rest Area**:
The staff area outside the shop, behind the Staff Door, where the Staff Avatar waits while no Staff Call is being served. She starts there, and returns there after Hang Up, Seated on the Rest Seat. Marked in the Staff Console scene by the `Cheryll Room Point` object. See [ADR-0022](Docs/adr/0022-cheryll-exists-from-link-connect.md)
_Avoid_: Staff Room, back office, backstage

**Rest Seat**:
The wooden bench under the pergola in the Staff Rest Area, where the Staff Avatar sits to rest
_Avoid_: chair, bench (alone), spawn seat

**Seated**:
The state in which the Staff Avatar sits on the Rest Seat, the only place she sits (sitting on the floor was dropped). Any movement, a jump, a Bow or Answer makes her stand up first; a ringing Staff Call alone does not
_Avoid_: sitting mode, rest mode, Floor Sit

**Seated Skirt Lock**:
The one captured shape the Staff Avatar's skirt holds while Seated, draped over her lap, so every sit looks the same. It is stored in the Skirt Config and re-captured in Play Mode from the Jump Skirt's context menu
_Avoid_: frozen skirt, baked skirt

**Staff Door**:
The real door at the back of the shop, between the Storefront and the Staff Rest Area. It opens by itself for the Staff Avatar and closes again behind her
_Avoid_: back door

**Serving Spot**:
The fixed spot in the Storefront, just inside the Staff Door, where Answer sends the Staff Avatar. She runs there on her own, stays put if she is already in the Storefront, and warps there only when no route exists
_Avoid_: Staff Door (for the spot), spawn point

**Front Door**:
The glass door between the Storefront and the Street. It opens by itself for the Customer or the Staff Avatar and closes again behind them
_Avoid_: entrance, main door

**Street**:
The one block of road outside the Front Door, where the Customer and the Staff Avatar may walk freely
_Avoid_: outside, city, exterior

**Decor**:
Everything in the Storefront, the Staff Rest Area and the Street that is only there to look at and is never picked up. Decorative jewelry is never a Gem Model and stays out of the Customer's reach, except the two shelf crystals, which are only never grabbable
_Avoid_: props, decoration

**Customer Avatar**:
The 3D figure that stands in for the Customer on the Staff Console, seen only by the Staff
_Avoid_: player model, buyer avatar

**Staff Call**:
A Customer's request for the Staff to come and serve them live in the Storefront
_Avoid_: call button, help

**Host Address**:
The LAN address of the Staff PC that the Quest's Staff Link connects to, typed in the headset or found by Host Discovery. Teleop uses the Robot Address instead. See [ADR-0023](Docs/adr/0023-lan-host-address-and-udp-discovery.md)
_Avoid_: server IP, PC IP

**Host Discovery**:
The UDP broadcast in the LAN that lets the Quest find the Host Address (from the Staff Console) and the Robot Address (from the Robot PC) without typing them. Each beacon carries its role, `staff` or `robot`. See [ADR-0023](Docs/adr/0023-lan-host-address-and-udp-discovery.md)
_Avoid_: auto IP, pairing

**Quest PC**:
The PC the Meta Quest 3 is tethered to over Quest Link, home of the Storefront; a client of the Staff Link ([ADR-0027](Docs/adr/0027-three-pcs-quest-staff-robot.md))
_Avoid_: Host PC, headset PC, PC1

**Quest Link**:
Meta's USB-C or Air Link connection that runs the Storefront on the Quest PC and streams it to the headset; the demo mode ([ADR-0027](Docs/adr/0027-three-pcs-quest-staff-robot.md), [LAN_SETUP](Docs/lan/LAN_SETUP.md))
_Avoid_: tether, Link cable

**Staff PC**:
The PC home of the Staff Console and host of the Staff Link; its address is the Host Address ([ADR-0027](Docs/adr/0027-three-pcs-quest-staff-robot.md))
_Avoid_: Host PC, server PC, PC2

**Host Beacon**:
One Host Discovery packet: its sender's role (`staff` or `robot`), IPv4 address and port (Staff Link or Teleop), broadcast about once a second. See [ADR-0023](Docs/adr/0023-lan-host-address-and-udp-discovery.md)
_Avoid_: ping, announce packet

**Incoming**:
The Staff Console state while a Staff Call rings and has not been answered yet

**Serving**:
The Staff Console state from answering a Staff Call until it ends, while Cheryll is out serving the Customer

**In call**:
The Customer state from Answer until the Staff Call ends; live voice works only here. See [ADR-0030](Docs/adr/0030-staff-opens-the-microphone-voice-fades-with-distance.md)

**Mic Toggle**:
The Staff's on/off switch for their microphone while Serving, off after Answer
_Avoid_: push-to-talk, mute key

**Music Player**:
The object in the Storefront that turns the background music on and off when the Customer selects it with a Controller; the Staff turns it on and off from the Music section of the Operator Panel. On/off is separate from each machine's own mute and volume
_Avoid_: jukebox, radio, speaker

**Opening**:
What the Customer sees once per app launch when the Storefront first starts, before they can move: the shop's logo appears out of black, flies toward them into a soft white, and the shop fades in from the white. Any Controller button skips to that last fade
_Avoid_: intro, splash, cutscene (Splash means Unity's or Meta's own loading screen)

### Packing station

**Packing Station**:
All of the real hardware: the MG400, conveyor, Gem Stock and Bag Closer
_Avoid_: cell, robot station

**Packing Sequence**:
All the packing work for one Order on the Packing Station: one Pack of every Gem Piece of the Order and its Bow into the Gift Bag a person set under the Drop Point, then the conveyor for the Exit Time to close the bag and carry it to the end ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md))
_Avoid_: packing flow, process

**Gem Piece**:
A real miniature gem on the Packing Station, with a real Cut and Color
_Avoid_: real gem, block, cube

**Gem Stock**:
The storage for Gem Pieces on the Packing Station. In the game it is made up of several Stock Slots; the real one is the Gem Tray ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md))
_Avoid_: storage, inventory, tray alone (that is the Order Tray; the real one is the Gem Tray)

**Gem Tray**:
The real Gem Stock: a tray with 12 Tray Holes ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md))
_Avoid_: tray alone (that is the Order Tray), rack

**Tray Hole**:
One of the 12 holes in the Gem Tray, holding one Gem Piece
_Avoid_: slot (that is the Stock Slot), pocket, cell

**Bow Rod**:
A rod carrying one Bow, held on by a magnet. The Suction Cup picks it up by the rod
_Avoid_: bow stick, bow holder

**Bow**:
The rabbit-shaped bow that decorates the Gift Bag, put on by the arm and held by a magnet on the bag. It is not the ribbon, which people attach by hand
_Avoid_: rabbit bow, ribbon (that is attached by hand)

**Bow Spot**:
One of the places on the bow display where a Bow Rod waits to be picked (3 since 2026-12-08); `pack` takes the lowest-numbered full one
_Avoid_: bow slot, bow hole

**Drop Point**:
The taught point above the mouth of the Gift Bag where the Suction Cup lets each Gem Piece go
_Avoid_: drop zone, bag point

**Bow Standby**:
The taught point near the Gift Bag that the Bow Rod passes on its way into and out of the Bow Point
_Avoid_: bow approach, pre-bow point

**Bow Point**:
The taught point where the magnet on the Gift Bag pulls the Bow off the Bow Rod
_Avoid_: bow drop

**Rod Bin**:
The taught place where the arm lets an empty Bow Rod fall
_Avoid_: trash, discard point

**Transit Z**:
The one height the arm rose to before travelling between taught points. **Retired from `pack`** ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md), amended 2026-12-08): `pack` now travels by Planned Paths with a clearance over the Floor Surface. The grid sweep keeps its own `--transit-z`
_Avoid_: safe height

**Travel Height**:
The height at which `pack` slides sideways between taught points: the Drop Point's own taught z. A gem is lifted straight up toward it before any sideways move, and the empty arm comes straight down from it ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md), amended 2026-12-08)
Not the grid sweep's Transit Z
_Avoid_: safe height

**Lift Height**:
The highest point straight above a Tray Hole the arm may climb to: capped at Travel Height, never below the hover ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md), amended 2026-12-08)
_Avoid_: hover height, safe height

**Pulled-in Point**:
The point a far Gem Piece is reached and left through: on the gem's own angle around the base, at the Drop Point's distance from it. Carrying, the gem goes straight up from its hole, straight in to this point (pull-in) and straight up to Travel Height before the Planned Path to the Drop Point; empty, the arm comes the same way in reverse (push-out) ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md), amended 2026-12-08)
_Avoid_: waypoint, via point

**Points File**:
The CSV file on the Robot PC that holds every taught point, whether each Tray Hole and Bow Spot is full, and which Gem (Cut + Color) each Tray Hole holds. People edit it by hand. It is the one place that pairs Gems with Tray Holes ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md), amended 2026-12-09)
_Avoid_: positions file, teach file

**Pack**:
The Teleop Bridge command that runs the arm's part of one Packing Sequence: each named Tray Hole to the Drop Point, then, unless left out, one Bow Rod to the Bow Point and the Rod Bin, then Home
_Avoid_: pick job, routine

**Stock Slot**:
One position in the Gem Stock for a single Cut + Color. It carries a label people can read and can hold several Gem Pieces
_Avoid_: bin, cell, compartment

**Stock Count**:
The number of Gem Pieces of one Gem the Storefront may sell: how many of its Tray Holes Robot Status reports full, or 0 for a Gem with no Tray Hole. Before any Robot Status it is the catalog's stored number. The Customer reads it as "In stock" in the Gem Details Panel ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md))
_Avoid_: quantity, stock level

**Gift Bag**:
The paper bag on the conveyor. One bag receives every Gem Piece of one Order. Its ribbon is attached by hand before it goes onto the conveyor ([ADR-0005](Docs/adr/0005-paper-gift-bag.md)); the arm adds the Bow ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md))
In the Storefront, a virtual Gift Bag shows the Gems of one approved Order and becomes one of the Customer's Belongings once picked up
_Avoid_: gift box, box

**Suction Cup**:
The suction head at the end of the MG400 arm, used to pick up Gem Pieces. Its pump sucks on DO9 and blows on DO10 to release ({G})
_Avoid_: gripper

**Bag Sensor**:
The sensor on MG400 input DI2 once planned to detect a Gift Bag in front of the arm ([ADR-0027](Docs/adr/0027-three-pcs-quest-staff-robot.md)). **Not used** (grill 2026-12-09): the Packing Sequence trusts that a bag stands under the Drop Point ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md))
_Avoid_: bag-stop switch, proximity sensor

**Exit Time**:
How long the conveyor runs after the Pack to carry the Gift Bag through the Bag Closer to the end of the conveyor. A setting on the Robot PC, measured on the real conveyor ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md))
_Avoid_: conveyor time, run time

**Bag Closer**:
The mechanism that closes the mouth of the Gift Bag: a squeezer the conveyor carries the bag through, with no UNO ([ADR-0041](Docs/adr/0041-pack-picks-taught-points-from-a-points-file.md))
_Avoid_: lid servo, gripper, lid-closing hand

**Hub**:
The role on the Robot PC that accepts or declines each Order from the Storefront and runs its Packing Sequence. The Teleop Bridge plays this role: there is no separate Hub program ([ADR-0045](Docs/adr/0045-teleop-bridge-is-the-hub-orders-by-tray-hole.md))
_Avoid_: server, orchestrator, backend

### Remote maintenance

**Maintenance Operator**:
The team member who wears a Quest and drives the robot arm remotely to retrieve a Dropped Gem
_Avoid_: technician, admin, driver

**Teleop**:
The mode in which the Maintenance Operator's Controller position is mapped to the MG400 end-effector position
_Avoid_: remote control, manual mode

**Teleop Bridge**:
The Robot PC program that receives Teleop and Robot Panel messages from the Quest, and `move_path` from the grid sweep on the PC, over UDP, clamps them to the safe workspace, drives the MG400 and sends Robot Status back (`Dobot/src/hub/teleop/`; [ADR-0024](Docs/adr/0024-robot-panel-presets-and-robot-status.md))
_Avoid_: relay, teleop server

**Robot PC**:
The PC wired to the MG400, home of the Hub and the Teleop Bridge ([ADR-0024](Docs/adr/0024-robot-panel-presets-and-robot-status.md), [ADR-0027](Docs/adr/0027-three-pcs-quest-staff-robot.md))
_Avoid_: Dobot PC, PC3, robot server

**SSH Client**:
Any machine a teammate uses to reach the Robot PC by SSH, to run and watch the Python side: their own laptop, or the Quest PC or the Staff PC ([ADR-0027](Docs/adr/0027-three-pcs-quest-staff-robot.md), [LAN_SETUP](Docs/lan/LAN_SETUP.md))
_Avoid_: Client PC, Host PC

**Robot Address**:
The LAN address of the Robot PC that the Quest sends Teleop and Robot Panel commands to, typed in the headset or found from the Robot PC's beacon. See [ADR-0023](Docs/adr/0023-lan-host-address-and-udp-discovery.md)
_Avoid_: Dobot IP, MG400 IP (that is the arm's own address, set only on the Robot PC)

**Robot Panel**:
The left Hand Menu in AR Mode, whose slots send commands and Preset Actions to the Teleop Bridge ([ADR-0024](Docs/adr/0024-robot-panel-presets-and-robot-status.md), [ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: control page, dashboard (that is the MG400's port 29999), robot UI

**Preset Action**:
A named, numbered list of arm steps (move, pump, wait, home) kept in a file on the Robot PC, checked against the safe workspace when loaded and run by the Teleop Bridge when the Robot Panel sends its id. "Preset" alone means the same ([ADR-0024](Docs/adr/0024-robot-panel-presets-and-robot-status.md))
_Avoid_: macro, script, routine

**Robot Status**:
The packet the Teleop Bridge sends back to whoever sent last (the Quest, or the grid sweep on the PC) a few times a second: robot mode, error, pose, pump state, Stop latch, last command result, the Preset list and the running Preset's progress ([ADR-0024](Docs/adr/0024-robot-panel-presets-and-robot-status.md))
_Avoid_: feedback (that is the MG400's port 30004), telemetry, ack

**Workspace Map**:
The space the Suction Cup tip may move in, measured by touching the tip to points around the real setup: a Floor Surface bounded by a Reach Edge. The Teleop Bridge's safe workspace once one is recorded ([ADR-0034](Docs/adr/0034-measured-workspace-map-replaces-estimated-clamps.md))
_Avoid_: reach map, envelope, safe zone

**Floor Surface**:
The lowest height the tip may go at each point on the table, joined from the touched points on the table and on top of each obstacle, with each obstacle widened sideways by a margin. Inside the Reach Edge, spots with no touched point near are filled from the points around them ([ADR-0034](Docs/adr/0034-measured-workspace-map-replaces-estimated-clamps.md), [ADR-0039](Docs/adr/0039-fill-unmeasured-floor-from-neighbours.md))
_Avoid_: heightmap, terrain, ground

**Unmeasured Edge**:
A jump in the Floor Surface between neighbouring touched points that differ in height by more than the sweep's hover, where an obstacle's real edge lies somewhere between them and the joined surface can sit below it. The grid sweep hovers above its highest point there ([ADR-0042](Docs/adr/0042-sweep-clears-unmeasured-edges-at-their-highest-corner.md))
_Avoid_: cliff, step, steep triangle (that is how it is found, not what it is)

**Reach Edge**:
The closed loop traced with the tip around the outer edge of where the arm can go. With a Workspace Map it is the reach limit, kept 10 mm inside because it is traced at the arm's hard limit, and capped on each move by the arm's own solver ([ADR-0034](Docs/adr/0034-measured-workspace-map-replaces-estimated-clamps.md), [ADR-0036](Docs/adr/0036-reach-edge-replaces-the-estimated-reach-band.md), [ADR-0037](Docs/adr/0037-margins-inside-the-reach-edge-and-reach-ceiling.md))
_Avoid_: boundary, reach band (that is the estimated 225–365 mm fallback), fence

**Reach Ceiling**:
The highest z the tip reaches at each distance from the base, measured in 2 mm steps from drag logs and kept in the Workspace Map, with a margin below it the tip may not cross ([ADR-0037](Docs/adr/0037-margins-inside-the-reach-edge-and-reach-ceiling.md))
_Avoid_: reach band, height limit, `Z_MAX_MM` (that is the fixed top for every distance)

**Planned Path**:
The checked path of blended straight-line moves the Teleop Bridge plans for every Cartesian move, around the base and over the Floor Surface, before the arm moves ([ADR-0040](Docs/adr/0040-planned-path-over-the-workspace-map.md))
_Avoid_: route, trajectory, `move_path` (that is the sweep's exact list of points, never lifted)

**Room Map**:
The objects around the arm, each a named box measured with the left Controller, kept for planning the layout and never for safety ([ADR-0035](Docs/adr/0035-controller-room-map-for-layout-planning.md))
_Avoid_: obstacle map, nested diagram

**Arm Calibration**:
The three touches of a Controller to the Suction Cup that tie headset space to the arm's coordinates for the Room Map ([ADR-0035](Docs/adr/0035-controller-room-map-for-layout-planning.md))
_Avoid_: registration, alignment, calibrate (that is the MG400's test message)

**Dropped Gem**:
A Gem Piece lying on the MG400's table or on the Gem Stock but not in any Stock Slot
_Avoid_: lost gem, fallen item

**Engage**:
The state in which the arm follows the Maintenance Operator's right Controller in AR Mode ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: Deadman (the retired press-and-hold), enable (that is the MG400's Enable), control mode

**Engage Arrow**:
The arrow in the Teleop scene that shows the arm's front as the Teleop Bridge takes it: fixed where the right Controller was at Engage, pointing along the Engage yaw, until Engage ends ([#586](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/586), [ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: compass, direction indicator

**Hand Menu**:
A radial menu at one Controller. The right one switches between AR Mode and Game Mode; the left one is the Robot Panel in AR Mode and the Belongings Menu in Game Mode ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md), [ADR-0044](Docs/adr/0044-customers-belongings-receipt-pocket-belongings-menu.md))
_Avoid_: action menu, pie menu, wheel, wrist panel

**AR Mode**:
The headset showing the real room through its cameras, where the Maintenance Operator drives the arm in Teleop. Not the Storefront ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: AR shop, AR storefront, maintenance scene

**HUD**:
The translucent display that floats around the Maintenance Operator's view in AR Mode, showing the arm's and the Teleop session's state at the edges of sight ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: overlay, status panel, Console Panel (that is the Staff Console's)

**HUD Boot**:
The short start sequence of the HUD on every entry to AR Mode, which doubles as a pre-flight check of the arm and its link ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: intro, splash, Link Start

**HUD Notice**:
A short HUD message about a change, such as an error or Engage starting ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: toast, popup, alert

**Game Mode**:
The headset showing the Storefront to a Customer; "Game" is its label in the Hand Menu ([ADR-0026](Docs/adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md))
_Avoid_: VR mode, shop mode
