using System;
using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class ReceiptTextTests
    {
        private static readonly GemKey RedRound = new GemKey(GemCut.Round, GemColor.Red);
        private static readonly GemKey BlueEmerald = new GemKey(GemCut.Emerald, GemColor.Blue);

        private static string NameOf(GemKey k) => k.Equals(RedRound) ? "Ruby" : null;

        private static readonly DateTime At = new DateTime(2026, 12, 8, 14, 32, 5);
        private const string Head = "LoveRobot Jewelry\n08 Dec 2026  14:32\nOrder #0001\n";
        private const string Foot = "\nAPPROVED CARD •••• 0494";

        [Test]
        public void Build_HeaderOrderLinesTotalAndCardFooter()
        {
            var lines = new List<OrderLine>
            {
                new OrderLine(RedRound, 1200), new OrderLine(RedRound, 1200),
                new OrderLine(BlueEmerald, 45900),
            };
            Assert.That(ReceiptText.Build(lines, NameOf, 1, At), Is.EqualTo(
                Head + "Ruby  ฿1,200\nRuby  ฿1,200\nBlue Emerald  ฿45,900\nTotal ฿48,300" + Foot));
        }

        [Test]
        public void Build_NullNameLookup_FallsBackToCutAndColor() =>
            Assert.That(ReceiptText.Build(new[] { new OrderLine(BlueEmerald, 10) }, null, 1, At),
                Is.EqualTo(Head + "Blue Emerald  ฿10\nTotal ฿10" + Foot));

        [Test]
        public void Build_OrderNumberIsZeroPaddedToFourDigits() =>
            Assert.That(ReceiptText.Build(new[] { new OrderLine(RedRound, 1) }, NameOf, 42, At),
                Does.Contain("Order #0042\n"));

        [Test]
        public void Build_DateComesFromTheArgument_NotTheClock() =>
            Assert.That(ReceiptText.Build(new[] { new OrderLine(RedRound, 1) }, NameOf, 1,
                new DateTime(2031, 1, 2, 3, 4, 0)), Does.Contain("02 Jan 2031  03:04\n"));

        [Test]
        public void CardDigits_AreTheSharedConstant() =>
            Assert.That(CardDigits.LastFour, Is.EqualTo("0494"));

        [Test]
        public void LineCount_CountsTextLines() =>
            Assert.That(ReceiptText.LineCount("a\nb\nc"), Is.EqualTo(3));
    }
}
