using System;

namespace JewelryShop.Core
{
    /// <summary>Distances and sizes for the Viewing Zone (ADR-0031).</summary>
    [Serializable]
    public struct ViewingZoneSettings
    {
        /// <summary>Minimum horizontal distance to open the panel (m).</summary>
        public float NearM;
        /// <summary>Maximum horizontal distance to open the panel (m).</summary>
        public float FarM;
        /// <summary>Vertical size of the inner zone (m).</summary>
        public float SizeM;
        /// <summary>Scales the vertical size and depth band for keeping the panel open.</summary>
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

        /// <summary>The Gem Model is inside the opening or retention zone.</summary>
        public bool IsInZone { get; }

        /// <summary>True when the panel is on the right, which is when the Gem Model is in the
        /// left half of the view; false when the panel is on the left.</summary>
        public bool IsPanelOnRight { get; }
    }

    /// <summary>The Viewing Zone determines when and where the Gem Details Panel appears.</summary>
    public static class ViewingZone
    {
        /// <summary>Updates the zone using level head axes and the previous zone state.</summary>
        public static ViewingZoneState Next(float rightM, float upM, float forwardM,
            ViewingZoneState previous, ViewingZoneSettings settings)
        {
            var radiusSquaredM2 = rightM * rightM + forwardM * forwardM;
            // Allow rounding at the left and right edges (90 degrees from the front).
            var isAtFrontOrSide = forwardM >= -0.001f;
            var outerScale = Math.Max(1f, settings.OuterScale);
            var halfHeightM = settings.SizeM * 0.5f;
            var outerFarM = settings.FarM
                + (settings.FarM - settings.NearM) * 0.5f * (outerScale - 1f);
            var isInZone = previous.IsInZone
                ? radiusSquaredM2 <= outerFarM * outerFarM
                    && Math.Abs(upM) <= halfHeightM * outerScale
                : isAtFrontOrSide && radiusSquaredM2 >= settings.NearM * settings.NearM
                    && radiusSquaredM2 <= settings.FarM * settings.FarM
                    && Math.Abs(upM) <= halfHeightM;
            var isPanelOnRight = previous.IsPanelOnRight;
            if (isInZone && isAtFrontOrSide
                && (!previous.IsInZone || Math.Abs(rightM) > settings.SwitchDistanceM))
                isPanelOnRight = rightM < 0f;
            return new ViewingZoneState(isInZone, isPanelOnRight);
        }
    }
}
