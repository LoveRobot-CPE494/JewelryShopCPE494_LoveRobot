# Shortcut cheat sheet

Generated, do not edit. After changing a binding, run the Unity menu `JewelryShop > Write Shortcut Cheat Sheet` and commit this page; `ShortcutCheatSheetTests` fails while it is stale. See ADR-0028.

## Staff

| Action | Keyboard and mouse | XR |
|---|---|---|
| Move | WASD (W, S, A, D) | - |
| Run | Left Shift [Keyboard]<br>Right Shift [Keyboard] | - |
| Jump | Space [Keyboard] | - |
| Gesture1 | 1 [Keyboard] | - |
| Gesture2 | 2 [Keyboard] | - |
| Gesture3 | 3 [Keyboard] | - |
| Gesture4 | 4 [Keyboard] | - |
| Gesture5 | 5 [Keyboard] | - |
| Gesture6 | 6 [Keyboard] | - |
| IdleLock | 7 [Keyboard] | - |
| Sit | B [Keyboard] | - |
| LookAt | 8 [Keyboard] | - |
| Focus | F [Keyboard] | - |
| ObjectLook | E [Keyboard] | - |
| ResetLook | R [Keyboard] | - |
| ClickWalkToggle | M [Keyboard] | - |
| CameraCut | V [Keyboard] | - |
| CameraZoom | Scroll [Mouse] | - |
| MicToggle | T [Keyboard] | - |
| LookHold | Right Button [Mouse] | - |
| Look | Delta [Mouse] | - |
| Click | Left Button [Mouse] | - |
| Point | Position [Mouse] | - |
| OrderPanelToggle | Z [Keyboard] | - |
| HeaderToggle | X [Keyboard] | - |
| OperatorPanelToggle | C [Keyboard] | - |
| ConsolePanelsToggle | Tab [Keyboard] | - |
| ReturnCard | G [Keyboard] | - |
| Certificate | Y [Keyboard] | - |
| FaceCustomer | 9 [Keyboard] | - |

## Storefront

| Action | Keyboard and mouse | XR |
|---|---|---|
| GemDetails | F [Keyboard] | - |
| RollHold | Left Alt [Keyboard] | - |
| Roll | Delta [Mouse] | - |
| RollScroll | Scroll [Mouse] | - |
| HandMenuToggle | B [Keyboard] | Primary2DAxisClick [RightHand XR Controller] |
| HandMenuStick | Keys (Numpad 8, Numpad 2, Numpad 4, Numpad 6) | Primary2DAxis [RightHand XR Controller] |
| Warp | - | Primary2DAxisClick [LeftHand XR Controller] |
| NewTurn | - | secondaryButton [LeftHand XR Controller] |
| DevReturnCard | U [Keyboard] | - |
| DevCertificate | O [Keyboard] | - |

## Teleop

| Action | Keyboard and mouse | XR |
|---|---|---|
| Grip | G [Keyboard] | GripButton [RightHand XR Controller] |
| Trigger | T [Keyboard] | TriggerButton [RightHand XR Controller] |
| Home | H [Keyboard] | - |
| Stop | Space [Keyboard] | secondaryButton [RightHand XR Controller] |
| UpDown | RF (F, R) | - |
| StickNudge | - | Primary2DAxis [RightHand XR Controller] |
| Position | - | devicePosition [RightHand XR Controller] |
| HandMenuToggle | B [Keyboard] | Primary2DAxisClick [RightHand XR Controller] |
| Engage | E [Keyboard] | primaryButton [RightHand XR Controller] |
| LeftHandMenuToggle | V [Keyboard] | Primary2DAxisClick [LeftHand XR Controller] |
| LeftHandMenuStick | Numpad (Numpad 8, Numpad 2, Numpad 4, Numpad 6) | Primary2DAxis [LeftHand XR Controller] |
| AnyButton | - | MenuButton [RightHand XR Controller]<br>primaryButton [LeftHand XR Controller]<br>secondaryButton [LeftHand XR Controller]<br>TriggerButton [LeftHand XR Controller]<br>GripButton [LeftHand XR Controller]<br>MenuButton [LeftHand XR Controller] |

## Controller Model

