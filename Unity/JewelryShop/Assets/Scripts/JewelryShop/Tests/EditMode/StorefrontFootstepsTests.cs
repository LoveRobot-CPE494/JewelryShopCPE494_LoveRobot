using NUnit.Framework;
using JewelryShop.Storefront;
using UnityEngine;

namespace JewelryShop.Tests
{
    /// <summary>The walking/audio boundary of #502: what counts as walked distance.</summary>
    [TestFixture]
    public class StorefrontFootstepsTests
    {
        private GameObject _rig;
        private Transform _head;

        [SetUp]
        public void SetUp()
        {
            _rig = new GameObject("Rig");
            _head = new GameObject("Head").transform;
            _head.SetParent(_rig.transform, false);
            _head.localPosition = new Vector3(0.3f, 1.6f, 0.2f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_rig);

        private float Measure(System.Action move)
        {
            var world = _head.position;
            var local = _rig.transform.InverseTransformPoint(world);
            move();
            return StorefrontFootsteps.StickDisplacement(_rig.transform, world, local);
        }

        [Test]
        public void StickDisplacement_RigMoved_CountsHorizontalMetres()
        {
            var metres = Measure(() => _rig.transform.position += new Vector3(0f, 0.5f, 0.04f));
            Assert.That(metres, Is.EqualTo(0.04f).Within(1e-4f));
        }

        [Test]
        public void StickDisplacement_PhysicalStepWithRigStill_IsZero()
        {
            var metres = Measure(() => _head.localPosition += new Vector3(0.5f, 0f, 0f));
            Assert.That(metres, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void StickDisplacement_TurnAroundTheHead_IsZero()
        {
            var metres = Measure(() => _rig.transform.RotateAround(_head.position, Vector3.up, 30f));
            Assert.That(metres, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Tick_Unwired_DoesNothingAndDoesNotThrow()
        {
            var go = new GameObject("Footsteps");
            var footsteps = go.AddComponent<StorefrontFootsteps>();
            Assert.DoesNotThrow(() => footsteps.Tick(0.02f));
            Object.DestroyImmediate(go);
        }
    }
}
