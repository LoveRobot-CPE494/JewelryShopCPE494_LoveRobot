// MG400Teleop.cs  —  Remote Maintenance (Teleop): Controller ขวาของ Quest 3 -> mg400_bridge.py (UDP)
// ใช้กับโปรเจกต์ Unity 6 + XR Interaction Toolkit 3 + OpenXR (ตาม ADR-0003)
//
// Teleop input v2 (ADR-0026, #237). The rules live in Core/TeleopSession; this component only
// reads the input into a TeleopFrame and carries out what the session asks (UDP, haptics).
//   A            = Engage on; press again to end it
//   Trigger ค้าง = pump sucks, ปล่อย = pump holds   (only while Engaged)
//   Grip ค้าง    = pump blows, ปล่อย = pump holds    (only while Engaged)
//   Trigger + Grip ค้างพร้อมกัน = pump sucks (suck wins)
//   B            = Stop (sent 3 times) and Engage ends
//   Thumbstick   = nudge Z up/down while Engaged
//   Right Hand Menu: opening it ends Engage; its Home slot sends the arm Home
//
// ทดสอบใน Editor ด้วย XR Interaction Simulator (ไม่ใส่แว่น) ใช้คีย์บอร์ด:
//   E = Engage, T ค้าง = Trigger, G ค้าง = Grip, H = Home, Space = Stop, R / F = ขึ้น / ลง
//   (ตำแหน่งยังมาจาก Right Controller ที่ Simulator ขยับให้)

// shortcut: teammate's Teleop, ported (#210) and given the v2 controls through TeleopSession
// (#237). Naming and typed messages (ADR-0008) are owed when it is brought up to standard
// (ADR-0017).

using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using JewelryShop.Core;
using JewelryShop.HandMenus;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;   // ชื่อซ้ำกับ UnityEngine.InputSystem
using XrUsages = UnityEngine.XR.CommonUsages;

namespace JewelryShop.Teleop
{
public class MG400Teleop : MonoBehaviour
{
    [Header("ปลายทาง: Robot PC ที่รัน mg400_bridge.py")]
    [Tooltip("Robot Address and Teleop port come from here (ADR-0023/0024); the address is the "
        + "discovered or typed Robot Address, never a field on this script.")]
    [SerializeField] HostAddressConfig hostAddressConfig;
    [Range(5, 60)] public float sendHz = 20f;

    [Header("Controller ขวา")]
    [Tooltip("ลาก XR Origin > Camera Offset > Right Controller มาใส่ (เว้นว่างได้ จะอ่านจากอุปกรณ์ตรง ๆ)")]
    public Transform rightController;

    [Tooltip("Untracked frames in a row that Engage survives; it ends on the next one. Tune on "
        + "the headset (ADR-0026).")]
    [SerializeField, Range(0, TeleopSession.MaxTrackingGraceFrames)]
    private int _trackingGraceFrames = 2;

    [Tooltip("The farthest the right Controller may move in one frame while Engaged (metres); "
        + "farther ends Engage before the pose is sent. Tune on the headset (#326).")]
    [SerializeField, Range(0.01f, 0.3f)]
    private float _maxPoseJump = 0.05f;

    [Tooltip("Seconds A is refused after a recenter or a boundary change; each new event "
        + "restarts it (#326).")]
    [SerializeField, Range(0f, 2f)]
    private float _recenterSettleSeconds = 0.5f;

    [Tooltip("The right Hand Menu in this scene: opening it ends Engage; its Home slot sends "
        + "Home; leaving AR Mode ends Engage first. Empty = the one found in the scene.")]
    [SerializeField] private RightHandMenuBehaviour _rightHandMenu;

    [Tooltip("The left Hand Menu (the Robot Panel) in this scene: opening it ends Engage; its "
        + "commands go to the Robot Address on 9000. Empty = the one found in the scene.")]
    [SerializeField] private LeftHandMenuBehaviour _leftHandMenu;

    [Header("Thumbstick ขึ้น-ลง")]
    [Tooltip("ความเร็วขึ้น-ลงเมื่อดัน Thumbstick สุด (เมตร/วินาที ของ Controller)")]
    public float thumbstickSpeed = 0.05f;

    [Header("แสดงสถานะ (ไม่ใส่ก็ได้)")]
    public TMPro.TMP_Text statusText;

    [Tooltip("The Teleop HUD (#239). Without it there is no HUD Boot, so A is never held back by "
        + "an invisible boot; a warning says so.")]
    [SerializeField] private TeleopHudPanel _hud;

    [Tooltip("Boot chime and HUD Notice sounds. Optional: without it the HUD is silent.")]
    [SerializeField] private HudAudio _hudAudio;

