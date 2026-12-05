using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.Storefront;
using TMPro;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Storefront dev key (O) shows the held Gem's Certificate, facing the Customer, with no
    // Staff Call (ADR-0033). Key presses ride a fake keyboard.
    [TestFixture]
    public class CertificateHologramTests
    {
        private GameObject _root;
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("CertificateTestRoot");
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            foreach (var hologram in Object.FindObjectsByType<CertificateHologram>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.Destroy(hologram.gameObject);
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DevKey_HeldGem_ShowsCertificateFacingCamera_ThenHidesAfterItsTime()
        {
            var head = NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(0f, 90f, 0f));
            Build(0.5f);
            yield return null;
            Hold(_left, _rubyGrab);

            yield return TapExpectingAnchorWarning();
            var hologram = FindHologram();

            Assert.That(hologram, Is.Not.Null);
            Assert.That(hologram.IsShown, Is.True);
            Assert.That(hologram.GetComponentInChildren<Collider>(true), Is.Null);
            var away = Vector3.ProjectOnPlane(
                hologram.transform.position - head.position, Vector3.up).normalized;
            Assert.That(Vector3.Dot(hologram.transform.forward, away), Is.GreaterThan(0.98f));

            yield return new WaitForSeconds(0.8f);

            Assert.That(hologram.IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator DevKey_GemInEitherHand_ShowsCertificate(
            [Values(true, false)] bool isLeft)
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build(10f);
            yield return null;
            Hold(isLeft ? _left : _right, _rubyGrab);

            yield return TapExpectingAnchorWarning();

            Assert.That(FindHologram().IsShown, Is.True);
        }

        [UnityTest]
        public IEnumerator DevKey_SecondPress_HidesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build(10f);
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();
            Assert.That(FindHologram().IsShown, Is.True);

            yield return Tap();

            Assert.That(FindHologram().IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator DevKey_SecondPressAfterLettingGo_HidesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build(10f);
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();
            _manager.SelectExit((IXRSelectInteractor)_left, (IXRSelectInteractable)_rubyGrab);

            yield return Tap();

            Assert.That(FindHologram().IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator DevKey_DifferentGem_ReplacesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build(10f);
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();
            _manager.SelectExit((IXRSelectInteractor)_left, (IXRSelectInteractable)_rubyGrab);
            Hold(_right, _sapphireGrab);

            yield return Tap();

            var holograms = Object.FindObjectsByType<CertificateHologram>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(holograms, Has.Length.EqualTo(1));
            Assert.That(holograms[0].IsShown, Is.True);
            Assert.That(holograms[0].GetComponent<TMP_Text>().text, Does.Contain("Sapphire"));
            Assert.That(holograms[0].GetComponent<TMP_Text>().text, Does.Not.Contain("Ruby"));
        }

        [UnityTest]
        public IEnumerator DevKey_NoGemHeld_ShowsNothing()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build(10f);
            yield return null;

            yield return Tap();

            Assert.That(FindHologram(), Is.Null);
        }

        [UnityTest]
        public IEnumerator StateChanged_LeavingInCall_HidesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build(10f);
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();

            ChangeState(StaffCallState.InCall);
            Assert.That(FindHologram().IsShown, Is.True);
            ChangeState(StaffCallState.Idle);

            Assert.That(FindHologram().IsShown, Is.False);
        }

        private XRInteractionManager _manager;
        private XRDirectInteractor _left;
        private XRDirectInteractor _right;
        private XRGrabInteractable _rubyGrab;
        private XRGrabInteractable _sapphireGrab;
        private StaffHelpBehaviour _help;

        private static CertificateHologram FindHologram() =>
            Object.FindFirstObjectByType<CertificateHologram>(FindObjectsInactive.Include);

        private Transform NewHead(Vector3 position, Quaternion rotation)
        {
            var head = new GameObject("head", typeof(Camera)) { tag = "MainCamera" };
            head.transform.SetParent(_root.transform);
            head.transform.SetPositionAndRotation(position, rotation);
            return head.transform;
        }

        private void Build(float seconds)
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
            _left = NewHand("left hand");
            _right = NewHand("right hand");
            _rubyGrab = NewGem("Ruby");
            _sapphireGrab = NewGem("Sapphire");

            var helpGo = new GameObject("staff help");
            helpGo.SetActive(false);
            helpGo.transform.SetParent(_root.transform);
            _help = helpGo.AddComponent<StaffHelpBehaviour>();
            Set(_help, "_certificateSeconds", seconds);
            LogAssert.Expect(LogType.Warning, new Regex("Staff Call not wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Payment Card not wired"));
            helpGo.SetActive(true);
        }

        private XRDirectInteractor NewHand(string name)
        {
            var hand = new GameObject(name);
            hand.transform.SetParent(_root.transform);
            hand.AddComponent<SphereCollider>().isTrigger = true;
            return hand.AddComponent<XRDirectInteractor>();
        }

        private XRGrabInteractable NewGem(string gemName)
        {
            var entry = ScriptableObject.CreateInstance<GemCatalogEntry>();
            Set(entry, "_gemName", gemName);
            var gemGo = new GameObject(gemName);
            gemGo.SetActive(false);
            gemGo.transform.SetParent(_root.transform);
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            var grab = gemGo.AddComponent<XRGrabInteractable>();
            Set(gemGo.AddComponent<GemModel>(), "_entry", entry);
            gemGo.SetActive(true);
            return grab;
        }

        private void Hold(XRDirectInteractor hand, XRGrabInteractable grab) =>
            _manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);

        // Stands in for the Staff Call session leaving a state.
        private void ChangeState(StaffCallState state) =>
            typeof(StaffHelpBehaviour)
                .GetMethod("OnStateChanged", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(_help, new object[] { state });

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        // The first Show finds no Staff Avatar hand and warns once.
        private IEnumerator TapExpectingAnchorWarning()
        {
            LogAssert.Expect(LogType.Warning, new Regex("no Certificate anchor wired"));
            yield return Tap();
        }

        private IEnumerator Tap()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.O));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }
    }
}
