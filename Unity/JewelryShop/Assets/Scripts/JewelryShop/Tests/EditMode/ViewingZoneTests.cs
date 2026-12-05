using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class ViewingZoneTests
    {
        private static readonly ViewingZoneSettings S = ViewingZoneSettings.Defaults;
        private static readonly ViewingZoneState Closed = default;

        // Defaults: inner radius band 0.20..0.45 m and height 0.25 m.
        private static ViewingZoneState Step(
            float right, float up, float forward, ViewingZoneState prev) =>
            ViewingZone.Next(right, up, forward, prev, S);

        [Test]
        public void Next_EntersInnerZone_Opens() =>
            Assert.That(Step(0f, 0f, 0.3f, Closed).IsInZone, Is.True);

        [TestCase(0f, 0f, 0.15f, TestName = "tooNear")]
        [TestCase(0f, 0f, 0.5f, TestName = "tooFar")]
        [TestCase(0f, 0.15f, 0.3f, TestName = "tooHigh")]
        [TestCase(0f, 0f, -0.3f)]
        public void Next_OutsideInnerZoneWhileClosed_StaysClosed(
            float rightM, float upM, float forwardM) =>
            Assert.That(Step(rightM, upM, forwardM, Closed).IsInZone, Is.False);

        [Test]
        public void Next_BetweenInnerAndOuter_WhileOpen_StaysOpen()
        {
            var open = Step(0f, 0f, 0.3f, Closed);
            // 0.5 is inside the outer zone (to 0.5125).
            Assert.That(Step(0f, 0f, 0.5f, open).IsInZone, Is.True);
            Assert.That(Step(0.17f, 0f, 0.3f, open).IsInZone, Is.True);
            Assert.That(Step(0f, 0f, 0.1f, open).IsInZone, Is.True);
        }

        [TestCase(-0.35f, true)]
        [TestCase(0.35f, false)]
        public void Next_GemBesideHead_OpensOnOppositeSide(float rightM, bool isPanelOnRight)
        {
            var open = Step(rightM, 0f, 0f, Closed);
            Assert.That(open.IsInZone, Is.True);
            Assert.That(open.IsPanelOnRight, Is.EqualTo(isPanelOnRight));
        }

        [Test]
        public void Next_HeadTurnsAwayWhileGemIsNear_StaysOpenOnCurrentSide()
        {
            var open = Step(-0.05f, 0f, 0.3f, Closed);
            var turned = Step(0.22f, 0f, -0.22f, open);
            Assert.That(turned.IsInZone, Is.True);
            Assert.That(turned.IsPanelOnRight, Is.True);
        }

        [Test]
        public void Next_LeavesOuterZone_Closes()
        {
            var open = Step(0f, 0f, 0.3f, Closed);
            Assert.That(Step(0f, 0f, 0.6f, open).IsInZone, Is.False);
            Assert.That(Step(0.5f, 0f, 0.3f, open).IsInZone, Is.False);
            Assert.That(Step(0f, 0.2f, 0.3f, open).IsInZone, Is.False);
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
