using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables for aligning a held Gem Model behind the Loupe lens.</summary>
    [Serializable]
    public struct LoupeOnGemSettings
    {
        /// <summary>Maximum projected lens radius fraction required to show.</summary>
        public float ShowRadiusFraction;
        /// <summary>Maximum Gem distance behind the lens, in metres.</summary>
        public float ShowMaxBehindM;
        /// <summary>Hide radius fraction; clamped to at least the show radius.</summary>
        public float HideRadiusFraction;
        /// <summary>Hide depth behind the lens; clamped to at least the show depth.</summary>
        public float HideMaxBehindM;
        /// <summary>Distance from the lens toward the Customer for the enlarged copy.</summary>
        public float CopyOffsetM;

        public static LoupeOnGemSettings Defaults => new LoupeOnGemSettings
        {
            ShowRadiusFraction = 1.25f,
            ShowMaxBehindM = 0.30f,
            HideRadiusFraction = 1.75f,
            HideMaxBehindM = 0.35f,
            CopyOffsetM = 0.03f,
        };
    }

    /// <summary>The rule's answer: shown or not, and where the copy goes.</summary>
    public readonly struct LoupeOnGemResult
    {
        public LoupeOnGemResult(bool isShown, InclusionVec3 copyPosition)
        {
            IsShown = isShown;
            CopyPosition = copyPosition;
        }

        public bool IsShown { get; }
        public InclusionVec3 CopyPosition { get; }
    }

    /// <summary>Shows the enlarged copy only when the held Gem is behind and aligned with the lens.
    /// </summary>
    public static class LoupeOnGem
    {
        /// <summary>Feed the previous IsShown value back in to apply the wider hide bounds.</summary>
        public static LoupeOnGemResult Next(InclusionVec3 lens, InclusionVec3 lensForward,
            float lensRadiusM, InclusionVec3 gem, bool isLoupeHeld, bool isGemHeld,
            bool wasShown, LoupeOnGemSettings settings)
        {
            var normalLength = Length(lensForward);
            var copy = normalLength > 1e-6f
                ? Add(lens, Scale(lensForward, -settings.CopyOffsetM / normalLength))
                : lens;
            if (!isLoupeHeld || !isGemHeld || normalLength <= 1e-6f)
                return new LoupeOnGemResult(false, copy);

            var normal = Scale(lensForward, 1f / normalLength);
            var fromLens = Sub(gem, lens);
            var behind = Dot(fromLens, normal);
            var projected = Sub(fromLens, Scale(normal, behind));
            var radiusLimit = lensRadiusM * (wasShown
                ? Math.Max(settings.HideRadiusFraction, settings.ShowRadiusFraction)
                : settings.ShowRadiusFraction);
            var depthLimit = wasShown
                ? Math.Max(settings.HideMaxBehindM, settings.ShowMaxBehindM)
                : settings.ShowMaxBehindM;
            var isShown = behind > 0f && behind <= depthLimit
                && Length(projected) <= Math.Max(0f, radiusLimit);
            return new LoupeOnGemResult(isShown, copy);
        }

        private static InclusionVec3 Add(InclusionVec3 a, InclusionVec3 b) =>
            new InclusionVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        private static InclusionVec3 Scale(InclusionVec3 value, float scale) =>
            new InclusionVec3(value.X * scale, value.Y * scale, value.Z * scale);

        private static InclusionVec3 Sub(InclusionVec3 a, InclusionVec3 b) =>
            new InclusionVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        private static float Dot(InclusionVec3 a, InclusionVec3 b) =>
            a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        private static float Length(InclusionVec3 a) => (float)Math.Sqrt(Dot(a, a));
    }
}
