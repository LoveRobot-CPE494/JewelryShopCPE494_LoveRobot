// MG400Teleop.cs  —  Remote Maintenance (Teleop): Controller ขวาของ Quest 3 -> mg400_bridge.py (UDP)
// ใช้กับโปรเจกต์ Unity 6 + XR Interaction Toolkit 3 + OpenXR (ตาม ADR-0003)
//
// ปุ่ม (ตามตาราง 4.3 ในรายงาน):
//   Trigger ค้าง = แขนตาม Controller — ปล่อยแล้วแขนหยุดทันที
//                  ทุกครั้งที่กด Trigger ใหม่ ตำแหน่ง Controller ตอนนั้น = ตำแหน่งแขนตอนนั้น (แขนไม่กระโดด)
//   Grip ค้าง    = หัวดูดทำงาน, ปล่อย = ปล่อยของ
//   A            = กลับ Home
//   B            = หยุดฉุกเฉิน (ต้องปล่อยแล้วกด Trigger ใหม่ถึงบังคับต่อได้)
//   Thumbstick   = ขยับขึ้น-ลงทีละน้อย (ขณะกด Trigger)
//
// ทดสอบใน Editor ด้วย XR Interaction Simulator (ไม่ใส่แว่น) ใช้คีย์บอร์ด:
//   T ค้าง = Trigger (บังคับแขน), G ค้าง = Grip (หัวดูด), H = Home, Space = Stop, R / F = ขึ้น / ลง
//   (ตำแหน่งยังมาจาก Right Controller ที่ Simulator ขยับให้)

// shortcut: teammate's Teleop, ported with its controls unchanged (#210); the message text
// lives in Core/TeleopMessages (pinned by tests). Naming and typed messages (ADR-0008) are
// owed when it is brought up to standard (ADR-0017); the controls change in #237.

