using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Loupe rides in the Loupe Pocket and flies back to it (ADR-0032).
    [TestFixture]
    public class PocketTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _left, _right;
        private Transform _head;
        private Pocket _pocket;
        private PocketItem _loupe;

        [SetUp]
        public void SetUp() => _root = new GameObject("PocketTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LetGoAwayFromPocket_FliesBackToPocket()
        {
            Build();
            yield return null;
            Select(_left, _loupe);
            _left.transform.position = new Vector3(3f, 1f, 3f); // XRI carries the Loupe along
            _loupe.transform.position = _left.transform.position;
            yield return null;
            Assert.That(_loupe.IsHome, Is.False);

            _manager.SelectExit((IXRSelectInteractor)_left,
                (IXRSelectInteractable)Grab(_loupe.gameObject));
            yield return new WaitForSeconds(0.4f);

            Assert.That(_loupe.IsHome, Is.True);
            Assert.That(_loupe.transform.position,
                Is.EqualTo(_pocket.Pose.position).Using(new Vector3EqualityComparer(0.001f)));
        }

        [UnityTest]
        public IEnumerator GrabbedInPocket_LoupeComesOut()
        {
            Build();
            yield return null;
            Assert.That(_loupe.IsHome, Is.True);

            Select(_left, _loupe);
            _left.transform.position = new Vector3(0.5f, 1.2f, 0.5f);
            yield return new WaitForSeconds(0.3f); // past XRI's 0.15 s attach ease-in

            Assert.That(_loupe.IsHome, Is.False);
            Assert.That(Vector3.Distance(_loupe.transform.position, _pocket.Pose.position),
                Is.GreaterThan(0.1f), "carried by the hand, not pinned to the pocket");
        }

        [UnityTest]
        public IEnumerator GrabbedInPocket_EitherHandTakesLoupeOut([Values(0, 1)] int handIndex)
        {
            Build();
            yield return null;
            var hand = handIndex == 0 ? _left : _right;

            Select(hand, _loupe);
            yield return null;

            Assert.That(Holds(hand, Grab(_loupe.gameObject)), Is.True);
            Assert.That(_loupe.IsHome, Is.False);
        }

        // ADR-0044: changing hands means letting go first.
        [UnityTest]
        public IEnumerator LoupeHeld_OtherHandCannotTakeIt_UntilLetGo()
        {
            Build();
            yield return null;
            var grab = Grab(_loupe.gameObject);
            Select(_left, _loupe);

            Select(_right, _loupe);
            yield return null;
            Assert.That(Holds(_left, grab), Is.True);
            Assert.That(Holds(_right, grab), Is.False);

            _manager.SelectExit((IXRSelectInteractor)_left, (IXRSelectInteractable)grab);
            Select(_right, _loupe);
            yield return null;
            Assert.That(Holds(_right, grab), Is.True);
        }

        [UnityTest]
        public IEnumerator HeadTurnedOrPitched_PocketFollowsYawNotPitch()
        {
            Build();
            yield return null;
            var before = _pocket.Pose.position;

            _head.rotation = Quaternion.Euler(60f, 0f, 20f);
            yield return null;
            Assert.That(_pocket.Pose.position,
                Is.EqualTo(before).Using(new Vector3EqualityComparer(0.001f)));

            _head.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return null;
            Assert.That(_pocket.Pose.position.x, Is.GreaterThan(before.x + 0.05f), "east: +X");
        }

        [UnityTest]
        public IEnumerator DroppedInOrderTray_LoupeIsRefused()
        {
            Build();
            var trayGo = new GameObject("tray");
            trayGo.transform.SetParent(_root.transform);
            trayGo.transform.position = new Vector3(5f, 1f, 5f);
            var box = trayGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one;
            var tray = trayGo.AddComponent<OrderTray>();
            yield return null;

            Select(_left, _loupe);
            _left.transform.position = trayGo.transform.position;
            _loupe.transform.position = trayGo.transform.position;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(tray.Order.Lines.Count, Is.EqualTo(0));
            Assert.That(Grab(_loupe.gameObject).isSelected, Is.True, "kept in hand");
        }

        [UnityTest]
        public IEnumerator LoupeHeld_OtherHandStillGrabsAGem()
        {
            Build();
            var gemGo = new GameObject("gem");
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            gemGo.AddComponent<XRGrabInteractable>();
            gemGo.transform.SetParent(_root.transform);
            yield return null;

            Select(_left, _loupe);
            _manager.SelectEnter((IXRSelectInteractor)_right,
                (IXRSelectInteractable)Grab(gemGo));
            yield return null;

            Assert.That(Grab(_loupe.gameObject).isSelected, Is.True);
            Assert.That(Grab(gemGo).isSelected, Is.True);
        }

        [UnityTest]
        public IEnumerator NoHead_WarnsOnceAndKeepsRunning()
        {
            var go = new GameObject("lonely", typeof(Pocket));
            go.transform.SetParent(_root.transform);
            LogAssert.Expect(LogType.Warning, new Regex("Pocket: no head"));
            yield return null;
            yield return null; // a second frame must not warn again
            Assert.That(go.GetComponent<Pocket>().Pose.position, Is.EqualTo(go.transform.position));
        }

        private static bool Holds(IXRSelectInteractor hand, IXRSelectInteractable item) =>
            hand.IsSelecting(item);

        private static XRGrabInteractable Grab(GameObject go) =>
            go.GetComponent<XRGrabInteractable>();

        private void Select(XRDirectInteractor hand, PocketItem item) =>
            _manager.SelectEnter((IXRSelectInteractor)hand,
                (IXRSelectInteractable)Grab(item.gameObject));

        private void Build()
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
            _left = NewHand("left");
            _right = NewHand("right");
            _head = new GameObject("head").transform;
            _head.SetParent(_root.transform);
            _head.position = new Vector3(0f, 1.6f, 0f);

            var pocketGo = new GameObject("pocket");
            pocketGo.SetActive(false);
            pocketGo.transform.SetParent(_root.transform);
            _pocket = pocketGo.AddComponent<Pocket>();
            Set(_pocket, "_head", _head);

            var loupeGo = new GameObject("loupe");
            loupeGo.SetActive(false);
            loupeGo.transform.SetParent(_root.transform);
            loupeGo.AddComponent<BoxCollider>();
            loupeGo.AddComponent<Rigidbody>();
            loupeGo.AddComponent<XRGrabInteractable>();
            _loupe = loupeGo.AddComponent<PocketItem>();
            Set(_loupe, "_pocket", _pocket);
            Set(_loupe, "_returnDelaySeconds", 0f);
            Set(_loupe, "_flightDurationSeconds", 0.1f);
            pocketGo.SetActive(true);
            loupeGo.SetActive(true);
        }

        private XRDirectInteractor NewHand(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            go.AddComponent<SphereCollider>().isTrigger = true;
            return go.AddComponent<XRDirectInteractor>();
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
