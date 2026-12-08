using System;

namespace JewelryShop.Core
{
    /// <summary>
    /// A Controller pulse the session asks for; the scene plays it. B asks for Stop, the strong
    /// pulse, in place of EngageEnd.
    /// </summary>
    public enum TeleopHaptic { EngageStart, EngageEnd, Stop }

    /// <summary>Why the last Engage ended, for the status line.</summary>
    public enum TeleopEndReason
    {
        None, Toggled, Stopped, TrackingLost, HeadsetOff, FocusLost, MenuOpened, LeftArMode,
        Home, Interrupted, Recentered, BoundaryChanged, PoseJump,
    }

    /// <summary>One frame of input, as plain values the scene read from the right Controller,
    /// the headset and the app.</summary>
    public struct TeleopFrame
    {
        /// <summary>Clock time in seconds; only differences between frames matter.</summary>
        public double Time;

        /// <summary>The right Controller has a pose this frame; X/Y/Z are valid only then.
        /// </summary>
        public bool IsTracked;

        /// <summary>The Controller is tracked but its tracking state lacks the Position or the
        /// Rotation bit: the frame counts as untracked.</summary>
        public bool IsPoseDegraded;

        /// <summary>The tracking origin was updated (a recenter) since the last frame.</summary>
        public bool IsRecentered;

        /// <summary>The Guardian boundary changed since the last frame.</summary>
        public bool IsBoundaryChanged;

        /// <summary>Right Controller position in headset tracking space (metres).</summary>
        public float X, Y, Z;

        /// <summary>The right Controller's forward direction, its floor components.</summary>
        public float ForwardX, ForwardZ;

        /// <summary>Held state of A, B, Trigger, Grip and the Home key this frame.</summary>
        public bool IsEngageHeld, IsStopHeld, IsTriggerHeld, IsGripHeld, IsHomeHeld;

        /// <summary>Stick up/down, -1..1, deadzone already applied.</summary>
        public float StickY;

        /// <summary>The headset is worn (true where the device does not report it).</summary>
        public bool IsUserPresent;

        /// <summary>The app has focus (not paused, no system menu over it).</summary>
        public bool HasFocus;

        /// <summary>Any button on either Controller is held this frame; a press skips the HUD
        /// Boot (one held when it started must be let go first).</summary>
        public bool IsAnyButtonHeld;
    }

    /// <summary>
    /// The Teleop session model (ADR-0026, #237), with no engine in it: input frames and menu
    /// events in; Teleop messages, haptic requests and the status state out. A toggles Engage, and
    /// Engage ends on its own when the Controller stays untracked past the grace, the headset
    /// comes off, the app loses focus, the tracking space is recentered or its boundary changes,
    /// the Controller jumps farther in one frame than a hand can, B is pressed, a Hand Menu opens
    /// or AR Mode is left. Every
    /// end holds the pump first (pump off while still Engaged), so nothing ever blows on its own.
    /// The pump buttons act on presses and releases only while Engaged.
    /// </summary>
    public sealed class TeleopSession
    {
        /// <summary>The most untracked frames <see cref="TrackingGraceFrames"/> allows.</summary>
        public const int MaxTrackingGraceFrames = 10;

        private const int StopRepeats = 3;   // UDP may drop one
        private const int ReleaseRepeats = 2;   // after the first, spaced to outlast a burst loss
        private const double ReleaseRepeatSeconds = 0.1;

        private TeleopFrame _last;
        private float _lastTrackedX, _lastTrackedY, _lastTrackedZ;
        private double _settleEndTime = double.NegativeInfinity;
        private int _untrackedFrames;
        private int _trackingGraceFrames = 2;
        private bool _isMenuOpen;
        private float _scale = 1f;
        private float _yawDeg;
        private EngageArrow _engageArrow;   // placed at Engage; shown only while Engaged
        private float _zOffset;
        private bool _isTriggerLive;   // pressed during this Engage and still held
        private bool _isGripLive;
        private double _nextPoseTime;
        private int _releasesLeft;
        private double? _nextReleaseTime;   // null = timed from the next Tick
        private double _bootStart;
        private bool _hasReleasedSinceBoot;   // a button held at boot start must be let go first

        /// <summary>Raised with each Teleop message to send, in order.</summary>
        public event Action<string> Sent;

        /// <summary>Raised when the Controller should pulse.</summary>
        public event Action<TeleopHaptic> HapticRequested;

