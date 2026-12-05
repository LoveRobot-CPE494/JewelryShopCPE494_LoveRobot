using System.Collections;
using System.Collections.Generic;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The index Trigger picks up a Gem Model and everything else on either Controller (#355, then
    // Select moved to the Trigger); the Grip picks up nothing. Real XRI selection driven by fake
    // Quest controllers wired like the Shortcut Config.
    [TestFixture]
    public class GemTriggerPickupTests
    {
        private const string ControllerLayout = "GemPickupTestController";
        private const string HandLayout = "GemPickupTestHand";
        private const string ControllerJson = @"{
            ""name"": ""GemPickupTestController"", ""extend"": ""XRController"", ""format"": ""GEMC"",
            ""controls"": [
                { ""name"": ""gripButton"", ""layout"": ""Button"", ""usage"": ""GripButton"" },
                { ""name"": ""triggerButton"", ""layout"": ""Button"", ""usage"": ""TriggerButton"" }
            ] }";
        private const string HandJson = @"{
            ""name"": ""GemPickupTestHand"", ""type"": ""UnityEngine.InputSystem.InputDevice"", ""format"": ""GEMH"",
            ""controls"": [ { ""name"": ""pinch"", ""layout"": ""Button"" } ] }";

        private sealed class Hand
        {
            public XRDirectInteractor Interactor;
            public InputDevice Device;
        }

        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private readonly List<InputAction> _actions = new List<InputAction>();
        private GameObject _root;
        private XRInteractionManager _manager;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;

        [OneTimeSetUp]
        public void RegisterLayouts()
        {
            InputSystem.RegisterLayout(ControllerJson);
            InputSystem.RegisterLayout(HandJson);
        }

        [OneTimeTearDown]
        public void RemoveLayouts()
        {
            InputSystem.RemoveLayout(ControllerLayout);
            InputSystem.RemoveLayout(HandLayout);
        }

        [SetUp]
        public void SetUp()
        {
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _root = new GameObject("GemTriggerPickupTestRoot");
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var action in _actions) action.Dispose();
            _actions.Clear();
            foreach (var device in _devices) InputSystem.RemoveDevice(device);
            _devices.Clear();
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            Object.Destroy(_root); // not Immediate: TextMeshPro unregisters on a frame
            yield return null;
        }

        [UnityTest]
        public IEnumerator Trigger_HoveringGem_PicksUpAndReleaseDrops([Values("LeftHand", "RightHand")] string side)
        {
            var hand = NewHand(side);
            var gem = NewGem();
            yield return Hover(hand);

            Press(hand, "triggerButton", 1f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "picked up");

            Press(hand, "triggerButton", 0f);
            yield return Frames(3);
            Assert.That(gem.isSelected, Is.False, "released with the Trigger");
        }

        [UnityTest]
        public IEnumerator Grip_PhysicalController_DoesNotPickUpGem()
        {
            var hand = NewHand("RightHand");
            var gem = NewGem();
            yield return Hover(hand);

            Press(hand, "gripButton", 1f);
            yield return Frames(4);

            Assert.That(gem.isSelected, Is.False);
        }

        [UnityTest]
        public IEnumerator Trigger_PhysicalController_PicksUpOtherGrabbables()
        {
            var hand = NewHand("RightHand");
            var card = NewOther();
            yield return Hover(hand);

            Press(hand, "triggerButton", 1f);
            yield return Frames(3);

            Assert.That(hand.Interactor.IsSelecting(card), Is.True);
        }

        [UnityTest]
        public IEnumerator Grip_HoveringOtherGrabbable_DoesNotPickItUp()
        {
            var hand = NewHand("RightHand");
            var card = NewOther();
            yield return Hover(hand);

            Press(hand, "gripButton", 1f);
            yield return Frames(4);

            Assert.That(card.isSelected, Is.False);
        }

        [UnityTest]
        public IEnumerator Grip_GemHeldByTrigger_PressAndReleaseKeepGem()
        {
            var hand = NewHand("RightHand");
            var gem = NewGem();
            yield return Hover(hand);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);

            Press(hand, "gripButton", 1f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "Grip pressed");
            Press(hand, "gripButton", 0f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "Grip released");
        }

        [UnityTest]
        public IEnumerator Grip_OtherHeldByTrigger_PressAndReleaseKeepIt()
        {
            var hand = NewHand("RightHand");
            var card = NewOther();
            NewGemAt(new Vector3(0.04f, 0f, 0f));
            yield return Hover(hand);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(card) || hand.Interactor.hasSelection, Is.True, "precondition");
            var held = hand.Interactor.firstInteractableSelected;

            Press(hand, "gripButton", 1f);
            yield return Frames(3);
            Press(hand, "gripButton", 0f);
            yield return Frames(3);

            Assert.That(hand.Interactor.IsSelecting(held), Is.True);
            Assert.That(hand.Interactor.interactablesSelected.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Trigger_AlreadyDownWhenAimedAtGem_IsNotAPickup()
        {
            var hand = NewHand("RightHand");
            var gem = NewGem();
            // The test teleports the Gem Model; an interpolated body would pull it back.
            gem.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            gem.transform.position = new Vector3(0f, 0f, 50f); // out of reach
            // The collider moves on a physics step; wait until the interactor has let go of it.
            for (var i = 0; i < 20 && (i == 0 || hand.Interactor.hasHover); i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.That(hand.Interactor.hasHover, Is.False, "precondition: out of reach");
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);

            gem.transform.position = hand.Interactor.transform.position; // swept onto it
            yield return Hover(hand);
            yield return Frames(4);
            Assert.That(gem.isSelected, Is.False);

            Press(hand, "triggerButton", 0f); // a fresh press does pick it up
            yield return Frames(2);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "control: a new press picks up");
        }

        [UnityTest]
        public IEnumerator Grip_SimulatedController_DoesNotPickUpGem()
        {
            var hand = NewHand("RightHand", simulated: true);
            var gem = NewGem();
            yield return Hover(hand);

            SimulatorPress(hand, ControllerButton.GripButton);
            yield return Frames(4);

            Assert.That(gem.isSelected, Is.False);
        }

        [UnityTest]
        public IEnumerator Trigger_SimulatedController_PicksUpGem()
        {
            var hand = NewHand("RightHand", simulated: true);
            var gem = NewGem();
            yield return Hover(hand);

            SimulatorPress(hand, ControllerButton.TriggerButton);
            yield return Frames(3);

            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "picked up");

            SimulatorRelease(hand);
            yield return Frames(3);
            Assert.That(gem.isSelected, Is.False, "released");
        }

        [UnityTest]
        public IEnumerator Pinch_HandTracking_PicksUpGem()
        {
            var hand = NewHand("RightHand", isHand: true);
            var gem = NewGem();
            yield return Hover(hand);

            Press(hand, "pinch", 1f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "picked up");

            Press(hand, "pinch", 0f);
            yield return Frames(3);
            Assert.That(gem.isSelected, Is.False, "released");
        }

        [UnityTest]
        public IEnumerator Trigger_WithGripAlsoDown_PicksUpGem()
        {
            var hand = NewHand("RightHand");
            var gem = NewGem();
            yield return Hover(hand);

            Press(hand, "gripButton", 1f);
            yield return Frames(2);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);

            Assert.That(hand.Interactor.IsSelecting(gem), Is.True);
        }

        [UnityTest]
        public IEnumerator SecondHand_Trigger_DoesNotTakeGemFromFirst()
        {
            var first = NewHand("LeftHand");
            var second = NewHand("RightHand");
            var gem = NewGem();
            yield return Hover(first);
            yield return Hover(second);
            Press(first, "triggerButton", 1f);
            yield return Frames(3);

            Press(second, "triggerButton", 1f);
            yield return Frames(3);
            Assert.That(first.Interactor.IsSelecting(gem), Is.True, "kept");
            Assert.That(second.Interactor.hasSelection, Is.False);

            Press(second, "triggerButton", 0f);
            yield return Frames(3);
            Assert.That(first.Interactor.IsSelecting(gem), Is.True, "second hand letting go changes nothing");
            Press(first, "triggerButton", 0f);
            yield return Frames(3);
            Assert.That(gem.isSelected, Is.False);
        }

        [UnityTest]
        public IEnumerator Trigger_GemCancelledWhileTriggerHeld_IsNotPickedUpAgain()
        {
            var hand = NewHand("RightHand");
            var gem = NewGem();
            yield return Hover(hand);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);

            _manager.CancelInteractableSelection((IXRSelectInteractable)gem);
            yield return Frames(4);

            Assert.That(gem.isSelected, Is.False, "the Order Tray's cancel stays cancelled");
            Press(hand, "triggerButton", 0f);
            yield return Frames(2);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);
            Assert.That(hand.Interactor.IsSelecting(gem), Is.True, "control: a new press picks up");
        }

        private Hand NewHand(string side, bool simulated = false, bool isHand = false)
        {
            var usage = side == "LeftHand" ? CommonUsages.LeftHand : CommonUsages.RightHand;
            var device = simulated
                ? InputSystem.AddDevice<XRSimulatedController>()
                : InputSystem.AddDevice(isHand ? HandLayout : ControllerLayout);
            _devices.Add(device);
            InputSystem.SetDeviceUsage(device, usage);

            var go = new GameObject("interactor " + side);
            go.SetActive(false);
            go.transform.SetParent(_root.transform);
            go.transform.position = side == "LeftHand" ? new Vector3(-0.01f, 0f, 0f) : new Vector3(0.01f, 0f, 0f);
            var collider = go.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 0.05f;
            var interactor = go.AddComponent<XRDirectInteractor>();
            interactor.interactionManager = _manager;
            interactor.selectInput = Reader(isHand ? "<GemPickupTestHand>{" + side + "}/pinch"
                : "<XRController>{" + side + "}/{TriggerButton}");
            interactor.activateInput = Reader("<XRController>{" + side + "}/{GripButton}");
            go.SetActive(true);
            return new Hand { Interactor = interactor, Device = device };
        }

        private XRInputButtonReader Reader(string binding)
        {
            var action = new InputAction("test", InputActionType.Button, binding);
            _actions.Add(action);
            var reader = new XRInputButtonReader("test");
            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            reader.inputActionPerformed = action;
            reader.inputActionValue = action;
            action.Enable();
            return reader;
        }

        private XRGrabInteractable NewGem() => NewGemAt(Vector3.zero);

        private XRGrabInteractable NewGemAt(Vector3 position)
        {
            var go = Body("gem", position);
            var grab = go.AddComponent<XRGrabInteractable>();
            go.AddComponent<GemModel>();
            go.SetActive(true);
            return grab;
        }

        private XRGrabInteractable NewOther()
        {
            var go = Body("card", Vector3.zero);
            var grab = go.AddComponent<XRGrabInteractable>();
            go.SetActive(true);
            return grab;
        }

        private GameObject Body(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(_root.transform);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;
            return go;
        }

        // Physics trigger contacts need a fixed step, then a frame for XRI to hover and install the reader.
        private IEnumerator Hover(Hand hand)
        {
            for (var i = 0; i < 20 && !hand.Interactor.hasHover; i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.That(hand.Interactor.hasHover, Is.True, "precondition: hovering");
            yield return Frames(2);
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        // As the XR Interaction Simulator does, the state changes inside the next dynamic update:
        // a queued event for this device lands in the before-render update, whose press edge XRI
        // never sees.
        private static void SimulatorPress(Hand hand, ControllerButton button) =>
            SimulatorChange(hand, new XRSimulatedControllerState().WithButton(button));

        private static void SimulatorRelease(Hand hand) =>
            SimulatorChange(hand, new XRSimulatedControllerState());

        private static void SimulatorChange(Hand hand, XRSimulatedControllerState state)
        {
            void Change()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                InputSystem.onBeforeUpdate -= Change;
                InputState.Change(hand.Device, state);
            }
            InputSystem.onBeforeUpdate += Change;
        }

        private static void Press(Hand hand, string control, float value)
        {
            using (StateEvent.From(hand.Device, out var eventPtr))
            {
                ((UnityEngine.InputSystem.Controls.ButtonControl)hand.Device[control])
                    .WriteValueIntoEvent(value, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }
    }
}
