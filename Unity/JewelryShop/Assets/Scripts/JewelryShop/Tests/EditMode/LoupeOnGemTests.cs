using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class LoupeOnGemTests
    {
        private static readonly InclusionVec3 Lens = new InclusionVec3(0f, 0f, 0f);
        private static readonly InclusionVec3 Forward = new InclusionVec3(0f, 0f, 1f);
        private const float Radius = 0.04f;

        private static LoupeOnGemResult Step(InclusionVec3 gem, bool wasShown,
            bool isLoupeHeld = true, bool isGemHeld = true,
            LoupeOnGemSettings? settings = null, InclusionVec3? forward = null) =>
            LoupeOnGem.Next(Lens, forward ?? Forward, Radius, gem, isLoupeHeld, isGemHeld,
                wasShown, settings ?? LoupeOnGemSettings.Defaults);

        [Test]
        public void Next_GemBehindLensInsideShowRadius_Shows() =>
            Assert.That(Step(new InclusionVec3(0.02f, 0f, 0.1f), false).IsShown, Is.True);

        [Test]
        public void Next_GemOutsideShowRadius_Hides() =>
            Assert.That(Step(new InclusionVec3(0.051f, 0f, 0.1f), false).IsShown, Is.False);

        [Test]
        public void Next_BetweenShowAndHideRadius_KeepsShownState()
        {
            var gem = new InclusionVec3(0.06f, 0f, 0.1f);
            Assert.That(Step(gem, false).IsShown, Is.False);
            Assert.That(Step(gem, true).IsShown, Is.True);
        }

        [Test]
        public void Next_GemTooFarBehind_Hides() =>
            Assert.That(Step(new InclusionVec3(0f, 0f, 0.31f), false).IsShown, Is.False);

        [Test]
        public void Next_GemInFrontOfLens_Hides() =>
            Assert.That(Step(new InclusionVec3(0f, 0f, -0.02f), false).IsShown, Is.False);

        [Test]
        public void Next_GemNotHeld_Hides() =>
            Assert.That(Step(new InclusionVec3(0f, 0f, 0.1f), true, isGemHeld: false)
                .IsShown, Is.False);

        [Test]
        public void Next_LoupeNotHeld_Hides() =>
            Assert.That(Step(new InclusionVec3(0f, 0f, 0.1f), true, isLoupeHeld: false)
                .IsShown, Is.False);

        [Test]
        public void Next_CopySitsTowardCustomerFromLens()
        {
            var copy = Step(new InclusionVec3(0f, 0f, 0.1f), false).CopyPosition;
            Assert.That(copy.X, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(copy.Z, Is.EqualTo(-0.03f).Within(1e-4f));
        }

        [Test]
        public void Next_HideRadiusBelowShowRadius_UsesShowRadius()
        {
            var settings = LoupeOnGemSettings.Defaults;
            settings.HideRadiusFraction = 0.1f;
            Assert.That(Step(new InclusionVec3(0.025f, 0f, 0.1f), true,
                settings: settings).IsShown, Is.True);
        }

        [Test]
        public void Next_HideDepthBelowShowDepth_UsesShowDepth()
        {
            var settings = LoupeOnGemSettings.Defaults;
            settings.HideMaxBehindM = 0.1f;
            Assert.That(Step(new InclusionVec3(0f, 0f, 0.25f), true,
                settings: settings).IsShown, Is.True);
        }

        [Test]
        public void Next_ZeroLensForward_Hides()
        {
            var zero = new InclusionVec3(0f, 0f, 0f);
            Assert.That(Step(new InclusionVec3(0f, 0f, 0.1f), false, forward: zero)
                .IsShown, Is.False);
        }
    }
}