        /// <summary>Poses sent per second while Engaged.</summary>
        public float PoseHz { get; set; } = 20f;

        /// <summary>Z nudge speed with the stick fully tilted (metres per second).</summary>
        public float NudgeSpeed { get; set; } = 0.05f;

        /// <summary>
        /// Untracked frames in a row that Engage survives; it ends on the next one. 0..10, tuned
        /// on the headset (ADR-0026).
        /// </summary>
        public int TrackingGraceFrames
        {
            get => _trackingGraceFrames;
            set => _trackingGraceFrames = Math.Max(0, Math.Min(MaxTrackingGraceFrames, value));
        }

        /// <summary>
        /// The farthest the Controller may move in one frame while Engaged (metres), measured from
        /// the last tracked pose; farther ends Engage before that pose is sent. Tuned on the
        /// headset (#326).
        /// </summary>
        public float MaxPoseJump { get; set; } = 0.05f;

        /// <summary>
        /// How long A is refused after a recenter or a boundary change (seconds); each new event
        /// restarts it (#326).
        /// </summary>
        public double RecenterSettleSeconds { get; set; } = 0.5;

        /// <summary>The arm follows the right Controller.</summary>
        public bool IsEngaged { get; private set; }

        /// <summary>The pump mode last asked of the Bridge; Off is holding.</summary>
        public PumpMode Pump { get; private set; }

        /// <summary>
        /// The scale sent with the next Engage: 0.25, 0.5 or 1 (the Bridge never accepts more than
        /// 1x). A value that is not one of them is ignored.
        /// </summary>
        public float Scale
        {
            get => _scale;
            set { if (TeleopChoices.IsScale(value)) _scale = value; }
        }

        /// <summary>How long the HUD Boot runs unless skipped (seconds).</summary>
        public double BootSeconds { get; set; } = 2.0;

        /// <summary>The HUD Boot is running: A does not Engage until it ends or is skipped. B
        /// (Stop) is never held back by it.</summary>
        public bool IsBooting { get; private set; }

        /// <summary>Starts the HUD Boot at this clock time: every entry to AR Mode (ADR-0026).
        /// </summary>
        public void StartBoot(double time)
        {
            _bootStart = time;
            IsBooting = true;
            _hasReleasedSinceBoot = false;
        }

        /// <summary>Seconds since the HUD Boot began; 0 when none runs.</summary>
        public double BootElapsedSeconds(double time) =>
            IsBooting ? Math.Max(0, time - _bootStart) : 0;

        /// <summary>Why the last Engage ended; None before the first end.</summary>
        public TeleopEndReason LastEnd { get; private set; }

        /// <summary>The hint shown while not Engaged in AR Mode (ADR-0026): point the Controller
        /// the way the arm reaches, not at the arm, then press A.</summary>
        public const string EngageHint =
            "ชี้ Controller ไปทางที่แขนเอื้อมไป (ไม่ใช่ที่แขน) แล้วกด A";

        /// <summary>
        /// What the HUD shows now, from this session and the Robot Panel's view. The hint shows
        /// only while not Engaged in AR Mode.
        /// </summary>
        public TeleopHudState HudState(RobotPanelView robot, AppMode mode, double time)
        {
            var booting = IsBooting && time < _bootStart + BootSeconds;
            return new TeleopHudState
            {
                Mode = mode,
                IsEngaged = IsEngaged,
                Scale = Scale,
                Pump = Pump,
                LinkAlive = robot.LinkAlive,
                RobotMode = robot.Mode,
                ErrorId = robot.ErrorId,
                StopLatched = robot.StopLatched,
                LastEnd = LastEnd,
                Hint = !IsEngaged && mode == AppMode.Ar ? EngageHint : null,
                IsBooting = booting,
                BootElapsedSeconds = booting ? BootElapsedSeconds(time) : 0,
                IsBootLinkOk = robot.LinkAlive,
                IsBootModeOk = robot.LinkAlive && robot.Mode == "enabled",
                IsBootPumpOk = robot.LinkAlive,   // Robot Status always carries the pump (suction)
                EngageArrow = IsEngaged ? _engageArrow : null,
            };
        }

        /// <summary>Degrees clockwise from above of a floor direction (ADR-0026).</summary>
        public static float YawDegrees(float forwardX, float forwardZ) =>
            (float)(Math.Atan2(forwardX, forwardZ) * 180.0 / Math.PI);

