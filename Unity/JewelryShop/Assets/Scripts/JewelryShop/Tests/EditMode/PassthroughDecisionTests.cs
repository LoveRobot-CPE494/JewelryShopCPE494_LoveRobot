using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class PassthroughDecisionTests
    {
        [Test]
        public void Evaluate_AllAvailable_UsesPassthrough()
        {
            var d = PassthroughDecision.Evaluate(
                hasCamera: true, hasCameraManager: true, isXrLoaderActive: true);
            Assert.That(d.UsePassthrough, Is.True);
        }

        [TestCase(false, true, true, "camera")]
        [TestCase(true, false, true, "AR Camera Manager")]
        [TestCase(true, true, false, "XR loader")]
        public void Evaluate_AnythingMissing_PlainBackgroundWithReason(
            bool camera, bool manager, bool loader, string word)
        {
            var d = PassthroughDecision.Evaluate(camera, manager, loader);
            Assert.That(d.UsePassthrough, Is.False);
            Assert.That(d.Reason, Does.StartWith("plain background").And.Contain(word));
        }

        [Test]
        public void Confirm_SubsystemRunning_StaysOn()
        {
            var d = PassthroughDecision.Confirm(
                isSubsystemRunning: true, isSessionUnsupported: false);
            Assert.That(d.UsePassthrough, Is.True);
        }

        [Test]
        public void Confirm_SubsystemNotRunning_FallsBackWithReason()
        {
            var d = PassthroughDecision.Confirm(
                isSubsystemRunning: false, isSessionUnsupported: false);
            Assert.That(d.UsePassthrough, Is.False);
            Assert.That(d.Reason, Does.StartWith("plain background").And.Contain("subsystem"));
        }

        [Test]
        public void Confirm_SessionUnsupported_FallsBackEvenIfSubsystemRuns()
        {
            var d = PassthroughDecision.Confirm(
                isSubsystemRunning: true, isSessionUnsupported: true);
            Assert.That(d.UsePassthrough, Is.False);
            Assert.That(d.Reason, Does.Contain("unsupported"));
        }
    }
}
