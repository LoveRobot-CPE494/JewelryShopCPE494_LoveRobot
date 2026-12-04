using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class PaymentCardReturnRuleTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ShouldReturn_LetGoAwayFromPocket_Stays(bool isLinked) =>
            Assert.That(PaymentCardReturnRule.ShouldReturn(
                PaymentCardEvent.LetGo, isLinked), Is.False);

        [TestCase(false)]
        [TestCase(true)]
        public void ShouldReturn_LetGoAtPocket_Returns(bool isLinked) =>
            Assert.That(PaymentCardReturnRule.ShouldReturn(
                PaymentCardEvent.LetGoAtPocket, isLinked), Is.True);

        [TestCase(false)]
        [TestCase(true)]
        public void ShouldReturn_Approved_Returns(bool isLinked) =>
            Assert.That(PaymentCardReturnRule.ShouldReturn(
                PaymentCardEvent.Approved, isLinked), Is.True);

        [Test]
        public void ShouldReturn_OutOfAreaNoStaffLink_Returns() =>
            Assert.That(PaymentCardReturnRule.ShouldReturn(
                PaymentCardEvent.LeftPlayableArea, false), Is.True);

        [Test]
        public void ShouldReturn_OutOfAreaWithStaffLink_Stays() =>
            Assert.That(PaymentCardReturnRule.ShouldReturn(
                PaymentCardEvent.LeftPlayableArea, true), Is.False);
    }
}
