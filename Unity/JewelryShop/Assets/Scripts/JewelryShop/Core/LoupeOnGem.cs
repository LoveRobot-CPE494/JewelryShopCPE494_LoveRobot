using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables of the Loupe-on-Gem rule (ADR-0032). Distances are metres from the
    /// Loupe to the held Gem Model's centre.</summary>
    [Serializable]
    public struct LoupeOnGemSettings
    {
        /// <summary>The Loupe View shows once the Loupe is this close.</summary>
        public float ShowDistanceM;
        /// <summary>It hides only past this (larger than show: no flicker at the edge).</summary>
        public float HideDistanceM;
        /// <summary>The copy floats this far behind the Loupe, on the head-to-Loupe line.</summary>
        public float CopyDistanceM;
        /// <summary>When on, the Loupe's forward must also point at the Gem Model.</summary>
        public bool IsFacingRequired;
        /// <summary>Facing: shows within this angle (degrees) of the Gem Model.</summary>
        public float ShowAngleDegrees;
        /// <summary>Facing: hides only past this angle (degrees).</summary>
        public float HideAngleDegrees;

        /// <summary>The ADR-0032 defaults.</summary>
        public static LoupeOnGemSettings Defaults => new LoupeOnGemSettings
        {
            ShowDistanceM = 0.10f,
            HideDistanceM = 0.15f,
            CopyDistanceM = 0.30f,
            IsFacingRequired = false,
            ShowAngleDegrees = 45f,
            HideAngleDegrees = 60f,
        };
    }

    /// <summary>The rule's answer: shown or not, and where the copy goes.</summary>
    public readonly struct LoupeOnGemResult
    {
        /// <summary>A result from its parts.</summary>
        public LoupeOnGemResult(bool isShown, InclusionVec3 copyPosition)
        {
            IsShown = isShown;
            CopyPosition = copyPosition;
        }

        /// <summary>True while the Loupe View should show.</summary>
        public bool IsShown { get; }
        /// <summary>Where the copy goes: behind the Loupe on the head-to-Loupe line.</summary>
        public InclusionVec3 CopyPosition { get; }
    }

    /// <summary>The rule for the Loupe View: a held Loupe held up to a held Gem Model shows the
    /// copy just behind the Loupe, as if seen through it (ADR-0032).</summary>
    public static class LoupeOnGem
    {
        /// <summary>Returns whether the Loupe View shows and where its copy goes. Feed last
        /// frame's IsShown back in as <paramref name="wasShown"/>. A hide limit below its show
        /// limit counts as equal to it, so the view cannot flicker every frame.</summary>
        public static LoupeOnGemResult Next(InclusionVec3 loupe, InclusionVec3 loupeForward,
            InclusionVec3 gem, InclusionVec3 head, bool isLoupeHeld, bool isGemHeld,
            bool wasShown, LoupeOnGemSettings settings)
        {
            var copy = CopyPosition(loupe, loupeForward, head, settings.CopyDistanceM);
            if (!isLoupeHeld || !isGemHeld) return new LoupeOnGemResult(false, copy);

            var toGem = Sub(gem, loupe);
            var distance = Length(toGem);
            var isNear = distance <= (wasShown
                ? Math.Max(settings.HideDistanceM, settings.ShowDistanceM)
                : settings.ShowDistanceM);
            if (isNear && settings.IsFacingRequired && distance > 1e-6f)
            {
                var cosine = Dot(loupeForward, toGem) / (Length(loupeForward) * distance);
                var angle = (float)(
                    Math.Acos(Math.Max(-1f, Math.Min(1f, cosine))) * 180.0 / Math.PI);
                isNear = angle <= (wasShown
                    ? Math.Max(settings.HideAngleDegrees, settings.ShowAngleDegrees)
                    : settings.ShowAngleDegrees);
            }
            return new LoupeOnGemResult(isNear, copy);
        }

        // Falls back to straight out along the Loupe when the head sits on the Loupe.
        private static InclusionVec3 CopyPosition(
            InclusionVec3 loupe, InclusionVec3 forward, InclusionVec3 head, float distance)
        {
            var line = Sub(loupe, head);
            if (Length(line) < 1e-6f) line = forward;
            var length = Length(line);
            if (length < 1e-6f) return loupe;
            var scale = distance / length;
            return new InclusionVec3(
                loupe.X + line.X * scale, loupe.Y + line.Y * scale,
                loupe.Z + line.Z * scale);
        }

        private static InclusionVec3 Sub(InclusionVec3 a, InclusionVec3 b) =>
            new InclusionVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        private static float Dot(InclusionVec3 a, InclusionVec3 b) =>
            a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        private static float Length(InclusionVec3 a) => (float)Math.Sqrt(Dot(a, a));
    }
}
