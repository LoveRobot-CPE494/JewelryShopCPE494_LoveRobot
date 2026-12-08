using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    // #377: a held object stuck away from its Controller snaps back after a short wait.
    [TestFixture]
    public class HeldObjectLeashTests
    {
        private static HeldObjectLeashStep Step(float distanceM, float secondsBeyond,
            float deltaSeconds, float limitM = 0.5f, float limitSeconds = 1f) =>
            HeldObjectLeash.Next(distanceM, secondsBeyond, deltaSeconds,
                new HeldObjectLeashSettings { DistanceM = limitM, StuckSeconds = limitSeconds });

        [Test]
        public void Defaults_Read_AreHalfAMetreForOneSecond()
        {
            Assert.That(HeldObjectLeashSettings.Defaults.DistanceM, Is.EqualTo(0.5f));
            Assert.That(HeldObjectLeashSettings.Defaults.StuckSeconds, Is.EqualTo(1f));
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        public void Next_WithinDistanceForLong_NeverSnaps(float distanceM)
        {
            var step = Step(distanceM, 0f, 10f);

            Assert.That(step.IsSnapDue, Is.False);
            Assert.That(step.SecondsBeyond, Is.Zero);
        }

        [Test]
        public void Next_BeyondForLessThanTheTime_DoesNotSnap()
        {
            var step = Step(0.6f, 0.5f, 0.4f);

            Assert.That(step.IsSnapDue, Is.False);
            Assert.That(step.SecondsBeyond, Is.EqualTo(0.9f).Within(1e-5f));
        }

        [Test]
        public void Next_BeyondForTheFullTime_SnapsAndStartsOver()
        {
            var step = Step(0.6f, 0.75f, 0.25f);

            Assert.That(step.IsSnapDue, Is.True);
            Assert.That(step.SecondsBeyond, Is.Zero);
        }

        [Test]
        public void Next_BackWithinDistance_ResetsTheTimer()
        {
            var back = Step(0.4f, 0.9f, 0.05f);
            var outAgain = Step(0.6f, back.SecondsBeyond, 0.5f);

            Assert.That(back.SecondsBeyond, Is.Zero);
            Assert.That(outAgain.IsSnapDue, Is.False, "the time started over");
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Next_DistanceZeroOrLess_LeashOffNeverSnaps(float limitM) =>
            Assert.That(Step(5f, 10f, 10f, limitM).IsSnapDue, Is.False);

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Next_TimeZeroOrLess_SnapsAsSoonAsBeyond(float limitSeconds) =>
            Assert.That(Step(0.6f, 0f, 0f, limitSeconds: limitSeconds).IsSnapDue, Is.True);
    }
}
