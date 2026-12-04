using System;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class LoupeOnGemTests
    {
        private static readonly InclusionVec3 Head = new InclusionVec3(0f, 0f, 0f);
        private static readonly InclusionVec3 Gem = new InclusionVec3(0f, 0f, 0.4f);
        private static readonly InclusionVec3 Forward = new InclusionVec3(0f, 0f, 1f);

        // Loupe on the head-to-Gem line, `gap` metres short of the Gem.
        private static LoupeOnGemResult Step(float gap, bool wasShown, bool isLoupeHeld = true,
            bool isGemHeld = true, LoupeOnGemSettings? settings = null) =>
            LoupeOnGem.Next(new InclusionVec3(0f, 0f, 0.4f - gap), Forward, Gem, Head,
                isLoupeHeld, isGemHeld, wasShown, settings ?? LoupeOnGemSettings.Defaults);

        private static bool Show(InclusionVec3 loupe, InclusionVec3 forward, bool wasShown,
            LoupeOnGemSettings settings) =>
            LoupeOnGem.Next(loupe, forward, Gem, Head, true, true, wasShown, settings).IsShown;

        [Test]
        public void Next_InsideShowDistance_Shows() =>
            Assert.That(Step(0.09f, false).IsShown, Is.True);

        [Test]
        public void Next_BetweenShowAndHide_KeepsState()
        {
            Assert.That(Step(0.12f, false).IsShown, Is.False);
            Assert.That(Step(0.12f, true).IsShown, Is.True);
        }

        [Test]
        public void Next_BeyondHide_Hides() =>
            Assert.That(Step(0.16f, true).IsShown, Is.False);

        [Test]
        public void Next_GemNotHeld_Hides() =>
            Assert.That(Step(0.05f, true, isGemHeld: false).IsShown, Is.False);

        [Test]
        public void Next_LoupeNotHeld_Hides() =>
            Assert.That(Step(0.05f, true, isLoupeHeld: false).IsShown, Is.False);

        [Test]
        public void Next_LoupeOnHeadLine_PutsCopyBehindLoupe()
        {
            var copy = Step(0.05f, false).CopyPosition; // Loupe at z 0.35, 0.30 m past it
            Assert.That(copy.X, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(copy.Z, Is.EqualTo(0.65f).Within(1e-4f));
        }

        [Test]
        public void Next_LoupeOffAxisAndForwardDiffers_PutsCopyOnHeadToLoupeLine()
        {
            var head = new InclusionVec3(1f, 1.6f, 0f);
            var loupe = new InclusionVec3(1.2f, 1.4f, 0.4f); // head to Loupe: (0.2, -0.2, 0.4)
            var forward = new InclusionVec3(1f, 0f, 0f);     // unrelated to that line
            var copy = LoupeOnGem.Next(loupe, forward, loupe, head, true, true, false,
                LoupeOnGemSettings.Defaults).CopyPosition;

            var length = (float)Math.Sqrt(0.2f * 0.2f + 0.2f * 0.2f + 0.4f * 0.4f);
            var step = 0.30f / length;
            Assert.That(copy.X, Is.EqualTo(loupe.X + 0.2f * step).Within(1e-4f));
            Assert.That(copy.Y, Is.EqualTo(loupe.Y - 0.2f * step).Within(1e-4f));
            Assert.That(copy.Z, Is.EqualTo(loupe.Z + 0.4f * step).Within(1e-4f));
        }

        [Test]
        public void Next_FacingNotRequired_IgnoresWhereTheLoupePoints()
        {
            var loupe = new InclusionVec3(0f, 0f, 0.35f);
            var away = new InclusionVec3(0f, 0f, -1f);
            Assert.That(Show(loupe, away, false, LoupeOnGemSettings.Defaults), Is.True);
        }

        [Test]
        public void Next_FacingRequired_NeedsLoupePointedAtGem()
        {
            var settings = LoupeOnGemSettings.Defaults;
            settings.IsFacingRequired = true;
            var loupe = new InclusionVec3(0f, 0f, 0.35f);
            var away = new InclusionVec3(0f, 0f, -1f);
            Assert.That(Show(loupe, Forward, false, settings), Is.True);
            Assert.That(Show(loupe, away, false, settings), Is.False);
            // Hysteresis: 50 deg off hides a closed view but keeps an open one (show 45, hide 60).
            var fifty = new InclusionVec3(1.1918f, 0f, 1f); // tan 50 deg
            Assert.That(Show(loupe, fifty, false, settings), Is.False);
            Assert.That(Show(loupe, fifty, true, settings), Is.True);
        }

        [Test]
        public void Next_FacingRequiredAndShownButSeventyDegreesOff_Hides()
        {
            var settings = LoupeOnGemSettings.Defaults;
            settings.IsFacingRequired = true;
            var loupe = new InclusionVec3(0f, 0f, 0.35f);
            var seventy = new InclusionVec3(2.7475f, 0f, 1f); // tan 70 deg
            Assert.That(Show(loupe, seventy, true, settings), Is.False);
        }

        [Test]
        public void Next_HideDistanceBelowShowDistance_ActsAsEqualSoNoFlicker()
        {
            var settings = LoupeOnGemSettings.Defaults;
            settings.HideDistanceM = 0.05f; // below show (0.10)
            Assert.That(Step(0.09f, false, settings: settings).IsShown, Is.True);
            Assert.That(Step(0.09f, true, settings: settings).IsShown, Is.True);
        }

        [Test]
        public void Next_HideAngleBelowShowAngle_ActsAsEqualSoNoFlicker()
        {
            var settings = LoupeOnGemSettings.Defaults;
            settings.IsFacingRequired = true;
            settings.HideAngleDegrees = 10f; // below show (45)
            var loupe = new InclusionVec3(0f, 0f, 0.35f);
            var forty = new InclusionVec3(0.8391f, 0f, 1f); // tan 40 deg
            Assert.That(Show(loupe, forty, false, settings), Is.True);
            Assert.That(Show(loupe, forty, true, settings), Is.True);
        }
    }
}
