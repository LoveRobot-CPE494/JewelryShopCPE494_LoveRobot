using System;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StaffCameraLiftTests
    {
        private const float BaseFov = 60f;
        private const float Open = float.PositiveInfinity;
        private static readonly CameraSettings s_settings = CameraSettings.Defaults;

        private static LiftedCameraPose Pose(float back = 0.15f, float mouse = 0f,
            float headroom = 1.4f, float blend = 1f) =>
            StaffCameraLift.Compute(s_settings, back, mouse, BaseFov, headroom, blend);

        [Test]
        public void Compute_TightCorner_RisesToLiftHeightAndPitchesWithinRange()
        {
            var pose = Pose(headroom: Open);
            Assert.That(pose.UseFirstPerson, Is.False);
            Assert.That(pose.HeightMeters, Is.EqualTo(s_settings.LiftHeightMeters));
            Assert.That(pose.PitchDownDegrees, Is.InRange(s_settings.LiftedMinPitchDegrees,
                s_settings.LiftedMaxPitchDegrees));
        }

        [Test]
        public void Compute_AnyMouseAndBack_NeverPointsStraightDown()
        {
            foreach (var mouse in new[] { -90f, -35f, 0f, 25f, 90f })
            foreach (var back in new[] { 0f, 0.15f, 1f })
                Assert.That(Pose(back, mouse).PitchDownDegrees, Is.LessThan(89.5f),
                    $"mouse {mouse}, back {back}");
        }

        [Test]
        public void Compute_LowCeiling_CapsHeightAtCeilingMinusMargin()
        {
            var headroom = 0.8f;
            var pose = Pose(headroom: headroom);
            Assert.That(pose.HeightMeters,
                Is.EqualTo(headroom - s_settings.CeilingMarginMeters).Within(1e-5f));
        }

        [Test]
        public void Compute_HighCeiling_CapsHeightAtConfiguredLift()
        {
            Assert.That(Pose(headroom: 10f).HeightMeters, Is.EqualTo(s_settings.LiftHeightMeters));
        }

        [Test]
        public void Compute_Pivot_StaysInsideTheVerticalFrustum()
        {
            foreach (var mouse in new[] { -90f, -35f, 0f, 25f, 90f })
            foreach (var back in new[] { 0f, 0.15f, 0.5f })
            foreach (var headroom in new[] { 0.55f, 0.8f, 1.4f, Open })
            {
                var pose = Pose(back, mouse, headroom);
                var pivotDown = Math.Atan2(pose.HeightMeters, back) * 180.0 / Math.PI;
                Assert.That(Math.Abs(pivotDown - pose.PitchDownDegrees),
                    Is.LessThan(pose.FovDegrees / 2f),
                    $"mouse {mouse}, back {back}, headroom {headroom}");
            }
        }

        [Test]
        public void Compute_MouseLookDown_SteepensPitchWithinTheRange()
        {
            var flat = Pose(back: 1f, mouse: -30f).PitchDownDegrees;
            var steep = Pose(back: 1f, mouse: 10f).PitchDownDegrees;
            Assert.That(steep, Is.GreaterThan(flat));
            Assert.That(flat, Is.GreaterThanOrEqualTo(s_settings.LiftedMinPitchDegrees));
            Assert.That(steep, Is.LessThanOrEqualTo(s_settings.LiftedMaxPitchDegrees));
        }

        [Test]
        public void Compute_NoFovBoostAndTinyBack_NeverExceedsMaxPitch()
        {
            var settings = s_settings;
            settings.FovBoostDegrees = 0f;
            foreach (var back in new[] { 0f, 0.05f, 0.15f })
            foreach (var mouse in new[] { -90f, 0f, 90f })
                Assert.That(StaffCameraLift.Compute(settings, back, mouse, BaseFov, Open, 1f)
                    .PitchDownDegrees, Is.LessThanOrEqualTo(settings.LiftedMaxPitchDegrees),
                    $"back {back}, mouse {mouse}");
        }

        [Test]
        public void Compute_LowLintelWithRoomForAHeadlessLift_FallsBackToFirstPerson()
        {
            // 0.6 m of headroom (a door lintel) allows only 0.35 m of lift: inside her head.
            var pose = Pose(back: 0.15f, headroom: 0.6f);
            Assert.That(pose.UseFirstPerson, Is.True);
        }

        [Test]
        public void Compute_LiftedCamera_NeverEndsWithinHeadClearOfThePivot()
        {
            foreach (var back in new[] { 0f, 0.05f, 0.15f })
            foreach (var headroom in new[] { 0.3f, 0.6f, 0.7f, 0.8f, 1.4f, Open })
            {
                var pose = Pose(back, headroom: headroom);
                if (pose.UseFirstPerson) continue;
                var distance = Math.Sqrt(pose.HeightMeters * pose.HeightMeters + back * back);
                Assert.That(distance, Is.GreaterThanOrEqualTo(s_settings.HeadClearMeters),
                    $"back {back}, headroom {headroom}");
            }
        }

        [Test]
        public void Compute_ZeroHeadClear_TurnsTheCheckOff()
        {
            var settings = s_settings;
            settings.HeadClearMeters = 0f;
            Assert.That(StaffCameraLift.Compute(settings, 0.15f, 0f, BaseFov, 0.6f, 1f)
                .UseFirstPerson, Is.False);
        }

        [Test]
        public void Compute_HeadroomUnderMinimum_FallsBackToFirstPerson()
        {
            Assert.That(Pose(headroom: s_settings.MinHeadroomMeters - 0.01f).UseFirstPerson,
                Is.True);
            var settings = s_settings;
            settings.HeadClearMeters = 0f; // isolate the headroom rule from the head-clear rule
            Assert.That(StaffCameraLift.Compute(settings, 0.15f, 0f, BaseFov,
                settings.MinHeadroomMeters, 1f).UseFirstPerson, Is.False);
        }

        [Test]
        public void Compute_Fov_EasesFromBaseToBasePlusBoost()
        {
            Assert.That(Pose(blend: 0f).FovDegrees, Is.EqualTo(BaseFov).Within(1e-4f));
            Assert.That(Pose(blend: 0.5f).FovDegrees,
                Is.EqualTo(BaseFov + s_settings.FovBoostDegrees / 2f).Within(1e-4f));
            Assert.That(Pose(blend: 1f).FovDegrees,
                Is.EqualTo(BaseFov + s_settings.FovBoostDegrees).Within(1e-4f));
        }

        [Test]
        public void Compute_ZeroBoost_KeepsFovFixed()
        {
            var settings = s_settings;
            settings.FovBoostDegrees = 0f;
            var pose = StaffCameraLift.Compute(settings, 0.15f, 0f, BaseFov, Open, 1f);
            Assert.That(pose.FovDegrees, Is.EqualTo(BaseFov).Within(1e-4f));
        }
    }
}
