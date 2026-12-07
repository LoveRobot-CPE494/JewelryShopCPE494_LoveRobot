using JewelryShop.Storefront;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class NewTurnHandoffTests
    {
        [Test]
        public void ApplyFloorOffset_Twice_ReplacesTheOffsetAndNeverStacks()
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
                camera.transform.localPosition = new Vector3(0.2f, 1.1f, 0.1f);
                rig.Camera = camera;

                NewTurnHandoff.ApplyFloorOffset(rig, 0.5f);
                NewTurnHandoff.ApplyFloorOffset(rig, 0.5f);

                Assert.That(rig.CameraYOffset, Is.EqualTo(0.5f));
                Assert.That(floor.localPosition.y, Is.EqualTo(0.5f));
                Assert.That(rig.CameraInOriginSpaceHeight, Is.EqualTo(1.6f).Within(1e-4f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
