using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class StaffExitSequenceTests
    {
        [Test]
        public void Tick_BeforeBegin_Waits()
        {
            var sequence = new StaffExitSequence();
            Assert.That(sequence.Tick(0.1f, false), Is.EqualTo(StaffExitStep.Wait));
            Assert.That(sequence.IsRunning, Is.False);
        }

        [Test]
        public void Tick_WithoutACall_ShutsTheLinkThenQuitsWhenItIsDown()
        {
            var sequence = new StaffExitSequence();
            sequence.Begin(isCallActive: false);

            Assert.That(sequence.Tick(0.016f, false), Is.EqualTo(StaffExitStep.ShutDownLink));
            Assert.That(sequence.Tick(0.016f, false), Is.EqualTo(StaffExitStep.Wait));
            Assert.That(sequence.Tick(0.016f, true), Is.EqualTo(StaffExitStep.Quit));
            Assert.That(sequence.Tick(0.016f, true), Is.EqualTo(StaffExitStep.Wait));
            Assert.That(sequence.IsRunning, Is.False);
        }

        [Test]
        public void Tick_WithACall_HangsUpFirstAndLetsTheMessageOutBeforeShuttingDown()
        {
            var sequence = new StaffExitSequence();
            sequence.Begin(isCallActive: true);

            Assert.That(sequence.Tick(0.016f, false), Is.EqualTo(StaffExitStep.HangUp));
            Assert.That(sequence.Tick(0.1f, false), Is.EqualTo(StaffExitStep.Wait));
            Assert.That(sequence.Tick(StaffExitSequence.HangUpGraceSeconds, false),
                Is.EqualTo(StaffExitStep.ShutDownLink));
            Assert.That(sequence.Tick(0.016f, true), Is.EqualTo(StaffExitStep.Quit));
        }

        [Test]
        public void Tick_LinkNeverStops_QuitsAfterTheTimeout()
        {
            var sequence = new StaffExitSequence();
            sequence.Begin(isCallActive: false);
            sequence.Tick(0.016f, false);

            Assert.That(sequence.Tick(StaffExitSequence.ShutDownTimeoutSeconds, false),
                Is.EqualTo(StaffExitStep.Quit));
        }

        [Test]
        public void Begin_WhileRunning_IsIgnored()
        {
            var sequence = new StaffExitSequence();
            sequence.Begin(isCallActive: false);
            sequence.Tick(0.016f, false);
            sequence.Begin(isCallActive: true);

            Assert.That(sequence.Tick(0.016f, true), Is.EqualTo(StaffExitStep.Quit));
        }
    }
}
