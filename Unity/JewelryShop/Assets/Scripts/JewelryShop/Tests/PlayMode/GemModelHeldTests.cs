using System.Collections;
using System.Reflection;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // A held Gem Model is stopped by walls and returns to the Controller (#375).
    [TestFixture]
    public class GemModelHeldTests
    {
        private const float WallNearFaceX = 0.9f;
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _controller;
        private GemModel _gem;
        private XRGrabInteractable _grab;

        [SetUp]
        public void SetUp() => _root = new GameObject("GemModelHeldTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Grab_ControllerPushedIntoWall_GemModelStaysOnNearSide()
        {
            Build();
            yield return null;
            Hold();

            yield return MoveControllerTo(2f);
            yield return WaitUntilOrTimeout(() => _gem.transform.position.x > 0.5f);
            yield return new WaitForSeconds(0.3f); // time to push through, were the wall absent

            Assert.That(_gem.transform.position.x, Is.LessThan(WallNearFaceX));
            Assert.That(_gem.transform.position.x, Is.GreaterThan(0.5f), "pushed up to the wall");
            Assert.That(_grab.isSelected, Is.True);
        }

        [UnityTest]
        public IEnumerator Grab_ControllerPulledBackOutOfWall_GemModelReturnsAndIsStillHeld()
        {
            Build();
            yield return null;
            Hold();
            yield return MoveControllerTo(2f);
            yield return WaitUntilOrTimeout(() => _gem.transform.position.x > 0.5f);

            yield return MoveControllerTo(0f);
            yield return new WaitForSeconds(0.8f); // 1.3 s since the jump: the leash is 1 s

            Assert.That(GemToControllerMeters(), Is.LessThan(0.05f));
            Assert.That(_grab.isSelected, Is.True);
        }

        [UnityTest]
        public IEnumerator Release_GemModelAwayFromHome_FliesHomeToDisplayCase()
        {
            Build();
            Vector3 home = _gem.transform.position;
            yield return null;
            Hold();
            _controller.transform.position = new Vector3(0f, 0f, 2f);
            yield return WaitUntilOrTimeout(() => HomeDistance(home) > 1.9f);

            _manager.SelectExit((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);
            Vector3 releasePoint = _gem.transform.position;
            // Past the 0.2 s delay, the first flight frame must still be near the release point.
            yield return WaitUntilOrTimeout(() => _gem.GetComponent<Rigidbody>().isKinematic);
            Assert.That(Vector3.Distance(_gem.transform.position, releasePoint), Is.LessThan(0.5f),
                "no pop when the flight starts");

            yield return WaitUntilOrTimeout(() => HomeDistance(home) < 0.01f);

            Assert.That(HomeDistance(home), Is.LessThan(0.01f));
        }

        // A Gem Model at home stays put when something knocks it (a neighbor, the Loupe).
        [UnityTest]
        public IEnumerator Rest_AtHomeHitByAnotherBody_StaysAtHome()
        {
            Build();
            Vector3 home = _gem.transform.position;
            var body = _gem.GetComponent<Rigidbody>();
            yield return WaitUntilOrTimeout(() => body.isKinematic); // settled and locked
            var knocker = new GameObject("knocker");
            knocker.transform.SetParent(_root.transform);
            knocker.transform.position = new Vector3(-0.3f, 0f, 0f);
            knocker.AddComponent<SphereCollider>().radius = 0.05f;
            var knockerBody = knocker.AddComponent<Rigidbody>();
            knockerBody.useGravity = false;
            knockerBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            knockerBody.linearVelocity = new Vector3(3f, 0f, 0f);

            yield return new WaitForSeconds(0.5f);

            Assert.That(HomeDistance(home), Is.LessThan(0.001f));
            Assert.That(knocker.transform.position.x, Is.LessThan(0f), "it bounced off");
        }

        // Placed above the Display Case, it drops onto it; a flight home ends on that resting
        // spot and stays, instead of dropping (and tipping) again.
        [UnityTest]
        public IEnumerator Release_PlacedAboveACase_FliesBackToWhereItCameToRest()
        {
            Build();
            var displayCase = new GameObject("displayCase");
            displayCase.transform.SetParent(_root.transform);
            displayCase.transform.position = new Vector3(0f, -0.1f, 0f);
            displayCase.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.1f, 0.5f);
            var body = _gem.GetComponent<Rigidbody>();
            body.useGravity = true;
            Set(_gem, "_isGravityOn", true);
            yield return WaitUntilOrTimeout(() => body.isKinematic); // dropped, settled, locked
            Vector3 rest = _gem.transform.position;
            Quaternion restRotation = _gem.transform.rotation;
            Assert.That(rest.y, Is.LessThan(-0.02f), "dropped onto the case");

            Hold();
            _controller.transform.position = new Vector3(0f, 0.5f, -0.6f);
            yield return WaitUntilOrTimeout(() => HomeDistance(rest) > 0.5f);
            _manager.SelectExit((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);
            yield return WaitUntilOrTimeout(() => body.isKinematic && HomeDistance(rest) < 0.001f);
            yield return new WaitForSeconds(0.3f);

            Assert.That(HomeDistance(rest), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(_gem.transform.rotation, restRotation), Is.LessThan(0.5f));
            Assert.That(body.isKinematic, Is.True, "locked at home");
        }

        // #377: the Controller jumps behind the wall (a teleport); the stuck Gem Model snaps back.
        [UnityTest]
        public IEnumerator Grab_StuckBehindWallForOneSecond_SnapsBackToControllerStillHeld()
        {
            Build();
            yield return null;
            Hold();
            yield return null;

            _controller.transform.position = new Vector3(2f, 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(_gem.transform.position.x, Is.LessThan(WallNearFaceX), "stuck at the wall");
            yield return new WaitForSeconds(0.8f); // 1.3 s since the jump: the leash is 1 s

            Assert.That(GemToControllerMeters(), Is.LessThan(0.05f));
            Assert.That(_grab.isSelected, Is.True);
        }

        [UnityTest]
        public IEnumerator Release_StuckBehindWall_NeverSnapsAndFliesHome()
        {
            Build();
            Vector3 home = _gem.transform.position;
            yield return null;
            Hold();
            _controller.transform.position = new Vector3(2f, 0f, 0f);
            yield return new WaitForSeconds(0.3f);

            _manager.SelectExit((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);
            yield return new WaitForSeconds(1.5f); // past the 1 s leash; delay + flight is 0.4 s

            Assert.That(HomeDistance(home), Is.LessThan(0.01f));
        }

        // #378: a held Gem Model passes through the others in the Display Case, not walls.
        [UnityTest]
        public IEnumerator Grab_PassedThroughNeighborGemModel_NeighborStaysAndWallStillStops()
        {
            Build();
            var neighbor = NewGem("neighbor", new Vector3(0.5f, 0f, 0f));
            yield return null;
            Hold();

            yield return MoveControllerTo(2f);
            yield return WaitUntilOrTimeout(() => _gem.transform.position.x > 0.6f);
            yield return new WaitForSeconds(0.2f);

            Assert.That(Vector3.Distance(neighbor.transform.position, new Vector3(0.5f, 0f, 0f)),
                Is.LessThan(0.001f), "neighbor not knocked");
            Assert.That(_gem.transform.position.x, Is.GreaterThan(0.6f), "passed the neighbor");
            Assert.That(_gem.transform.position.x, Is.InRange(WallNearFaceX - 0.1f, WallNearFaceX),
                "stopped at the wall");
        }

        [UnityTest]
        public IEnumerator Release_BackHome_GemModelsCollideAgain()
        {
            Build();
            var neighbor = NewGem("neighbor", new Vector3(0.5f, 0f, 0f));
            yield return null;
            Hold();
            yield return null;
            var gemCollider = _gem.GetComponent<Collider>();
            var neighborCollider = neighbor.GetComponent<Collider>();
            Assert.That(Physics.GetIgnoreCollision(gemCollider, neighborCollider), Is.True,
                "precondition: ignored while held");

            _manager.SelectExit((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);
            yield return new WaitForSeconds(0.6f); // delay + flight home is 0.4 s

            Assert.That(Physics.GetIgnoreCollision(gemCollider, neighborCollider), Is.False);
        }

        // Two Gem Models held at once: the first one home must not let the other shove it.
        [UnityTest]
        public IEnumerator Release_OtherGemModelStillHeld_PairStaysIgnored()
        {
            Build();
            var other = NewGem("other", new Vector3(0f, 0.5f, 0f));
            var otherHand = new GameObject("other controller");
            otherHand.transform.SetParent(_root.transform);
            otherHand.transform.position = other.transform.position;
            otherHand.AddComponent<SphereCollider>().isTrigger = true;
            var otherController = otherHand.AddComponent<XRDirectInteractor>();
            yield return null;
            Hold();
            _manager.SelectEnter((IXRSelectInteractor)otherController,
                (IXRSelectInteractable)other.GetComponent<XRGrabInteractable>());
            yield return null;

            _manager.SelectExit((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);
            yield return new WaitForSeconds(0.6f); // home

            Assert.That(Physics.GetIgnoreCollision(
                _gem.GetComponent<Collider>(), other.GetComponent<Collider>()), Is.True);
        }

        // ADR-0044: a held Gem Model stays in the first hand; after letting go the other takes it.
        [UnityTest]
        public IEnumerator Grab_OtherHandTriesToTake_StaysInFirstHandUntilLetGo()
        {
            Build();
            var otherHand = new GameObject("other hand");
            otherHand.transform.SetParent(_root.transform);
            otherHand.AddComponent<SphereCollider>().isTrigger = true;
            var other = otherHand.AddComponent<XRDirectInteractor>();
            yield return null;
            Hold();

            _manager.SelectEnter((IXRSelectInteractor)other, (IXRSelectInteractable)_grab);
            yield return null;
            Assert.That(Holds(_controller, _grab), Is.True);
            Assert.That(Holds(other, _grab), Is.False);

            _manager.SelectExit((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);
            _manager.SelectEnter((IXRSelectInteractor)other, (IXRSelectInteractable)_grab);
            yield return null;
            Assert.That(Holds(other, _grab), Is.True);
        }

        private static bool Holds(IXRSelectInteractor hand, IXRSelectInteractable item) =>
            hand.IsSelecting(item);

        private float GemToControllerMeters() =>
            Vector3.Distance(_gem.transform.position, _controller.transform.position);

        private float HomeDistance(Vector3 home) => Vector3.Distance(_gem.transform.position, home);

        // Waits for the outcome, not a fixed time; the assert after it reports a timeout.
        private static IEnumerator WaitUntilOrTimeout(System.Func<bool> isDone)
        {
            float deadline = Time.time + 5f;
            while (!isDone() && Time.time < deadline) yield return null;
        }

        // Spread over frames so the wall, not a teleport, is what stops the Gem Model.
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

        private void Hold() =>
            _manager.SelectEnter((IXRSelectInteractor)_controller, (IXRSelectInteractable)_grab);

        private void Build()
        {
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

            _gem = NewGem("gem", Vector3.zero);
            _grab = _gem.GetComponent<XRGrabInteractable>();
        }

        private GemModel NewGem(string name, Vector3 position)
        {
            var gemObject = new GameObject(name);
            gemObject.SetActive(false);
            gemObject.transform.SetParent(_root.transform);
            gemObject.transform.position = position;
            gemObject.AddComponent<BoxCollider>().size = Vector3.one * 0.05f;
            var body = gemObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            gemObject.AddComponent<XRGrabInteractable>();
            new GameObject("Greybox").transform.SetParent(gemObject.transform, false);
            var gem = gemObject.AddComponent<GemModel>();
            Set(gem, "_returnDelaySeconds", 0.2f);
            Set(gem, "_flightDurationSeconds", 0.2f);
            gemObject.SetActive(true);
            return gem;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
