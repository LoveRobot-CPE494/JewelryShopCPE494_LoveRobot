using System;

namespace JewelryShop.Core
{
    /// <summary>The hand holding the Customer's Gem Model.</summary>
    public enum CustomerHand : byte { None, Left, Right }

    /// <summary>A tracked position and quaternion in Storefront world space.</summary>
    public struct CustomerTrackedPose
    {
        /// <summary>Whether both position and rotation are tracked.</summary>
        public bool IsTracked;
        /// <summary>Position in meters.</summary>
        public float X, Y, Z;
        /// <summary>Unit quaternion components.</summary>
        public float RotationX, RotationY, RotationZ, RotationW;

        internal bool HasChanged(in CustomerTrackedPose other)
        {
            if (IsTracked != other.IsTracked) return true;
            if (!IsTracked) return false;

            // q and -q describe the same rotation.
            var dot = RotationX * other.RotationX + RotationY * other.RotationY
                + RotationZ * other.RotationZ + RotationW * other.RotationW;
            var sign = dot < 0f ? -1f : 1f;
            return CustomerPose.Far(X, other.X, CustomerPose.PositionEpsilonMeters)
                || CustomerPose.Far(Y, other.Y, CustomerPose.PositionEpsilonMeters)
                || CustomerPose.Far(Z, other.Z, CustomerPose.PositionEpsilonMeters)
                || CustomerPose.Far(RotationX, sign * other.RotationX, CustomerPose.RotationEpsilon)
                || CustomerPose.Far(RotationY, sign * other.RotationY, CustomerPose.RotationEpsilon)
                || CustomerPose.Far(RotationZ, sign * other.RotationZ, CustomerPose.RotationEpsilon)
                || CustomerPose.Far(RotationW, sign * other.RotationW, CustomerPose.RotationEpsilon);
        }
    }

    /// <summary>What the Quest tells the Staff Console about the Customer.</summary>
    public struct CustomerPose
    {
        /// <summary>Headset and both controller grips in Storefront world space.</summary>
        public CustomerTrackedPose Head, LeftGrip, RightGrip;
        /// <summary>Body anchor on the Storefront floor, in meters.</summary>
        public float BodyX, BodyZ;
        /// <summary>Head yaw on the floor plane, in degrees.</summary>
        public float HeadYawDegrees;
        /// <summary>The Gem Model's <see cref="GemKeyCode"/>, or None when empty.</summary>
        public byte GemCode;
        /// <summary>The hand that holds the Gem Model.</summary>
        public CustomerHand GemHand;
        /// <summary>True while the Payment Card is out of the Card Pocket (ADR-0033).</summary>
        public bool IsCardOut;
        /// <summary>Travels with the pose so the Staff Console can play Jumping0 and lift Alice
        /// (#185).</summary>
        public bool IsAirborne;
        /// <summary>Changes after an applied XRI teleport, warp, or tracking-origin reset.</summary>
        public ushort ResetSequence;
        /// <summary>Payment Card position in meters; zero while it is in the Card Pocket.</summary>
        public float CardX, CardY, CardZ;
        /// <summary>Payment Card rotation as a unit quaternion; zero while it is in the Card
        /// Pocket.</summary>
        public float CardRotX, CardRotY, CardRotZ, CardRotW;

        /// <summary>Position changes smaller than this (meters) are headset jitter, not
        /// sent.</summary>
        public const float PositionEpsilonMeters = 0.005f;
        /// <summary>Yaw changes smaller than this (degrees) are not sent.</summary>
        public const float YawEpsilonDegrees = 0.5f;
        /// <summary>Quaternion component changes smaller than this are not sent.</summary>
        public const float RotationEpsilon = 0.002f;

        /// <summary>True when something moved beyond the jitter epsilons (or the held Gem or the
        /// Payment Card's out-of-pocket flag changed); gates network writes.</summary>
        public bool HasChanged(in CustomerPose other)
        {
            return ResetSequence != other.ResetSequence
                || GemCode != other.GemCode || GemHand != other.GemHand
                || IsCardOut != other.IsCardOut
                || IsAirborne != other.IsAirborne
                || Far(CardX, other.CardX, PositionEpsilonMeters)
                || Far(CardY, other.CardY, PositionEpsilonMeters)
                || Far(CardZ, other.CardZ, PositionEpsilonMeters)
                || Far(CardRotX, other.CardRotX, RotationEpsilon)
                || Far(CardRotY, other.CardRotY, RotationEpsilon)
                || Far(CardRotZ, other.CardRotZ, RotationEpsilon)
                || Far(CardRotW, other.CardRotW, RotationEpsilon)
                || Far(BodyX, other.BodyX, PositionEpsilonMeters)
                || Far(BodyZ, other.BodyZ, PositionEpsilonMeters)
                || Math.Abs(CustomerPoseSmoother.ShortestDeltaDegrees(
                    HeadYawDegrees, other.HeadYawDegrees)) > YawEpsilonDegrees
                || Head.HasChanged(other.Head)
                || LeftGrip.HasChanged(other.LeftGrip)
                || RightGrip.HasChanged(other.RightGrip);
        }

