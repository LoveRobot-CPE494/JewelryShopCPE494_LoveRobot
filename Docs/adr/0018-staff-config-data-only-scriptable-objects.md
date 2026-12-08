---
status: accepted
---

# Staff Config is data-only ScriptableObject config, no event channels

The Staff Console's movement and camera tuning used to sit as constants and serialized fields inside `StaffConsoleMovement`. They move into **Staff Config** assets so a teammate can tune them without touching code, and so later tickets (gravity, jump, collision) read the same values.

Decided:

- **A Staff Config is a ScriptableObject that holds only data.** It has no methods that act, no events and no references to scene objects. Components read it; nothing writes to it at runtime.
- **No event channels.** A change to a Staff Config is picked up when the component starts, not pushed to listeners. The Staff Console is one scene with one avatar, so a channel would add moving parts and no value.
- **The rules live in plain C# in `JewelryShop.Core`** (`MovementSettings`, `CameraSettings`): the defaults and the validation. The ScriptableObject only holds a settings struct and hands out a validated copy.
- **Bad values are clamped with a warning, never thrown.** A missing config asset falls back to the defaults with a warning, so the scene still works before an asset is assigned.
- **Defaults equal the old constants**, so the preview walks and orbits the camera exactly as before.
- **One create-asset menu:** JewelryShop > Staff Console. Assets live in their own folders under `Assets/Settings/`.

## Considered Options

- **Keep serialized fields on the component:** no new assets, but the tuning cannot be shared or reused by the next tickets.
- **ScriptableObject event channels:** decouples listeners, but nothing here needs to listen.

## Consequences

- `StaffConsoleMovement` now reads gravity, step height, slope limit and capsule size for its CharacterController, plus `KillPlaneYMeters` for the respawn. `EdgeMarginMeters` is removed with the circular platform clamp.
- `StaffConsoleMovement` also reads `JumpHeightMeters`, `JumpTakeoffDelaySeconds` and `AirControl`.
  - Takeoff speed comes from jump height and the configured gravity.
  - The Jump pose follows takeoff and landing.
- `StaffConsoleMovement` reads the camera fields too.
  - The camera reads the collision radius, layer mask and relax speed. The default mask targets
    the `CameraBlocking` layer used by walls and ceilings.
  - `EyeHeightMeters` sets the orbit pivot and first-person height. `FirstPersonForwardMeters`
    and `FirstPersonMaxLookDownDegrees` set the first-person placement and pitch limit.
  - `EyeHeightMeters` replaces `PivotHeightMeters` (0.9 m, mid-body). An old asset reads it as 0
    and gets the 1.6 m default with a warning.
  - A wall squeezing the third-person camera raises it into a high over-the-shoulder shot that
    aims `AimAheadMeters` ahead of the Staff Avatar (#281). The pose comes from
    `StaffCameraLift` in Core.
    - `LiftHeightMeters` sets the lift, and an upward cast caps it at the ceiling minus
      `CeilingMarginMeters`.
    - Pitch stays between `LiftedMinPitchDegrees` and `LiftedMaxPitchDegrees`.
    - The FOV eases up by `FovBoostDegrees` (0 turns it off).
    - Under `MinHeadroomMeters`, or when the lifted camera would end within `HeadClearMeters` of
      the eye pivot (a low door lintel), the view goes to first person on its own and returns on
      leaving. A manual V choice is kept.
    - The lift threshold keeps the serialized name `FirstPersonThresholdMeters`.
    - `CeilingMarginMeters`, `FovBoostDegrees`, `MinHeadroomMeters` and `HeadClearMeters` accept 0, so an asset saved
      before #281 reads 0 for them until a human sets them.
  - V cycles the Camera Views: Third-Person, First-Person, Left Shoulder, Right Shoulder, then back
    (#285). Each cut is at once and keeps the look direction; the Staff Console starts in
    Third-Person View and a respawn keeps the chosen view. The first-person fallback never changes the choice.
  - A Shoulder View sits `ShoulderSideMeters` (0.45) to one side, the requested shoulder zoom
    (`ShoulderBackMinMeters` 0.9 to `ShoulderBackMaxMeters` 1.5) behind
    and `ShoulderHeightMeters` (0.0) above the eye pivot, relative to the camera heading, level at zero
    pitch, with the base field of view. Both sides share the values. Walls pull it in and it eases
    out at the relax speed; it has no wall lift, FOV boost or side swap. Within `HeadClearMeters` of
    the eye pivot, first person shows until there is room.
    - Side and back read 0 on an older asset and get the default with a warning; height accepts 0.
  - The mouse wheel zooms Third Person (orbit radius `ThirdPersonMinMeters` 1.2 to
    `ThirdPersonMaxMeters` 2.5) and both Shoulder Views (one shared back offset) by `ZoomStepMeters`
    (0.1) per notch (#529). Third Person starts at `ThirdPersonStartMeters` (2.5, kept inside its
    range) and the shoulders at their wide end; V and respawn keep each requested
    distance; First Person and the pointer over UI ignore the wheel. Walls still pull the camera in,
    and it returns to the requested distance once clear.
    - Each end must lie in 0.5–10 m and the step in 0.01–1 m; 0, NaN or out-of-range values get the
      default with a warning, and a min above max resets that range to its defaults.
  - The first V press still cuts from third to first person. The Staff Avatar's head and hair stay visible.
  - The Jewelry shop camera collider uses the solid part of the shell mesh. The exterior glass
    stays in the avatar's collision mesh and the camera can pass through it for a wide view.
- The two assets must be created in the Editor and assigned on the movement component by a human.
