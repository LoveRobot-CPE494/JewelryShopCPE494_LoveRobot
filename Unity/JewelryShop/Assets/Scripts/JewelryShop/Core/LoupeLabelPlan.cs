using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables for the enlarged copy's size (ADR-0043).</summary>
    [Serializable]
    public struct LoupeLabelPlanSettings
    {
        /// <summary>Gem distance behind the lens where the copy is largest, in metres.</summary>
        public float NearBehindM;
        /// <summary>Gem distance behind the lens where the copy is smallest, in metres.</summary>
        public float FarBehindM;
        /// <summary>Copy diameter as a fraction of the lens diameter at the near distance.</summary>
        public float NearFraction;
        /// <summary>Copy diameter as a fraction of the lens diameter at the far distance.</summary>
        public float FarFraction;
        /// <summary>Gap between the copy or rim and the Halo Ring, in metres.</summary>
        public float RingGapM;

        public static LoupeLabelPlanSettings Defaults => new LoupeLabelPlanSettings
        {
            NearBehindM = 0.04f,
            FarBehindM = 0.30f,
            NearFraction = 1.5f,
            FarFraction = 0.9f,
            RingGapM = 0.01f,
        };
    }

    /// <summary>The Loupe label plan: how big the copy is and where the Halo Ring sits.</summary>
    public static class LoupeLabelPlan
    {
        /// <summary>Copy diameter in metres: linear in the Gem's distance behind the lens,
        /// clamped outside the near and far distances.</summary>
        public static float CopyDiameterM(
            float gemBehindM, float lensDiameterM, LoupeLabelPlanSettings settings)
        {
            var span = settings.FarBehindM - settings.NearBehindM;
            var t = span > 1e-6f ? (gemBehindM - settings.NearBehindM) / span : 0f;
            t = Math.Max(0f, Math.Min(1f, t));
            var near = settings.NearFraction;
            var fraction = near + (settings.FarFraction - near) * t;
            return lensDiameterM * fraction;
        }

        /// <summary>Halo Ring radius in metres: just outside the copy or the rim, whichever is
        /// bigger.</summary>
        public static float RingRadiusM(
            float copyDiameterM, float lensDiameterM, LoupeLabelPlanSettings settings) =>
            Math.Max(copyDiameterM, lensDiameterM) * 0.5f + settings.RingGapM;
    }
}
