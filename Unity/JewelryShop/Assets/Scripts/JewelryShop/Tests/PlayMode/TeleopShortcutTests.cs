using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.Teleop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace JewelryShop.Tests
{
    // Keys and buttons go into fake devices; the messages are read from a loopback socket, so
    // nothing leaves this PC. The saved addresses are swapped for test keys.
    [TestFixture]
    public class TeleopShortcutTests
    {
        private const string ControllerLayout = "TeleopTestController";
        private const string ControllerLayoutJson = @"{
            ""name"": ""TeleopTestController"", ""extend"": ""XRController"", ""format"": ""TELE"",
            ""controls"": [
                { ""name"": ""gripButton"", ""layout"": ""Button"", ""usage"": ""GripButton"" },
                { ""name"": ""triggerButton"", ""layout"": ""Button"", ""usage"": ""TriggerButton"" },
                { ""name"": ""primaryButton"", ""layout"": ""Button"" },
                { ""name"": ""secondaryButton"", ""layout"": ""Button"" },
                { ""name"": ""thumbstick"", ""layout"": ""Vector2"", ""usage"": ""Primary2DAxis"" }
            ] }";

        private static readonly Vector3 s_hand = new Vector3(0.1f, 0.2f, 0.3f);
        private static readonly string s_engage =
            TeleopMessages.Engage(s_hand.x, s_hand.y, s_hand.z);
        private static readonly string s_pose = TeleopMessages.Pose(s_hand.x, s_hand.y, s_hand.z);

        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInputBehavior;
        private string _realKey;
        private string _realRobotKey;
        private string _realAutomaticKey;
        private GameObject _root;
        private HostAddressConfig _config;
        private UdpClient _bridge;
        private Keyboard _keyboard;
        private MG400Teleop _teleop;

        [SetUp]
        public void SetUp()
        {
            _realKey = HostAddressStore.Key;
            _realRobotKey = HostAddressStore.RobotKey;
            _realAutomaticKey = HostAddressStore.AutomaticKey;
            HostAddressStore.Key = "JewelryShop.Tests.HostAddress";
            HostAddressStore.RobotKey = "JewelryShop.Tests.RobotAddress";
            HostAddressStore.AutomaticKey = "JewelryShop.Tests.AutomaticAddress";
            DeleteTestKeys();
            PlayerPrefs.SetInt(HostAddressStore.AutomaticKey, 0); // no discovered robot

            // The test runner may be unfocused while it feeds the fake devices.
            var settings = InputSystem.settings;
            _backgroundBehavior = settings.backgroundBehavior;
            _editorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.RegisterLayout(ControllerLayoutJson);
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _devices.Add(_keyboard);

            _bridge = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var port = ((IPEndPoint)_bridge.Client.LocalEndPoint).Port;
            _config = ScriptableObject.CreateInstance<HostAddressConfig>();
            JsonUtility.FromJsonOverwrite(
                $"{{\"_defaultRobotAddress\":\"127.0.0.1\",\"_teleopPort\":{port}}}", _config);
            Assert.That(_config.DefaultRobotAddress, Is.EqualTo("127.0.0.1"));
            Assert.That(_config.TeleopPort, Is.EqualTo(port));

            _root = new GameObject("TeleopTestRoot");
            _root.SetActive(false); // the config must be there before Start
            _teleop = _root.AddComponent<MG400Teleop>();
            typeof(MG400Teleop)
                .GetField("hostAddressConfig", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_teleop, _config);
            var hand = new GameObject("Hand").transform;
            hand.SetParent(_root.transform, false);
            hand.localPosition = s_hand;
            _teleop.rightController = hand;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_config != null) Object.DestroyImmediate(_config);
            _bridge?.Close();
            foreach (var device in _devices)
                if (device.added) InputSystem.RemoveDevice(device);
            _devices.Clear();
            InputSystem.RemoveLayout(ControllerLayout);
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInputBehavior;
            DeleteTestKeys();
            HostAddressStore.Key = _realKey;
            HostAddressStore.RobotKey = _realRobotKey;
            HostAddressStore.AutomaticKey = _realAutomaticKey;
        }

        [UnityTest]
        public IEnumerator Update_HomeKeyHeld_SendsHomeOnce()
        {
            yield return Begin();

            yield return Hold(Key.H);

            Assert.That(Received(), Is.EqualTo(new[] { TeleopMessages.Home }));
        }

        [UnityTest]
        public IEnumerator Update_StopKeyHeld_SendsStopThreeTimes()
        {
            yield return Begin();

            yield return Hold(Key.Space);

            Assert.That(Received(), Is.EqualTo(new[]
                { TeleopMessages.Stop, TeleopMessages.Stop, TeleopMessages.Stop }));
        }

        [UnityTest]
        public IEnumerator Update_GripKeyHeldThenReleased_SendsPumpOnThenOff()
        {
            yield return Begin();

            yield return Hold(Key.G);
            yield return Hold();

            Assert.That(Received(), Is.EqualTo(new[]
                { TeleopMessages.Grip(true), TeleopMessages.Grip(false) }));
        }

        [UnityTest]
        public IEnumerator Update_TriggerKeyHeldThenReleased_SendsEngagePosesRelease()
        {
            yield return Begin();

            yield return Hold(Key.T);
            AssertEngagedStream(Received());
            yield return Hold();

            Assert.That(Last(Received()), Is.EqualTo(TeleopMessages.Release));
        }

        [UnityTest]
        public IEnumerator Update_UpAndDownKeysTogether_KeepTheHeight()
        {
            yield return Begin();

            yield return Hold(Key.T, Key.R, Key.F);
            AssertEngagedStream(Received());
            yield return Hold(Key.T, Key.R);

            Assert.That(HeightOf(Last(Received())), Is.GreaterThan(s_hand.y));
        }

        [UnityTest]
        public IEnumerator Update_StickInDeadzoneThenFullDown_KeepsThenLowersTheHeight()
        {
            var controller = AddController();
            yield return Begin();

            Queue(controller, "thumbstick", new Vector2(0f, 0.2f));
            yield return Hold(Key.T);
            AssertEngagedStream(Received());
            Queue(controller, "thumbstick", new Vector2(0f, -1f));
            yield return Wait();

            Assert.That(HeightOf(Last(Received())), Is.LessThan(s_hand.y));
        }

        [UnityTest]
        public IEnumerator Update_ControllerButtons_SendTheSameMessagesAsTheKeys()
        {
            var controller = AddController();
            yield return Begin();

            Queue(controller, "gripButton", 1f);
            yield return Wait();
            Queue(controller, "primaryButton", 1f);
            yield return Wait();
            Queue(controller, "secondaryButton", 1f);
            yield return Wait();

            Assert.That(Received(), Is.EqualTo(new[]
            {
                TeleopMessages.Grip(true), TeleopMessages.Home,
                TeleopMessages.Stop, TeleopMessages.Stop, TeleopMessages.Stop,
            }));
        }

        [UnityTest]
        public IEnumerator Update_KeyReleasedWhileTriggerHeld_StaysEngagedUntilBothRelease()
        {
            var controller = AddController();
            yield return Begin();

            yield return Hold(Key.T);
            Queue(controller, "triggerButton", 1f);
            yield return Wait();
            yield return Hold();
            AssertEngagedStream(Received());
            Queue(controller, "triggerButton", 0f);
            yield return Wait();

            Assert.That(Last(Received()), Is.EqualTo(TeleopMessages.Release));
        }

        [UnityTest]
        public IEnumerator Update_ControllerLostWhileTriggerHeld_SendsRelease()
        {
            var controller = AddController();
            yield return Begin();
            Queue(controller, "triggerButton", 1f);
            yield return Wait();
            AssertEngagedStream(Received());

            InputSystem.RemoveDevice(controller);
            yield return Wait();

            Assert.That(Last(Received()), Is.EqualTo(TeleopMessages.Release));
        }

        [UnityTest]
        public IEnumerator Update_DeviceAddedAfterStopWithTriggerHeld_DoesNotEngageAgain()
        {
            yield return Begin();
            yield return Hold(Key.T);
            yield return Hold(Key.T, Key.Space);
            Assert.That(Last(Received()), Is.EqualTo(TeleopMessages.Stop));

            AddController();
            yield return Wait();

            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_SimulatedControllerTrigger_IsIgnored()
        {
            var simulated = InputSystem.AddDevice<XRSimulatedController>();
            _devices.Add(simulated);
            InputSystem.SetDeviceUsage(simulated, CommonUsages.RightHand);
            yield return Begin();

            InputSystem.QueueStateEvent(simulated,
                new XRSimulatedControllerState().WithButton(ControllerButton.TriggerButton));
            yield return Wait();

            Assert.That(simulated.triggerButton.isPressed, Is.True, "precondition");
            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_NoHandWired_WaitsForAControllerPose()
        {
            _teleop.rightController = null;
            var controller = AddController();
            yield return Begin();

            Queue(controller, "triggerButton", 1f);
            yield return Wait();
            Assert.That(Received(), Is.Empty);
            Queue(controller, "devicePosition", s_hand);
            yield return Wait();

            AssertEngagedStream(Received());
        }

        [UnityTest]
        public IEnumerator OnDisable_TriggerHeld_ReleasesOnceAndNeedsANewPress()
        {
            yield return Begin();
            yield return Hold(Key.T);
            AssertEngagedStream(Received());

            _teleop.enabled = false;
            yield return Wait();
            Assert.That(Last(Received()), Is.EqualTo(TeleopMessages.Release));
            _teleop.enabled = true;
            yield return Wait();
            yield return Hold();
            Assert.That(Received(), Is.Empty);

            yield return Hold(Key.T);
            AssertEngagedStream(Received());
        }

        private static void DeleteTestKeys()
        {
            PlayerPrefs.DeleteKey(HostAddressStore.Key);
            PlayerPrefs.DeleteKey(HostAddressStore.RobotKey);
            PlayerPrefs.DeleteKey(HostAddressStore.AutomaticKey);
        }

        // Starts Teleop and drops its greeting Release.
        private IEnumerator Begin()
        {
            _root.SetActive(true);
            yield return Wait();
            Assert.That(Received(), Is.EqualTo(new[] { TeleopMessages.Release }));
        }

        private InputDevice AddController()
        {
            var controller = InputSystem.AddDevice(ControllerLayout);
            _devices.Add(controller);
            InputSystem.SetDeviceUsage(controller, CommonUsages.RightHand);
            return controller;
        }

        private static void Queue<T>(InputDevice device, string control, T value) where T : struct
        {
            using (StateEvent.From(device, out var eventPtr))
            {
                ((InputControl<T>)device[control]).WriteValueIntoEvent(value, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }

        private IEnumerator Hold(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return Wait();
        }

        // Long enough for a few 20 Hz poses.
        private static IEnumerator Wait()
        {
            yield return new WaitForSecondsRealtime(0.25f);
            yield return null;
        }

        private List<string> Received()
        {
            var messages = new List<string>();
            while (_bridge.Available > 0)
            {
                IPEndPoint sender = null;
                messages.Add(Encoding.UTF8.GetString(_bridge.Receive(ref sender)));
            }
            return messages;
        }

        private static string Last(List<string> messages) =>
            messages.Count > 0 ? messages[messages.Count - 1] : null;

        private static float HeightOf(string pose)
        {
            Assert.That(pose, Does.StartWith("{\"type\":\"pose\""));
            return JsonUtility.FromJson<PoseHeight>(pose).y;
        }

        private static void AssertEngagedStream(List<string> messages)
        {
            Assert.That(messages.Count, Is.GreaterThan(1));
            Assert.That(messages[0], Is.EqualTo(s_engage));
            messages.RemoveAt(0);
            Assert.That(messages, Is.All.EqualTo(s_pose));
        }

        [System.Serializable]
        private struct PoseHeight
        {
            public float y;
        }
    }
}
