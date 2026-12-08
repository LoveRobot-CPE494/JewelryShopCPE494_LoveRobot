using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class HandoffMeasurementTests
    {
        private const float StepSeconds = 0.1f;
        private static readonly Quaternion Level = Quaternion.identity;

        private static HandoffMeasurement Started()
        {
            var measurement = new HandoffMeasurement(new HandoffSettings());
            measurement.Restart(0f);
            return measurement;
        }

        private static HandoffMeasurement.Phase Run(HandoffMeasurement measurement,
            float fromSeconds, float toSeconds, Vector3 position, Quaternion rotation,
            bool isTracked = true)
        {
            var phase = HandoffMeasurement.Phase.Countdown;
            for (var timeSeconds = fromSeconds; timeSeconds <= toSeconds + 1e-4f;
                timeSeconds += StepSeconds)
                phase = measurement.Tick(timeSeconds, position, rotation, isTracked);
            return phase;
        }

        [Test]
        public void Tick_StillHead_WaitsOutTheCountdownThenAppliesEyeHeightMinusHeadY()
        {
            var measurement = Started();

            Assert.That(Run(measurement, 0f, 2.9f, new Vector3(0f, 1.1f, 0f), Level),
                Is.EqualTo(HandoffMeasurement.Phase.Countdown));
            Assert.That(Run(measurement, 3f, 3.6f, new Vector3(0f, 1.1f, 0f), Level),
                Is.EqualTo(HandoffMeasurement.Phase.Done));
            Assert.That(measurement.FloorOffsetYMeters, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [TestCase(1.1f)]
        [TestCase(1.9f)]
        public void Tick_SameHeadAgain_GivesTheSameOffset(float headYMeters)
        {
            var first = Started();
            Run(first, 0f, 4f, new Vector3(0f, headYMeters, 0f), Level);
            var second = new HandoffMeasurement(new HandoffSettings());
            second.Restart(100f);
            Run(second, 100f, 104f, new Vector3(0f, headYMeters, 0f), Level);

            Assert.That(second.FloorOffsetYMeters, Is.EqualTo(first.FloorOffsetYMeters));
        }

        [Test]
        public void Tick_HeadKeepsMoving_NeverAppliesAndRestartsAfterTimeout()
        {
            var measurement = Started();
            var isApplied = false;
            for (var timeSeconds = 0f; timeSeconds < 8.15f; timeSeconds += StepSeconds)
            {
                var sway = new Vector3(Mathf.Sin(timeSeconds * 8f) * 0.05f, 1.2f, 0f);
                isApplied |= measurement.Tick(timeSeconds, sway, Level)
                    == HandoffMeasurement.Phase.Done;
            }

            Assert.That(isApplied, Is.False);
            Assert.That(measurement.CurrentHint, Is.EqualTo(HandoffMeasurement.Hint.HoldStill));
            Assert.That(measurement.CountdownRemainingSeconds(8.15f), Is.GreaterThan(0f),
                "countdown ran again");
        }

        [Test]
        public void Tick_AfterTimeout_HoldStillClearsWhenTheRestartedCountdownEnds()
        {
            var measurement = Started();
            for (var timeSeconds = 0f; timeSeconds < 11.3f; timeSeconds += StepSeconds)
                measurement.Tick(timeSeconds,
                    new Vector3(Mathf.Sin(timeSeconds * 8f) * 0.05f, 1.2f, 0f), Level);

            Assert.That(measurement.CurrentHint, Is.EqualTo(HandoffMeasurement.Hint.Prompt));
        }

        [Test]
        public void Tick_HeadTurnsMoreThanLimit_IsNotStill()
        {
            var measurement = Started();
            Run(measurement, 0f, 3.2f, Vector3.up, Level);
            var phase = measurement.Tick(3.3f, Vector3.up, Quaternion.Euler(0f, 5f, 0f));

            Assert.That(phase, Is.Not.EqualTo(HandoffMeasurement.Phase.Done));
        }

        [Test]
        public void Tick_FrameStallThenJump_DoesNotApplyOnTheLoneNewSample()
        {
            var measurement = Started();
            Run(measurement, 0f, 3.2f, Vector3.up, Level);

            var phase = measurement.Tick(4.5f, Vector3.up + Vector3.right, Level);

            Assert.That(phase, Is.Not.EqualTo(HandoffMeasurement.Phase.Done));
        }

        [Test]
        public void Tick_EverySampleNearTheNewestButSpreadTooWide_DoesNotApply()
        {
            var measurement = Started();
            var isApplied = false;
            for (var step = 0; step < 40; step++)
            {
                var x = step % 2 == 0 ? -0.0175f : 0.0175f;
                isApplied |= measurement.Tick(step * StepSeconds, new Vector3(x, 1f, 0f), Level)
                    == HandoffMeasurement.Phase.Done;
            }

            var lastPhase = measurement.Tick(4f, new Vector3(0f, 1f, 0f), Level);

            Assert.That(isApplied, Is.False);
            Assert.That(lastPhase, Is.Not.EqualTo(HandoffMeasurement.Phase.Done));
        }

        [Test]
        public void Tick_HeadNotTracked_NeverAppliesUntilTheWindowRefills()
        {
            var measurement = Started();

            Assert.That(Run(measurement, 0f, 4f, Vector3.up, Level, isTracked: false),
                Is.Not.EqualTo(HandoffMeasurement.Phase.Done));
            Assert.That(measurement.Tick(4.1f, Vector3.up, Level),
                Is.Not.EqualTo(HandoffMeasurement.Phase.Done), "tracked again, window empty");
            Assert.That(Run(measurement, 4.2f, 4.8f, Vector3.up, Level),
                Is.EqualTo(HandoffMeasurement.Phase.Done));
        }

        [TestCase(-70f)]
        [TestCase(70f)]
        public void Tick_StillButPitchedBeyondLimit_RefusesAndAsksToLookAhead(float pitchDegrees)
        {
            var measurement = Started();

            var phase = Run(measurement, 0f, 4f, Vector3.up,
                Quaternion.Euler(pitchDegrees, 0f, 0f));

            Assert.That(phase, Is.Not.EqualTo(HandoffMeasurement.Phase.Done));
            Assert.That(measurement.CurrentHint, Is.EqualTo(HandoffMeasurement.Hint.LookAhead));
        }

        [Test]
        public void Tick_AfterLookAheadHint_HeadMovesAgain_HintClears()
        {
            var measurement = Started();
            Run(measurement, 0f, 3.8f, Vector3.up, Quaternion.Euler(70f, 0f, 0f));
            Assert.That(measurement.CurrentHint, Is.EqualTo(HandoffMeasurement.Hint.LookAhead));

            measurement.Tick(3.9f, Vector3.up + Vector3.right * 0.2f, Level);

            Assert.That(measurement.CurrentHint, Is.EqualTo(HandoffMeasurement.Hint.Prompt));
        }

        [Test]
        public void Restart_MidCountdown_StartsTheCountdownOver()
        {
            var measurement = Started();
            Run(measurement, 0f, 2.5f, Vector3.up, Level);

            measurement.Restart(2.6f);

            Assert.That(measurement.CountdownRemainingSeconds(2.6f), Is.EqualTo(3f).Within(1e-4f));
            Assert.That(Run(measurement, 2.6f, 5.5f, Vector3.up, Level),
                Is.EqualTo(HandoffMeasurement.Phase.Countdown));
        }
    }
}
