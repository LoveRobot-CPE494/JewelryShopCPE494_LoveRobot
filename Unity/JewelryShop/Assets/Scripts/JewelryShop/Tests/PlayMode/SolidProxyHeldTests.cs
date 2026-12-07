using System.Collections;
using System.Reflection;
using JewelryShop.Core;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // #410: a held Gem Model (any held object) is stopped by a thin solid stand-in for a screen,
    // panel or body, however hard the Controller pushes. The Gem Model is the real one: the same
    // Velocity Tracking, Continuous Dynamic and 5 cm box as the prefab.
    [TestFixture]
    public class SolidProxyHeldTests
    {
        private const float PanelCenterX = 1f;
        private const float PanelThicknessM = 0.04f;
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _controller;
        private GemModel _gem;

        [SetUp]
        public void SetUp() => _root = new GameObject("SolidProxyHeldTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        // The Staff Call and Network Settings panels are 4 cm boxes; the Controller pushes at
        // walking speed, a swing, and a teleport-like jump.
        [UnityTest]
        public IEnumerator Grab_PushedIntoThinPanel_GemModelStaysInFront(
            [Values(0.05f, 0.3f, 1f)] float controllerStepMeters)
        {
            Build();
            AddBox("panel", new Vector3(PanelCenterX, 0f, 0f),
                new Vector3(PanelThicknessM, 0.6f, 0.8f));
            yield return Push(controllerStepMeters);

            Assert.That(_gem.transform.position.x, Is.LessThan(PanelCenterX - PanelThicknessM / 2f));
            Assert.That(_gem.transform.position.x, Is.GreaterThan(0.5f), "pushed up to the panel");
        }

        // The cause of "dragged through a screen" (most likely): the panel has no collider, or only
        // a trigger. Control for the test above: without a solid box the same push goes through.
        [UnityTest]
        public IEnumerator Grab_PushedIntoPanelWithNoSolidCollider_GemModelGoesThrough(
            [Values(false, true)] bool hasTriggerBox)
        {
            Build();
            if (hasTriggerBox)
            {
                AddBox("panel", new Vector3(PanelCenterX, 0f, 0f), new Vector3(PanelThicknessM, 0.6f, 0.8f));
                _root.transform.Find("panel").GetComponent<BoxCollider>().isTrigger = true;
            }
            yield return Push(0.05f);

            Assert.That(_gem.transform.position.x, Is.GreaterThan(PanelCenterX + PanelThicknessM));
        }

        // The Staff avatar: a capsule that moves with its parent's transform.
        public enum StaffBody { NoRigidbody, KinematicDiscrete, KinematicContinuousDynamic, KinematicSpeculative }

        [UnityTest]
        public IEnumerator Grab_PushedIntoStaffCapsule_GemModelStaysInFront(
            [Values] StaffBody kind, [Values(0.3f, 2f)] float controllerStepMeters)
        {
            Build();
            var body = new GameObject("staff");
            body.transform.SetParent(_root.transform);
            body.transform.position = new Vector3(PanelCenterX, 0f, 0f);
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.radius = 0.22f;
            capsule.height = 1.66f;
            if (kind != StaffBody.NoRigidbody)
            {
                var rigidbody = body.AddComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                rigidbody.useGravity = false;
                rigidbody.collisionDetectionMode = kind == StaffBody.KinematicContinuousDynamic
                    ? CollisionDetectionMode.ContinuousDynamic
                    : kind == StaffBody.KinematicSpeculative
                        ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.Discrete;
            }
            yield return Push(controllerStepMeters);

            Assert.That(_gem.transform.position.x, Is.LessThan(PanelCenterX - 0.22f));
            Assert.That(_gem.transform.position.x, Is.GreaterThan(0.5f), "pushed up to the body");
        }

        // Moves the Controller from 0 to 2 m in steps, then waits a little.
        private IEnumerator Push(float stepMeters)
        {
            yield return null;
            _manager.SelectEnter((IXRSelectInteractor)_controller,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());
            while (_controller.transform.position.x < 2f)
            {
                float x = Mathf.Min(2f, _controller.transform.position.x + stepMeters);
                _controller.transform.position = new Vector3(x, 0f, 0f);
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
        }

        private void AddBox(string name, Vector3 position, Vector3 size)
        {
            var box = new GameObject(name);
            box.transform.SetParent(_root.transform);
            box.transform.position = position;
            box.AddComponent<BoxCollider>().size = size;
        }

        private void Build()
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
            var controllerObject = new GameObject("controller");
            controllerObject.transform.SetParent(_root.transform);
            controllerObject.AddComponent<SphereCollider>().isTrigger = true;
            _controller = controllerObject.AddComponent<XRDirectInteractor>();

            var gemObject = new GameObject("gem");
            gemObject.SetActive(false);
            gemObject.transform.SetParent(_root.transform);
            gemObject.AddComponent<BoxCollider>().size = Vector3.one * 0.05f;
            var body = gemObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 0.05f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            gemObject.AddComponent<XRGrabInteractable>();
            new GameObject("Greybox").transform.SetParent(gemObject.transform, false);
            // The leash would snap a Gem Model stuck for 1 s to the Controller, behind the solid
            // thing; slow frames in a long run make that happen. Off here: the solid is the subject.
            typeof(HeldObjectLeashBehaviour).GetField("_settings", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(gemObject.AddComponent<HeldObjectLeashBehaviour>(), new HeldObjectLeashSettings());
            _gem = gemObject.AddComponent<GemModel>();
            gemObject.SetActive(true);
        }
    }
}
