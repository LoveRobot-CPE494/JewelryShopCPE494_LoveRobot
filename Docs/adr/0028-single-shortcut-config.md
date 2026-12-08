---
status: accepted
---

# One Shortcut Config holds every key and button

Decided (grill, 2026-11-29). Keys were hard-coded in several scripts across the Staff Console, the Storefront and the Teleop scene. One Gem Details action lived in its own `.inputactions` asset. The XRI samples carried their own assets. Nobody could see in one place which key does what, and F already meant three different things in three scenes. All of them move into one **Shortcut Config**.

Decided:

- **One Input System asset, `Shortcuts.inputactions`, is the only place a key, mouse input or button is defined.** It covers every scene: Staff Console, Storefront, Teleop, and the XRI controls (the Starter Assets input actions and the XR Interaction Simulator controls, copied in).
- **One action map per scene** (`Staff`, `Storefront`, `Teleop`) plus the copied XRI maps and one `Controller Model` map for grip poses ([ADR-0015](0015-storefront-headset-locomotion.md)). A key may repeat across maps, but not inside one.
- **XR and XR Sim are control schemes, not separate maps.** Each action carries its `Keyboard&Mouse` binding and, when it is used in the headset, its `XR` (Quest Controller) binding.
- **Our code reads the asset through its generated C# class**, so there is no Inspector wiring and a renamed action fails to compile. Only XRI components keep `InputActionReference` fields. A one-click Editor menu repoints them at the copied maps; a human saves the scene.
- **The move is a pure refactor: every key stays as it is.** The Staff Gesture Map keeps which slot plays which gesture; the keys for the slots move to the Shortcut Config.
- **On-screen hints read the key name from the binding**, so they follow a change in the config.
- **Every new feature adds its keys here.** Guarded by an EditMode test that fails on direct `Keyboard.current` / `Mouse.current` / `Key` reads in runtime code, a test that fails on a duplicate binding inside one map and scheme, and the `coder` skill rule.
- **A cheat sheet (`Docs/unity/SHORTCUTS.md`) is generated from the asset** by an Editor menu, and a test fails when it is out of date.
- **Keys change only by editing the asset in the Editor.** The Staff Console is the one exception (amended 2026-12-09, below); an in-game settings UI elsewhere is an open question ([Q-13 #273](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/273)).
- **The Python Hub and the UNO are untouched.** They receive messages, never keys, so the Robot PC needs neither Unity nor the asset.

## Considered Options

- **A Staff Config-style ScriptableObject with `Key` enums ([ADR-0018](0018-staff-config-data-only-scriptable-objects.md)):** fits the existing config pattern, but a `Key` cannot express a Quest Controller button, a WASD composite or a mouse delta.
- **A cheat sheet only, code unchanged:** cheap, but it goes stale and the keys stay scattered.
- **`InputActionReference` fields on each component:** dozens of Inspector wires for a human, and a missing wire fails silently at runtime.
- **Leave the XRI sample assets alone:** no copying, but the XRI keys stay out of the one place people look.

## Consequences

- `GemDetails.inputactions` is merged in and deleted. `GemDetailsBehaviour` loses its `InputActionReference` field.
- `MG400Teleop` reads Quest buttons through actions instead of `CommonUsages`. That path must be re-checked on a real Quest and MG400 (Robot pen, with `--dry-run` first).
- Teleop controls v2 ([ADR-0026](0026-teleop-controls-engage-toggle-pump-hand-menus.md), spec 019) adds its inputs as Shortcut Config bindings, not direct reads.
- The XRI sample assets stay in `Samples/` but nothing references them.

## Amended (2026-12-05): the Trigger grabs

Users found it natural to grab with the index finger. On both Quest Controllers, the copied XRI Interaction maps now differ from the sample in one place: **Select / Select Value are on the Trigger**, and **Activate / Activate Value are on the Grip**. UI Press stays on the Trigger, so one finger grabs and clicks UI. Hand tracking and the other devices keep the sample's bindings. Grab Move and Teleport Mode Cancel stay on the Grip (Grab Move is off in every scene). The copy test allows exactly this swap.

- Every grabbable, Gem Model or not, is now picked up by the Trigger, so the Gem Model's own Trigger pickup (#355, `GemPickupInput`) is gone. What stays: a Gem Model stays with the first Controller that holds it, and a Trigger press on a Gem Model never clicks UI behind it (`GemUiPressGate`).
- Teleop was already on the index finger (ADR-0026, amended 2026-12-04): the `Trigger` action (T, Trigger) engages the arm and the `Grip` action (G, Grip) runs the suction.


## Amended (2026-12-09): Staff runtime overrides

The Staff Console menu (spec 041, #532) lets the Staff rebind the keyboard keys of the **Staff map** while the app runs. The asset stays the source of the shipped defaults.

- **Only Staff overrides are saved**, as Input System binding-override JSON of the Staff map under one PlayerPrefs key (`JewelryShop.Staff.BindingOverrides`), on the Staff PC only. The Storefront, Teleop, XR and every other map are never overridden, and the asset is never written.
- **Every Staff consumer gets its copy of the config from `StaffShortcuts.Create()`**, which applies the saved overrides. A rebind or a reset reaches all live copies at once and raises `StaffShortcuts.Changed`, so on-screen hints read the key name again from the effective binding.
- **Escape is reserved for the menu**: the Staff map has a `Menu` action on Escape, and no other Staff command may take it. A key already used inside the Staff map is refused with the name of the command that owns it.
- **While the menu or a key capture is up, the Staff map is suspended** on every copy (`StaffShortcuts.SetBlocked`); the Staff Link and Staff Call keep running.
- The cheat sheet (`SHORTCUTS.md`) still lists the shipped defaults only.
- The guard tests are unchanged: runtime code still never reads `Keyboard.current`; the key capture uses the Input System's interactive rebinding.
