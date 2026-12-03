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
            yield return WaitUntilOrTimeout(() => GemToControllerMeters() < 0.05f);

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

            var gemObject = new GameObject("gem");
            gemObject.SetActive(false);
            gemObject.transform.SetParent(_root.transform);
            gemObject.AddComponent<BoxCollider>().size = Vector3.one * 0.05f;
            var body = gemObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _grab = gemObject.AddComponent<XRGrabInteractable>();
            new GameObject("Greybox").transform.SetParent(gemObject.transform, false);
            _gem = gemObject.AddComponent<GemModel>();
            Set(_gem, "_returnDelaySeconds", 0.2f);
            Set(_gem, "_flightDurationSeconds", 0.2f);
            gemObject.SetActive(true);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