| Action | Keyboard and mouse | XR |
|---|---|---|
| Left Grip Position | - | devicePosition [LeftHand XR Controller] |
| Left Grip Rotation | - | deviceRotation [LeftHand XR Controller] |
| Right Grip Position | - | devicePosition [RightHand XR Controller] |
| Right Grip Rotation | - | deviceRotation [RightHand XR Controller] |
| Left Tracking State | - | trackingState [LeftHand XR Controller] |
| Right Tracking State | - | trackingState [RightHand XR Controller] |

## XRI Head

| Action | Keyboard and mouse | XR |
|---|---|---|
| Position | - | centerEyePosition [XR HMD]<br>devicePosition [HandheldARInputDevice] |
| Rotation | - | centerEyeRotation [XR HMD]<br>deviceRotation [HandheldARInputDevice] |
| Is Tracked | - | isTracked [XR HMD] |
| Tracking State | - | trackingState [XR HMD] |
| Eye Gaze Position | - | Vector 3 Fallback (pose/position, centerEyePosition, (unbound)) |
| Eye Gaze Rotation | - | Quaternion Fallback (pose/rotation, centerEyeRotation, (unbound)) |
| Eye Gaze Is Tracked | - | Button Fallback (pose/isTracked, isTracked, (unbound)) |
| Eye Gaze Tracking State | - | Integer Fallback (pose/trackingState, trackingState, (unbound)) |

## XRI Left

| Action | Keyboard and mouse | XR |
|---|---|---|
| Position | - | Vector 3 Fallback (pointerPosition, devicePosition, devicePosition) |
| Rotation | - | Quaternion Fallback (pointerRotation, deviceRotation, deviceRotation) |
| Is Tracked | - | isTracked [LeftHand XR Controller]<br>isTracked [LeftHand XRHandDevice] |
| Tracking State | - | trackingState [LeftHand XR Controller]<br>trackingState [LeftHand XRHandDevice] |
| Haptic Device | - | Any [LeftHand XR Controller] |
| Aim Position | - | devicePosition [LeftHand MetaAimHand]<br>pointer/position [LeftHand HandInteraction]<br>pointer/position [LeftHand HandInteractionPoses]<br>pointer/position [LeftHand HoloLensHand]<br>aimPosition [LeftHand XRHandDevice] |
| Aim Rotation | - | deviceRotation [LeftHand MetaAimHand]<br>pointer/rotation [LeftHand HandInteraction]<br>pointer/rotation [LeftHand HandInteractionPoses]<br>pointer/rotation [LeftHand HoloLensHand]<br>aimRotation [LeftHand XRHandDevice] |
| Meta Aim Flags | - | aimFlags [LeftHand MetaAimHand] |
| Pinch Position | - | Vector 3 Fallback (pinchPosition, pinchPose/position, pinchPose/position) |
| Poke Position | - | Vector 3 Fallback (pokePosition, pokePose/position, pokePose/position) |
| Poke Rotation | - | Quaternion Fallback (pokeRotation, pokePose/rotation, pokePose/rotation) |
| Grip Position | - | gripPosition [LeftHand XRHandDevice] |
| Grip Rotation | - | gripRotation [LeftHand XRHandDevice] |
| Thumbstick | - | Primary2DAxis [LeftHand XR Controller] |

## XRI Left Interaction

