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
        /// <summary>Gem distance under which the Close stage shows, in metres.</summary>
        public float CloseBehindM;
        /// <summary>Gem distance under which the Middle stage shows, in metres.</summary>
        public float MiddleBehindM;
        /// <summary>How much farther than an edge the Gem must go to leave the nearer stage.</summary>
        public float HysteresisM;
        /// <summary>Most labels at once, in every stage.</summary>
        public int MaxLabels;

        public static LoupeLabelPlanSettings Defaults => new LoupeLabelPlanSettings
        {
            NearBehindM = 0.04f,
            FarBehindM = 0.30f,
            NearFraction = 1.5f,
            FarFraction = 0.9f,
            RingGapM = 0.01f,
            CloseBehindM = 0.10f,
            MiddleBehindM = 0.20f,
            HysteresisM = 0.01f,
            MaxLabels = 3,
        };
    }

    /// <summary>How much the Loupe View labels, by how far the Gem is behind the lens.</summary>
    public enum LoupeDepthStage
    {
        /// <summary>Legend only.</summary>
        Far,
        /// <summary>Cut-part Callouts.</summary>
        Middle,
        /// <summary>All Callouts.</summary>
        Close,
    }

    /// <summary>The Depth Stage and the Callouts it labels, a prefix of the input list.</summary>
    public readonly struct LoupeLabels
    {
        public readonly LoupeDepthStage Stage;
        public readonly System.Collections.Generic.IReadOnlyList<LoupeCallout> Callouts;

        public LoupeLabels(
            LoupeDepthStage stage, System.Collections.Generic.IReadOnlyList<LoupeCallout> callouts)
        {
            Stage = stage;
            Callouts = callouts;
        }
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

        /// <summary>The Depth Stage for the Gem's distance behind the lens, and the Callouts it
        /// labels. <paramref name="previous"/> is the last stage (null when the view first shows:
        /// no hysteresis bias); a nearer stage is held until the Gem passes its edge plus the
        /// hysteresis. <paramref name="callouts"/> are Cut parts first (LoupeCallouts order), so
        /// the labelled ones are always a prefix of it.</summary>
        public static LoupeLabels Next(LoupeDepthStage? previous, float gemBehindM,
            System.Collections.Generic.IReadOnlyList<LoupeCallout> callouts,
            LoupeLabelPlanSettings settings)
        {
            var closeEdge = settings.CloseBehindM
                + (previous == LoupeDepthStage.Close ? settings.HysteresisM : 0f);
            var middleEdge = settings.MiddleBehindM
                + (previous == LoupeDepthStage.Close || previous == LoupeDepthStage.Middle
                    ? settings.HysteresisM : 0f);
            var stage = gemBehindM < closeEdge ? LoupeDepthStage.Close
                : gemBehindM < middleEdge ? LoupeDepthStage.Middle : LoupeDepthStage.Far;

            var labelled = new System.Collections.Generic.List<LoupeCallout>();
            if (stage != LoupeDepthStage.Far && callouts != null)
                foreach (var callout in callouts)
                {
                    if (labelled.Count >= settings.MaxLabels) break;
                    if (stage == LoupeDepthStage.Middle && !callout.IsCut) break;
                    labelled.Add(callout);
                }
            return new LoupeLabels(stage, labelled);
        }
    }
}
