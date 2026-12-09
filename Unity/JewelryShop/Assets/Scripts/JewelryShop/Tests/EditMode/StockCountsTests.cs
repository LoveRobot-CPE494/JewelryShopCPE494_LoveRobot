using System;
using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StockCountsTests
    {
        private static readonly GemKey RedRound = new GemKey(GemCut.Round, GemColor.Red);

        private static StockCounts WithHoles(params (int id, bool isFull)[] holes)
        {
            var stockCounts = new StockCounts();
            var map = new Dictionary<int, bool>();
            foreach (var (id, isFull) in holes) map[id] = isFull;
            stockCounts.SetHoles(map);
            return stockCounts;
        }

        private static Order OrderOf(GemKey key)
        {
            var order = new Order();
            order.Add(key, 10, 99);
            return order;
        }

        [Test]
        public void StockCount_FirstSight_IsTheStartingNumber()
        {
            Assert.That(new StockCounts().StockCount(RedRound, 1), Is.EqualTo(1));
        }

        [Test]
        public void StockCount_AfterStatus_HolesDoNotChangeIt()
        {
            var stockCounts = WithHoles((1, false));
            Assert.That(stockCounts.StockCount(RedRound, 1), Is.EqualTo(1));
            stockCounts.SetHoles(new Dictionary<int, bool>());
            Assert.That(stockCounts.StockCount(RedRound, 1), Is.EqualTo(1));
        }

        [Test]
        public void CheckoutSucceeded_LowersTheCountToZero_WithOrWithoutStatus()
        {
            foreach (var stockCounts in new[] { new StockCounts(), WithHoles((1, false)) })
            {
                var order = OrderOf(RedRound);
                Assert.That(stockCounts.StockCount(RedRound, 1), Is.EqualTo(1));
                stockCounts.CheckoutSucceeded(order);
                Assert.That(order.Lines.Count, Is.EqualTo(0));
                Assert.That(stockCounts.StockCount(RedRound, 1), Is.EqualTo(0));
            }
        }

        [Test]
        public void Add_AfterCheckout_IsSoldOut()
        {
            var stockCounts = new StockCounts();
            stockCounts.StockCount(RedRound, 1);
            stockCounts.CheckoutSucceeded(OrderOf(RedRound));
            Assert.That(new Order().Add(RedRound, 10, stockCounts.StockCount(RedRound, 1)),
                Is.EqualTo(Order.AddResult.SoldOut));
        }
    }

    [TestFixture]
    public class StockCountsOrderHolesTests
    {
        private static readonly GemKey RedRound = new GemKey(GemCut.Round, GemColor.Red);
        private static readonly GemKey BlueEmerald = new GemKey(GemCut.Emerald, GemColor.Blue);

        private static StockCounts WithHoles(params (int id, bool isFull)[] holes)
        {
            var stockCounts = new StockCounts();
            var map = new Dictionary<int, bool>();
            foreach (var (id, isFull) in holes) map[id] = isFull;
            stockCounts.SetHoles(map);
            return stockCounts;
        }

        private static Order OrderOf(params GemKey[] keys)
        {
            var order = new Order();
            foreach (var key in keys) order.Add(key, 10, 99);
            return order;
        }

        [Test]
        public void TryOrderHoles_SeveralLines_EachTakesFirstFullHoleNotTakenEarlier()
        {
            var stockCounts = WithHoles((1, false), (2, true), (3, true), (7, true));
            var order = OrderOf(RedRound, BlueEmerald, RedRound);
            IReadOnlyList<int> HolesOf(GemKey key) =>
                key.Equals(RedRound) ? new[] { 1, 2, 3 } : new[] { 2, 7 };
            Assert.That(stockCounts.TryOrderHoles(order, HolesOf, out var ids), Is.True);
            Assert.That(ids, Is.EqualTo(new[] { 2, 7, 3 }));
        }

        [Test]
        public void TryOrderHoles_LineWithNoFreeHole_FailsWholeOrderWithNoIds()
        {
            var stockCounts = WithHoles((2, true));
            var order = OrderOf(RedRound, RedRound);
            Assert.That(stockCounts.TryOrderHoles(order, key => new[] { 2, 5 }, out var ids),
                Is.False);
            Assert.That(ids, Is.Null);
        }

        [Test]
        public void TryOrderHoles_NoStatusYet_FailsWithNoIds()
        {
            var stockCounts = new StockCounts();
            Assert.That(stockCounts.TryOrderHoles(OrderOf(RedRound), key => new[] { 1 },
                out var ids), Is.False);
            Assert.That(ids, Is.Null);
        }
    }
}
