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
        /// <summary>Close stage: a Callout is labelled only within this many degrees of facing
        /// the eye.</summary>
        public float FacingArcHalfDeg;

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
            FacingArcHalfDeg = 70f,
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

    /// <summary>The Depth Stage, the Callouts it labels and (Close only) the hidden ones.</summary>
    public readonly struct LoupeLabels
    {
        public readonly LoupeDepthStage Stage;
        /// <summary>The labelled Callouts, in label order (Close: nearest to facing
        /// first).</summary>
        public readonly System.Collections.Generic.IReadOnlyList<LoupeCallout> Callouts;
        /// <summary>Indices into the input list of the labelled Callouts, same order.</summary>
        public readonly System.Collections.Generic.IReadOnlyList<int> LabelledIndices;
        /// <summary>Indices into the input list of every Callout not labelled in Close
        /// (outside the Facing Arc or past the cap); empty in Middle and Far.</summary>
        public readonly System.Collections.Generic.IReadOnlyList<int> HiddenIndices;

        public LoupeLabels(LoupeDepthStage stage,
            System.Collections.Generic.IReadOnlyList<LoupeCallout> callouts,
            System.Collections.Generic.IReadOnlyList<int> labelledIndices,
            System.Collections.Generic.IReadOnlyList<int> hiddenIndices)
        {
            Stage = stage;
            Callouts = callouts;
            LabelledIndices = labelledIndices;
            HiddenIndices = hiddenIndices;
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
        /// hysteresis. <paramref name="callouts"/> are Cut parts first (LoupeCallouts order).
        /// Middle labels the first Cut parts up to the cap. Close labels only Callouts inside the
        /// Facing Arc, nearest to facing first, up to the cap; every other Callout is hidden.
        /// <paramref name="facingAnglesDeg"/> is each Callout's angle from facing the eye, in
        /// degrees (null = all facing head on).</summary>
        public static LoupeLabels Next(LoupeDepthStage? previous, float gemBehindM,
            System.Collections.Generic.IReadOnlyList<LoupeCallout> callouts,
            LoupeLabelPlanSettings settings,
            System.Collections.Generic.IReadOnlyList<float> facingAnglesDeg = null)
        {
            var closeEdge = settings.CloseBehindM
                + (previous == LoupeDepthStage.Close ? settings.HysteresisM : 0f);
            var middleEdge = settings.MiddleBehindM
                + (previous == LoupeDepthStage.Close || previous == LoupeDepthStage.Middle
                    ? settings.HysteresisM : 0f);
            var stage = gemBehindM < closeEdge ? LoupeDepthStage.Close
                : gemBehindM < middleEdge ? LoupeDepthStage.Middle : LoupeDepthStage.Far;

            var labelled = new System.Collections.Generic.List<int>();
            var hidden = new System.Collections.Generic.List<int>();
            if (stage == LoupeDepthStage.Middle && callouts != null)
            {
                for (var i = 0; i < callouts.Count && labelled.Count < settings.MaxLabels; i++)
                {
                    if (!callouts[i].IsCut) break;
                    labelled.Add(i);
                }
            }
            else if (stage == LoupeDepthStage.Close && callouts != null)
            {
                // A scene saved before this setting existed holds 0: use the default width.
                var arc = settings.FacingArcHalfDeg > 0f
                    ? settings.FacingArcHalfDeg : LoupeLabelPlanSettings.Defaults.FacingArcHalfDeg;
                var inArc = new System.Collections.Generic.List<int>();
                for (var i = 0; i < callouts.Count; i++)
                    if (AngleOf(facingAnglesDeg, i) <= arc) inArc.Add(i);
                // Nearest to facing first; equal angles keep list order.
                inArc.Sort((a, b) =>
                {
                    var byAngle = AngleOf(facingAnglesDeg, a)
                        .CompareTo(AngleOf(facingAnglesDeg, b));
                    return byAngle != 0 ? byAngle : a.CompareTo(b);
                });
                for (var i = 0; i < inArc.Count && i < settings.MaxLabels; i++)
                    labelled.Add(inArc[i]);
                for (var i = 0; i < callouts.Count; i++)
                    if (!labelled.Contains(i)) hidden.Add(i);
            }
            var shown = new System.Collections.Generic.List<LoupeCallout>(labelled.Count);
            foreach (var index in labelled) shown.Add(callouts[index]);
            return new LoupeLabels(stage, shown, labelled, hidden);
        }

        // A missing angle counts as facing the eye head on.
        private static float AngleOf(
            System.Collections.Generic.IReadOnlyList<float> angles, int i) =>
            angles != null && i < angles.Count ? angles[i] : 0f;
    }
}