        internal static bool Far(float a, float b, float epsilon) => Math.Abs(a - b) > epsilon;
    }

    /// <summary>
    /// A one-slot mailbox for the Customer's latest pose. The scene object that knows it writes
    /// it; the one that needs it reads it. The StaffLinkBehaviour owns it and hands it out, and
    /// Networking moves it across the link, so only Networking sees Netcode (ADR-0008/0010).
    /// </summary>
    public sealed class CustomerPoseMailbox
    {
        /// <summary>True while a Customer is attached and has published a pose.</summary>
        public bool IsAvailable { get; private set; }

        /// <summary>The last published pose; meaningful only while
        /// <see cref="IsAvailable"/>.</summary>
        public CustomerPose Latest { get; private set; }

        /// <summary>Changes on the first sample from a new connection or after a clear.</summary>
        public uint StreamVersion { get; private set; }

        /// <summary>Store a new pose and mark the mailbox available.</summary>
        public void Publish(in CustomerPose pose, bool startsNewStream = false)
        {
            if (!IsAvailable || startsNewStream) StreamVersion++;
            Latest = pose;
            IsAvailable = true;
        }

        /// <summary>Drop the pose (disconnect, or the source stopped); readers see
        /// unavailable.</summary>
        public void Clear() => IsAvailable = false;

        /// <summary>
        /// Clear only when the Customer is gone for good: a held Staff Call keeps the last pose
        /// so the Customer Avatar keeps standing while the headset is in AR Mode (ADR-0026).
        /// </summary>
        public void ClearUnlessLinkedOrHeld(bool isLinked, bool isHeld)
        {
            if (!isLinked && !isHeld) Clear();
        }
    }

    /// <summary>One byte on the wire for the held Gem: Cut * 8 + Color, 255 for none.</summary>
    public static class GemKeyCode
    {
        /// <summary>The code for "no Gem in hand".</summary>
        public const byte None = 255;

        /// <summary>The wire code of a Gem.</summary>
        public static byte Encode(GemKey key) => (byte)((int)key.Cut * 8 + (int)key.Color);

        /// <summary>The Gem for a wire code; false for <see cref="None"/> or an unknown
        /// code.</summary>
        public static bool TryDecode(byte code, out GemKey key)
        {
            var cut = code / 8;
            var color = code % 8;
            var isValid = code != None && Enum.IsDefined(typeof(GemCut), cut)
                && Enum.IsDefined(typeof(GemColor), color);
            key = isValid ? new GemKey((GemCut)cut, (GemColor)color) : default;
            return isValid;
        }
    }

    /// <summary>
    /// Smooths the body anchor, head height and yaw. Snaps on a pose reset or a
    /// large position discontinuity such as recentering the headset.
    /// </summary>
    public sealed class CustomerPoseSmoother
    {
        /// <summary>A horizontal gap larger than this snaps without a teleport signal.</summary>
        public const float TeleportSnapMeters = 1f;
        private const float FollowRatePerSecond = 15f;

        /// <summary>The smoothed body placement.</summary>
        public struct Result
        {
            /// <summary>Position in meters.</summary>
            public float X, Y, Z;
            /// <summary>Yaw in degrees.</summary>
            public float YawDegrees;
            /// <summary>True when this step snapped (first sample or teleport) instead of
            /// gliding.</summary>
            public bool IsSnap;
        }

        private Result _current;
        private ushort _resetSequence;
        private bool _hasValue;

        /// <summary>Forget the last placement; the next <see cref="Step"/> snaps.</summary>
        public void Reset() => _hasValue = false;

        /// <summary>Signed turn from <paramref name="from"/> to <paramref name="to"/> by the short
        /// way, in degrees (-180 to 180).</summary>
        public static float ShortestDeltaDegrees(float from, float to) =>
            ((to - from) % 360f + 540f) % 360f - 180f;