    const int FallbackTeleopPort = 9000;
    private const float EngagePulseAmplitude = 0.4f;
    private const float EngagePulseSeconds = 0.1f;
    private const float StopPulseAmplitude = 1f;
    private const float StopPulseSeconds = 0.3f;

    UdpClient udp;
    HostDiscovery discovery;   // own one: the Teleop scene has no Staff Link
    readonly TeleopTarget target = new TeleopTarget();
    readonly TeleopSendTracker sendTracker = new TeleopSendTracker();
    private readonly TeleopSession _session = new TeleopSession();
    private readonly HudNotices _notices = new HudNotices();

    /// <summary>Clock for the "has sent" window (tests may swap it).</summary>
    public Func<double> Clock { get; set; } = () => Time.realtimeSinceStartupAsDouble;

    /// <summary>A packet left in the last second. "Sent" only: UDP has no acknowledgement.
    /// </summary>
    public bool HasSentRecently => sendTracker.HasSentRecently(Clock());

    /// <summary>When the last packet left (Clock time); meaningless before the first send.
    /// </summary>
    public double LastSentTime => sendTracker.LastSentTime;

    /// <summary>The app (in the Editor, the Editor itself) has focus; tests may swap it.</summary>
    public Func<bool> HasFocus { get; set; }

    InputDevice right;   // ใช้สั่งสั่นและอ่านทิศเท่านั้น
    private InputDevice _head;    // userPresence only
    Shortcuts shortcuts;
    private bool _hasFocus = true;
    private bool _hasSeenController;   // a real right Controller, at any time
    private readonly List<XRInputSubsystem> _inputSubsystems = new List<XRInputSubsystem>();
    private bool _isRecentered, _isBoundaryChanged;   // latched until the next ReadFrame
    private bool _hasWarnedNoInputSubsystem;
    string status = "";

    void Awake()
    {
        _session.Sent += Send;
        _session.HapticRequested += Haptic;
#if UNITY_EDITOR
        HasFocus ??= () => UnityEditorInternal.InternalEditorUtility.isApplicationActive;
#else
        HasFocus ??= () => _hasFocus;
#endif
    }

    void OnEnable()
    {
        if (shortcuts != null) return;
        shortcuts = new Shortcuts();
#if !UNITY_EDITOR
        // คีย์บอร์ดใช้เฉพาะทดสอบใน Editor
        shortcuts.bindingMask = InputBinding.MaskByGroup(shortcuts.XRScheme.bindingGroup);
#endif
        // On until OnDestroy: turning it off with the component would drop a held A for a
        // frame on re-enable, and that frame reads as a new press (a second Engage).
        shortcuts.Teleop.Enable();
    }

    // The relative mapping carries a tracking-space shift to the arm, so a recenter (several
    // events per recenter) or a boundary change ends Engage. Retried from Update until the XR
    // input subsystem is up.
    private void SubscribeTrackingSpace()
    {
        if (_inputSubsystems.Count > 0) return;
        SubsystemManager.GetSubsystems(_inputSubsystems);
        foreach (var subsystem in _inputSubsystems)
        {
            subsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
            subsystem.boundaryChanged += OnBoundaryChanged;
        }
        if (_inputSubsystems.Count == 0 && !_hasWarnedNoInputSubsystem && !Application.isEditor)
        {
            _hasWarnedNoInputSubsystem = true;
            Debug.LogWarning("[MG400] no XR input subsystem yet: a recenter or boundary change "
                + "cannot end Engage until it starts (the pose-jump limit still applies).", this);
        }
    }

    private void UnsubscribeTrackingSpace()
    {
        foreach (var subsystem in _inputSubsystems)
        {
            subsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
            subsystem.boundaryChanged -= OnBoundaryChanged;
        }
        _inputSubsystems.Clear();
    }

    private void OnTrackingOriginUpdated(XRInputSubsystem subsystem) => _isRecentered = true;

    private void OnBoundaryChanged(XRInputSubsystem subsystem) => _isBoundaryChanged = true;

    void Start()
    {
        if (hostAddressConfig == null)
            Debug.LogWarning("[MG400] Host Address Config not wired; using Teleop port "
                + FallbackTeleopPort + " and the saved Robot Address only.", this);
        discovery = new HostDiscovery(hostAddressConfig);
        discovery.Refresh(Time.realtimeSinceStartupAsDouble);
        Retarget();
        WireHandMenu();
        WireLeftHandMenu();
        StartHud();
    }