| Action | Keyboard and mouse | XR |
|---|---|---|
| Select | - | TriggerButton [LeftHand XR Controller]<br>indexPressed [LeftHand MetaAimHand]<br>graspFirm [LeftHand HandInteraction]<br>pinchTouched [LeftHand HandInteraction]<br>squeezePressed [LeftHand HoloLensHand]<br>select [LeftHand KHRSimpleController]<br>pinchTouched [LeftHand XRHandDevice]<br>graspFirm [LeftHand XRHandDevice] |
| Select Value | - | Trigger [LeftHand XR Controller]<br>pinchStrengthIndex [LeftHand MetaAimHand]<br>graspValue [LeftHand HandInteraction]<br>pinchValue [LeftHand HandInteraction]<br>squeeze [LeftHand HoloLensHand]<br>pinchValue [LeftHand XRHandDevice]<br>graspValue [LeftHand XRHandDevice] |
| Activate | - | GripButton [LeftHand XR Controller] |
| Activate Value | - | Grip [LeftHand XR Controller] |
| UI Press | - | TriggerButton [LeftHand XR Controller]<br>indexPressed [LeftHand MetaAimHand]<br>pointerActivated [LeftHand HandInteraction]<br>selectPressed [LeftHand HoloLensHand]<br>select [LeftHand KHRSimpleController]<br>pinchTouched [LeftHand XRHandDevice] |
| UI Press Value | - | Trigger [LeftHand XR Controller]<br>pinchStrengthIndex [LeftHand MetaAimHand]<br>pointerActivateValue [LeftHand HandInteraction]<br>select [LeftHand HoloLensHand]<br>pinchValue [LeftHand XRHandDevice] |
| UI Scroll | - | Primary2DAxis [LeftHand XR Controller] |
| Translate Manipulation | - | Primary2DAxis [LeftHand XR Controller] |
| Rotate Manipulation | - | Primary2DAxis [LeftHand XR Controller] |
| Manipulation | - | Primary2DAxis [LeftHand XR Controller] |
| Scale Toggle | - | Primary2DAxisClick [LeftHand XR Controller] |
| Scale Over Time | - | Primary2DAxis [LeftHand XR Controller] |

## XRI Left Locomotion

| Action | Keyboard and mouse | XR |
|---|---|---|
| Teleport Mode | - | Primary2DAxis [LeftHand XR Controller] |
| Teleport Mode Cancel | - | GripButton [LeftHand XR Controller] |
| Turn | - | Primary2DAxis [LeftHand XR Controller] |
| Snap Turn | - | Primary2DAxis [LeftHand XR Controller] |
| Move | - | Primary2DAxis [LeftHand XR Controller] |
| Grab Move | - | GripButton [LeftHand XR Controller] |

## XRI Right

| Action | Keyboard and mouse | XR |
|---|---|---|
| Position | - | Vector 3 Fallback (pointerPosition, devicePosition, devicePosition) |
| Rotation | - | Quaternion Fallback (pointerRotation, deviceRotation, deviceRotation) |
| Is Tracked | - | isTracked [RightHand XR Controller]<br>isTracked [RightHand XRHandDevice] |
| Tracking State | - | trackingState [RightHand XR Controller]<br>trackingState [RightHand XRHandDevice] |
| Haptic Device | - | Any [RightHand XR Controller] |
| Aim Position | - | devicePosition [RightHand MetaAimHand]<br>pointer/position [RightHand HandInteraction]<br>pointer/position [RightHand HandInteractionPoses]<br>pointer/position [RightHand HoloLensHand]<br>aimPosition [RightHand XRHandDevice] |
| Aim Rotation | - | deviceRotation [RightHand MetaAimHand]<br>pointer/rotation [RightHand HandInteraction]<br>pointer/rotation [RightHand HandInteractionPoses]<br>pointer/rotation [RightHand HoloLensHand]<br>aimRotation [RightHand XRHandDevice] |
| Meta Aim Flags | - | aimFlags [RightHand MetaAimHand] |
| Pinch Position | - | Vector 3 Fallback (pinchPosition, pinchPose/position, pinchPose/position) |
| Poke Position | - | Vector 3 Fallback (pokePosition, pokePose/position, pokePose/position) |
| Poke Rotation | - | Quaternion Fallback (pokeRotation, pokePose/rotation, pokePose/rotation) |
| Grip Position | - | gripPosition [RightHand XRHandDevice] |
| Grip Rotation | - | gripRotation [RightHand XRHandDevice] |
| Thumbstick | - | Primary2DAxis [RightHand XR Controller] |

## XRI Right Interaction

