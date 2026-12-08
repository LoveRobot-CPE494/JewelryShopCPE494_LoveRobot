using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Tests
{
    // Holding left Y runs the handoff and a short press does nothing (#386).
    [TestFixture]
    public class NewTurnHandoffFlowTests
    {
        private const string Layout = "NewTurnTestController";
        private const string LayoutJson = @"{
            ""name"": ""NewTurnTestController"", ""extend"": ""XRController"", ""format"": ""NTRN"",
            ""controls"": [ { ""name"": ""secondaryButton"", ""layout"": ""Button"" } ] }";

        private sealed class RecordingProvider : TeleportationProvider
        {
            public int Requests;
            public bool IsAccepting = true;

            public override bool QueueTeleportRequest(TeleportRequest teleportRequest)
            {
                Requests++;
                return IsAccepting;
            }
        }

        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInputBehavior;
        private GameObject _root;
        private NewTurnHandoff _handoff;
        private XROrigin _rig;
        private RecordingProvider _provider;
        private CanvasGroup _fade;
        private MonoBehaviour _blocked;
        private TMP_Text _prompt;
        private TMP_Text _countdown;
        private ButtonControl _leftY;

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
            _root = new GameObject("NewTurnFlowTestRoot");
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
        public IEnumerator OnEnable_Unwired_WarnsAndLeavesTheHoldOff()
        {
            LogAssert.Expect(LogType.Warning, new Regex("NewTurnHandoff: .*unwired"));
            var handoffObject = new GameObject("unwired");
            handoffObject.transform.SetParent(_root.transform);
            var handoff = handoffObject.AddComponent<NewTurnHandoff>();
            yield return null;

            Assert.That(handoff.NewTurnAction.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator LeftY_ShortPress_DoesNothing()
        {
            Build();
            yield return null;

            Queue(1f);
            yield return new WaitForSecondsRealtime(0.4f);
            Queue(0f);
            yield return new WaitForSecondsRealtime(0.2f);

            Assert.That(_handoff.IsRunning, Is.False);
            Assert.That(_fade.alpha, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator LeftY_HeldTwoSeconds_BlocksInputThenAppliesHeightAndWarps()
        {
            Build();
            yield return null;

            Queue(1f);
            yield return new WaitForSecondsRealtime(2.3f);
            Assert.That(_handoff.IsRunning, Is.True);
            Assert.That(_blocked.enabled, Is.False, "input blocked during the flow");
            Queue(0f);

            var isInputBackWhileDark = false;
            var deadlineSeconds = Time.realtimeSinceStartup + 6f;
            while (_handoff.IsRunning && Time.realtimeSinceStartup < deadlineSeconds)
            {
                isInputBackWhileDark |= _blocked.enabled && _fade.alpha > 0.01f;
                yield return null;
            }

            Assert.That(isInputBackWhileDark, Is.False);
            Assert.That(_handoff.IsRunning, Is.False);
            Assert.That(_rig.CameraInOriginSpaceHeight, Is.EqualTo(1.6f).Within(1e-3f));
            Assert.That(_provider.Requests, Is.EqualTo(1));
            Assert.That(_blocked.enabled, Is.True, "input back after the flow");
            Assert.That(_fade.alpha, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator TrackingOriginUpdated_MidFlow_RestartsTheCountdown()
        {
            Build();
            yield return null;
            Queue(1f);
            yield return new WaitForSecondsRealtime(2.3f);
            var deadlineSeconds = Time.realtimeSinceStartup + 3f;
            while (_countdown.text != "1" && Time.realtimeSinceStartup < deadlineSeconds)
                yield return null;
            Assert.That(_countdown.text, Is.EqualTo("1"), "the countdown ran down first");

            _handoff.OnTrackingOriginUpdated(null);
            yield return null;
            yield return null;

            Assert.That(_countdown.text, Is.EqualTo("2"), "the countdown started over");
        }

        [UnityTest]
        public IEnumerator Warp_Refused_WarnsAndStillEndsTheFlow()
        {
            Build();
            _provider.IsAccepting = false;
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("NewTurnHandoff: the warp was refused"));

            Queue(1f);
            yield return new WaitForSecondsRealtime(2.3f);
            Queue(0f);
            var deadlineSeconds = Time.realtimeSinceStartup + 6f;
            while (_handoff.IsRunning && Time.realtimeSinceStartup < deadlineSeconds)
                yield return null;

            Assert.That(_handoff.IsRunning, Is.False);
        }

        [UnityTest]
        public IEnumerator Disable_MidFlow_RestoresInputAndFade()
        {
            Build();
            yield return null;
            Queue(1f);
            yield return new WaitForSecondsRealtime(2.3f);
            Assert.That(_handoff.IsRunning, Is.True);

            _handoff.enabled = false;
            yield return null;

            Assert.That(_blocked.enabled, Is.True);
            Assert.That(_fade.alpha, Is.EqualTo(0f));
            Assert.That(_prompt.gameObject.activeSelf, Is.False);
            Assert.That(_countdown.gameObject.activeSelf, Is.False);
            Assert.That(_provider.Requests, Is.Zero, "a cancelled flow never warps");
        }

        private void Queue(float value)
        {
            using (StateEvent.From(_leftY.device, out var eventPtr))
            {
                _leftY.WriteValueIntoEvent(value, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }

        private void Build()
        {
            var device = InputSystem.AddDevice(Layout);
            _devices.Add(device);
            InputSystem.SetDeviceUsage(device, CommonUsages.LeftHand);
            _leftY = device.GetChildControl<ButtonControl>("secondaryButton");

            var providerObject = new GameObject("provider");
            providerObject.SetActive(false);
            providerObject.transform.SetParent(_root.transform);
            _provider = providerObject.AddComponent<RecordingProvider>();
            var start = new GameObject("start").transform;
            start.SetParent(_root.transform);

            var warpObject = new GameObject("warp");
            warpObject.SetActive(false);
            warpObject.transform.SetParent(_root.transform);
            var warp = warpObject.AddComponent<WarpToStartBehaviour>();
            Set(warp, "_startPoint", start);
            Set(warp, "_teleportationProvider", _provider);
            warpObject.SetActive(true);

            var rigObject = new GameObject("XR Origin");
            rigObject.SetActive(false);
            rigObject.transform.SetParent(_root.transform);
            _rig = rigObject.AddComponent<XROrigin>();
            _rig.Origin = rigObject;
            var floor = new GameObject("Camera Floor Offset").transform;
            floor.SetParent(rigObject.transform, false);
            floor.localPosition = Vector3.up * 1.6f;
            _rig.CameraFloorOffsetObject = floor.gameObject;
            _rig.Camera = new GameObject("Camera").AddComponent<Camera>();
            _rig.Camera.transform.SetParent(floor, false);
            _rig.Camera.transform.localPosition = new Vector3(0.1f, 1.1f, 0f);
            rigObject.SetActive(true);

            var viewObject = new GameObject("view");
            viewObject.transform.SetParent(_root.transform);
            _fade = viewObject.AddComponent<CanvasGroup>();
            _prompt = new GameObject("prompt").AddComponent<TextMeshPro>();
            _countdown = new GameObject("countdown").AddComponent<TextMeshPro>();
            _blocked = new GameObject("blocked").AddComponent<Probe>();
            _blocked.transform.SetParent(_root.transform);

            var handoffObject = new GameObject("handoff");
            handoffObject.SetActive(false);
            handoffObject.transform.SetParent(_root.transform);
            _handoff = handoffObject.AddComponent<NewTurnHandoff>();
            Set(_handoff, "_warp", warp);
            Set(_handoff, "_origin", _rig);
            Set(_handoff, "_fade", _fade);
            Set(_handoff, "_prompt", _prompt);
            Set(_handoff, "_countdown", _countdown);
            Set(_handoff, "_blockedWhileActive", new Behaviour[] { _blocked });
            Set(_handoff, "_fadeSeconds", 0.05f);
            Set(_handoff, "_settings", new HandoffSettings { CountdownSeconds = 1.5f });
            _handoff.HeadTrackedCheck = () => true;
            handoffObject.SetActive(true);
        }

        private sealed class Probe : MonoBehaviour { }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