    // HUD Boot on every entry to AR Mode (this scene): A waits for it, B never does (#239).
    private void StartHud()
    {
        if (_hud == null)
        {
            Debug.LogWarning("[MG400] no Teleop HUD wired: no HUD Boot, and Engage is not "
                + "gated by it.", this);
            return;
        }
        _notices.Raised += OnNoticeRaised;
        _session.StartBoot(Time.unscaledTimeAsDouble);
        if (_hudAudio != null) _hudAudio.PlayBoot();
    }

    private void OnNoticeRaised(HudNoticeKind kind)
    {
        if (_hudAudio != null) _hudAudio.PlayNotice(kind);
    }

    // The HUD only renders: this builds its state from the session and the Robot Panel.
    private void UpdateHud()
    {
        if (_hud == null) return;
        var now = Time.unscaledTimeAsDouble;
        var robot = _leftHandMenu != null && _leftHandMenu.Menu != null
            ? _leftHandMenu.Status : new RobotPanelView();   // no panel = link never alive
        var mode = _rightHandMenu != null ? _rightHandMenu.Mode : AppMode.Ar;
        var state = _session.HudState(robot, mode, now);
        if (!state.IsBooting) _notices.Observe(state, now);   // no Notices under the boot
        _hud.Render(state, _notices.Active);
    }

    private void WireLeftHandMenu()
    {
        if (_leftHandMenu == null)
            _leftHandMenu = FindFirstObjectByType<LeftHandMenuBehaviour>();
        if (_leftHandMenu == null || _leftHandMenu.Menu == null)
        {
            Debug.LogWarning("[MG400] no left Hand Menu (Robot Panel): its commands are not "
                + "sent and opening it will not end Engage.", this);
            return;
        }
        _leftHandMenu.Menu.Opened += _session.MenuOpened;
        _leftHandMenu.Menu.Closed += OnLeftMenuClosed;
        _leftHandMenu.CommandRequested += SendBytes;
        if (_leftHandMenu.Menu.IsOpen) _session.MenuOpened();
    }

    // Closing one menu while the other is still open keeps Engage waiting.
    private void OnLeftMenuClosed()
    {
        if (_rightHandMenu == null || _rightHandMenu.Menu == null || !_rightHandMenu.Menu.IsOpen)
            _session.MenuClosed();
    }

    private void OnRightMenuClosed()
    {
        if (_leftHandMenu == null || _leftHandMenu.Menu == null || !_leftHandMenu.Menu.IsOpen)
            _session.MenuClosed();
    }

    private void WireHandMenu()
    {
        if (_rightHandMenu == null)
            _rightHandMenu = FindFirstObjectByType<RightHandMenuBehaviour>();
        if (_rightHandMenu == null || _rightHandMenu.Menu == null)
        {
            Debug.LogWarning("[MG400] no right Hand Menu: opening it will not end Engage and "
                + "Home is on the H key only.", this);
            return;
        }
        _rightHandMenu.Menu.Opened += _session.MenuOpened;
        _rightHandMenu.Menu.Closed += OnRightMenuClosed;
        _rightHandMenu.HomeSelected += _session.Home;
        _rightHandMenu.SwitchRequested += OnSwitchRequested;
        if (_rightHandMenu.Menu.IsOpen) _session.MenuOpened();
    }

    private void OnSwitchRequested(AppMode mode)
    {
        if (mode != AppMode.Ar) _session.LeaveArMode();
    }

    // The one place Teleop learns where to send: the resolved Robot Address, discovered
    // (Automatic on, fresh robot beacon) or typed; null when neither is valid.
    string ResolveRobotAddress() => discovery.RobotAddress;

    int TeleopPort => hostAddressConfig != null && hostAddressConfig.TeleopPort != 0
        ? hostAddressConfig.TeleopPort : FallbackTeleopPort;

    // Picks up a changed Robot Address (typed or discovered) without restarting the app.
    void Retarget()
    {
        if (!target.TryRetarget(ResolveRobotAddress(), _session.IsEngaged, out _)) return;

        // Pump hold and Release go to the old target: it is never left following.
        _session.Interrupt();
        udp?.Close();
        udp = null;

        var address = target.Address;
        if (address == null)
        {
            // Logged once per change to "no address", not every frame.
            Debug.LogWarning("[MG400] no valid Robot Address; Teleop is not sending.", this);
            return;
        }
        udp = new UdpClient();
        udp.Connect(address, TeleopPort);
        Debug.Log($"[MG400] ส่งไปที่ {address}:{TeleopPort}");
        Send(TeleopMessages.Release);   // บอก bridge ว่าเริ่มแบบยังไม่บังคับ
    }

