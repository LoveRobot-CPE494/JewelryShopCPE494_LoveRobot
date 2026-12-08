using System.Linq;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.Teleop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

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
            Assert.That(d.IsPassthrough, Is.True);
        }

        [TestCase(false, true, true, "camera")]
        [TestCase(true, false, true, "AR Camera Manager")]
        [TestCase(true, true, false, "XR loader")]
        public void Evaluate_AnythingMissing_PlainBackgroundWithReason(
            bool camera, bool manager, bool loader, string word)
        {
            var d = PassthroughDecision.Evaluate(camera, manager, loader);
            Assert.That(d.IsPassthrough, Is.False);
            Assert.That(d.Reason, Does.StartWith("plain background").And.Contain(word));
        }

        [Test]
        public void Confirm_SubsystemRunning_StaysOn()
        {
            var d = PassthroughDecision.Confirm(
                isSubsystemRunning: true, isSessionUnsupported: false);
            Assert.That(d.IsPassthrough, Is.True);
        }

        [Test]
        public void Confirm_SubsystemNotRunning_FallsBackWithReason()
        {
            var d = PassthroughDecision.Confirm(
                isSubsystemRunning: false, isSessionUnsupported: false);
            Assert.That(d.IsPassthrough, Is.False);
            Assert.That(d.Reason, Does.StartWith("plain background").And.Contain("subsystem"));
        }

        [Test]
        public void Confirm_SessionUnsupported_FallsBackEvenIfSubsystemRuns()
        {
            var d = PassthroughDecision.Confirm(
                isSubsystemRunning: true, isSessionUnsupported: true);
            Assert.That(d.IsPassthrough, Is.False);
            Assert.That(d.Reason, Does.Contain("unsupported"));
        }

        // Touch Plus models in AR Mode (#358, #385): hidden only while passthrough is confirmed.
        private static GameObject[] MakeModels() =>
            new[] { new GameObject("TouchPlus_Left"), new GameObject("TouchPlus_Right") };

        private static void DestroyAll(GameObject[] models)
        {
            foreach (var m in models) Object.DestroyImmediate(m);
        }

        [Test]
        public void ApplyVisibility_Passthrough_HidesEveryControllerModel()
        {
            var models = MakeModels();
            var on = PassthroughDecision.Confirm(isSubsystemRunning: true, isSessionUnsupported: false);
            try
            {
                PassthroughController.ApplyVisibility(on, null, models, null);
                Assert.That(models.Select(m => m.activeSelf), Is.All.False);
            }
            finally { DestroyAll(models); }
        }

        [Test]
        public void ApplyVisibility_PlainFallback_KeepsControllerModelsVisible()
        {
            var models = MakeModels();
            var off = PassthroughDecision.Confirm(isSubsystemRunning: false, isSessionUnsupported: false);
            try
            {
                PassthroughController.ApplyVisibility(off, null, models, null);
                Assert.That(models.Select(m => m.activeSelf), Is.All.True);
            }
            finally { DestroyAll(models); }
        }

        [Test]
        public void ApplyVisibility_NoModelsWired_WarnsAndDoesNotThrow()
        {
            var on = PassthroughDecision.Confirm(isSubsystemRunning: true, isSessionUnsupported: false);
            LogAssert.Expect(LogType.Warning, new Regex("virtual floor not wired"));
            LogAssert.Expect(LogType.Warning, new Regex("controller models not wired"));
            Assert.DoesNotThrow(() => PassthroughController.ApplyVisibility(on, null, null, null));
        }

        [Test]
        public void ApplyVisibility_OneModelUnwired_HidesTheOtherAndWarns()
        {
            var model = new GameObject("TouchPlus_Left");
            var on = PassthroughDecision.Confirm(
                isSubsystemRunning: true, isSessionUnsupported: false);
            try
            {
                LogAssert.Expect(LogType.Warning, new Regex("virtual floor not wired"));
                LogAssert.Expect(LogType.Warning, new Regex("controller model not wired"));
                PassthroughController.ApplyVisibility(on, null, new[] { model, null }, null);
                Assert.That(model.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(model); }
        }
    }
}
