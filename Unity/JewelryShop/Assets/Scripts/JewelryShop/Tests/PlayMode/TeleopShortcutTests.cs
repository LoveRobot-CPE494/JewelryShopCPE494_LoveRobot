using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using JewelryShop.Core;
using JewelryShop.HandMenus;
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

        private const int FullTracking = (int)(UnityEngine.XR.InputTrackingState.Position
            | UnityEngine.XR.InputTrackingState.Rotation);
        private static readonly Vector3 s_hand = new Vector3(0.1f, 0.2f, 0.3f);
        private static readonly string s_engage =
            TeleopMessages.Engage(s_hand.x, s_hand.y, s_hand.z, 0f, 1f);
        private static readonly string s_pose = TeleopMessages.Pose(s_hand.x, s_hand.y, s_hand.z);

        // Sent once and repeated twice.
        private static readonly string[] s_releases =
            { TeleopMessages.Release, TeleopMessages.Release, TeleopMessages.Release };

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
        private XRSimulatedController _simulated;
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
            _simulated = InputSystem.AddDevice<XRSimulatedController>();
            _devices.Add(_simulated);
            InputSystem.SetDeviceUsage(_simulated, CommonUsages.RightHand);
            InputSystem.QueueStateEvent(_simulated, new XRSimulatedControllerState
            {
                isTracked = true,
                trackingState = FullTracking,
                devicePosition = s_hand,
            });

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
            _teleop.HasFocus = () => true;   // the test runner may be unfocused
            typeof(MG400Teleop)
                .GetField("hostAddressConfig", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_teleop, _config);
            var hand = new GameObject("Hand").transform;
            hand.SetParent(_root.transform, false);
            hand.localPosition = s_hand;
            _teleop.RightControllerAim = hand;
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
        public IEnumerator Update_EngageKeyPressedThenPressedAgain_SendsEngagePosesThenRelease()
        {
            yield return Begin();

            yield return Hold(Key.E);
            yield return Hold();
            AssertEngagedStream(Received());
            yield return Hold(Key.E);

            Assert.That(Received(), Is.EqualTo(s_releases));
        }

        [UnityTest]
        public IEnumerator Update_TriggerAndGripKeysWhileNotEngaged_SendNothing()
        {
            yield return Begin();

            yield return Hold(Key.T);
            yield return Hold(Key.G);
            yield return Hold();

            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_TriggerThenGripKeysWhileEngaged_SuckHoldBlowHold()
        {
            yield return Begin();
            yield return Hold(Key.E);
            yield return Hold();
            Received();

            yield return Hold(Key.T);
            yield return Hold();
            yield return Hold(Key.G);
            yield return Hold();

            Assert.That(Pumps(Received()), Is.EqualTo(new[]
            {
                TeleopMessages.Pump(PumpMode.Suck), TeleopMessages.Pump(PumpMode.Off),
                TeleopMessages.Pump(PumpMode.Blow), TeleopMessages.Pump(PumpMode.Off),
            }));
        }

        [UnityTest]
        public IEnumerator Update_EngageEndedWhileTriggerHeld_HoldsThePumpThenReleases()
        {
            yield return Begin();
            yield return Hold(Key.E);
            yield return Hold();
            yield return Hold(Key.T);
            Received();

            yield return Hold(Key.T, Key.E);

            Assert.That(Received(), Is.EqualTo(new[]
            {
                TeleopMessages.Pump(PumpMode.Off),
                TeleopMessages.Release, TeleopMessages.Release, TeleopMessages.Release,
            }));
        }

        [UnityTest]
        public IEnumerator Update_UpAndDownKeysTogether_KeepTheHeight()
        {
            yield return Begin();

            yield return Hold(Key.E, Key.R, Key.F);
            AssertEngagedStream(Received());
            yield return Hold(Key.R);

            Assert.That(HeightOf(Last(Received())), Is.GreaterThan(s_hand.y));
        }

        [UnityTest]
        public IEnumerator Update_StickInDeadzoneThenFullDown_KeepsThenLowersTheHeight()
        {
            var controller = AddTrackedController();
            yield return Begin();

            Queue(controller, "thumbstick", new Vector2(0f, 0.2f));
            yield return Hold(Key.E);
            AssertEngagedStream(Received());
            Queue(controller, "thumbstick", new Vector2(0f, -1f));
            yield return Wait();

            Assert.That(HeightOf(Last(Received())), Is.LessThan(s_hand.y));
        }

        [UnityTest]
        public IEnumerator Update_ControllerButtons_EngagePumpAndStop()
        {
            var controller = AddTrackedController();
            yield return Begin();

            Queue(controller, "primaryButton", 1f);
            yield return Wait();
            AssertEngagedStream(Received());
            Queue(controller, "triggerButton", 1f);
            yield return Wait();
            Queue(controller, "secondaryButton", 1f);
            yield return Wait();

            var messages = Received();
            messages.RemoveAll(m => m == s_pose);
            Assert.That(messages, Is.EqualTo(new[]
            {
                TeleopMessages.Pump(PumpMode.Suck), TeleopMessages.Pump(PumpMode.Off),
                TeleopMessages.Stop, TeleopMessages.Stop, TeleopMessages.Stop,
                TeleopMessages.Release, TeleopMessages.Release,
            }));
        }

        [UnityTest]
        public IEnumerator Update_ControllerUntrackedPastTheGrace_SendsRelease()
        {
            var controller = AddTrackedController();
            yield return Begin();
            Queue(controller, "primaryButton", 1f);
            yield return Wait();
            AssertEngagedStream(Received());

            Queue(controller, "isTracked", 0f);
            yield return Wait();

            Assert.That(Received(), Is.EqualTo(s_releases));
        }

        [UnityTest]
        public IEnumerator Update_ControllerRemovedWhileEngaged_SendsReleaseAndRefusesEngage()
        {
            var controller = AddTrackedController();
            yield return Begin();
            Queue(controller, "primaryButton", 1f);
            yield return Wait();
            AssertEngagedStream(Received());

            InputSystem.RemoveDevice(controller);
            yield return Wait();

            Assert.That(Received(), Is.EqualTo(s_releases));
            yield return Hold(Key.E);
            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_ControllerAppearsWhileEngagedByKey_SendsRelease()
        {
            yield return Begin();
            yield return Hold(Key.E);
            AssertEngagedStream(Received());

            AddTrackedController();
            yield return Wait();

            Assert.That(Received(), Is.EqualTo(s_releases));
        }

        [UnityTest]
        public IEnumerator Update_FocusLostWhileEngaged_SendsReleaseAndRefusesEngage()
        {
            yield return Begin();
            yield return Hold(Key.E);
            yield return Hold();
            AssertEngagedStream(Received());

            _teleop.HasFocus = () => false;
            yield return Wait();

            Assert.That(Received(), Is.EqualTo(s_releases));
            yield return Hold(Key.E);
            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_DeviceAddedAfterStopWithEngageHeld_DoesNotEngageAgain()
        {
            yield return Begin();
            yield return Hold(Key.E);
            yield return Hold(Key.E, Key.Space);
            Assert.That(Received(), Has.Exactly(3).EqualTo(TeleopMessages.Stop));

            AddTrackedController();
            yield return Wait();

            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_SimulatedControllerPrimaryButton_IsIgnored()
        {
            yield return Begin();

            var state = new XRSimulatedControllerState
            {
                isTracked = true,
                trackingState = FullTracking,
                devicePosition = s_hand,
            };
            InputSystem.QueueStateEvent(_simulated, state.WithButton(ControllerButton.PrimaryButton));
            yield return Wait();

            Assert.That(_simulated.primaryButton.isPressed, Is.True, "precondition");
            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Update_AimAndGripDiffer_SendsGripPositionWithAimYaw()
        {
            var controller = AddTrackedController();
            var grip = new Vector3(0.4f, 0.5f, 0.6f);
            _teleop.RightControllerAim.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _root.transform.position = new Vector3(5f, 6f, 7f);
            yield return Begin();
            Queue(controller, "devicePosition", grip);
            yield return Wait();

            yield return Hold(Key.E);

            var messages = Received();
            Assert.That(messages, Is.Not.Empty);
            Assert.That(messages[0],
                Is.EqualTo(TeleopMessages.Engage(grip.x, grip.y, grip.z, 90f, 1f)));
            Assert.That(messages, Does.Contain(TeleopMessages.Pose(grip.x, grip.y, grip.z)));
        }

        [UnityTest]
        public IEnumerator Update_GripPoseMissingOrLost_SuppressesMotionAndReleases()
        {
            var controller = AddTrackedController();
            yield return Begin();
            Queue(controller, "devicePosition", Vector3.zero);
            yield return Wait();

            yield return Hold(Key.E);
            Assert.That(Received(), Is.Empty);
            yield return Hold();
            Queue(controller, "devicePosition", s_hand);
            yield return Wait();
            yield return Hold(Key.E);
            AssertEngagedStream(Received());

            Queue(controller, "devicePosition", Vector3.zero);
            yield return Wait();

            Assert.That(Received(), Is.EqualTo(s_releases));
        }

        [UnityTest]
        public IEnumerator Update_HandMenuOpenedWhileEngaged_SendsReleaseAndStaysOffAfterClose()
        {
            var menu = AddHandMenu();
            yield return Begin();
            yield return Hold(Key.E);
            AssertEngagedStream(Received());

            menu.Menu.Open();
            yield return Wait();
            Assert.That(Received(), Is.EqualTo(s_releases));
            menu.Menu.Close();
            yield return Wait();

            Assert.That(Received(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator OnDisable_Engaged_ReleasesOnceAndNeedsANewPress()
        {
            yield return Begin();
            yield return Hold(Key.E);
            AssertEngagedStream(Received());

            _teleop.enabled = false;
            yield return Wait();
            Assert.That(Last(Received()), Is.EqualTo(TeleopMessages.Release));
            _teleop.enabled = true;
            yield return Wait();
            yield return Hold();
            Assert.That(Received(), Is.Empty);

            yield return Hold(Key.E);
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

        // A real right Controller reports its own tracking; Teleop follows it.
        private InputDevice AddTrackedController()
        {
            var controller = InputSystem.AddDevice(ControllerLayout);
            _devices.Add(controller);
            InputSystem.SetDeviceUsage(controller, CommonUsages.RightHand);
            using (StateEvent.From(controller, out var eventPtr))
            {
                ((InputControl<float>)controller["isTracked"]).WriteValueIntoEvent(1f, eventPtr);
                ((InputControl<int>)controller["trackingState"])
                    .WriteValueIntoEvent(FullTracking, eventPtr);
                ((InputControl<Vector3>)controller["devicePosition"])
                    .WriteValueIntoEvent(s_hand, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
            return controller;
        }

        // A right Hand Menu in AR Mode, wired to Teleop before either starts.
        private RightHandMenuBehaviour AddHandMenu()
        {
            var menu = _root.AddComponent<RightHandMenuBehaviour>();
            typeof(RightHandMenuBehaviour)
                .GetField("_mode", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(menu, AppMode.Ar);
            typeof(MG400Teleop)
                .GetField("_rightHandMenu", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_teleop, menu);
            return menu;
        }

        private static List<string> Pumps(List<string> messages) =>
            messages.FindAll(m => m.StartsWith("{\"type\":\"pump\""));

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

        // Long enough for a few 20 Hz poses and for the Release repeats.
        private static IEnumerator Wait()
        {
            yield return new WaitForSecondsRealtime(0.4f);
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