        /// <summary>Move toward the target by one frame; snaps on the first sample or a
        /// teleport.</summary>
        public Result Step(float x, float y, float z, float yawDegrees, float deltaSeconds,
            ushort resetSequence = 0)
        {
            var dx = x - _current.X;
            var dy = y - _current.Y;
            var dz = z - _current.Z;
            // Floor distance only: the avatar's feet ignore height.
            var isSnap = !_hasValue || resetSequence != _resetSequence
                || dx * dx + dz * dz > TeleportSnapMeters * TeleportSnapMeters;
            _resetSequence = resetSequence;
            if (isSnap)
                _current = new Result
                {
                    X = x, Y = y, Z = z, YawDegrees = yawDegrees, IsSnap = true
                };
            else
            {
                _current.IsSnap = false;
                var t = 1f - (float)Math.Exp(-FollowRatePerSecond * Math.Max(0f, deltaSeconds));
                _current.X += dx * t;
                _current.Y += dy * t;
                _current.Z += dz * t;
                var yaw = _current.YawDegrees
                    + ShortestDeltaDegrees(_current.YawDegrees, yawDegrees) * t;
                _current.YawDegrees = (yaw % 360f + 360f) % 360f;
            }
            _hasValue = true;
            return _current;
        }
    }

    /// <summary>
    /// Body yaw that lags the head: a glance does not spin the whole body. Holds inside a dead
    /// zone (wide standing, narrow walking) and is dragged along past its edge. Snaps on a
    /// teleport.
    /// </summary>
    public sealed class CustomerBodyYaw
    {
        /// <summary>Head may turn this far from the body before it follows, standing
        /// (degrees).</summary>
        public const float StandingDeadZoneDegrees = 50f;
        /// <summary>No dead zone while walking: stick moves are head-relative, so the body
        /// faces the camera.</summary>
        public const float WalkingDeadZoneDegrees = 0f;
        private const float StandingFollowRatePerSecond = 8f, WalkingFollowRatePerSecond = 15f;
        private float _yaw;
        private bool _hasValue;

        /// <summary>Forget the body yaw; the next <see cref="Step"/> snaps to the head.</summary>
        public void Reset() => _hasValue = false;

        /// <summary>One frame: the body yaw in degrees (0 to 360) for this head yaw.</summary>
        public float Step(float headYawDegrees, bool isWalking, float deltaSeconds, bool isSnap)
        {
            if (!_hasValue || isSnap)
                _yaw = headYawDegrees;
            else
            {
                var zone = isWalking ? WalkingDeadZoneDegrees : StandingDeadZoneDegrees;
                var delta = CustomerPoseSmoother.ShortestDeltaDegrees(_yaw, headYawDegrees);
                var excess = delta - Math.Max(-zone, Math.Min(zone, delta));
                var rate = isWalking ? WalkingFollowRatePerSecond : StandingFollowRatePerSecond;
                var t = 1f - (float)Math.Exp(-rate * Math.Max(0f, deltaSeconds));
                _yaw += excess * t;
            }
            _yaw = (_yaw % 360f + 360f) % 360f;
            _hasValue = true;
            return _yaw;
        }
    }

    /// <summary>
    /// Turns the Customer's head height into a jump: how far to lift the avatar above the floor
    /// (head rise above its last grounded height) and which frame of the jump clip to show.
    /// </summary>
    public sealed class CustomerJump
    {
        /// <summary>Jump clip time of the takeoff foot contact (same clip Cheryll uses).</summary>
        public const float TakeoffPose = 0.36f;
        /// <summary>Jump clip time of the landing foot contact.</summary>
        public const float LandingPose = 0.75f;
        private float _groundedHeadY, _peakLift;
        private bool _hasGround;

        /// <summary>Meters to lift the avatar; 0 on the ground.</summary>
        public float LiftMeters { get; private set; }
        /// <summary>Normalized jump clip time: takeoff pose on the way up, easing to landing on
        /// the way down.</summary>
        public float Pose { get; private set; }

        /// <summary>Forget the grounded height (disconnect, teleport).</summary>
        public void Reset() { _hasGround = false; LiftMeters = _peakLift = 0f; Pose = TakeoffPose; }

