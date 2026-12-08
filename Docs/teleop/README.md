# Teleop (Quest side)

The Quest script is `Unity/JewelryShop/Assets/Scripts/JewelryShop/Teleop/MG400Teleop.cs`
(moved from `Dobot/teleop/unity/`, 016-04). It sends UDP to the **Robot Address** on the Config's
Teleop port (9000): with Automatic IP in LAN on (the default), the address in the Teleop
Bridge's `robot` beacon; otherwise, or with no fresh beacon, the typed or default one. It
follows a change of the Robot Address without a restart. `HasSentRecently` says a packet left in the last second
(UDP has no acknowledgement). Controls and wire format are unchanged ([ADR-0017](../adr/0017-teleop-udp-bridge-relative-mapping.md)).

## Build setup

- Android **Internet Access** must be set to **Require** (Player Settings > Other Settings).
- The Robot PC firewall must allow **UDP 9000**.
- The Quest (or, in Quest Link mode, the Host PC running the Editor) must accept inbound **UDP 9001**: the left Hand Menu (the Robot Panel, #238) receives Robot Status there. If the port is taken or blocked, the Console warns `RobotStatusReceiver: cannot listen` and the panel shows the link as not alive (the commands still go out on 9000). On the Host PC see [LAN_SETUP](../lan/LAN_SETUP.md) for the firewall rule.

## Editor tasks (human)

- Create the Teleop scene (XR Origin, Right Controller, a GameObject with `MG400Teleop`).
- Wire `Host Address Config` on `MG400Teleop` (and optionally Right Controller and Status Text).
- Add the left Hand Menu (Robot Panel): see the #238 wiring list in the PR (`LeftHandMenuBehaviour`, a `HandMenuView` with Source set to it, and `MG400Teleop` Left Hand Menu).
- On-device check: #212.

Test guide (Thai): [teleop-test-guide-th.pdf](teleop-test-guide-th.pdf).
