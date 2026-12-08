using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    public class PanelHeightHoldTests
    {
        [Test]
        public void Next_SmallMovesInsideDeadband_HeightHolds()
        {
            var hold = new PanelHeightHold();
            hold.Reset(1.2f);

            Assert.That(hold.Next(1.25f, 0.1f), Is.EqualTo(1.2f));
            Assert.That(hold.Next(1.12f, 0.1f), Is.EqualTo(1.2f));
        }

        [Test]
        public void Next_MovePastDeadband_GlidesAtFollowSpeed()
        {
            var hold = new PanelHeightHold();
            hold.Reset(1.2f);

            Assert.That(hold.Next(1.5f, 0.1f),
                Is.EqualTo(1.2f + PanelHeightHold.FollowMPerS * 0.1f).Within(1e-5f));
        }

        [Test]
        public void Next_AfterGlideArrives_HoldsAgainForSmallMoves()
        {
            var hold = new PanelHeightHold();
            hold.Reset(1.2f);
            for (int i = 0; i < 20; i++) hold.Next(1.5f, 0.1f);

            Assert.That(hold.Next(1.5f, 0.1f), Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(hold.Next(1.45f, 0.1f), Is.EqualTo(1.5f).Within(1e-5f));
        }

        [Test]
        public void Next_GlideKeepsGoingInsideDeadband_UntilItArrives()
        {
            var hold = new PanelHeightHold();
            hold.Reset(1.0f);
            hold.Next(1.3f, 0.1f); // starts following: 1.05

            Assert.That(hold.Next(1.1f, 0.1f), Is.EqualTo(1.1f).Within(1e-5f));
        }
    }
}