| Action | Keyboard and mouse | XR |
|---|---|---|
| Select | - | TriggerButton [RightHand XR Controller]<br>indexPressed [RightHand MetaAimHand]<br>graspFirm [RightHand HandInteraction]<br>pinchTouched [RightHand HandInteraction]<br>squeezePressed [RightHand HoloLensHand]<br>select [RightHand KHRSimpleController]<br>click [AndroidMouseInteraction]<br>pinchTouched [RightHand XRHandDevice]<br>graspFirm [RightHand XRHandDevice] |
| Select Value | - | Trigger [RightHand XR Controller]<br>pinchStrengthIndex [RightHand MetaAimHand]<br>graspValue [RightHand HandInteraction]<br>pinchValue [RightHand HandInteraction]<br>squeeze [RightHand HoloLensHand]<br>pinchValue [RightHand XRHandDevice]<br>graspValue [RightHand XRHandDevice] |
| Activate | - | GripButton [RightHand XR Controller] |
| Activate Value | - | Grip [RightHand XR Controller] |
| UI Press | - | TriggerButton [RightHand XR Controller]<br>indexPressed [RightHand MetaAimHand]<br>pointerActivated [RightHand HandInteraction]<br>selectPressed [RightHand HoloLensHand]<br>select [RightHand KHRSimpleController]<br>pinchTouched [RightHand XRHandDevice]<br>click [AndroidMouseInteraction] |
| UI Press Value | - | Trigger [RightHand XR Controller]<br>pinchStrengthIndex [RightHand MetaAimHand]<br>pointerActivateValue [RightHand HandInteraction]<br>select [RightHand HoloLensHand]<br>pinchValue [RightHand XRHandDevice] |
| UI Scroll | - | Primary2DAxis [RightHand XR Controller] |
| Translate Manipulation | - | Primary2DAxis [RightHand XR Controller] |
| Rotate Manipulation | - | Primary2DAxis [RightHand XR Controller] |
| Manipulation | - | Primary2DAxis [RightHand XR Controller] |
| Scale Toggle | - | Primary2DAxisClick [RightHand XR Controller] |
| Scale Over Time | - | Primary2DAxis [RightHand XR Controller] |

## XRI Right Locomotion

| Action | Keyboard and mouse | XR |
|---|---|---|
| Teleport Mode | - | Primary2DAxis [RightHand XR Controller] |
| Teleport Mode Cancel | - | GripButton [RightHand XR Controller] |
| Turn | - | Primary2DAxis [RightHand XR Controller] |
| Snap Turn | - | Primary2DAxis [RightHand XR Controller] |
| Move | - | Primary2DAxis [RightHand XR Controller] |
| Grab Move | - | GripButton [RightHand XR Controller] |
| Jump | - | PrimaryButton [RightHand XR Controller] |

## XRI UI

| Action | Keyboard and mouse | XR |
|---|---|---|
| Navigate | Keyboard (W, Up Arrow, S, Down Arrow, A, Left Arrow, D, Right Arrow) | Gamepad (Left Stick/Up, Right Stick/Up, Left Stick/Down, Right Stick/Down, Left Stick/Left, Right Stick/Left, Left Stick/Right, Right Stick/Right)<br>D-Pad [Gamepad]<br>Joystick (Stick/Up, Stick/Down, Stick/Left, Stick/Right) |
| Submit | - | Submit [Any] |
| Cancel | - | Cancel [Any] |
| Point | Position [Mouse] | Position [Pen]<br>Position [Touchscreen] |
| Click | Left Button [Mouse] | click [AndroidMouseInteraction]<br>Tip [Pen]<br>Press [Touchscreen] |
| ScrollWheel | Scroll [Mouse] | scroll [AndroidMouseInteraction] |
| MiddleClick | Middle Button [Mouse] | tertiaryClick [AndroidMouseInteraction] |
| RightClick | Right Button [Mouse] | secondaryClick [AndroidMouseInteraction] |

## Touchscreen Gestures

| Action | Keyboard and mouse | XR |
|---|---|---|
| Tap Start Position | One Modifier (Press, Position) | tapStartPosition [TouchscreenGestureInputController] |
| Drag Start Position | - | dragStartPosition [TouchscreenGestureInputController] |
| Drag Current Position | One Modifier (Press, Position) | dragCurrentPosition [TouchscreenGestureInputController] |
| Drag Delta | - | dragDelta [TouchscreenGestureInputController] |
| Pinch Start Position | - | pinchStartPosition1 [TouchscreenGestureInputController] |
| Pinch Gap | - | pinchGap [TouchscreenGestureInputController] |
| Pinch Gap Delta | Scroll/Y [Mouse]<br>1D Axis (Z, X) | pinchGapDelta [TouchscreenGestureInputController] |
| Twist Start Position | - | twistStartPosition1 [TouchscreenGestureInputController] |
| Twist Delta Rotation | 1D Axis (R, E) | twistDeltaRotation [TouchscreenGestureInputController] |
| Screen Touch Count | - | fingerCount [TouchscreenGestureInputController] |
| Spawn Object | One Modifier (Press, Position) | tapStartPosition [TouchscreenGestureInputController] |

