using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Tests
{
    // A stick click on a fake controller must reach the TeleportationProvider (#241).
    [TestFixture]
    public class WarpToStartClickTests
    {
        private const string Layout = "WarpTestController";
        private const string LayoutJson = @"{
            ""name"": ""WarpTestController"", ""extend"": ""XRController"", ""format"": ""WARP"",
            ""controls"": [
                { ""name"": ""stickClick"", ""layout"": ""Button"",
                  ""usage"": ""Primary2DAxisClick"" }
            ] }";

        private sealed class RecordingProvider : TeleportationProvider
        {
            public readonly List<TeleportRequest> Requests = new List<TeleportRequest>();

            public override bool QueueTeleportRequest(TeleportRequest teleportRequest)
            {
                Requests.Add(teleportRequest);
                return true;
            }
        }

        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInputBehavior;
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            var settings = InputSystem.settings;
            _backgroundBehavior = settings.backgroundBehavior;
            _editorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.RegisterLayout(LayoutJson);
            _root = new GameObject("WarpToStartClickTestRoot");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
            foreach (var device in _devices) InputSystem.RemoveDevice(device);
            _devices.Clear();
            InputSystem.RemoveLayout(Layout);
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInputBehavior;
        }

        [UnityTest]
        public IEnumerator LeftStickClick_Wired_RequestsOneWarpToTheStartPoint()
        {
            var (_, provider) = Build(isWired: true);
            var click = AddController(CommonUsages.LeftHand);
            yield return null;

            yield return Hold(click);

            Assert.That(provider.Requests.Count, Is.EqualTo(1), "one warp per click, even held");
            Assert.That(provider.Requests[0].destinationPosition,
                Is.EqualTo(new Vector3(1f, 2f, 3f)));
        }

        [UnityTest]
        public IEnumerator ManualWarp_Arrives_BumpsWarpSequenceOnce()
        {
            var (warp, _) = Build(isWired: true);
            var click = AddController(CommonUsages.LeftHand);
            yield return null;

            yield return Hold(click);
            warp.OnTeleportApplied(null);
            warp.OnTeleportApplied(null);

            Assert.That(warp.WarpSequence, Is.EqualTo(1), "one cue per completed manual warp");
        }

        [UnityTest]
        public IEnumerator DirectWarpCall_Arrives_NoCue()
        {
            var (warp, _) = Build(isWired: true);
            yield return null;

            warp.Warp();
            warp.OnTeleportApplied(null);

            Assert.That(warp.WarpSequence, Is.EqualTo(0), "New Turn reset is not a manual warp");
        }

        [UnityTest]
        public IEnumerator RightStickClick_Wired_DoesNotWarp()
        {
            var (_, provider) = Build(isWired: true);
            var click = AddController(CommonUsages.RightHand);
            yield return null;

            yield return Hold(click);

            Assert.That(provider.Requests, Is.Empty);
        }

        [UnityTest]
        public IEnumerator LeftStickClick_Disabled_DoesNotWarp()
        {
            var (warp, provider) = Build(isWired: true);
            var click = AddController(CommonUsages.LeftHand);
            warp.enabled = false;
            yield return null;

            yield return Hold(click);

            Assert.That(provider.Requests, Is.Empty);
        }

        [UnityTest]
        public IEnumerator OnEnable_Unwired_WarnsAndLeavesTheClickOff()
        {
            LogAssert.Expect(LogType.Warning, new Regex("WarpToStartBehaviour: .*unwired"));
            var (warp, _) = Build(isWired: false);
            yield return null;

            Assert.That(warp.WarpAction.enabled, Is.False);
        }

        private (WarpToStartBehaviour, RecordingProvider) Build(bool isWired)
        {
            // Inactive: XRI logs an error when a provider wakes without a LocomotionMediator.
            var providerGo = new GameObject("provider");
            providerGo.SetActive(false);
            providerGo.transform.SetParent(_root.transform);
            var provider = providerGo.AddComponent<RecordingProvider>();
            var start = new GameObject("start").transform;
            start.SetParent(_root.transform);
            start.position = new Vector3(1f, 2f, 3f);

            var go = new GameObject("warp");
            go.SetActive(false);
            go.transform.SetParent(_root.transform);
            var warp = go.AddComponent<WarpToStartBehaviour>();
            if (isWired)
            {
                Set(warp, "_startPoint", start);
                Set(warp, "_teleportationProvider", provider);
            }
            go.SetActive(true);
            return (warp, provider);
        }

        private ButtonControl AddController(InternedString hand)
        {
            var device = InputSystem.AddDevice(Layout);
            _devices.Add(device);
            InputSystem.SetDeviceUsage(device, hand);
            return device.GetChildControl<ButtonControl>("stickClick");
        }

        // Pressed for several frames, then released.
        private static IEnumerator Hold(ButtonControl button)
        {
            QueueValue(button, 1f);
            for (var i = 0; i < 3; i++) yield return null;
            QueueValue(button, 0f);
            yield return null;
        }

        private static void QueueValue(ButtonControl button, float value)
        {
            using (StateEvent.From(button.device, out var eventPtr))
            {
                button.WriteValueIntoEvent(value, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
