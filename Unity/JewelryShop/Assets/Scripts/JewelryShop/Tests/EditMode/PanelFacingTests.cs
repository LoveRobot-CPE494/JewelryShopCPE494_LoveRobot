using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class PanelFacingTests
    {
        private static readonly PanelFacingSettings s_d = PanelFacingSettings.Defaults;

        // Panel at the origin; the head is at (hx, hz); returns the snapped yaw.
        private static float Snap(float hx, float hz) =>
            PanelFacing.NextYaw(0f, 0f, hx, hz, 0f, 0.01f, true, s_d);

        [Test]
        public void Snap_HeadOnEachSide_ForwardPointsAwayFromHead()
        {
            Assert.That(Snap(0f, -2f), Is.EqualTo(0f).Within(0.01f));   // head south: face north
            Assert.That(Snap(-2f, 0f), Is.EqualTo(90f).Within(0.01f));  // head west: face east
            Assert.That(Snap(2f, 0f), Is.EqualTo(-90f).Within(0.01f));  // head east: face west
            Assert.That(Snap(0f, 2f), Is.EqualTo(180f).Within(0.01f));  // head north: face south
        }

        [Test]
        public void Ease_AcrossHalfTurn_TakesTheShortWay()
        {
            // From 170 toward -170 (target across 180): must go up, not down through 0.
            var yaw = PanelFacing.NextYaw(0f, 0f, 0.1736f, 0.9848f, 170f, 0.05f, false, s_d);
            Assert.That(yaw, Is.GreaterThan(170f));
            // From -170 toward 170: must go down.
            yaw = PanelFacing.NextYaw(0f, 0f, -0.1736f, 0.9848f, -170f, 0.05f, false, s_d);
            Assert.That(yaw, Is.LessThan(-170f));
        }

        [Test]
        public void Ease_SameTimeInOneOrManySteps_GivesTheSameYaw()
        {
            var one = PanelFacing.NextYaw(0f, 0f, 0f, -2f, 90f, 0.1f, false, s_d);
            var many = 90f;
            for (var i = 0; i < 10; i++)
                many = PanelFacing.NextYaw(0f, 0f, 0f, -2f, many, 0.01f, false, s_d);
            Assert.That(many, Is.EqualTo(one).Within(0.01f));
        }

        [Test]
        public void Ease_FrameRates_ReachAboutTheSameYawAfterOneSecond()
        {
            foreach (var dt in new[] { 1f / 30f, 1f / 72f, 1f / 120f })
            {
                var yaw = 90f;
                for (var t = 0f; t < 1f - 1e-4f; t += dt)
                    yaw = PanelFacing.NextYaw(0f, 0f, 0f, -2f, yaw, dt, false, s_d);
                Assert.That(yaw, Is.EqualTo(0f).Within(0.01f));
            }
        }

        [Test]
        public void Stop_HeadWithinStopDistance_KeepsYaw_ThenRecovers()
        {
            Assert.That(PanelFacing.NextYaw(0f, 0f, 0f, -0.1f, 33f, 0.1f, false, s_d),
                Is.EqualTo(33f));
            Assert.That(PanelFacing.NextYaw(0f, 0f, 0f, -0.1f, 33f, 0.1f, true, s_d),
                Is.EqualTo(33f));
            Assert.That(PanelFacing.NextYaw(0f, 0f, 0f, -2f, 33f, 0.1f, false, s_d),
                Is.LessThan(33f));
        }

        [Test]
        public void Snap_JumpsToTargetInOneUpdate()
        {
            Assert.That(PanelFacing.NextYaw(0f, 0f, -2f, 0f, 0f, 0.001f, true, s_d),
                Is.EqualTo(90f).Within(0.01f));
        }
    }
}
