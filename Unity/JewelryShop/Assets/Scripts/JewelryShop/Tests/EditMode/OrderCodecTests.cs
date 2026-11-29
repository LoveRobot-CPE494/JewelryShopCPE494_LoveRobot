using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class OrderCodecTests
    {
        private static readonly GemKey RedRound = new GemKey(GemCut.Round, GemColor.Red);
        private static readonly GemKey BlueEmerald = new GemKey(GemCut.Emerald, GemColor.Blue);

        private static Order TwoGems()
        {
            var order = new Order();
            order.Add(RedRound, 45900, 5);
            order.Add(BlueEmerald, 1200, 5);
            return order;
        }

        [Test]
        public void EncodeThenDecode_RoundTripsLinesAndTotal()
        {
            Assert.That(OrderCodec.TryDecode(OrderCodec.Encode(TwoGems()), out var back), Is.True);

            Assert.That(back.Lines.Count, Is.EqualTo(2));
            Assert.That(back.Lines[0].Key, Is.EqualTo(RedRound));
            Assert.That(back.Lines[0].PriceBaht, Is.EqualTo(45900));
            Assert.That(back.Lines[1].Key, Is.EqualTo(BlueEmerald));
            Assert.That(back.TotalBaht, Is.EqualTo(47100));
        }

        [Test]
        public void EncodeThenDecode_EmptyOrder_IsEmpty()
        {
            var data = OrderCodec.Encode(new Order());

            Assert.That(OrderCodec.TryDecode(data, out var back), Is.True);
            Assert.That(back.Lines, Is.Empty);
        }

        [Test]
        public void DecodedOrder_TurnsIntoPanelRows_WithKeyNamesAndTotal()
        {
            OrderCodec.TryDecode(OrderCodec.Encode(TwoGems()), out var back);

            var rows = OrderPanelText.Rows(back, null);

            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows[0].Name, Is.EqualTo("Red Round"));
            Assert.That(rows[0].Price, Is.EqualTo(OrderPanelText.FormatBaht(45900)));
            Assert.That(OrderPanelText.TotalText(back),
                Is.EqualTo("Total " + OrderPanelText.FormatBaht(47100)));
        }

        [Test]
        public void TryDecode_Garbage_IsRejected()
        {
            var good = OrderCodec.Encode(TwoGems());
            var truncated = new byte[good.Length - 1];
            System.Array.Copy(good, truncated, truncated.Length);
            var trailing = new byte[good.Length + 1];
            System.Array.Copy(good, trailing, good.Length);
            var badCut = (byte[])good.Clone(); badCut[1] = 99;
            var badColor = (byte[])good.Clone(); badColor[2] = 99;
            var negative = (byte[])good.Clone(); negative[3] = 0x80;

            var bogusCount = new byte[] { 255 };
            foreach (var data in new List<byte[]>
                { null, new byte[0], truncated, trailing, badCut, badColor, negative, bogusCount })
            {
                Assert.That(OrderCodec.TryDecode(data, out var order), Is.False);
                Assert.That(order, Is.Null);
            }
        }
    }
}
