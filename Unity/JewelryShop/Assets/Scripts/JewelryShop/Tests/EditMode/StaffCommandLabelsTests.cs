using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class StaffCommandLabelsTests
    {
        [TestCase("MicToggle", null, 0, 1, "Microphone")]
        [TestCase("Move", "up", 0, 1, "Move forward")]
        [TestCase("Move", "left", 0, 1, "Move left")]
        [TestCase("Gesture3", null, 0, 1, "Gesture 3")]
        [TestCase("ConsolePanelsToggle", null, 0, 1, "All Console Panels")]
        [TestCase("Run", null, 1, 2, "Run (2)")]
        [TestCase("Run", null, 0, 2, "Run (1)")]
        [TestCase("NewThingHere", null, 0, 1, "New Thing Here")]
        public void Label_Command_ReadsPlain(string action, string part, int slot, int count,
            string expected)
        {
            Assert.That(StaffCommandLabels.Label(action, part, slot, count), Is.EqualTo(expected));
        }

        [TestCase("Point", false)]
        [TestCase("Move", true)]
        [TestCase("Menu", true)]
        public void IsListed_Action_HidesPlumbing(string action, bool expected)
        {
            Assert.That(StaffCommandLabels.IsListed(action), Is.EqualTo(expected));
        }
    }
}
