using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class FootstepCadenceTests
    {
        private const float Dt = 0.02f;

        // Walks `seconds` at `speed` m/s with the stick held; returns the steps heard.
        private static int Walk(FootstepCadence cadence, float speed, float seconds)
        {
            var steps = 0;
            for (var t = 0f; t < seconds; t += Dt)
                if (cadence.Advance(Dt, true, true, speed * Dt)) steps++;
            return steps;
        }

        [Test]
        public void Advance_StickHeldAndMoving_StepsOncePerStride()
        {
            var cadence = new FootstepCadence(0.7f);
            // 1.4 m/s for 5 s = 7 m = 10 strides; the first step comes half a stride early.
            Assert.That(Walk(cadence, 1.4f, 5f), Is.EqualTo(10).Within(1));
        }

        [Test]
        public void Advance_SlowerWalk_GivesFewerSteps()
        {
            var fast = Walk(new FootstepCadence(0.7f), 1.4f, 5f);
            var slow = Walk(new FootstepCadence(0.7f), 0.7f, 5f);
            Assert.That(slow, Is.LessThan(fast));
            Assert.That(slow, Is.EqualTo(fast / 2).Within(1));
        }

        [Test]
        public void Advance_StickReleased_NoStepEvenWithDisplacement()
        {
            var cadence = new FootstepCadence(0.7f);
            Assert.That(cadence.Advance(Dt, false, true, 2f * Dt), Is.False);
            var steps = 0;
            for (var i = 0; i < 100; i++) if (cadence.Advance(Dt, false, true, 1.4f * Dt)) steps++;
            Assert.That(steps, Is.Zero);
        }

        [Test]
        public void Advance_StickHeldIntoWall_NoStep()
        {
            var cadence = new FootstepCadence(0.7f);
            var steps = 0;
            for (var i = 0; i < 500; i++) if (cadence.Advance(Dt, true, true, 0f)) steps++;
            Assert.That(steps, Is.Zero);
        }

        [Test]
        public void Advance_Airborne_NoStepAndProgressLost()
        {
            var cadence = new FootstepCadence(0.7f);
            Assert.That(cadence.Advance(Dt, true, false, 5f * Dt), Is.False);
            // Half a stride of fresh progress is needed again: a tiny move does not step.
            Assert.That(cadence.Advance(Dt, true, true, 0.05f), Is.False);
        }

        [Test]
        public void Advance_JumpFasterThanWalkingCap_IsIgnoredAsTeleportOrRecenter()
        {
            var cadence = new FootstepCadence(0.7f, 6f);
            // 10 m in one frame is a teleport or a recenter, not walking.
            Assert.That(cadence.Advance(Dt, true, true, 10f), Is.False);
            Assert.That(cadence.Advance(Dt, true, true, 0.05f), Is.False);
        }

        [Test]
        public void Reset_DropsProgress()
        {
            var cadence = new FootstepCadence(0.7f);
            Assert.That(cadence.Advance(Dt, true, true, 0.3f), Is.False);
            cadence.Reset();
            Assert.That(cadence.Advance(Dt, true, true, 0.1f), Is.False);
        }

        [Test]
        public void Advance_ZeroDeltaTime_NoStep()
        {
            Assert.That(new FootstepCadence(0.7f).Advance(0f, true, true, 5f), Is.False);
        }
    }
}
