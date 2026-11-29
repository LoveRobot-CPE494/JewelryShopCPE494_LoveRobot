using System;

namespace JewelryShop.Core
{
    /// <summary>The wall-lifted Staff camera at full lift: how high, how far down, how wide.</summary>
    public readonly struct LiftedCameraPose
    {
        /// <summary>A pose: height above the pivot, downward tilt, field of view, fallback flag.</summary>
        public LiftedCameraPose(float heightMeters, float pitchDownDegrees, float fovDegrees,
            bool useFirstPerson)
        {
            HeightMeters = heightMeters;
            PitchDownDegrees = pitchDownDegrees;
            FovDegrees = fovDegrees;
            UseFirstPerson = useFirstPerson;
        }

        /// <summary>Camera height above the eye pivot.</summary>
        public float HeightMeters { get; }

        /// <summary>Downward tilt; 0 is level, 90 is straight down.</summary>
        public float PitchDownDegrees { get; }

        /// <summary>Vertical field of view, already eased by the lift blend.</summary>
        public float FovDegrees { get; }

        /// <summary>Too little headroom for a lift: use the first-person view instead.</summary>
        public bool UseFirstPerson { get; }
    }

    /// <summary>High over-the-shoulder pose for a tight corner (011-01).</summary>
    public static class StaffCameraLift
    {
        // The pivot may sit this share of the half field of view off the frame centre.
        private const float FrustumShare = 0.9f;
        private const float MaxPitchDegrees = 89f;
        private const float RadiansToDegrees = 180f / (float)Math.PI;

        /// <summary>
        /// The lifted pose for a squeezed camera: raised to the lesser of the configured lift and
        /// the room under the ceiling, tilted toward the floor ahead of her, never past the
        /// configured steepest pitch.
        /// </summary>
        /// <param name="backMeters">Free room behind the pivot, horizontally.</param>
        /// <param name="mousePitchDegrees">Look-down offset from the mouse; positive looks down.</param>
        /// <param name="headroomMeters">Gap from the pivot up to the ceiling; infinity if none.</param>
        /// <param name="blend">0 = no lift, 1 = full lift; only the field of view uses it.</param>
        public static LiftedCameraPose Compute(CameraSettings settings, float backMeters,
            float mousePitchDegrees, float baseFovDegrees, float headroomMeters, float blend)
        {
            var fullFov = baseFovDegrees + settings.FovBoostDegrees;
            var fov = baseFovDegrees + settings.FovBoostDegrees * Math.Min(1f, Math.Max(0f, blend));
            if (headroomMeters < settings.MinHeadroomMeters)
                return new LiftedCameraPose(0f, 0f, fov, true);

            var height = Math.Max(0f, Math.Min(settings.LiftHeightMeters,
                headroomMeters - settings.CeilingMarginMeters));
            var back = Math.Max(0f, backMeters);
            // Under a low lintel she is lifted only a little: that lands inside her head.
            if (IsInsideHead(settings, height, back))
                return new LiftedCameraPose(0f, 0f, fov, true);

            // Aim at the floor ahead of her, not at her head: she sits low, the room fills the rest.
            var aim = AtanDegrees((height + settings.EyeHeightMeters) /
                (back + settings.AimAheadMeters));
            var pitch = aim + mousePitchDegrees;
            // Keep her eye pivot in frame first; the pitch range below has the last word.
            var pivotPitch = height > 0f || back > 0f ? AtanDegrees(height / back) : 0f;
            var slack = FrustumShare * fullFov / 2f;
            pitch = Math.Max(pivotPitch - slack, Math.Min(pivotPitch + slack, pitch));
            pitch = Math.Min(settings.LiftedMaxPitchDegrees,
                Math.Max(settings.LiftedMinPitchDegrees, pitch));
            return new LiftedCameraPose(height, Math.Min(MaxPitchDegrees, pitch), fov, false);
        }

        /// <summary>Whether a camera this far above and behind her eye pivot is inside her head.</summary>
        public static bool IsInsideHead(CameraSettings settings, float heightMeters,
            float backMeters) =>
            Math.Sqrt(heightMeters * heightMeters + backMeters * backMeters) <
            settings.HeadClearMeters;

        // Atan of a ratio, so back = 0 gives 90 degrees instead of a division fault.
        private static float AtanDegrees(float ratio) =>
            float.IsInfinity(ratio) ? 90f : (float)Math.Atan(ratio) * RadiansToDegrees;
    }
}