    void Update()
    {
        discovery.Tick(Time.realtimeSinceStartupAsDouble);
        Retarget();
        if (!right.isValid) right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!_head.isValid) _head = InputDevices.GetDeviceAtXRNode(XRNode.Head);

        SubscribeTrackingSpace();
        _session.TrackingGraceFrames = _trackingGraceFrames;
        _session.MaxPoseJump = _maxPoseJump;
        _session.RecenterSettleSeconds = _recenterSettleSeconds;
        _session.PoseHz = sendHz;
        _session.NudgeSpeed = thumbstickSpeed;
        // The Robot Panel's pick, for the next Engage; 1x without a left Hand Menu.
        if (_leftHandMenu != null && _leftHandMenu.Choices != null)
            _session.Scale = _leftHandMenu.Choices.Scale;
        _session.Tick(ReadFrame());

        SetStatus(Describe());
        if (statusText) statusText.text = status;
        UpdateHud();
    }

    private TeleopFrame ReadFrame()
    {
        var frame = new TeleopFrame
        {
            Time = Time.unscaledTimeAsDouble,
            IsEngageHeld = IsHeld(shortcuts.Teleop.Engage),
            IsStopHeld = IsHeld(shortcuts.Teleop.Stop),
            IsTriggerHeld = IsHeld(shortcuts.Teleop.Trigger),
            IsGripHeld = IsHeld(shortcuts.Teleop.Grip),
            IsHomeHeld = IsHeld(shortcuts.Teleop.Home),
            StickY = Stick(),
            IsUserPresent = IsUserPresent(),
            HasFocus = HasFocus(),
            IsRecentered = _isRecentered,
            IsBoundaryChanged = _isBoundaryChanged,
            IsPoseDegraded = IsPoseDegraded(),
        };
        _isRecentered = _isBoundaryChanged = false;
        // Every button on both Controllers skips the HUD Boot. AnyButton holds the ones no other
        // action binds (a binding is never shared); the stick clicks are the two menu toggles.
        frame.IsAnyButtonHeld = IsHeld(shortcuts.Teleop.AnyButton) || frame.IsEngageHeld
            || frame.IsStopHeld || frame.IsTriggerHeld || frame.IsGripHeld || frame.IsHomeHeld
            || IsHeld(shortcuts.Teleop.HandMenuToggle)
            || IsHeld(shortcuts.Teleop.LeftHandMenuToggle);
        if (IsTracked() && TryGetPosition(out var pos))
        {
            frame.IsTracked = true;
            frame.X = pos.x;
            frame.Y = pos.y;
            frame.Z = pos.z;
            var forward = Forward();
            frame.ForwardX = forward.x;
            frame.ForwardZ = forward.z;
        }
        return frame;
    }

    private string Describe()
    {
        var engage = _session.IsEngaged ? "Engaged"
            : _session.LastEnd == TeleopEndReason.None ? "กด A เพื่อบังคับแขน"
            : $"Engage ended ({_session.LastEnd}) — กด A เพื่อบังคับต่อ";
        var mode = _rightHandMenu != null ? _rightHandMenu.Mode : AppMode.Ar;
        return $"{mode} | {engage} | pump {PumpLabel(_session.Pump)} | "
            + $"scale {_session.Scale:0.##}x";
    }

    private static string PumpLabel(PumpMode mode) =>
        mode == PumpMode.Suck ? "sucking" : mode == PumpMode.Blow ? "blowing" : "holding";

    // The real right Controller's own tracking flag. With no such device (the Editor with the
    // Simulator or keys) a wired Controller counts as tracked, until a real one has been seen:
    // after that, and always in a build, no device means untracked.
    private bool IsTracked()
    {
        foreach (var control in shortcuts.Teleop.Position.controls)
            if (!IsSimulated(control) && control.device is TrackedDevice tracked)
            {
                // Engaged without it: its pose would make the arm jump.
                if (!_hasSeenController) _session.Interrupt();
                _hasSeenController = true;
                return tracked.isTracked.isPressed;
            }
        return Application.isEditor && !_hasSeenController;
    }

    // Tracked, yet missing the Position or the Rotation bit: the pose is not trustworthy.
    private bool IsPoseDegraded()
    {
        const InputTrackingState fullPose =
            InputTrackingState.Position | InputTrackingState.Rotation;
        foreach (var control in shortcuts.Teleop.Position.controls)
            if (!IsSimulated(control) && control.device is TrackedDevice tracked)
                return ((InputTrackingState)tracked.trackingState.ReadValue() & fullPose)
                    != fullPose;
        return false;   // no real Controller: IsTracked decides
    }

