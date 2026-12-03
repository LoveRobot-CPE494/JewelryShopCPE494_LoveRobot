using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class PaymentCardTests
    {
        static readonly Bounds Area = new Bounds(Vector3.zero, new Vector3(10, 4, 10));

        [Test]
        public void IsOutside_PointInsideArea_IsFalse() =>
            Assert.That(PaymentCard.IsOutside(Area, new Vector3(1, 0.5f, 1)), Is.False);

        [Test]
        public void IsOutside_FellThroughFloor_IsTrue() =>
            Assert.That(PaymentCard.IsOutside(Area, new Vector3(0, -50, 0)), Is.True);

        [Test]
        public void IsOutside_PastWall_IsTrue() =>
            Assert.That(PaymentCard.IsOutside(Area, new Vector3(20, 0, 0)), Is.True);

        [Test]
        public void IsOutside_AreaUnset_IsNeverTrue() =>
            Assert.That(PaymentCard.IsOutside(default, new Vector3(999, -999, 999)), Is.False);
    }
}
