---
status: accepted
---

# Answer starts In call, the Staff opens their own microphone, and voice fades with distance both ways

Decided (grill of [#67](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/67), 2026-12-02). `Arrived` was to be sent when Cheryll walked up to the Customer ([#68](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/issues/68)), but that ticket closed without it, so no call ever reached In call and live voice could never start.

Decided:

- **Answer starts In call.** The Staff Console sends `Arrived` right after Answer, so the Customer's microphone is open for the whole call and the Customer has no mute key. (Amended 2026-12-03 after a live test: at first the Mic Toggle's first press sent it.)
- **The Staff's own microphone starts off** and the Mic Toggle (`MicToggle`, key T, in the Shortcut Config, [ADR-0028](0028-single-shortcut-config.md)) turns it on and off. Hang-up or link loss resets it to off.
- **Nobody hears their own voice.** Each end sends only to the other. The Customer records from the headset microphone, and the Staff Console never does while another microphone exists.
- **It is a toggle, not push-to-talk.** The Staff still hears the Customer while the microphone is off.
- **Voice fades with distance on both ends**, full within a near distance and silent at a far one, both in `VoiceConfig`. On the Quest the Staff's voice is 3D from Cheryll's head. On the Staff Console the Customer's voice has no direction, and its volume follows the Cheryll–Customer distance, never the camera's.
- **Without a Customer pose the Customer's voice plays at full volume**, so a lost pose never silences a call.

## Considered Options

- **In call on the Mic Toggle's first press:** tried first; the Customer could not be heard until the Staff pressed a key.
- **In call when Cheryll is near the Customer:** hands-free, but a missing pose or a blocked path means no voice at all.
- **Distance on the Quest only, plain 2D on the Staff Console:** always clear, but less lifelike. This was #67's original criterion; it is replaced.

## Consequences

- The Customer passes "Staff is coming" at once. A Staff who forgets T is not heard, so the Staff Console shows the microphone state.
- With both apps on one PC, Windows can play the Staff Console through the headset: give it another output in the Volume mixer.
- The Staff Console adds an `AudioListener` when its scene has none.