    // Not reported by every headset: then the headset counts as worn.
    private bool IsUserPresent() =>
        !_head.isValid || !_head.TryGetFeatureValue(XrUsages.userPresence, out bool present)
        || present;

    // ตำแหน่งใน tracking space (หน่วยเมตร) — ใช้ localPosition เพื่อไม่ขึ้นกับว่า XR Origin วางตรงไหนในฉาก
    bool TryGetPosition(out Vector3 pos)
    {
        if (rightController)
        {
            pos = rightController.localPosition;
            return true;
        }
        // A Controller with no pose yet reads exactly zero: engaging there would make the arm jump.
        foreach (var control in shortcuts.Teleop.Position.controls)
        {
            if (!IsSimulated(control) && control is Vector3Control position
                && !position.CheckStateIsAtDefault())
            {
                pos = position.ReadValue();
                return true;
            }
        }
        pos = default;
        return false;
    }

    // Where the Controller points, in the same tracking space as its position (ADR-0026 yaw).
    private Vector3 Forward()
    {
        if (rightController) return rightController.localRotation * Vector3.forward;
        if (right.isValid
            && right.TryGetFeatureValue(XrUsages.deviceRotation, out Quaternion rotation))
            return rotation * Vector3.forward;
        return Vector3.forward;   // yaw 0, the Bridge's own default
    }

    // Asks the bound controls, not IsPressed(): IsPressed() drops for a moment when any bound
    // device connects or leaves, and that would read as a new press of A or B.
    static bool IsHeld(InputAction action)
    {
        foreach (var control in action.controls)
            if (!IsSimulated(control) && control is ButtonControl button && button.isPressed)
                return true;
        return false;
    }

    // The Simulator's own keys press its fake Controller (Space can toggle Grip there, so Space
    // would Stop and pump at once). Teleop uses its keyboard bindings instead, as before.
    static bool IsSimulated(InputControl control) =>
        control.device.layout == "XRSimulatedController";

    float Stick()
    {
        float y = 0f;
        foreach (var control in shortcuts.Teleop.StickNudge.controls)
            if (!IsSimulated(control) && control is Vector2Control stick) y = stick.ReadValue().y;
        if (Mathf.Abs(y) <= 0.2f) y = 0f;   // deadzone
        return Mathf.Clamp(y + shortcuts.Teleop.UpDown.ReadValue<float>(), -1f, 1f);
    }

    private void Haptic(TeleopHaptic kind)
    {
        if (!right.isValid) return;
        if (kind == TeleopHaptic.Stop)
            right.SendHapticImpulse(0, StopPulseAmplitude, StopPulseSeconds);
        else
            right.SendHapticImpulse(0, EngagePulseAmplitude, EngagePulseSeconds);
    }

    void SetStatus(string s)
    {
        if (s != status) Debug.Log("[MG400] " + s);
        status = s;
    }

    void Send(string json) => SendBytes(Encoding.UTF8.GetBytes(json));

    void SendBytes(byte[] bytes)
    {
        if (udp == null) return;   // no valid Robot Address (warned once in Retarget)
        try
        {
            udp.Send(bytes, bytes.Length);
            sendTracker.MarkSent(Clock());
        }
        catch (Exception e)
        {
            SetStatus("ส่งไม่ได้: " + e.Message);
        }
    }

    void OnApplicationFocus(bool focused) => _hasFocus = focused;

    void OnApplicationPause(bool paused)
    {
        _hasFocus = !paused;
        if (paused) _session.Interrupt();   // no Update runs while paused
    }

    void OnDisable()
    {
        UnsubscribeTrackingSpace();
        _isRecentered = _isBoundaryChanged = false;   // no stale settle on re-enable
        _session.Interrupt();   // an A still held on re-enable must be pressed again
    }

    void OnDestroy()
    {
        if (_rightHandMenu != null && _rightHandMenu.Menu != null)
        {
            _rightHandMenu.Menu.Opened -= _session.MenuOpened;
            _rightHandMenu.Menu.Closed -= OnRightMenuClosed;
            _rightHandMenu.HomeSelected -= _session.Home;
            _rightHandMenu.SwitchRequested -= OnSwitchRequested;
        }
        if (_leftHandMenu != null && _leftHandMenu.Menu != null)
        {
            _leftHandMenu.Menu.Opened -= _session.MenuOpened;
            _leftHandMenu.Menu.Closed -= OnLeftMenuClosed;
            _leftHandMenu.CommandRequested -= SendBytes;
        }
        udp?.Close();
        discovery?.Dispose();
        shortcuts?.Teleop.Disable();
        shortcuts?.Dispose();
    }
}
}
