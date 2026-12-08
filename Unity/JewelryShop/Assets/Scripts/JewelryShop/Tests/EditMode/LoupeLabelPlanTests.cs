using JewelryShop.Core;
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
    }
}
