using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GemKeyTests
    {
        [TestCase("Round Red", GemCut.Round, GemColor.Red)]
        [TestCase("Emerald Blue", GemCut.Emerald, GemColor.Blue)]
        public void TryParse_CutAndColorName_GivesTheKey(string name, GemCut cut, GemColor color)
        {
            Assert.That(GemKey.TryParse(name, out var key), Is.True);
            Assert.That(key, Is.EqualTo(new GemKey(cut, color)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Round")]
        [TestCase("Red Round")]
        [TestCase("Round  Red")]
        [TestCase("Round 99")]
        [TestCase("Oval Red")]
        public void TryParse_AnythingElse_IsFalse(string name)
        {
            Assert.That(GemKey.TryParse(name, out _), Is.False);
        }
    }
}