using System;
using System.Net.Sockets;
using System.Text;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;   // ชื่อซ้ำกับ UnityEngine.InputSystem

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

    [Header("Thumbstick ขึ้น-ลง")]
    [Tooltip("ความเร็วขึ้น-ลงเมื่อดัน Thumbstick สุด (เมตร/วินาที ของ Controller)")]
    public float thumbstickSpeed = 0.05f;

    [Header("แสดงสถานะ (ไม่ใส่ก็ได้)")]
    public TMPro.TMP_Text statusText;

    const int FallbackTeleopPort = 9000;

    UdpClient udp;
    HostDiscovery discovery;   // own one: the Teleop scene has no Staff Link
    readonly TeleopTarget target = new TeleopTarget();
    readonly TeleopSendTracker sendTracker = new TeleopSendTracker();

    /// <summary>Clock for the "has sent" window (tests may swap it).</summary>
    public Func<double> Clock { get; set; } = () => Time.realtimeSinceStartupAsDouble;

    /// <summary>A packet left in the last second. "Sent" only: UDP has no acknowledgement.
    /// </summary>
    public bool HasSentRecently => sendTracker.HasSentRecently(Clock());

    /// <summary>When the last packet left (Clock time); meaningless before the first send.
    /// </summary>
    public double LastSentTime => sendTracker.LastSentTime;

    InputDevice right;   // ใช้สั่งสั่นเท่านั้น
    Shortcuts shortcuts;
    float nextSend;
    bool engaged, wasArmHeld, wasSuctionHeld, lastA, lastB;
    float zOffset;
    string status = "พร้อม — กด Trigger ค้างเพื่อบังคับแขน";

    void OnEnable()
    {
        if (shortcuts != null) return;
        shortcuts = new Shortcuts();
#if !UNITY_EDITOR
        // คีย์บอร์ดใช้เฉพาะทดสอบใน Editor
        shortcuts.bindingMask = InputBinding.MaskByGroup(shortcuts.XRScheme.bindingGroup);
#endif
        // On until OnDestroy: turning it off with the component would drop a held Trigger for a
        // frame on re-enable, and that frame reads as a new press (a second Engage).
        shortcuts.Teleop.Enable();
    }

    void Start()
    {
        if (hostAddressConfig == null)
            Debug.LogWarning("[MG400] Host Address Config not wired; using Teleop port "
                + FallbackTeleopPort + " and the saved Robot Address only.", this);
        discovery = new HostDiscovery(hostAddressConfig);
        discovery.Refresh(Time.realtimeSinceStartupAsDouble);
        Retarget();
    }

    // The one place Teleop learns where to send: the resolved Robot Address, discovered
    // (Automatic on, fresh robot beacon) or typed; null when neither is valid.
    string ResolveRobotAddress() => discovery.RobotAddress;

    int TeleopPort => hostAddressConfig != null && hostAddressConfig.TeleopPort != 0
        ? hostAddressConfig.TeleopPort : FallbackTeleopPort;

    // Picks up a changed Robot Address (typed or discovered) without restarting the app.
    void Retarget()
    {
        if (!target.TryRetarget(ResolveRobotAddress(), engaged, out var releaseOld)) return;

        if (releaseOld) Send(TeleopMessages.Release);   // ไม่ทิ้งแขนค้างไว้ที่ปลายทางเก่า
        udp?.Close();
        udp = null;
        engaged = false;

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
        if (!right.isValid)
            right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        // Index finger moves the arm, middle finger runs the suction: Trigger and Grip are
        // swapped from table 4.3 (ADR-0026, amended 2026-12-04).
        bool isArmHeld = IsHeld(shortcuts.Teleop.Trigger);
        bool isSuctionHeld = IsHeld(shortcuts.Teleop.Grip);
        bool a = IsHeld(shortcuts.Teleop.Home);
        bool b = IsHeld(shortcuts.Teleop.Stop);
        float stickY = Stick();

        if (!TryGetPosition(out Vector3 pos))
        {
            SetStatus("ไม่เจอ Controller ขวา");
            return;
        }

        // ----- B: หยุดฉุกเฉิน (ส่ง 3 ครั้งกัน UDP หาย) -----
        if (b && !lastB)
        {
            for (int i = 0; i < 3; i++) Send(TeleopMessages.Stop);
            engaged = false;
            Haptic(1f, 0.3f);
            SetStatus("หยุดฉุกเฉิน — ปล่อย Trigger แล้วกดใหม่เพื่อบังคับต่อ");
        }

        // ----- A: กลับ Home -----
        if (a && !lastA)
        {
            Send(TeleopMessages.Home);
            engaged = false;
            SetStatus("กลับ Home — กด Trigger ใหม่เพื่อบังคับต่อ");
        }

        // ----- Trigger: กดค้างให้แขนตาม -----
        if (isArmHeld && !wasArmHeld)
        {
            zOffset = 0f;
            Send(TeleopMessages.Engage(pos.x, pos.y, pos.z));
            engaged = true;
            Haptic(0.4f, 0.1f);
            SetStatus("กำลังบังคับแขน");
        }
        else if (!isArmHeld && wasArmHeld && engaged)
        {
            Send(TeleopMessages.Release);
            engaged = false;
            SetStatus("ปล่อยแล้ว แขนหยุด");
        }

        // ----- Grip: หัวดูด -----
        if (isSuctionHeld != wasSuctionHeld)
            Send(TeleopMessages.Grip(isSuctionHeld));

        // ----- ส่งตำแหน่งขณะบังคับ -----
        if (engaged)
        {
            zOffset += stickY * thumbstickSpeed * Time.deltaTime;
            if (Time.time >= nextSend)
            {
                nextSend = Time.time + 1f / sendHz;
                Send(TeleopMessages.Pose(pos.x, pos.y + zOffset, pos.z));
            }
        }

        wasArmHeld = isArmHeld; wasSuctionHeld = isSuctionHeld; lastA = a; lastB = b;
        if (statusText) statusText.text = status;
    }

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

    // Asks the bound controls, not IsPressed(): IsPressed() drops for a moment when any bound
    // device connects or leaves, and that would Engage again past the Stop latch.
    static bool IsHeld(InputAction action)
    {
        foreach (var control in action.controls)
            if (!IsSimulated(control) && control is ButtonControl button && button.isPressed)
                return true;
        return false;
    }

    // The Simulator's own keys press its fake Controller (Space can toggle Grip there, so Space
    // would Stop and Engage at once). Teleop uses its keyboard bindings instead, as before.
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

    void Haptic(float amp, float sec)
    {
        if (right.isValid) right.SendHapticImpulse(0, amp, sec);
    }

    void SetStatus(string s)
    {
        if (s != status) Debug.Log("[MG400] " + s);
        status = s;
    }

    void Send(string json)
    {
        if (udp == null) return;   // no valid Robot Address (warned once in Retarget)
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            udp.Send(bytes, bytes.Length);
            sendTracker.MarkSent(Clock());
        }
        catch (Exception e)
        {
            SetStatus("ส่งไม่ได้: " + e.Message);
        }
    }

    void OnDisable()
    {
        if (!engaged) return;
        Send(TeleopMessages.Release);
        engaged = false;   // a Trigger still held on re-enable must be pressed again
        SetStatus("ปล่อยแล้ว แขนหยุด");
    }

    void OnDestroy()
    {
        udp?.Close();
        discovery?.Dispose();
        shortcuts?.Teleop.Disable();
        shortcuts?.Dispose();
    }
}
}
