using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class OrderFeedbackTests
    {
        [Test]
        public void MessageFor_Added_IsNull() =>
            Assert.That(OrderFeedback.MessageFor(Order.AddResult.Added), Is.Null);

        [Test]
        public void MessageFor_Full_IsOrderIsFull() =>
            Assert.That(OrderFeedback.MessageFor(Order.AddResult.Full), Is.EqualTo("Order is full"));

        [Test]
        public void MessageFor_SoldOut_IsSoldOut() =>
            Assert.That(OrderFeedback.MessageFor(Order.AddResult.SoldOut), Is.EqualTo("Sold out"));

        [TestCase(0, true)]
        [TestCase(-1, true)]
        [TestCase(1, false)]
        [TestCase(5, false)]
        public void ShowsSoldOutTag_OnlyWhenStockCountIsZero(int stock, bool expected) =>
            Assert.That(OrderFeedback.ShowsSoldOutTag(stock), Is.EqualTo(expected));

        [TestCase(1, 1, true)]
        [TestCase(1, 0, false)]
        [TestCase(2, 1, false)]
        [TestCase(0, 0, true)]
        public void ShowsSoldOutTag_CountsGemsAlreadyInTheOrder(int stock, int inOrder, bool expected) =>
            Assert.That(OrderFeedback.ShowsSoldOutTag(stock, inOrder), Is.EqualTo(expected));

        [Test]
        public void Order_CountOf_FollowsAddAndRemove()
        {
            var key = new GemKey(GemCut.Round, GemColor.Red);
            var order = new Order();
            Assert.That(order.CountOf(key), Is.EqualTo(0));
            order.Add(key, 100, 2);
            Assert.That(order.CountOf(key), Is.EqualTo(1));
            order.RemoveAt(0);
            Assert.That(order.CountOf(key), Is.EqualTo(0));
        }
    }
}