        /// <summary>Feed one frame of input; sends whatever it calls for.</summary>
        public void Tick(TeleopFrame frame)
        {
            RepeatRelease(frame.Time);
            if (IsBooting && frame.Time >= _bootStart + BootSeconds) IsBooting = false;
            var skipsBoot = IsBooting && _hasReleasedSinceBoot && frame.IsAnyButtonHeld;
            if (!frame.IsAnyButtonHeld) _hasReleasedSinceBoot = true;
            if (frame.IsPoseDegraded) frame.IsTracked = false;
            if (frame.IsRecentered || frame.IsBoundaryChanged)
                _settleEndTime = frame.Time + RecenterSettleSeconds;
            _untrackedFrames = frame.IsTracked ? 0 : _untrackedFrames + 1;
            if (Pressed(frame.IsStopHeld, _last.IsStopHeld))
            {
                Stop();   // B wins over an A pressed in the same frame
            }
            else
            {
                var hasEndedNow = EndOnLostConditions(frame);
                if (Pressed(frame.IsHomeHeld, _last.IsHomeHeld))
                {
                    Home();   // ends Engage before a pump edge in this frame is followed
                }
                else if (Pressed(frame.IsEngageHeld, _last.IsEngageHeld))
                {
                    if (IsEngaged) End(TeleopEndReason.Toggled);
                    else if (!hasEndedNow && CanEngage(frame)) Start(frame);
                }
                else if (IsEngaged)
                {
                    Follow(frame);
                }
            }
            if (skipsBoot) IsBooting = false;   // after the decisions: this press never Engages
            if (frame.IsTracked)
            {
                _lastTrackedX = frame.X;
                _lastTrackedY = frame.Y;
                _lastTrackedZ = frame.Z;
            }
            _last = frame;
        }

        /// <summary>A Hand Menu opened: Engage ends (a pause, not a stop) and A waits.</summary>
        public void MenuOpened()
        {
            _isMenuOpen = true;
            if (IsEngaged) End(TeleopEndReason.MenuOpened);
        }

        /// <summary>The Hand Menu closed; Engage stays off until A is pressed again.</summary>
        public void MenuClosed() => _isMenuOpen = false;

        /// <summary>
        /// Called before the switch to Game Mode is acted on: Engage ends first. Nothing is
        /// latched, so a switch that fails leaves Teleop usable in this scene.
        /// </summary>
        public void LeaveArMode()
        {
            if (IsEngaged) End(TeleopEndReason.LeftArMode);
        }

        /// <summary>
        /// Sends the arm Home, ending Engage first. Only the Teleop scene (AR Mode) has a session;
        /// the Game Mode menu disables its Home slot.
        /// </summary>
        public void Home()
        {
            if (IsEngaged) End(TeleopEndReason.Home);
            Send(TeleopMessages.Home);
        }

        /// <summary>
        /// Ends Engage from outside the input (the scene disabled, the Robot Address changed),
        /// sending to the current target before it goes.
        /// </summary>
        public void Interrupt()
        {
            if (IsEngaged) End(TeleopEndReason.Interrupted);
            // Often no Tick follows: the repeats still owed go out now.
            for (; _releasesLeft > 0; _releasesLeft--) Send(TeleopMessages.Release);
        }

        private void OweReleases()
        {
            _releasesLeft = ReleaseRepeats;
            _nextReleaseTime = null;
        }

        // A lost Release would leave the arm following and the pump on; the Bridge holds the pump
        // on every Release.
        private void RepeatRelease(double time)
        {
            if (_releasesLeft == 0) return;
            _nextReleaseTime ??= time + ReleaseRepeatSeconds;
            if (time < _nextReleaseTime) return;
            Send(TeleopMessages.Release);
            _releasesLeft--;
            _nextReleaseTime = null;
        }

        private static bool Pressed(bool isHeld, bool wasHeld) => isHeld && !wasHeld;

        private bool CanEngage(TeleopFrame frame) =>
            !IsBooting && !_isMenuOpen && frame.IsTracked && frame.IsUserPresent && frame.HasFocus
            && frame.Time >= _settleEndTime;

        // True when it ended Engage: an A pressed in that frame neither toggles nor re-Engages.
        private bool EndOnLostConditions(TeleopFrame frame)
        {
            if (!IsEngaged) return false;
            if (!frame.IsUserPresent) End(TeleopEndReason.HeadsetOff);
            else if (!frame.HasFocus) End(TeleopEndReason.FocusLost);
            else if (frame.IsRecentered) End(TeleopEndReason.Recentered);
            else if (frame.IsBoundaryChanged) End(TeleopEndReason.BoundaryChanged);
            else if (_untrackedFrames > TrackingGraceFrames) End(TeleopEndReason.TrackingLost);
            else if (frame.IsTracked && IsJump(frame)) End(TeleopEndReason.PoseJump);
            return !IsEngaged;
        }

