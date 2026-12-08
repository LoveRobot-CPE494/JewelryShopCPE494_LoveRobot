using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class StaffExitDialogTextTests
    {
        [Test]
        public void For_Idle_OnlyAsksToCloseTheConsole()
        {
            var text = StaffExitDialogText.For(StaffCallState.Idle);
            Assert.That(text.Title, Is.EqualTo("Exit the Staff Console?"));
            Assert.That(text.Body, Does.Not.Contain("waiting").And.Not.Contain("end the call"));
            Assert.That(text.ConfirmLabel, Is.EqualTo("Exit"));
        }

        [Test]
        public void For_Incoming_SaysACustomerIsWaiting()
        {
            Assert.That(StaffExitDialogText.For(StaffCallState.Incoming).Body,
                Does.Contain("customer is waiting"));
        }

        [Test]
        public void For_Serving_SaysExitingEndsTheCall()
        {
            Assert.That(StaffExitDialogText.For(StaffCallState.Serving).Body,
                Does.Contain("end the call"));
        }

        [TestCase(StaffCallState.Idle, false)]
        [TestCase(StaffCallState.Incoming, false)]
        [TestCase(StaffCallState.Serving, true)]
        public void EndsCall_State_OnlyServingHasACallToEnd(StaffCallState state, bool expected)
        {
            Assert.That(StaffExitDialogText.EndsCall(state), Is.EqualTo(expected));
        }
    }
}
