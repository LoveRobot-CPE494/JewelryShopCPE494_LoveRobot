using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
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
                  ""usage"": ""Primary2DAxisClick"" },
                { ""name"": ""secondaryButton"", ""layout"": ""Button"" }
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
        private readonly List<XRHMD> _disabledHeadsets = new List<XRHMD>();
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
            foreach (var headset in _disabledHeadsets)
            {
                if (headset.added) InputSystem.EnableDevice(headset);
            }
            _disabledHeadsets.Clear();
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
        public IEnumerator RightStickClick_Wired_DoesNotWarp()
        {
            var (_, provider) = Build(isWired: true);
            var click = AddController(CommonUsages.RightHand);
            yield return null;

            yield return Hold(click);

            Assert.That(provider.Requests, Is.Empty);
        }

        [UnityTest]
        public IEnumerator RightB_TrackingReturns_RecentersWithoutWarping()
        {
            var (_, provider) = Build(isWired: true);
            var rigObject = new GameObject("XR Origin");
            rigObject.SetActive(false);
            rigObject.transform.SetParent(_root.transform);
            var rig = rigObject.AddComponent<XROrigin>();
            rig.Origin = rigObject;
            rig.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            rig.CameraYOffset = 1.6f;
            var floor = new GameObject("Camera Floor Offset").transform;
            floor.SetParent(rigObject.transform, false);
            floor.localPosition = Vector3.up * 1.6f;
            rig.CameraFloorOffsetObject = floor.gameObject;
            rig.Camera = new GameObject("Camera").AddComponent<Camera>();
            rig.Camera.transform.SetParent(floor, false);
            rig.Camera.transform.localPosition = new Vector3(0.3f, 0.4f, 0.2f);
            var mediator = rigObject.AddComponent<LocomotionMediator>();
            rigObject.GetComponent<XRBodyTransformer>().xrOrigin = rig;
            rigObject.SetActive(true);
            provider.mediator = mediator;

            // The open Storefront can already have a tracked simulator HMD.
            foreach (var device in InputSystem.devices)
            {
                if (device is XRHMD headset && headset.enabled)
                {
                    InputSystem.DisableDevice(headset);
                    _disabledHeadsets.Add(headset);
                }
            }

            var headsetDevice = InputSystem.AddDevice<XRHMD>();
            _devices.Add(headsetDevice);
            var leftButton = AddController(CommonUsages.LeftHand, "secondaryButton");
            var rightButton = AddController(CommonUsages.RightHand, "secondaryButton");
            yield return null;
            var initialHeight = rig.CameraInOriginSpaceHeight;
            Assert.That(initialHeight, Is.Not.EqualTo(1.6f).Within(1e-4f));

            QueueTracking(headsetDevice, isTracked: true);
            yield return Hold(leftButton);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(rig.CameraInOriginSpaceHeight, Is.EqualTo(initialHeight).Within(1e-4f));

            QueueTracking(headsetDevice, isTracked: false);
            yield return Hold(rightButton);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(rig.CameraInOriginSpaceHeight, Is.EqualTo(initialHeight).Within(1e-4f));

            QueueTracking(headsetDevice, isTracked: true);
            var deadlineSeconds = Time.realtimeSinceStartup + 2f;
            while (Mathf.Abs(rig.CameraInOriginSpaceHeight - 1.6f) > 1e-4f
                && Time.realtimeSinceStartup < deadlineSeconds)
                yield return null;

            Assert.That(rig.CameraInOriginSpaceHeight, Is.EqualTo(1.6f).Within(1e-4f));
            Assert.That(provider.Requests, Is.Empty);
        }

        private static void QueueTracking(XRHMD headset, bool isTracked)
        {
            using (StateEvent.From(headset, out var inputEvent))
            {
                headset.isTracked.WriteValueIntoEvent(isTracked ? 1f : 0f, inputEvent);
                headset.trackingState.WriteValueIntoEvent(isTracked ? 3 : 0, inputEvent);
                InputSystem.QueueEvent(inputEvent);
            }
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

        private ButtonControl AddController(InternedString hand, string control = "stickClick")
        {
            var device = InputSystem.AddDevice(Layout);
            _devices.Add(device);
            InputSystem.SetDeviceUsage(device, hand);
            return device.GetChildControl<ButtonControl>(control);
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
