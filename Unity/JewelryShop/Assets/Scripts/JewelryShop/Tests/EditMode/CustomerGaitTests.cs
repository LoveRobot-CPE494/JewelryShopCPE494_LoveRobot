using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class CustomerGaitTests
    {
        private const float Dt = 0.02f;

        private static CustomerPoseSmoother.Result At(float x, float z, float yaw = 0f,
            bool isSnap = false) =>
            new CustomerPoseSmoother.Result { X = x, Z = z, YawDegrees = yaw, IsSnap = isSnap };

        private static CustomerGait.Output Walk(CustomerGait gait, float speed, float yaw,
            float dirX, float dirZ, int steps)
        {
            var output = default(CustomerGait.Output);
            for (var i = 1; i <= steps; i++)
                output = gait.Step(At(dirX * speed * Dt * i, dirZ * speed * Dt * i, yaw), Dt);
            return output;
        }

        [Test]
        public void Step_StandingStill_IsNotMoving()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = gait.Step(At(0f, 0f), Dt);
            Assert.That(output.IsMoving, Is.False);
            Assert.That(output.Forward, Is.EqualTo(0f));
        }

        [Test]
        public void Step_WalkingForward_IsMovingWithForwardBlend()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = Walk(gait, 1f, 0f, 0f, 1f, 40);
            Assert.That(output.IsMoving, Is.True);
            Assert.That(output.Forward, Is.EqualTo(1f).Within(0.05f));
            Assert.That(output.Right, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void Step_WalkingSidewaysToTheRight_BlendsRight()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = Walk(gait, 1f, 0f, 1f, 0f, 40); // yaw 0 faces +Z, so +X is her right
            Assert.That(output.Right, Is.EqualTo(1f).Within(0.05f));
            Assert.That(output.Forward, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void Step_SlowDrift_StaysInDeadZone()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = Walk(gait, 0.05f, 0f, 0f, 1f, 100);
            Assert.That(output.IsMoving, Is.False);
        }

        [Test]
        public void Step_StandingHeadSway_DoesNotStartWalking()
        {
            var smoother = new CustomerPoseSmoother();
            var gait = new CustomerGait(1f);
            for (var frame = 0; frame < 100; frame++)
            {
                var x = 0.03f * (float)System.Math.Sin(3f * System.Math.PI * frame * Dt);
                var body = smoother.Step(x, 1.6f, 0f, 0f, Dt);
                Assert.That(gait.Step(body, Dt).IsMoving, Is.False, $"frame {frame}");
            }
        }

        [Test]
        public void Step_PurposefulSlowMovement_StartsWalking()
        {
            var smoother = new CustomerPoseSmoother();
            var gait = new CustomerGait(1f);
            var output = default(CustomerGait.Output);
            for (var frame = 0; frame <= 25; frame++)
            {
                var body = smoother.Step(0f, 1.6f, frame * Dt * 0.25f, 0f, Dt);
                output = gait.Step(body, Dt);
            }
            Assert.That(output.IsMoving, Is.True);
        }

        [Test]
        public void Step_Teleport_ReportsNoWalk()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            Walk(gait, 1f, 0f, 0f, 1f, 40);
            var output = gait.Step(At(10f, 10f, 0f, true), Dt);
            Assert.That(output.IsMoving, Is.False);
            Assert.That(output.Forward, Is.EqualTo(0f));
            Assert.That(output.Right, Is.EqualTo(0f));
        }

        [Test]
        public void Step_AfterTeleport_DoesNotCountTheJumpAsSpeed()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            gait.Step(At(10f, 10f, 0f, true), Dt);
            var output = gait.Step(At(10f, 10f), Dt);
            Assert.That(output.IsMoving, Is.False);
        }

        [Test]
        public void Reset_NextStepIsFirstSample_NoWalk()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            Walk(gait, 1f, 0f, 0f, 1f, 40);
            gait.Reset();
            Assert.That(gait.Step(At(5f, 5f), Dt).IsMoving, Is.False);
        }

        [Test]
        public void Step_ZeroDelta_DoesNotDivideByZero()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = gait.Step(At(1f, 0f), 0f);
            Assert.That(float.IsNaN(output.Forward), Is.False);
        }

        [Test]
        public void Step_Yaw90MovingPlusX_IsForward()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f, 90f), Dt);
            var output = Walk(gait, 1f, 90f, 1f, 0f, 40);
            Assert.That(output.Forward, Is.EqualTo(1f).Within(0.05f));
            Assert.That(output.Right, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void Step_Yaw90MovingPlusZ_IsLeft()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f, 90f), Dt);
            var output = Walk(gait, 1f, 90f, 0f, 1f, 40);
            Assert.That(output.Right, Is.EqualTo(-1f).Within(0.05f));
            Assert.That(output.Forward, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void Step_TwoMetersPerSecond_ClampsBlendToOne()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = Walk(gait, 2f, 0f, 0f, 1f, 60);
            Assert.That(output.Forward, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Step_Diagonal_BlendsBothAndStaysUnitLength()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = Walk(gait, 2f, 0f, 0.7071f, 0.7071f, 60);
            Assert.That(output.Forward, Is.EqualTo(0.7071f).Within(0.02f));
            Assert.That(output.Right, Is.EqualTo(0.7071f).Within(0.02f));
        }

        [Test]
        public void Step_WalkThenStop_KeepsWalkingUntilSpeedDecaysBelowStop()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            Walk(gait, 1f, 0f, 0f, 1f, 40);
            var z = 0.8f;
            var first = gait.Step(At(0f, z), Dt); // one frame after stopping: still decaying
            Assert.That(first.IsMoving, Is.True);
            var steps = 0;
            var output = first;
            while (output.IsMoving && steps++ < 500) output = gait.Step(At(0f, z), Dt);
            Assert.That(output.IsMoving, Is.False);
            Assert.That(steps, Is.GreaterThan(1).And.LessThan(500));
        }

        [Test]
        public void Step_SlowWalk_BlendStaysUnitLengthAndRateDrops()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var output = Walk(gait, 0.3f, 0f, 0f, 1f, 100);
            Assert.That(output.IsMoving, Is.True);
            Assert.That(output.Forward, Is.EqualTo(1f).Within(0.01f));
            Assert.That(output.PlaybackRate, Is.EqualTo(CustomerGait.MinPlaybackRate));
        }

        [Test]
        public void Step_QuestSpeed_PlaybackRateFollowsSpeed()
        {
            var gait = new CustomerGait(1f);
            gait.Step(At(0f, 0f), Dt);
            var slow = Walk(gait, 1.5f, 0f, 0f, 1f, 80);
            Assert.That(slow.PlaybackRate, Is.EqualTo(1.5f).Within(0.03f));
            var fast = Walk(gait, 5f, 0f, 0f, 1f, 80);
            Assert.That(fast.PlaybackRate, Is.EqualTo(CustomerGait.MaxPlaybackRate));
        }

        [Test]
        public void Step_Still_PlaybackRateIsOne()
        {
            var gait = new CustomerGait(1f);
            Assert.That(gait.Step(At(0f, 0f), Dt).PlaybackRate, Is.EqualTo(1f));
        }

        [Test]
        public void BodyYaw_StandingGlanceInsideDeadZone_HoldsBody()
        {
            var yaw = new CustomerBodyYaw();
            yaw.Step(0f, false, Dt, true);
            for (var i = 0; i < 100; i++) yaw.Step(40f, false, Dt, false);
            Assert.That(yaw.Step(40f, false, Dt, false), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void BodyYaw_StandingTurnPastDeadZone_FollowsToTheEdge()
        {
            var yaw = new CustomerBodyYaw();
            yaw.Step(0f, false, Dt, true);
            var body = 0f;
            for (var i = 0; i < 200; i++) body = yaw.Step(120f, false, Dt, false);
            Assert.That(body,
                Is.EqualTo(120f - CustomerBodyYaw.StandingDeadZoneDegrees).Within(0.5f));
        }

        [Test]
        public void BodyYaw_Walking_FacesTheHead()
        {
            var yaw = new CustomerBodyYaw();
            yaw.Step(0f, true, Dt, true);
            var body = 0f;
            for (var i = 0; i < 200; i++) body = yaw.Step(40f, true, Dt, false);
            Assert.That(body, Is.EqualTo(40f).Within(0.5f));
        }

        [Test]
        public void BodyYaw_SnapAndWrap_SnapsInstantlyAndTurnsTheShortWay()
        {
            var yaw = new CustomerBodyYaw();
            yaw.Step(350f, false, Dt, true);
            Assert.That(yaw.Step(200f, false, Dt, true), Is.EqualTo(200f));
            yaw.Step(350f, false, Dt, true);
            // 110 deg the short way, past 50
            for (var i = 0; i < 200; i++) yaw.Step(100f, false, Dt, false);
            var body = yaw.Step(100f, false, Dt, false);
            Assert.That(CustomerPoseSmoother.ShortestDeltaDegrees(body, 100f),
                Is.EqualTo(CustomerBodyYaw.StandingDeadZoneDegrees).Within(0.5f));
        }

        [Test]
        public void Jump_LiftsByRiseAboveGroundedHead_AndDropsOnLanding()
        {
            var jump = new CustomerJump();
            jump.Step(1.6f, false);
            Assert.That(jump.LiftMeters, Is.EqualTo(0f));
            jump.Step(1.9f, true);
            Assert.That(jump.LiftMeters, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(jump.Pose, Is.EqualTo(CustomerJump.TakeoffPose));
            jump.Step(2.2f, true);
            jump.Step(1.9f, true); // halfway down
            var halfway = (CustomerJump.TakeoffPose + CustomerJump.LandingPose) / 2f;
            Assert.That(jump.Pose, Is.EqualTo(halfway).Within(0.02f));
            jump.Step(1.6f, false);
            Assert.That(jump.LiftMeters, Is.EqualTo(0f));
        }

        [Test]
        public void Jump_AirborneOnFirstSample_DoesNotLiftByTheWholeHeadHeight()
        {
            var jump = new CustomerJump();
            jump.Step(3f, true);
            Assert.That(jump.LiftMeters, Is.EqualTo(0f));
        }

        [Test]
        public void Jump_HeadBelowGroundedWhileAirborne_NeverSinksTheAvatar()
        {
            var jump = new CustomerJump();
            jump.Step(1.6f, false);
            jump.Step(1.4f, true);
            Assert.That(jump.LiftMeters, Is.EqualTo(0f));
        }
    }
}
