using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class CheryllGoToTests
    {
        [TestCase(true, true, true, CheryllMove.Stay)]
        [TestCase(true, false, true, CheryllMove.Stay)]
        [TestCase(false, true, true, CheryllMove.Run)]
        [TestCase(false, false, true, CheryllMove.Warp)]
        [TestCase(true, true, false, CheryllMove.Run)]
        [TestCase(true, false, false, CheryllMove.Warp)]
        [TestCase(false, true, false, CheryllMove.Run)]
        [TestCase(false, false, false, CheryllMove.Warp)]
        public void Decide_AnyCombination_ReturnsTheRuleMove(bool isInStorefront,
            bool isRouteFound, bool isAnswer, CheryllMove expected)
        {
            Assert.That(CheryllGoTo.Decide(isInStorefront, isRouteFound, isAnswer),
                Is.EqualTo(expected));
        }
    }
}