## Android Mouse Interaction

| Action | Keyboard and mouse | XR |
|---|---|---|
| Click | Click [Mouse] | click [AndroidMouseInteraction] |
| Scroll | Scroll [Mouse] | scroll [AndroidMouseInteraction] |
| Aim | - | aim [AndroidMouseInteraction] |
| Secondary Click | Right Button [Mouse] | secondaryClick [AndroidMouseInteraction] |
| Tertiary Click | Middle Button [Mouse] | tertiaryClick [AndroidMouseInteraction] |
| Aim Position | Position [Mouse] | aim/position [AndroidMouseInteraction] |
| Aim Rotation | - | aim/rotation [AndroidMouseInteraction] |
| Mouse Position | - | aim/position/x [AndroidMouseInteraction] |
| Press | - | click [AndroidMouseInteraction] |

## Controller

| Action | Keyboard and mouse | XR |
|---|---|---|
| Axis 2D | 2D Vector (I, K, J, L) | - |
| Resting Hand Axis 2D | 2D Vector (I, K, J, L)<br>2D Vector (Forward, Back, Q, E) | - |
| Grip | G [Keyboard] | - |
| Trigger | T [Keyboard] | - |
| Primary Button | 1 [Keyboard] | - |
| Secondary Button | 2 [Keyboard] | - |
| Menu | M [Keyboard] | - |
| Primary 2D Axis Click | 3 [Keyboard] | - |
| Secondary 2D Axis Click | 4 [Keyboard] | - |
| Primary 2D Axis Touch | 5 [Keyboard] | - |
| Secondary 2D Axis Touch | 6 [Keyboard] | - |
| Primary Touch | 7 [Keyboard] | - |
| Secondary Touch | 8 [Keyboard] | - |

## Hands

| Action | Keyboard and mouse | XR |
|---|---|---|
| Poke | N [Keyboard] | - |
| Pinch | M [Keyboard] | - |
| Grab | K [Keyboard] | - |
| Thumb | L [Keyboard] | - |
| Open | O [Keyboard] | - |
| Fist | P [Keyboard] | - |
| Idle | - [Keyboard] | - |

## Main

| Action | Keyboard and mouse | XR |
|---|---|---|
| X Translate | 1D Axis (A, D) | - |
| Z Translate | 1D Axis (S, W) | - |
| Y Translate | 1D Axis (Q, E) | - |
| Toggle Manipulate Left | [ [Keyboard] | - |
| Toggle Manipulate Right | ] [Keyboard] | - |
| Toggle Manipulate Head | H [Keyboard] | - |
| Cycle Devices | Tab [Keyboard] | - |
| Keyboard Rotation Delta | 2D Vector (Up Arrow, Down Arrow, Left Arrow, Right Arrow) | - |
| Toggle Mouse | Right Button [Mouse] | - |
| Mouse Rotation Delta | Delta [Mouse] | - |
| Mouse Scroll | Scroll [Mouse] | - |
| Z Constraint | Z [Keyboard] | - |
| X Constraint | V [Keyboard] | - |
| Y Constraint | C [Keyboard] | - |
| Reset | R [Keyboard] | - |
| Cycle Quick Action | ` [Keyboard] | - |
| Toggle Perform Quick Action | Space [Keyboard] | - |
| Left Device Actions | Shift [Keyboard] | - |
| Toggle Primary 2D Axis Target | 9 [Keyboard] | - |
| Toggle Secondary 2D Axis Target | 0 [Keyboard] | - |
| Mouse Click | Left Button [Mouse] | - |
| Mouse Point | Position [Mouse] | - |

## UI

| Action | Keyboard and mouse | XR |
|---|---|---|
| ToggleActionMenu | X [Keyboard] | - |
| ToggleInputSelectionMenu | Y [Keyboard] | - |
