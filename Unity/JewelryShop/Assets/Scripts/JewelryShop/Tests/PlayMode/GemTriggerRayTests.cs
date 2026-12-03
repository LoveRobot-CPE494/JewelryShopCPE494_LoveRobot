using System.Collections;
using System.Collections.Generic;
using JewelryShop.Storefront;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JewelryShop.Tests
{
    // #355: the real Near-Far Interactor, XR UI Input Module and a world-space Button. One Trigger
    // press picks up a Gem Model or clicks UI, never both.
    [TestFixture]
    public class GemTriggerRayTests
    {
        private const string PrefabFolder =
            "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/Interactors/";
        private const string ControllerLayout = "GemRayTestController";
        private const string ControllerJson = @"{
            ""name"": ""GemRayTestController"", ""extend"": ""XRController"", ""format"": ""GEMR"",
            ""controls"": [
                { ""name"": ""gripButton"", ""layout"": ""Button"", ""usage"": ""GripButton"" },
                { ""name"": ""triggerButton"", ""layout"": ""Button"", ""usage"": ""TriggerButton"" }
            ] }";

        private sealed class PointerCounter : MonoBehaviour, IPointerDownHandler
        {
            public int Downs;
            public void OnPointerDown(PointerEventData eventData) => Downs++;
        }

        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private readonly List<InputAction> _actions = new List<InputAction>();
        private GameObject _root;
        private XRInteractionManager _manager;
        private Keyboard _keyboard;
        private PointerCounter _downs;
        private int _clicks;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;

        [OneTimeSetUp]
        public void RegisterLayout() => InputSystem.RegisterLayout(ControllerJson);

        [OneTimeTearDown]
        public void RemoveLayout() => InputSystem.RemoveLayout(ControllerLayout);

        [SetUp]
        public void SetUp()
        {
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onAfterUpdate += _keyboard.MakeCurrent;

            _root = new GameObject("GemTriggerRayTestRoot");
            var cameraGo = new GameObject("camera", typeof(Camera)) { tag = "MainCamera" };
            cameraGo.transform.SetParent(_root.transform);
            Child("origin").AddComponent<Unity.XR.CoreUtils.XROrigin>().Camera =
                cameraGo.GetComponent<Camera>(); // the ray's cast origin wants one
            _manager = Child("manager").AddComponent<XRInteractionManager>();
            var events = Child("events");
            events.AddComponent<EventSystem>();
            events.AddComponent<XRUIInputModule>();
            _clicks = 0;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.onAfterUpdate -= _keyboard.MakeCurrent;
            InputSystem.RemoveDevice(_keyboard);
            foreach (var action in _actions) action.Dispose();
            _actions.Clear();
            foreach (var device in _devices) InputSystem.RemoveDevice(device);
            _devices.Clear();
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            Object.Destroy(_root); // not Immediate: TextMeshPro unregisters on a frame
            yield return null;
        }

        // Criterion 1: the ray picks up by Trigger and lets go with it; Grip alone does not.
        [UnityTest]
        public IEnumerator Ray_Trigger_PicksUpGemAndReleaseDrops(
            [Values("Left", "Right")] string side)
        {
            var (hand, ray) = NewRay(side);
            var gem = NewGem(new Vector3(0f, 0f, 1f));
            yield return Aim(ray, gem);

            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Assert.That(ray.IsSelecting(gem), Is.True, "picked up");

            Press(hand, "triggerButton", 0f);
            yield return Frames(4);
            Assert.That(gem.isSelected, Is.False, "released with the Trigger");
        }

        [UnityTest]
        public IEnumerator Ray_GripAlone_DoesNotPickUpGem([Values("Left", "Right")] string side)
        {
            var (hand, ray) = NewRay(side);
            var gem = NewGem(new Vector3(0f, 0f, 1f));
            yield return Aim(ray, gem);

            Press(hand, "gripButton", 1f);
            yield return Frames(5);

            Assert.That(gem.isSelected, Is.False);
        }

        // Criterion 2: a gem in front of a Button.
        [UnityTest]
        public IEnumerator GemInFrontOfButton_OnePress_PicksUpGemAndDoesNotTouchButton()
        {
            NewButton();
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0f, 0f, 1f));
            yield return Aim(ray, gem);

            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);

            Assert.That(gem.isSelected, Is.False, "released");
            Assert.That(_downs.Downs, Is.EqualTo(0), "Button pointerDown");
            Assert.That(_clicks, Is.EqualTo(0), "Button click");
        }

        [UnityTest]
        public IEnumerator GemInFrontOfButton_OnePress_HoldsGem()
        {
            NewButton();
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0f, 0f, 1f));
            yield return Aim(ray, gem);

            Press(hand, "triggerButton", 1f);
            yield return Frames(4);

            Assert.That(ray.IsSelecting(gem), Is.True);
            Assert.That(_downs.Downs, Is.EqualTo(0), "Button pointerDown");
        }

        // Criterion 3: a Button in front of a gem.
        [UnityTest]
        public IEnumerator ButtonInFrontOfGem_OnePress_ClicksButtonAndDoesNotPickUpGem()
        {
            NewButton();
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0f, 0f, 3f));
            yield return AimAtButton(ray);

            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);

            Assert.That(_clicks, Is.EqualTo(1), "Button click");
            Assert.That(gem.isSelected, Is.False);
        }

        [UnityTest]
        public IEnumerator ButtonAlone_OnePress_Clicks()
        {
            NewButton();
            var (hand, ray) = NewRay("Left");
            yield return AimAtButton(ray);

            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);

            Assert.That(_clicks, Is.EqualTo(1));
        }

        // Criterion 4: press on the Button, sweep onto a gem while held.
        [UnityTest]
        public IEnumerator PressOnButton_SweepOntoGem_DoesNotPickUp()
        {
            NewButton();
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0.5f, 0f, 1f));
            yield return AimAtButton(ray);
            Press(hand, "triggerButton", 1f);
            yield return Frames(3);

            ray.transform.rotation = Quaternion.LookRotation(gem.transform.position);
            yield return Frames(6);
            Assert.That(gem.isSelected, Is.False, "held on the gem");
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);

            Assert.That(gem.isSelected, Is.False, "after release");
            Assert.That(_clicks, Is.EqualTo(0), "released off the Button");
            Assert.That(_downs.Downs, Is.EqualTo(1), "the press did reach the Button first");
        }

        // Criterion 5: press on a gem, sweep over the Button while held, release.
        [UnityTest]
        public IEnumerator PressOnGem_SweepOverButton_ThenRelease_DoesNotClick()
        {
            NewButton();
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0.5f, 0f, 1f));
            yield return Aim(ray, gem);
            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Assert.That(ray.IsSelecting(gem), Is.True, "precondition: held");

            ray.transform.rotation = Quaternion.identity; // over the Button
            yield return Frames(6);
            Assert.That(ray.IsSelecting(gem), Is.True, "still held over the Button");
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);

            Assert.That(_downs.Downs, Is.EqualTo(0), "Button pointerDown");
            Assert.That(_clicks, Is.EqualTo(0), "Button click");
        }

        // The Order Tray takes the Gem out of the hand with the Trigger still down.
        [UnityTest]
        public IEnumerator GemCancelledInFrontOfButton_ThenRelease_DoesNotTouchButton()
        {
            NewButton();
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0f, 0f, 1f));
            yield return Aim(ray, gem);
            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Assert.That(ray.IsSelecting(gem), Is.True, "precondition: held");

            gem.gameObject.SetActive(false); // cancels the selection
            yield return Frames(6);
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);

            Assert.That(_downs.Downs, Is.EqualTo(0), "Button pointerDown");
            Assert.That(_clicks, Is.EqualTo(0), "Button click");

            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Press(hand, "triggerButton", 0f);
            yield return Frames(4);
            Assert.That(_clicks, Is.EqualTo(1), "control: a new press clicks");
        }

        // Grip still rules every other grabbable, with the UI around.
        [UnityTest]
        public IEnumerator Ray_Grip_StillPicksUpOtherGrabbable()
        {
            var (hand, ray) = NewRay("Right");
            var card = NewGem(new Vector3(0f, 0f, 1f), isGem: false);
            yield return Aim(ray, card);

            Press(hand, "gripButton", 1f);
            yield return Frames(4);

            Assert.That(ray.IsSelecting(card), Is.True);
        }

        [UnityTest]
        public IEnumerator PressF_GemHeldByRayTrigger_OpensGemDetails()
        {
            var (hand, ray) = NewRay("Right");
            var gem = NewGem(new Vector3(0f, 0f, 1f));
            var entry = ScriptableObject.CreateInstance<GemCatalogEntry>();
            Set(entry, "_gemName", "Ruby");
            Set(gem.GetComponent<GemModel>(), "_entry", entry);
            var panel = Child("panel", typeof(TextMeshProUGUI));
            var detailsGo = Child("details");
            detailsGo.SetActive(false);
            var details = detailsGo.AddComponent<GemDetailsBehaviour>();
            Set(details, "_interactor", ray);
            Set(details, "_panel", panel);
            Set(details, "_text", panel.GetComponent<TextMeshProUGUI>());
            detailsGo.SetActive(true);
            yield return Aim(ray, gem);
            Press(hand, "triggerButton", 1f);
            yield return Frames(4);
            Assert.That(ray.IsSelecting(gem), Is.True, "precondition: held");

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.F));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;

            Assert.That(details.Flow.IsOpen, Is.True);
        }

        private GameObject Child(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            go.transform.SetParent(_root.transform, false);
            return go;
        }

        private (InputDevice, NearFarInteractor) NewRay(string side)
        {
            var device = InputSystem.AddDevice(ControllerLayout);
            _devices.Add(device);
            InputSystem.SetDeviceUsage(
                device, side == "Left" ? CommonUsages.LeftHand : CommonUsages.RightHand);

            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabFolder + side + "_NearFarInteractor.prefab");
            var go = Object.Instantiate(prefab, _root.transform);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var ray = go.GetComponent<NearFarInteractor>();
            ray.interactionManager = _manager;
            ray.selectInput = Reader($"<XRController>{{{side}Hand}}/{{GripButton}}");
            ray.activateInput = Reader($"<XRController>{{{side}Hand}}/{{TriggerButton}}");
            ray.uiPressInput = Reader($"<XRController>{{{side}Hand}}/{{TriggerButton}}");
            return (device, ray);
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

        private void NewButton()
        {
            var canvasGo = Child("canvas", typeof(Canvas));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rect = canvasGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(400f, 400f);
            canvasGo.transform.position = new Vector3(0f, 0f, 2f);
            canvasGo.transform.localScale = Vector3.one * 0.001f;

            var buttonGo = new GameObject("button", typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(canvasGo.transform, false);
            buttonGo.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 400f);
            buttonGo.GetComponent<Button>().onClick.AddListener(() => _clicks++);
            _downs = buttonGo.AddComponent<PointerCounter>();
        }

        private XRGrabInteractable NewGem(Vector3 position, bool isGem = true)
        {
            var go = Child(isGem ? "gem" : "card");
            go.SetActive(false);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            if (isGem) go.AddComponent<GemModel>();
            go.SetActive(true);
            return grab;
        }

        private IEnumerator Aim(NearFarInteractor ray, XRGrabInteractable target)
        {
            ray.transform.rotation = Quaternion.LookRotation(target.transform.position);
            for (var i = 0; i < 20 && !ray.IsHovering(target); i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.That(ray.IsHovering(target), Is.True, "precondition: ray hovers the target");
            yield return Frames(3);
        }

        private IEnumerator AimAtButton(NearFarInteractor ray)
        {
            ray.transform.rotation = Quaternion.identity;
            for (var i = 0; i < 20 && !ray.TryGetCurrentUIRaycastResult(out _); i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.That(ray.TryGetCurrentUIRaycastResult(out _), Is.True,
                "precondition: ray is on the Button");
            yield return Frames(3);
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static void Press(InputDevice device, string control, float value)
        {
            using (StateEvent.From(device, out var eventPtr))
            {
                ((UnityEngine.InputSystem.Controls.ButtonControl)device[control])
                    .WriteValueIntoEvent(value, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(target, value);
    }
}