        // The relative mapping would carry a tracking-space jump to the arm (ADR-0017). Measured
        // from the last tracked pose, however many untracked frames came between; exactly the
        // limit is allowed.
        private bool IsJump(TeleopFrame frame)
        {
            double dx = frame.X - _lastTrackedX;
            double dy = frame.Y - _lastTrackedY;
            double dz = frame.Z - _lastTrackedZ;
            double limit = MaxPoseJump;
            return dx * dx + dy * dy + dz * dz > limit * limit;
        }

        private void Stop()
        {
            if (IsEngaged)
            {
                HoldPump();
                OweReleases();   // the Stops go out together and may be lost together
                IsEngaged = false;
                LastEnd = TeleopEndReason.Stopped;
            }
            for (var i = 0; i < StopRepeats; i++) Send(TeleopMessages.Stop);
            HapticRequested?.Invoke(TeleopHaptic.Stop);
        }

        private void Follow(TeleopFrame frame)
        {
            FollowPump(frame);
            if (!frame.IsTracked) return;   // a pose is never guessed, nor nudged blind
            _zOffset += frame.StickY * NudgeSpeed * (float)(frame.Time - _last.Time);
            SendPose(frame);
        }

        private void Start(TeleopFrame frame)
        {
            _yawDeg = YawDegrees(frame.ForwardX, frame.ForwardZ);
            _engageArrow = new EngageArrow(frame.X, frame.Y, frame.Z, _yawDeg);
            // Owed repeats: one goes first (engage alone leaves the pump as it is), none after.
            if (_releasesLeft > 0) Send(TeleopMessages.Release);
            _releasesLeft = 0;
            _zOffset = 0f;
            _isTriggerLive = _isGripLive = false;
            _nextPoseTime = frame.Time;
            Send(TeleopMessages.Engage(frame.X, frame.Y, frame.Z, _yawDeg, Scale));
            IsEngaged = true;
            HapticRequested?.Invoke(TeleopHaptic.EngageStart);
        }

        private void End(TeleopEndReason reason)
        {
            HoldPump();
            Send(TeleopMessages.Release);
            OweReleases();
            IsEngaged = false;
            LastEnd = reason;
            HapticRequested?.Invoke(TeleopHaptic.EngageEnd);
        }

        // While still Engaged: the Bridge refuses pump once Engage has ended (ADR-0026).
        private void HoldPump()
        {
            if (Pump != PumpMode.Off) SetPump(PumpMode.Off);
        }

        // The pump follows the buttons held now: Trigger sucks, else Grip blows, else it holds
        // (decided 2026-12-08). Both held: suck wins, as blowing drops the Gem Piece. A button
        // counts only once pressed during this Engage while tracked: one held across Engage start
        // or pressed blind in the grace waits for a fresh press. A release always counts. A Grip
        // held while sucking is dropped, so lifting the Trigger holds and never blows: blowing
        // needs a fresh Grip press after the Trigger is let go.
        private void FollowPump(TeleopFrame frame)
        {
            if (frame.IsTracked)
            {
                _isTriggerLive |= Pressed(frame.IsTriggerHeld, _last.IsTriggerHeld);
                _isGripLive |= Pressed(frame.IsGripHeld, _last.IsGripHeld) && !_last.IsTriggerHeld;
            }
            _isTriggerLive &= frame.IsTriggerHeld;
            _isGripLive &= frame.IsGripHeld && !_isTriggerLive;
            var mode = _isTriggerLive ? PumpMode.Suck
                : _isGripLive ? PumpMode.Blow
                : PumpMode.Off;
            if (mode != Pump) SetPump(mode);
        }

        private void SetPump(PumpMode mode)
        {
            Send(TeleopMessages.Pump(mode));
            Pump = mode;
        }

        private void SendPose(TeleopFrame frame)
        {
            if (frame.Time < _nextPoseTime) return;
            _nextPoseTime = frame.Time + 1.0 / PoseHz;
            Send(TeleopMessages.Pose(frame.X, frame.Y + _zOffset, frame.Z));
        }

        private void Send(string message) => Sent?.Invoke(message);
    }
}
