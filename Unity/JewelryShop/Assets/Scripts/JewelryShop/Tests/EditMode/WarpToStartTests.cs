using JewelryShop.Storefront;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class WarpToStartTests
    {
        [TestCase(0.42f)]
        [TestCase(-0.38f)]
        public void TryRecenter_OffsetHead_SetsNeutralViewInPlace(float trackingHeightMeters)
        {
            var root = new GameObject("XR Origin");
            root.SetActive(false);
            try
            {
                var rig = root.AddComponent<XROrigin>();
                rig.Origin = root;
                var floor = new GameObject("Camera Floor Offset").transform;
                floor.SetParent(root.transform, false);
                floor.localPosition = Vector3.up * 1.6f;
                rig.CameraFloorOffsetObject = floor.gameObject;
                var camera = new GameObject("Camera").AddComponent<Camera>();
                camera.transform.SetParent(floor, false);
                camera.transform.localPosition = new Vector3(0.5f, trackingHeightMeters, -0.4f);
                camera.transform.localRotation = Quaternion.Euler(15f, -40f, 12f);
                rig.Camera = camera;
                var initialPosition = camera.transform.position;
                var initialRotation = camera.transform.localRotation;

                Assert.That(WarpToStartBehaviour.TryRecenter(rig, Vector3.right), Is.True);
                Assert.That(WarpToStartBehaviour.TryRecenter(rig, Vector3.right), Is.True);

                Assert.That(camera.transform.position.x,
                    Is.EqualTo(initialPosition.x).Within(1e-4f));
                Assert.That(camera.transform.position.z,
                    Is.EqualTo(initialPosition.z).Within(1e-4f));
                Assert.That(rig.CameraInOriginSpaceHeight, Is.EqualTo(1.6f).Within(1e-4f));
                Assert.That(Quaternion.Angle(camera.transform.localRotation, initialRotation),
                    Is.LessThan(0.01f));
                var heading =
                    Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                Assert.That(Vector3.Dot(heading, Vector3.right), Is.EqualTo(1f).Within(1e-4f));
                camera.transform.localPosition += Vector3.down * 0.25f;
                Assert.That(rig.CameraInOriginSpaceHeight, Is.EqualTo(1.35f).Within(1e-4f));

                camera.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var previousOffset = rig.CameraYOffset;
                Assert.That(WarpToStartBehaviour.TryRecenter(rig, Vector3.right), Is.False);
                Assert.That(rig.CameraYOffset, Is.EqualTo(previousOffset));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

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
    }
}
