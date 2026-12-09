using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class WarpToStartTests
    {
        [Test]
        public void BuildRequest_TiltedStart_KeepsPositionAndYawOnly()
        {
            var forward = Quaternion.Euler(30f, 90f, 10f) * Vector3.forward;

            var request = WarpToStartBehaviour.BuildRequest(new Vector3(1f, 2f, 3f), forward);

            Assert.That(request.destinationPosition, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(request.matchOrientation, Is.EqualTo(MatchOrientation.TargetUpAndForward));
            var dest = request.destinationRotation;
            Assert.That(Vector3.Dot(dest * Vector3.up, Vector3.up), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Vector3.Dot(dest * Vector3.forward, Vector3.right),
                Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void BuildRequest_LookingStraightDown_FallsBackToWorldForward()
        {
            var request = WarpToStartBehaviour.BuildRequest(Vector3.zero, Vector3.down);

            Assert.That(Vector3.Dot(request.destinationRotation * Vector3.forward,
                Vector3.forward), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Warp_Unwired_DoesNothing()
        {
            var go = new GameObject("WarpToStartTest");
            var warp = go.AddComponent<WarpToStartBehaviour>();

            var isQueued = warp.Warp();
            Object.DestroyImmediate(go);

            Assert.That(isQueued, Is.False);
        }

        [Test]
        public void OnTeleportApplied_NoManualWarpPending_StaysSilent()
        {
            var go = new GameObject("WarpToStartTest");
            var warp = go.AddComponent<WarpToStartBehaviour>();

            warp.OnTeleportApplied(null);
            Object.DestroyImmediate(go);

            Assert.That(warp.WarpSequence, Is.EqualTo(0));
        }
    }
}
