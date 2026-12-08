using JewelryShop.Core;
using static JewelryShop.Core.LoupeDepthStage;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class LoupeLabelPlanTests
    {
        private const float Lens = 0.08f;
        private static readonly LoupeLabelPlanSettings S = LoupeLabelPlanSettings.Defaults;

        private static float Copy(float gemBehindM) =>
            LoupeLabelPlan.CopyDiameterM(gemBehindM, Lens, S);

        private static float Ring(float copyDiameterM) =>
            LoupeLabelPlan.RingRadiusM(copyDiameterM, Lens, S);

        [Test]
        public void CopyDiameterM_AtFarDistance_Is90PercentOfLens() =>
            Assert.That(Copy(0.30f), Is.EqualTo(0.072f).Within(1e-5f));

        [Test]
        public void CopyDiameterM_AtNearDistance_Is150PercentOfLens() =>
            Assert.That(Copy(0.04f), Is.EqualTo(0.12f).Within(1e-5f));

        [Test]
        public void CopyDiameterM_Midway_IsLinear() =>
            Assert.That(Copy(0.17f), Is.EqualTo(0.096f).Within(1e-5f));

        [Test]
        public void CopyDiameterM_PastBothEnds_IsClamped()
        {
            Assert.That(Copy(0.01f), Is.EqualTo(0.12f).Within(1e-5f));
            Assert.That(Copy(0.50f), Is.EqualTo(0.072f).Within(1e-5f));
        }

        [Test]
        public void RingRadiusM_CopySmallerThanRim_SitsOutsideRim() =>
            Assert.That(Ring(0.072f), Is.EqualTo(0.05f).Within(1e-5f));

        [Test]
        public void RingRadiusM_CopyBiggerThanRim_SitsOutsideCopy() =>
            Assert.That(Ring(0.12f), Is.EqualTo(0.07f).Within(1e-5f));

        private static LoupeCallout Cut(string name) =>
            new LoupeCallout(name + "\nx", new InclusionVec3(0, 0, 0), true);

        private static LoupeCallout Inc(string name) =>
            new LoupeCallout(name + "\nx", new InclusionVec3(0, 0, 0), false);

        // Two Cut parts then two Inclusion kinds, in LoupeCallouts order.
        private static readonly LoupeCallout[] Four = { Cut("A"), Cut("B"), Inc("C"), Inc("D") };

        private static LoupeLabels Stage(LoupeDepthStage? previous, float d,
            LoupeCallout[] callouts = null) =>
            LoupeLabelPlan.Next(previous, d, callouts ?? Four, S);

        [Test]
        public void Next_FirstShow_StageComesStraightFromDistance()
        {
            Assert.That(Stage(null, 0.05f).Stage, Is.EqualTo(Close));
            Assert.That(Stage(null, 0.15f).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(null, 0.25f).Stage, Is.EqualTo(Far));
            // No hysteresis bias: 10.5 cm is Middle, 20.5 cm is Far.
            Assert.That(Stage(null, 0.105f).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(null, 0.205f).Stage, Is.EqualTo(Far));
        }

        [Test]
        public void Next_Far_ShowsNoCallouts() =>
            Assert.That(Stage(null, 0.30f).Callouts, Is.Empty);

        [Test]
        public void Next_Middle_LabelsOnlyCutParts()
        {
            var labels = Stage(null, 0.15f).Callouts;
            Assert.That(labels.Count, Is.EqualTo(2));
            Assert.That(labels, Has.All.Matches<LoupeCallout>(c => c.IsCut));
        }

        [Test]
        public void Next_Close_LabelsAllCalloutsUpToTheCap()
        {
            Assert.That(Stage(null, 0.05f).Callouts.Count, Is.EqualTo(3));
            Assert.That(Stage(null, 0.05f, new[] { Cut("A"), Inc("C") }).Callouts.Count,
                Is.EqualTo(2));
        }

        [Test]
        public void Next_CutPartsBeyondCap_MiddleShowsAtMostCap()
        {
            var many = new[] { Cut("A"), Cut("B"), Cut("C"), Cut("D"), Cut("E") };
            Assert.That(Stage(null, 0.15f, many).Callouts.Count, Is.EqualTo(3));
            Assert.That(Stage(null, 0.05f, many).Callouts.Count, Is.EqualTo(3));
        }

        [Test]
        public void Next_CloseEdge_EntersUnder10cmAndHoldsUntil11cm()
        {
            Assert.That(Stage(Middle, 0.0999f).Stage, Is.EqualTo(Close));
            Assert.That(Stage(Middle, S.CloseBehindM).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(Middle, 0.105f).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(Close, 0.105f).Stage, Is.EqualTo(Close));
            Assert.That(Stage(Close, 0.1099f).Stage, Is.EqualTo(Close));
            Assert.That(Stage(Close, S.CloseBehindM + S.HysteresisM).Stage,
                Is.EqualTo(Middle));
            Assert.That(Stage(Close, 0.1101f).Stage, Is.EqualTo(Middle));
        }

        [Test]
        public void Next_MiddleEdge_EntersUnder20cmAndHoldsUntil21cm()
        {
            Assert.That(Stage(Far, 0.1999f).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(Far, S.MiddleBehindM).Stage, Is.EqualTo(Far));
            Assert.That(Stage(Far, 0.205f).Stage, Is.EqualTo(Far));
            Assert.That(Stage(Middle, 0.205f).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(Middle, 0.2099f).Stage, Is.EqualTo(Middle));
            Assert.That(Stage(Middle, S.MiddleBehindM + S.HysteresisM).Stage,
                Is.EqualTo(Far));
            Assert.That(Stage(Middle, 0.2101f).Stage, Is.EqualTo(Far));
        }

        [Test]
        public void Next_FromCloseOutPastMiddleHysteresis_GoesStraightToFar() =>
            Assert.That(Stage(Close, 0.25f).Stage, Is.EqualTo(Far));

        [Test]
        public void Next_ShakyHandAroundEdge_DoesNotFlicker()
        {
            var stage = (LoupeDepthStage?)null;
            foreach (var d in new[] { 0.09f, 0.102f, 0.098f, 0.108f, 0.099f })
            {
                stage = Stage(stage, d).Stage;
                Assert.That(stage, Is.EqualTo(Close));
            }
        }

        [Test]
        public void Next_NullCallouts_IsEmpty() =>
            Assert.That(LoupeLabelPlan.Next(null, 0.05f, null, S).Callouts, Is.Empty);
    }
}