        /// <summary>One frame: the smoothed head height and the Quest's in-the-air flag.</summary>
        public void Step(float headY, bool isAirborne)
        {
            if (!isAirborne)
            {
                _groundedHeadY = headY;
                _hasGround = true;
                LiftMeters = _peakLift = 0f;
                Pose = TakeoffPose;
                return;
            }
            // Airborne from the first sample (late join): treat that height as the ground.
            if (!_hasGround) { _groundedHeadY = headY; _hasGround = true; }
            LiftMeters = Math.Max(0f, headY - _groundedHeadY);
            _peakLift = Math.Max(_peakLift, LiftMeters);
            Pose = _peakLift < 0.01f ? TakeoffPose
                : TakeoffPose + (LandingPose - TakeoffPose) * (1f - LiftMeters / _peakLift);
        }
    }

    /// <summary>
    /// Turns the smoothed body placement into the Animator's walk inputs: speed from the XZ
    /// movement, low-passed, with a dead zone. A snap (teleport) counts as no movement.
    /// </summary>
    public sealed class CustomerGait
    {
        /// <summary>Smoothed speed above this starts walking.</summary>
        public const float StartSpeedMetersPerSecond = 0.20f;
        /// <summary>Smoothed speed below this stops walking (lower than start: no
        /// flicker).</summary>
        public const float StopSpeedMetersPerSecond = 0.08f;
        /// <summary>Speed low-pass rate in 1/s (higher follows faster).</summary>
        private const float SmoothRatePerSecond = 8f;
        /// <summary>Walk clip speed scale limits: slower looks like wading, faster like a
        /// jog.</summary>
        public const float MinPlaybackRate = 0.6f, MaxPlaybackRate = 1.8f;
        private readonly float _walkSpeedMetersPerSecond;

        /// <summary>The walk inputs for the Animator.</summary>
        public struct Output
        {
            /// <summary>True while walking.</summary>
            public bool IsMoving;
            /// <summary>Walk blend along the body's facing, -1 to 1.</summary>
            public float Forward;
            /// <summary>Walk blend to the body's right, -1 to 1.</summary>
            public float Right;
            /// <summary>Walk clip speed scale so strides follow the real speed; 1 when
            /// still.</summary>
            public float PlaybackRate;
        }

        /// <param name="walkSpeedMetersPerSecond">Speed that maps to a full walk blend; pass the
        /// Staff Avatar's walk speed so one value tunes both.</param>
        public CustomerGait(float walkSpeedMetersPerSecond) =>
            _walkSpeedMetersPerSecond = Math.Max(0.01f, walkSpeedMetersPerSecond);

        private float _lastX, _lastZ, _velocityX, _velocityZ;
        private bool _hasValue, _isMoving;

        /// <summary>Forget the last placement; the next <see cref="Step"/> reports no
        /// walk.</summary>
        public void Reset()
        {
            _hasValue = false;
            _velocityX = _velocityZ = 0f;
            _isMoving = false;
        }

        /// <summary>One frame of the smoothed body placement.</summary>
        public Output Step(in CustomerPoseSmoother.Result body, float deltaSeconds)
        {
            if (!_hasValue || body.IsSnap)
            {
                _velocityX = _velocityZ = 0f;
                _isMoving = false;
            }
            else if (deltaSeconds > 0f)
            {
                var t = 1f - (float)Math.Exp(-SmoothRatePerSecond * deltaSeconds);
                _velocityX += ((body.X - _lastX) / deltaSeconds - _velocityX) * t;
                _velocityZ += ((body.Z - _lastZ) / deltaSeconds - _velocityZ) * t;
                var speed = (float)Math.Sqrt(_velocityX * _velocityX + _velocityZ * _velocityZ);
                var threshold = _isMoving ? StopSpeedMetersPerSecond : StartSpeedMetersPerSecond;
                _isMoving = speed > threshold;
            }
            _lastX = body.X;
            _lastZ = body.Z;
            _hasValue = true;
            if (!_isMoving) return new Output { PlaybackRate = 1f };

            var yaw = body.YawDegrees * (float)Math.PI / 180f;
            var sin = (float)Math.Sin(yaw);
            var cos = (float)Math.Cos(yaw);
            var forward = _velocityX * sin + _velocityZ * cos;
            var right = _velocityX * cos - _velocityZ * sin;
            var length = (float)Math.Sqrt(forward * forward + right * right);
            // Unit direction lands on the F/B/L/R clips; speed goes into the playback rate
            // instead.
            if (length > 1e-4f) { forward /= length; right /= length; }
            var rate = Math.Min(MaxPlaybackRate,
                Math.Max(MinPlaybackRate, length / _walkSpeedMetersPerSecond));
            return new Output
            {
                IsMoving = true, Forward = forward, Right = right, PlaybackRate = rate
            };
        }
    }
}
