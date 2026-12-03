using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class ViewingZoneTests
    {
        private static readonly ViewingZoneSettings S = ViewingZoneSettings.Defaults;
        private static readonly ViewingZoneState Closed = default;

        // Defaults: inner 0.20..0.45 m forward, 0.25 m wide and tall; outer x1.5 about the centre.
        private static ViewingZoneState Step(
            float right, float up, float forward, ViewingZoneState prev) =>
            ViewingZone.Next(right, up, forward, prev, S);

        [Test]
        public void Next_EntersInnerZone_Opens() =>
            Assert.That(Step(0f, 0f, 0.3f, Closed).IsInZone, Is.True);

        [TestCase(0f, 0f, 0.15f, TestName = "tooNear")]
        [TestCase(0f, 0f, 0.5f, TestName = "tooFar")]
        [TestCase(0.15f, 0f, 0.3f, TestName = "tooFarRight")]
        [TestCase(0f, 0.15f, 0.3f, TestName = "tooHigh")]
        public void Next_BetweenOuterAndInner_WhileClosed_StaysClosed(float r, float u, float f) =>
            Assert.That(Step(r, u, f, Closed).IsInZone, Is.False);

        [Test]
        public void Next_BetweenInnerAndOuter_WhileOpen_StaysOpen()
        {
            var open = Step(0f, 0f, 0.3f, Closed);
            // 0.5 is inside the outer zone (to 0.5125).
            Assert.That(Step(0f, 0f, 0.5f, open).IsInZone, Is.True);
            Assert.That(Step(0.17f, 0f, 0.3f, open).IsInZone, Is.True); // outer half-width 0.1875
        }

        [Test]
        public void Next_LeavesOuterZone_Closes()
        {
            var open = Step(0f, 0f, 0.3f, Closed);
            Assert.That(Step(0f, 0f, 0.6f, open).IsInZone, Is.False);
            Assert.That(Step(0.2f, 0f, 0.3f, open).IsInZone, Is.False);
            Assert.That(Step(0f, 0.2f, 0.3f, open).IsInZone, Is.False);
            Assert.That(Step(0f, 0f, 0.1f, open).IsInZone, Is.False);
        }

        [Test]
        public void Next_LeftHalfOnOpening_PanelGoesRight() =>
            Assert.That(Step(-0.05f, 0f, 0.3f, Closed).IsPanelOnRight, Is.True);

        [Test]
        public void Next_RightHalfOnOpening_PanelGoesLeft() =>
            Assert.That(Step(0.05f, 0f, 0.3f, Closed).IsPanelOnRight, Is.False);

        [Test]
        public void Next_GemCrossesMiddleWithinSwitchDistance_SideKept()
        {
            var open = Step(-0.05f, 0f, 0.3f, Closed); // panel on the right
            Assert.That(Step(0.03f, 0f, 0.3f, open).IsPanelOnRight, Is.True);
        }

        [Test]
        public void Next_GemPastSwitchDistance_SideSwitches()
        {
            var open = Step(-0.05f, 0f, 0.3f, Closed);
            var crossed = Step(0.05f, 0f, 0.3f, open);
            Assert.That(crossed.IsPanelOnRight, Is.False);
            Assert.That(Step(-0.03f, 0f, 0.3f, crossed).IsPanelOnRight, Is.False,
                "and back needs the distance too");
            Assert.That(Step(-0.05f, 0f, 0.3f, crossed).IsPanelOnRight, Is.True);
        }

        [Test]
        public void Next_AfterClosing_SideComesFromTheHalfOnNextOpening()
        {
            var open = Step(-0.05f, 0f, 0.3f, Closed);
            var closed = Step(0f, 0f, 0.8f, open);
            Assert.That(Step(0.05f, 0f, 0.3f, closed).IsPanelOnRight, Is.False);
        }
    }
}
