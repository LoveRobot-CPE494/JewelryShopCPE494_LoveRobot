using JewelryShop.Networking;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StorefrontZoneTests
    {
        private GameObject _zoneObject;
        private StorefrontZone _zone;

        [SetUp]
        public void SetUp()
        {
            _zoneObject = new GameObject("Zone");
            _zoneObject.transform.position = new Vector3(10f, 0f, 0f);
            _zoneObject.AddComponent<BoxCollider>().size = new Vector3(4f, 2f, 6f);
            _zone = _zoneObject.AddComponent<StorefrontZone>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_zoneObject);

        [Test]
        public void Contains_InsideBox_True() =>
            Assert.That(_zone.Contains(new Vector3(11f, 0.5f, 2f)), Is.True);

        [Test]
        public void Contains_OutsideBox_False()
        {
            Assert.That(_zone.Contains(new Vector3(0f, 0f, 0f)), Is.False);
            Assert.That(_zone.Contains(new Vector3(10f, 0f, 3.5f)), Is.False);
        }

        [Test]
        public void Contains_RotatedBox_UsesTheBoxNotItsBounds()
        {
            _zoneObject.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            // Inside the axis-aligned bounds of the rotated box, but off its corner.
            Assert.That(_zone.Contains(new Vector3(10f + 2.9f, 0f, 2.9f)), Is.False);
            Assert.That(_zone.Contains(new Vector3(10f, 0f, 2f)), Is.True);
        }
    }
}
