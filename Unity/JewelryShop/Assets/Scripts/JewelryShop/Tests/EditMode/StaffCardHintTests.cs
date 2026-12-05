using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StaffCardHintTests
    {
        [TestCase(true, true, true, true)]
        [TestCase(false, true, true, false)]  // not Serving
        [TestCase(true, false, true, false)]  // no Customer pose
        [TestCase(true, true, false, false)]  // card in the Card Pocket
        public void IsShown_ServingPoseAndCardOut_OnlyAllThreeShow(
            bool isServing, bool isPoseAvailable, bool isCardOut, bool expected)
        {
            Assert.That(StaffCardHint.IsShown(isServing, isPoseAvailable, isCardOut),
                Is.EqualTo(expected));
        }

        [Test]
        public void Label_KeyG_SaysCardDroppedPressG()
        {
            var label = StaffCardHint.Label("G");
            Assert.That(label, Does.Contain("Card dropped"));
            Assert.That(label, Does.Contain("press G"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void Label_BlankKey_FallsBackToG(string returnKey)
        {
            Assert.That(StaffCardHint.Label(returnKey), Does.Contain("press G to return"));
        }
    }
}
