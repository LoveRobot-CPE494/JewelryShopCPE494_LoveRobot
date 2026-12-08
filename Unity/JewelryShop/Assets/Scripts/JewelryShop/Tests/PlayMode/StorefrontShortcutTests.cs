using System.Collections;
using System.Reflection;
using JewelryShop.Storefront;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Viewing Zone, and F on a fake keyboard, open Gem Details while a Gem Model is held
    // through a real XRI selection.
    [TestFixture]
    public class StorefrontShortcutTests
    {
        private GameObject _root;
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("StorefrontShortcutTestRoot");
            var settings = InputSystem.settings;
            _originalBackgroundBehavior = settings.backgroundBehavior;
            _originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onAfterUpdate += _keyboard.MakeCurrent;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.onAfterUpdate -= _keyboard.MakeCurrent;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _originalBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _originalEditorInputBehavior;
            // Not DestroyImmediate: TextMeshPro unregisters from its update loop only on a frame.
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PressF_WhileHoldingGemModel_OpensGemDetails()
        {
            var (details, gem, interactor, manager) = Build();
            yield return null;

            manager.SelectEnter((IXRSelectInteractor)interactor,
                (IXRSelectInteractable)gem.GetComponent<XRGrabInteractable>());
            yield return Tap(Key.F);

            Assert.That(details.Flow.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator PressF_WithNothingHeld_StaysClosed()
        {
            var (details, _, _, _) = Build();
            yield return null;

            yield return Tap(Key.F);

            Assert.That(details.Flow.IsOpen, Is.False);
        }

        // #302: a far-held Gem put the panel behind the Staff Link HUD, 1.15 m ahead of the head.
        [UnityTest]
        public IEnumerator Panel_GemHeldFarAway_StaysNearerThanTheStaffLinkHud()
        {
            var (head, panel) = (NewChild("head"), default(Transform));
            yield return OpenAt(head, new Vector3(0f, 0f, 4f), p => panel = p);

            Assert.That(Vector3.Distance(head.position, panel.position), Is.LessThan(1f));
            Assert.That(panel.position.x, Is.EqualTo(-0.15f).Within(0.01f), "left of the Gem");
            Assert.That(panel.position.z, Is.GreaterThan(0f), "towards the Gem");
        }

        [UnityTest]
        public IEnumerator Panel_GemHeldInHand_SitsBesideTheGem()
        {
            var (head, panel) = (NewChild("head"), default(Transform));
            yield return OpenAt(head, new Vector3(0f, 0f, 0.5f), p => panel = p);

            // ADR-0031: on either side of the Gem Model, depending on its half of the view.
            var offset = panel.position - new Vector3(0f, 0f, 0.5f);
            Assert.That(Mathf.Abs(offset.x), Is.EqualTo(0.15f).Within(0.01f));
            Assert.That(new Vector2(offset.y, offset.z).magnitude, Is.LessThan(0.01f));
        }

        // ADR-0031: only the held Gem Model counts, and the panel takes the side opposite it.
        [UnityTest]
        public IEnumerator Zone_HeldGemMovedInFront_OpensOnTheOppositeSide_ClosesPastOuterZone()
        {
            var head = NewChild("head");
            var (details, gem, interactor, manager) = Build();
            Set(details, "_head", head);
            yield return null;
            manager.SelectEnter((IXRSelectInteractor)interactor,
                (IXRSelectInteractable)gem.GetComponent<XRGrabInteractable>());
            for (var i = 0; i < 30; i++) yield return null; // grab ease-in
            gem.GetComponent<XRGrabInteractable>().trackPosition = false;
            var panel = _root.transform.Find("panel");
            gem.transform.position = new Vector3(0f, 0f, 2f);
            yield return null;
            Assert.That(details.Flow.IsOpen, Is.False, "far from the eyes");

            gem.transform.position = new Vector3(-0.05f, 0f, 0.3f); // left half
            yield return null;
            Assert.That(details.Flow.IsOpen, Is.True);
            Assert.That(panel.position.x, Is.GreaterThan(gem.transform.position.x),
                "panel on the right");

            gem.transform.position = new Vector3(-0.05f, 0f, 0.5f); // between inner and outer
            yield return null;
            Assert.That(details.Flow.IsOpen, Is.True, "kept");

            gem.transform.position = new Vector3(-0.05f, 0f, 0.8f);
            yield return null;
            Assert.That(details.Flow.IsOpen, Is.False, "past the outer zone");
        }

        // The zone lives in the head's space: a moved and turned head still sees it in front.
        [UnityTest]
        public IEnumerator Zone_HeadMovedAndTurned_OpensWithPanelOppositeTheGemRelativeToHead()
        {
            var head = NewChild("head");
            head.position = new Vector3(5f, 0f, 5f);
            head.rotation = Quaternion.Euler(0f, 90f, 0f);
            var (details, gem, interactor, manager) = Build();
            Set(details, "_head", head);
            yield return HoldFree(gem, interactor, manager);

            gem.transform.position = head.position + head.forward * 0.3f - head.right * 0.05f;
            yield return null;

            Assert.That(details.Flow.IsOpen, Is.True);
            var panel = _root.transform.Find("panel");
            Assert.That(Vector3.Dot(panel.position - gem.transform.position, head.right),
                Is.GreaterThan(0.05f), "panel on the head's right, the Gem is in its left half");
        }

        [UnityTest]
        public IEnumerator Zone_HeadTurns_PanelStaysBesideGemUntilRelease()
        {
            var head = NewChild("head");
            var (details, gem, interactor, manager) = Build();
            Set(details, "_head", head);
            yield return HoldFree(gem, interactor, manager);
            var panel = _root.transform.Find("panel");

            gem.transform.position = new Vector3(-0.35f, 0f, 0f);
            yield return null;
            Assert.That(details.Flow.IsOpen, Is.True);
            Assert.That(panel.position.x, Is.GreaterThan(gem.transform.position.x));
            var position = panel.position;
            var rotation = panel.rotation;

            head.rotation = Quaternion.Euler(15f, 90f, 10f);
            yield return null;
            Assert.That(details.Flow.IsOpen, Is.True);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Distance(panel.position, position), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(panel.rotation, rotation), Is.LessThan(0.1f));

            gem.transform.position = new Vector3(0.15f, 0f, 0.3f);
            yield return null;
            Assert.That(panel.position.x - gem.transform.position.x,
                Is.EqualTo(position.x + 0.35f).Within(0.01f), "same side after crossing");

            manager.SelectExit((IXRSelectInteractor)interactor,
                (IXRSelectInteractable)gem.GetComponent<XRGrabInteractable>());
            yield return null;
            Assert.That(panel.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Panel_RightStickGesture_SelectsSideOnceUntilCentered()
        {
            var head = NewChild("head");
            var (details, gem, interactor, manager) = Build();
            Set(details, "_head", head);
            yield return HoldFree(gem, interactor, manager);
            gem.transform.position = new Vector3(0f, 0f, 0.3f);
            yield return null;
            var panel = _root.transform.Find("panel");
            Assert.That(panel.position.x, Is.LessThan(gem.transform.position.x));

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Numpad6));
            yield return null;
            yield return null; // LateUpdate consumes the stick after the input frame.
            Assert.That(panel.position.x, Is.GreaterThan(gem.transform.position.x));

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Numpad4));
            yield return null;
            yield return null;
            Assert.That(panel.position.x, Is.GreaterThan(gem.transform.position.x));

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return Tap(Key.Numpad4);
            Assert.That(panel.position.x, Is.LessThan(gem.transform.position.x));
        }

        [UnityTest]
        public IEnumerator Zone_HeadUnwired_UsesMainCamera()
        {
            var camera = new GameObject("camera", typeof(Camera)) { tag = "MainCamera" };
            camera.transform.SetParent(_root.transform);
            camera.transform.SetPositionAndRotation(
                new Vector3(0f, 1f, 0f), Quaternion.Euler(0f, 90f, 0f));
            var (details, gem, interactor, manager) = Build();
            yield return HoldFree(gem, interactor, manager);

            gem.transform.position = camera.transform.position + camera.transform.forward * 0.3f;
            yield return null;

            Assert.That(details.Flow.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator Zone_GemModelNotHeld_NeverOpens()
        {
            var head = NewChild("head");
            var (details, gem, _, _) = Build();
            Set(details, "_head", head);
            yield return null;

            gem.transform.position = new Vector3(0f, 0f, 0.3f); // in the Viewing Zone, in a case
            yield return null;
            yield return null;

            Assert.That(details.Flow.IsOpen, Is.False);
        }

        private IEnumerator HoldFree(
            GemModel gem, XRDirectInteractor interactor, XRInteractionManager manager)
        {
            yield return null;
            manager.SelectEnter((IXRSelectInteractor)interactor,
                (IXRSelectInteractable)gem.GetComponent<XRGrabInteractable>());
            for (var i = 0; i < 30; i++) yield return null; // grab ease-in
            gem.GetComponent<XRGrabInteractable>().trackPosition = false;
            // The test places the Gem Model by hand; physics would pull it back to the Controller.
            var body = gem.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }

        private Transform NewChild(string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(_root.transform);
            return child;
        }

        private IEnumerator OpenAt(
            Transform head, Vector3 gemPosition, System.Action<Transform> opened)
        {
            var (details, gem, interactor, manager) = Build();
            Set(details, "_head", head);
            interactor.transform.position = gemPosition;
            yield return null;
            manager.SelectEnter((IXRSelectInteractor)interactor,
                (IXRSelectInteractable)gem.GetComponent<XRGrabInteractable>());
            for (var i = 0; i < 30; i++) yield return null; // grab ease-in
            gem.GetComponent<XRGrabInteractable>().trackPosition = false;
            gem.transform.position = gemPosition;
            yield return null;
            // The grab's ease-in can carry the Gem Model through the Viewing Zone and open the
            // panel, which then glides; close it so F opens it with a snap to its place.
            if (details.Flow.IsOpen) yield return Tap(Key.F);
            yield return Tap(Key.F);
            opened(_root.transform.Find("panel"));
        }

        private (GemDetailsBehaviour, GemModel, XRDirectInteractor, XRInteractionManager) Build()
        {
            var manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            manager.transform.SetParent(_root.transform);

            var interactorGo = new GameObject("interactor");
            interactorGo.transform.SetParent(_root.transform);
            interactorGo.AddComponent<SphereCollider>().isTrigger = true;
            var interactor = interactorGo.AddComponent<XRDirectInteractor>();

            var entry = ScriptableObject.CreateInstance<GemCatalogEntry>();
            Set(entry, "_gemName", "Ruby");
            var gemGo = new GameObject("gem");
            gemGo.SetActive(false);
            gemGo.transform.SetParent(_root.transform);
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            gemGo.AddComponent<XRGrabInteractable>();
            var gem = gemGo.AddComponent<GemModel>();
            Set(gem, "_entry", entry);
            gemGo.SetActive(true);

            var panel = new GameObject("panel", typeof(TextMeshProUGUI));
            panel.transform.SetParent(_root.transform);
            var detailsGo = new GameObject("details");
            detailsGo.SetActive(false);
            detailsGo.transform.SetParent(_root.transform);
            var details = detailsGo.AddComponent<GemDetailsBehaviour>();
            Set(details, "_interactor", interactor);
            Set(details, "_panel", panel);
            Set(details, "_text", panel.GetComponent<TextMeshProUGUI>());
            detailsGo.SetActive(true);
            return (details, gem, interactor, manager);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        // Queued without InputSystem.Update so the next frame's own update sees a fresh press.
        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }
    }
}
