using System.Collections;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // A held Loupe and Payment Card are held like a Gem Model (#379): walls stop them, they
    // return to the hand, they pass through the other held objects.
    [TestFixture]
    public class LoupeCardHeldTests
    {
        private const float WallNearFaceX = 0.9f;
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _controller;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LoupeCardHeldTestRoot");
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
            var controllerObject = new GameObject("controller");
            controllerObject.transform.SetParent(_root.transform);
            controllerObject.AddComponent<SphereCollider>().isTrigger = true;
            _controller = controllerObject.AddComponent<XRDirectInteractor>();
            var wall = new GameObject("wall");
            wall.transform.SetParent(_root.transform);
            wall.transform.position = new Vector3(1f, 0f, 0f);
            wall.AddComponent<BoxCollider>().size = new Vector3(0.2f, 4f, 4f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Grab_ControllerPushedIntoWall_ItemStopsAtWall(
            [Values("Loupe", "Card")] string kind)
        {
            var item = NewItem(kind, Vector3.zero);
            yield return null;
            Hold(item);

            yield return MoveControllerTo(2f);
            yield return new WaitForSeconds(0.5f);

            Assert.That(item.transform.position.x, Is.LessThan(WallNearFaceX));
            Assert.That(item.transform.position.x, Is.GreaterThan(0.5f), "pushed up to the wall");
            Assert.That(Grab(item).isSelected, Is.True);
        }

        [UnityTest]
        public IEnumerator Grab_ControllerPulledBackOutOfWall_ItemReturnsToHand(
            [Values("Loupe", "Card")] string kind)
        {
            var item = NewItem(kind, Vector3.zero);
            yield return null;
            Hold(item);
            yield return MoveControllerTo(2f);
            yield return new WaitForSeconds(0.3f);

            yield return MoveControllerTo(0f);
            yield return new WaitForSeconds(0.8f);

            Assert.That(Vector3.Distance(item.transform.position, _controller.transform.position),
                Is.LessThan(0.05f));
            Assert.That(Grab(item).isSelected, Is.True);
        }

        // #377: the Controller jumps behind the wall (a teleport); the stuck item snaps back.
        [UnityTest]
        public IEnumerator Grab_StuckBehindWallForOneSecond_SnapsBackToController(
            [Values("Loupe", "Card")] string kind)
        {
            var item = NewItem(kind, Vector3.zero);
            yield return null;
            Hold(item);
            yield return null;

            _controller.transform.position = new Vector3(2f, 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(item.transform.position.x, Is.LessThan(WallNearFaceX), "stuck at the wall");
            yield return new WaitForSeconds(0.8f);

            Assert.That(Vector3.Distance(item.transform.position, _controller.transform.position),
                Is.LessThan(0.05f));
            Assert.That(Grab(item).isSelected, Is.True);
        }

        [UnityTest]
        public IEnumerator Grab_NearAnotherHandheld_PairIgnoredUntilDisabled(
            [Values("Loupe", "Card")] string kind)
        {
            var item = NewItem(kind, Vector3.zero);
            var neighbor = NewItem(kind == "Loupe" ? "Card" : "Loupe", new Vector3(0f, 0f, 0.5f));
            yield return null;
            Hold(item);
            var itemCollider = item.GetComponent<Collider>();
            var neighborCollider = neighbor.GetComponent<Collider>();

            Assert.That(Physics.GetIgnoreCollision(itemCollider, neighborCollider), Is.True);

            item.SetActive(false);

            Assert.That(Physics.GetIgnoreCollision(itemCollider, neighborCollider), Is.False);
        }

        // ADR-0044: a held item stays in the first hand; letting go lets the other hand take it.
        [UnityTest]
        public IEnumerator Grab_OtherHandTriesToTakeHeldItem_StaysInFirstHand(
            [Values("Loupe", "Card")] string kind)
        {
            var item = NewItem(kind, Vector3.zero);
            var otherHand = NewHand("other");
            yield return null;
            Hold(item);

            _manager.SelectEnter((IXRSelectInteractor)otherHand, (IXRSelectInteractable)Grab(item));
            yield return null;

            Assert.That(Holds(_controller, Grab(item)), Is.True);
            Assert.That(Holds(otherHand, Grab(item)), Is.False);
        }

        [UnityTest]
        public IEnumerator Grab_AfterLetGo_OtherHandCanTakeItem(
            [Values("Loupe", "Card")] string kind)
        {
            var item = NewItem(kind, Vector3.zero);
            var otherHand = NewHand("other");
            yield return null;
            Hold(item);
            _manager.SelectExit(
                (IXRSelectInteractor)_controller, (IXRSelectInteractable)Grab(item));

            _manager.SelectEnter((IXRSelectInteractor)otherHand, (IXRSelectInteractable)Grab(item));
            yield return null;

            Assert.That(Holds(otherHand, Grab(item)), Is.True);
        }

        // Criterion: tapping the Card Terminal with a held Payment Card still pays.
        [UnityTest]
        public IEnumerator Grab_PaymentCardMovedIntoTerminalZone_TapCounts()
        {
            var card = NewItem("Card", Vector3.zero);
            var zoneObject = new GameObject("zone");
            zoneObject.transform.SetParent(_root.transform);
            zoneObject.transform.position = new Vector3(0.5f, 0f, 0f);
            var zoneCollider = zoneObject.AddComponent<BoxCollider>();
            zoneCollider.isTrigger = true;
            zoneCollider.size = Vector3.one * 0.2f;
            var zone = zoneObject.AddComponent<CardTerminalZone>();
            int taps = 0;
            zone.Tapped += () => taps++;
            yield return null;
            Hold(card);

            yield return MoveControllerTo(0.6f);
            yield return new WaitForSeconds(0.3f);

            Assert.That(taps, Is.GreaterThan(0));
        }

        private XRDirectInteractor NewHand(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            go.AddComponent<SphereCollider>().isTrigger = true;
            return go.AddComponent<XRDirectInteractor>();
        }

        private static bool Holds(IXRSelectInteractor hand, IXRSelectInteractable item) =>
            hand.IsSelecting(item);

        private static XRGrabInteractable Grab(GameObject item) =>
            item.GetComponent<XRGrabInteractable>();

        private void Hold(GameObject item) => _manager.SelectEnter(
            (IXRSelectInteractor)_controller, (IXRSelectInteractable)Grab(item));

        // Spread over frames so the wall, not a teleport, is what stops the item.
        private IEnumerator MoveControllerTo(float x)
        {
            var controllerTransform = _controller.transform;
            while (!Mathf.Approximately(controllerTransform.position.x, x))
            {
                float nextX = Mathf.MoveTowards(controllerTransform.position.x, x, 0.05f);
                controllerTransform.position = new Vector3(nextX, 0f, 0f);
                yield return null;
            }
        }

        private GameObject NewItem(string kind, Vector3 position)
        {
            var go = new GameObject(kind);
            go.SetActive(false);
            go.transform.SetParent(_root.transform);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = Vector3.one * 0.05f;
            go.AddComponent<Rigidbody>();
            go.AddComponent<XRGrabInteractable>();
            if (kind == "Loupe") go.AddComponent<PocketItem>();
            else go.AddComponent<PaymentCard>();
            go.SetActive(true);
            return go;
        }
    }
}
