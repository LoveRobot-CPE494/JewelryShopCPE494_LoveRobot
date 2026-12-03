using JewelryShop.HandMenus;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    public sealed class HandMenuTeleportGateTests
    {
        private GameObject _controller;
        private GameObject _ray;
        private GameObject _nearFar;

        [SetUp]
        public void SetUp()
        {
            _controller = new GameObject("Right Controller");
            _ray = AddChild("Teleport Interactor");
            _ray.AddComponent<XRRayInteractor>();
            _nearFar = AddChild("Near-Far Interactor");
            _nearFar.AddComponent<NearFarInteractor>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_controller);
            foreach (var manager in Object.FindObjectsByType<
                XRInteractionManager>())
                Object.Destroy(manager.gameObject);
        }

        [Test]
        public void CancelAim_WhileAiming_HidesRayAndShowsNearFar()
        {
            _ray.SetActive(true);
            _nearFar.SetActive(false);

            HandMenuTeleportGate.CancelAim(_controller);

            Assert.That(_ray.activeSelf, Is.False);
            Assert.That(_nearFar.activeSelf, Is.True);
        }

        [Test]
        public void CancelAim_WhileNotAiming_LeavesNearFarAsItWas()
        {
            _ray.SetActive(false);
            _nearFar.SetActive(false);

            HandMenuTeleportGate.CancelAim(_controller);

            Assert.That(_ray.activeSelf, Is.False);
            Assert.That(_nearFar.activeSelf, Is.False);
        }

        private GameObject AddChild(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_controller.transform);
            return child;
        }
    }
}
