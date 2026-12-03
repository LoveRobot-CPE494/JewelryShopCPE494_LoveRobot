using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables of the Viewing Zone (ADR-0031): a box in front of the eyes.</summary>
    [Serializable]
    public struct ViewingZoneSettings
    {
        /// <summary>Inner zone starts this far in front of the eyes (m).</summary>
        public float NearM;
        /// <summary>Inner zone ends this far in front of the eyes (m).</summary>
        public float FarM;
        /// <summary>Inner zone width and height (m).</summary>
        public float SizeM;
        /// <summary>The outer zone is the inner box scaled by this about its centre.</summary>
        public float OuterScale;
        /// <summary>The panel keeps its side until the Gem Model is this far past the middle (m).
        /// </summary>
        public float SwitchDistanceM;

        public static ViewingZoneSettings Defaults => new ViewingZoneSettings
        {
            NearM = 0.20f,
            FarM = 0.45f,
            SizeM = 0.25f,
            OuterScale = 1.5f,
            SwitchDistanceM = 0.04f,
        };
    }

    /// <summary>What the Viewing Zone remembers between frames, and gives back.</summary>
    public readonly struct ViewingZoneState
    {
        public ViewingZoneState(bool isInZone, bool isPanelOnRight)
        {
            IsInZone = isInZone;
            IsPanelOnRight = isPanelOnRight;
        }

        /// <summary>The Gem Model is in the zone: opened by the inner box, kept by the outer.
        /// </summary>
        public bool IsInZone { get; }

        /// <summary>True when the panel is on the right, which is when the Gem Model is in the
        /// left half of the view; false when the panel is on the left.</summary>
        public bool IsPanelOnRight { get; }
    }

    /// <summary>The rule for the Viewing Zone and the side the Gem Details Panel takes
    /// (ADR-0031).</summary>
    public static class ViewingZone
    {
        /// <summary>
        /// Head-space position (right, up, forward in metres) of the held Gem Model, and last
        /// frame's state, in; this frame's state out. Feed the result back in next frame.
        /// </summary>
        public static ViewingZoneState Next(float right, float up, float forward,
            ViewingZoneState previous, ViewingZoneSettings s)
        {
            var inZone = Inside(right, up, forward, previous.IsInZone ? s.OuterScale : 1f, s);
            var onRight = previous.IsPanelOnRight;
            if (inZone && !previous.IsInZone) onRight = right < 0f; // on opening, from the half
            else if (inZone && onRight && right > s.SwitchDistanceM) onRight = false;
            else if (inZone && !onRight && right < -s.SwitchDistanceM) onRight = true;
            return new ViewingZoneState(inZone, onRight);
        }

        private static bool Inside(float right, float up, float forward, float scale,
            ViewingZoneSettings s)
        {
            var halfDepth = (s.FarM - s.NearM) * 0.5f * scale;
            var centre = (s.FarM + s.NearM) * 0.5f;
            var halfSize = s.SizeM * 0.5f * scale;
            return Math.Abs(forward - centre) <= halfDepth
                && Math.Abs(right) <= halfSize
                && Math.Abs(up) <= halfSize;
        }
    }
}
