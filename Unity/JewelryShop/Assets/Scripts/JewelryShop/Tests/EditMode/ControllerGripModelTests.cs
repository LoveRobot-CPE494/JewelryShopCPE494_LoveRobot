using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class ControllerGripModelTests
    {
        [Test]
        public void GripInAim_ComposedWithAim_GivesTheGripPose()
        {
            var aim = new Pose(new Vector3(0.1f, 1.2f, 0.4f), Quaternion.Euler(20f, -35f, 10f));
            var grip = new Pose(new Vector3(0.12f, 1.16f, 0.35f), Quaternion.Euler(-40f, -33f, 8f));

            var result = ControllerGripModel.GripInAim(aim, grip).GetTransformedBy(aim);

            Assert.That(Vector3.Distance(result.position, grip.position), Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(result.rotation, grip.rotation), Is.LessThan(0.1f));
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(15, true)]
        public void IsTracked_NeedsPositionAndRotation(int state, bool expected)
        {
            Assert.That(ControllerGripModel.IsTracked(state), Is.EqualTo(expected));
        }

        [Test]
        public void GripInAim_SamePose_IsIdentity()
        {
            var pose = new Pose(Vector3.one, Quaternion.Euler(30f, 60f, 0f));

            var result = ControllerGripModel.GripInAim(pose, pose);

            Assert.That(result.position.magnitude, Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(result.rotation, Quaternion.identity), Is.LessThan(0.1f));
        }
    }
}
