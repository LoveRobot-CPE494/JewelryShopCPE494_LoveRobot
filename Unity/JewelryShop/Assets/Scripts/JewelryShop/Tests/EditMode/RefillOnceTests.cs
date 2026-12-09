using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class RefillOnceTests
    {
        [Test]
        public void ShouldSend_WaitsForAStatus_ThenFiresOnce()
        {
            var refill = new RefillOnce(true);
            Assert.That(refill.ShouldSend(false), Is.False);
            Assert.That(refill.ShouldSend(true), Is.True);
            Assert.That(refill.ShouldSend(true), Is.False);
        }

        [Test]
        public void ShouldSend_Disabled_NeverFires()
        {
            var refill = new RefillOnce(false);
            Assert.That(refill.ShouldSend(true), Is.False);
        }

        [Test]
        public void Refill_IsTheBridgeRefillMessage()
        {
            Assert.That(System.Text.Encoding.UTF8.GetString(RobotPanelCommands.Refill()),
                Is.EqualTo("{\"type\": \"refill\"}"));
        }
    }
}
