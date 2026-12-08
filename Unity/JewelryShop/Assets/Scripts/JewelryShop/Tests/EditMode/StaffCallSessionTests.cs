using System;
using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StaffCallSessionTests
    {
        private sealed class FakeLink : IStaffLink
        {
            public bool IsConnected { get; set; } = true;
            public bool IsConnecting => false;
            public readonly List<StaffCallMessage> Sent = new List<StaffCallMessage>();
            public event Action<StaffCallMessage> MessageReceived;
            public string ServerAddress;
            public void SetServerAddress(string address) => ServerAddress = address;
            public void Connect() { }
            public void Disconnect() { IsConnected = false; }
            public void Send(StaffCallMessage message) => Sent.Add(message);
            public void SendOrder(byte[] payload) { }
            public event System.Action<byte[]> OrderReceived { add { } remove { } }
            public void SendMusicTrack(byte[] payload) { }
            public event System.Action<byte[]> MusicTrackReceived { add { } remove { } }
            public void Receive(StaffCallMessage message) => MessageReceived?.Invoke(message);
        }

        private sealed class FakeSpawner : ICheryllSpawner
        {
            public int Spawns, Despawns, ToServingSpot, ToRestArea;
            public void Spawn() => Spawns++;
            public void Despawn() => Despawns++;
            public void GoToServingSpot() => ToServingSpot++;
            public void GoToStaffRestArea() => ToRestArea++;
        }

        // One end of the call: its link, facade, clock, spawner and session.
        private sealed class End
        {
            public readonly FakeLink Link = new FakeLink();
            public readonly StaffLinkFacade Facade;
            public readonly FakeSpawner Spawner = new FakeSpawner();
            public readonly StaffCallSession Session;
            public double Now;
            public int Unavailables;

            public End(StaffCallRole role, bool connected = true)
            {
                Link.IsConnected = connected;
                Facade = new StaffLinkFacade(Link, 2, 4);
                Facade.Tick(0); // takes the link state
                Session = new StaffCallSession(role, Facade, () => Now, Spawner);
                Session.Unavailable += () => Unavailables++;
            }

            public void DropLink()
            {
                Link.IsConnected = false;
                Facade.Tick(Now);
            }
        }

        private static End Customer(bool connected = true) =>
            new End(StaffCallRole.Customer, connected);
        private static End Staff() => new End(StaffCallRole.Staff);

        // Deliver what `from` has sent since sentCount to `to`, as the wire would.
        private static void Flush(End from, End to, ref int sentCount)
        {
            for (; sentCount < from.Link.Sent.Count; sentCount++)
                to.Link.Receive(from.Link.Sent[sentCount]);
        }

        [Test]
        public void SuccessfulCall_CustomerAndStaffWalkEveryState()
        {
            var customer = Customer();
            var staff = Staff();
            int c = 0, s = 0;

            customer.Session.Call();
            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Calling));
            Flush(customer, staff, ref c);
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Incoming));

            staff.Session.Answer();
            Flush(staff, customer, ref s);
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
            Assert.That(staff.Spawner.ToServingSpot, Is.EqualTo(1));
            Assert.That(staff.Spawner.Spawns, Is.EqualTo(0)); // spawning is the link's job now
            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.StaffComing));
            Assert.That(customer.Session.IsCheryllVisible, Is.True);

            staff.Session.Arrive();
            Flush(staff, customer, ref s);
            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.InCall));
            Assert.That(customer.Session.IsCheryllVisible, Is.True);

            customer.Session.HangUp();
            Flush(customer, staff, ref c);
            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Session.IsCheryllVisible, Is.False);
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(1));
            Assert.That(staff.Spawner.Despawns, Is.EqualTo(0));
        }

        [Test]
        public void Answer_DuringRunBackAfterHangUp_SendsCheryllToServingSpotAgain()
        {
            var customer = Customer();
            var staff = Staff();
            int c = 0, s = 0;
            customer.Session.Call();
            Flush(customer, staff, ref c);
            staff.Session.Answer();
            staff.Session.HangUp();
            Flush(staff, customer, ref s); // she starts running back to the Staff Rest Area
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(1));

            customer.Session.Call();
            Flush(customer, staff, ref c);
            staff.Session.Answer();

            Assert.That(staff.Spawner.ToServingSpot, Is.EqualTo(2));
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
        }

        [Test]
        public void Reconnect_AfterCustomerSessionIsRecreated_ResumesCallWithoutWarpingCheryll()
        {
            var customer = Customer();
            var staff = Staff();
            int customerMessages = 0, staffMessages = 0;

            customer.Session.Call();
            Flush(customer, staff, ref customerMessages);
            staff.Session.Answer();
            staff.Session.Arrive();
            Flush(staff, customer, ref staffMessages);
            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.InCall));

            customer.Session.Dispose();
            staff.DropLink();
            Assert.That(staff.Spawner.ToRestArea, Is.Zero);

            var returningCustomer = Customer();
            Reconnect(staff);
            Flush(staff, returningCustomer, ref staffMessages);

            Assert.That(returningCustomer.Session.State, Is.EqualTo(StaffCallState.InCall));
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
            Assert.That(staff.Spawner.ToServingSpot, Is.EqualTo(1));
            Assert.That(staff.Spawner.ToRestArea, Is.Zero);
        }

        [Test]
        public void Cancel_FromCalling_ReturnsBothToIdle()
        {
            var customer = Customer();
            var staff = Staff();
            int c = 0;
            customer.Session.Call();
            Flush(customer, staff, ref c);

            customer.Session.Cancel();
            Flush(customer, staff, ref c);

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Unavailables, Is.EqualTo(0));
        }

        [Test]
        public void Call_NoStaffConsole_IsUnavailableAndStaysIdle()
        {
            var customer = Customer(connected: false);

            customer.Session.Call();

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Unavailables, Is.EqualTo(1));
            Assert.That(customer.Link.Sent, Is.Empty);
        }

        [Test]
        public void Tick_NoAnswerBefore60Seconds_KeepsCalling()
        {
            var customer = Customer();
            customer.Session.Call();

            customer.Now = 59.9;
            customer.Session.Tick();

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Calling));
        }

        // The Customer's Cancel (or timeout) crossed the Staff's Answer on the wire.
        [Test]
        public void Cancel_ArrivesAfterStaffAnswered_StaffGoesIdleAndCheryllWarpsBack()
        {
            var staff = Staff();
            staff.Link.Receive(StaffCallMessage.Call);
            staff.Session.Answer();

            staff.Link.Receive(StaffCallMessage.Cancel);

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(1));
        }

        [Test]
        public void Answer_ArrivesAfterCustomerCancelled_CustomerStaysIdle()
        {
            var customer = Customer();
            customer.Session.Call();
            customer.Session.Cancel();

            customer.Link.Receive(StaffCallMessage.Answer);

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Session.IsCheryllVisible, Is.False);
        }

        [Test]
        public void Tick_ExactlyAt60Seconds_TimesOutUnavailableAndCancelsTheCall()
        {
            var customer = Customer();
            var staff = Staff();
            int c = 0;
            customer.Session.Call();
            Flush(customer, staff, ref c);

            customer.Now = 60;
            customer.Session.Tick();
            Flush(customer, staff, ref c);

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Unavailables, Is.EqualTo(1));
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
        }

        [Test]
        public void HangUp_FromStaff_ReturnsCustomerToIdleAndCheryllDisappears()
        {
            var customer = Customer();
            var staff = Staff();
            int c = 0, s = 0;
            customer.Session.Call();
            Flush(customer, staff, ref c);
            staff.Session.Answer();
            Flush(staff, customer, ref s);

            staff.Session.HangUp();
            Flush(staff, customer, ref s);

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(1));
            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Session.IsCheryllVisible, Is.False);
        }

        [Test]
        public void LinkLost_CustomerMidCall_IdleAtOnceWithUnavailable()
        {
            var customer = Customer();
            customer.Session.Call();
            customer.Link.Receive(StaffCallMessage.Answer);

            customer.DropLink();

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Session.IsCheryllVisible, Is.False);
            Assert.That(customer.Unavailables, Is.EqualTo(1));
        }

        private static End ServingStaff()
        {
            var staff = Staff();
            staff.Link.Receive(StaffCallMessage.Call);
            staff.Session.Answer();
            return staff;
        }

        private static void Reconnect(End end)
        {
            end.Link.IsConnected = true;
            end.Facade.Tick(end.Now);
        }

        [Test]
        public void LinkLost_StaffServing_HoldsTheCallWithoutWarping()
        {
            var staff = ServingStaff();

            staff.DropLink();

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
            Assert.That(staff.Session.IsHeld, Is.True);
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(0));
        }

        [Test]
        public void Reconnect_WhileHeld_SendsResumeAndClearsHold()
        {
            var staff = ServingStaff();
            staff.DropLink();
            staff.Now = 60;

            Reconnect(staff);

            Assert.That(staff.Session.IsHeld, Is.False);
            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
            Assert.That(staff.Link.Sent, Does.Contain(StaffCallMessage.Resume));
        }

        [Test]
        public void Tick_HeldForAVeryLongTime_IsStillServing()
        {
            var staff = ServingStaff();
            staff.DropLink();

            staff.Now = 1e7;
            staff.Session.Tick();

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
            Assert.That(staff.Session.IsHeld, Is.True);
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(0));
        }

        [Test]
        public void HangUp_WhileHeld_EndsTheCall()
        {
            var staff = ServingStaff();
            staff.DropLink();

            staff.Session.HangUp();

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(staff.Session.IsHeld, Is.False);
            Assert.That(staff.Spawner.ToRestArea, Is.EqualTo(1));
        }

        [Test]
        public void LinkLost_StaffIncoming_EndsAsBefore()
        {
            var staff = Staff();
            staff.Link.Receive(StaffCallMessage.Call);

            staff.DropLink();

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(staff.Session.IsHeld, Is.False);
        }

        [Test]
        public void Resume_CustomerIdle_GoesStraightToInCall()
        {
            var customer = Customer();

            customer.Link.Receive(StaffCallMessage.Resume);

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.InCall));
            Assert.That(customer.Session.IsCheryllVisible, Is.True);
        }

        [Test]
        public void Resume_CustomerNotIdle_IsIgnored()
        {
            var calling = Customer();
            calling.Session.Call();
            calling.Link.Receive(StaffCallMessage.Resume);
            Assert.That(calling.Session.State, Is.EqualTo(StaffCallState.Calling));

            var coming = Customer();
            coming.Session.Call();
            coming.Link.Receive(StaffCallMessage.Answer);
            coming.Link.Receive(StaffCallMessage.Resume);
            Assert.That(coming.Session.State, Is.EqualTo(StaffCallState.StaffComing));
        }

        [Test]
        public void Resume_StaffIdle_IsIgnored()
        {
            var staff = Staff();

            staff.Link.Receive(StaffCallMessage.Resume);

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Idle));
        }

        [Test]
        public void LinkLost_WhileCalling_IsUnavailable()
        {
            var customer = Customer();
            customer.Session.Call();

            customer.DropLink();

            Assert.That(customer.Session.State, Is.EqualTo(StaffCallState.Idle));
            Assert.That(customer.Unavailables, Is.EqualTo(1));
        }

        [Test]
        public void Answer_NeverSpawnsOrDespawns_ThroughTheCall()
        {
            var staff = Staff();
            staff.Link.Receive(StaffCallMessage.Call);

            staff.Session.Answer();
            staff.Session.HangUp();

            Assert.That(staff.Spawner.Spawns, Is.EqualTo(0));
            Assert.That(staff.Spawner.Despawns, Is.EqualTo(0));
        }

        [Test]
        public void Call_WhileActive_IsIgnored()
        {
            var customer = Customer();
            customer.Session.Call();

            customer.Session.Call();

            Assert.That(customer.Link.Sent, Is.EqualTo(new[] { StaffCallMessage.Call }));
        }

        [Test]
        public void IncomingCall_WhileStaffBusy_IsIgnored()
        {
            var staff = Staff();
            staff.Link.Receive(StaffCallMessage.Call);
            staff.Session.Answer();

            staff.Link.Receive(StaffCallMessage.Call);

            Assert.That(staff.Session.State, Is.EqualTo(StaffCallState.Serving));
        }

        private sealed class FakeHelpTarget : IStaffHelpTarget
        {
            public int CardReturns;
            public int CertificatesShown;
            public bool HoldsGem = true;
            public void ReturnCardToPocket() => CardReturns++;
            public bool ShowCertificate()
            {
                if (HoldsGem) CertificatesShown++;
                return HoldsGem;
            }
        }

        [Test]
        public void ReturnCard_StaffServing_IsSent()
        {
            var staff = ServingStaff();
            var sentBefore = staff.Link.Sent.Count;

            Assert.That(staff.Session.ReturnCard(), Is.True);

            Assert.That(staff.Link.Sent.Count, Is.EqualTo(sentBefore + 1));
            Assert.That(staff.Link.Sent[sentBefore], Is.EqualTo(StaffCallMessage.ReturnCard));
        }

        [Test]
        public void ReturnCard_StaffNotServing_IsRefusedAndNotSent()
        {
            var idle = Staff();
            var incoming = Staff();
            incoming.Link.Receive(StaffCallMessage.Call);
            var customer = Customer();

            Assert.That(idle.Session.ReturnCard(), Is.False);
            Assert.That(incoming.Session.ReturnCard(), Is.False);
            Assert.That(customer.Session.ReturnCard(), Is.False);
            Assert.That(idle.Link.Sent, Is.Empty);
            Assert.That(incoming.Link.Sent, Has.No.Member(StaffCallMessage.ReturnCard));
            Assert.That(customer.Link.Sent, Is.Empty);
        }

        [Test]
        public void ReturnCard_CustomerInCall_StaffHelpRuleReturnsTheCard()
        {
            var customer = Customer();
            var target = new FakeHelpTarget();
            customer.Session.HelpRequested += m => StaffHelpRule.Apply(m, target);
            customer.Session.Call();
            customer.Link.Receive(StaffCallMessage.Answer);
            customer.Link.Receive(StaffCallMessage.Arrived);

            customer.Link.Receive(StaffCallMessage.ReturnCard);

            Assert.That(target.CardReturns, Is.EqualTo(1));
        }

        [Test]
        public void ReturnCard_CustomerNotInCall_IsIgnored()
        {
            var customer = Customer();
            var target = new FakeHelpTarget();
            customer.Session.HelpRequested += m => StaffHelpRule.Apply(m, target);

            customer.Link.Receive(StaffCallMessage.ReturnCard); // Idle
            customer.Session.Call();
            customer.Link.Receive(StaffCallMessage.ReturnCard); // Calling
            customer.Link.Receive(StaffCallMessage.Answer);
            customer.Link.Receive(StaffCallMessage.ReturnCard); // Staff coming

            Assert.That(target.CardReturns, Is.Zero);
        }

        [Test]
        public void Apply_DevPathWithoutACall_ReturnsTheCard()
        {
            var target = new FakeHelpTarget();

            StaffHelpRule.Apply(StaffCallMessage.ReturnCard, target);
            StaffHelpRule.Apply(StaffCallMessage.HangUp, target); // not Staff help

            Assert.That(target.CardReturns, Is.EqualTo(1));
        }

        [Test]
        public void ShowCertificate_StaffServing_IsSent()
        {
            var staff = ServingStaff();
            var sentBefore = staff.Link.Sent.Count;

            Assert.That(staff.Session.ShowCertificate(), Is.True);

            Assert.That(staff.Link.Sent[sentBefore], Is.EqualTo(StaffCallMessage.ShowCertificate));
        }

        [Test]
        public void ShowCertificate_NotServing_IsRefusedAndNotSent()
        {
            var idle = Staff();
            var customer = Customer();

            Assert.That(idle.Session.ShowCertificate(), Is.False);
            Assert.That(customer.Session.ShowCertificate(), Is.False);
            Assert.That(idle.Link.Sent, Is.Empty);
            Assert.That(customer.Link.Sent, Is.Empty);
        }

        [Test]
        public void ShowCertificate_CustomerInCall_ShowsWhenAGemIsHeld()
        {
            var customer = Customer();
            var target = new FakeHelpTarget();
            customer.Session.HelpRequested += m =>
                StaffHelpRule.Apply(m, target, customer.Session.ReplyCertificateNoGem);
            customer.Session.Call();
            customer.Link.Receive(StaffCallMessage.Answer);
            customer.Link.Receive(StaffCallMessage.Arrived);
            var sentBefore = customer.Link.Sent.Count;

            customer.Link.Receive(StaffCallMessage.ShowCertificate);

            Assert.That(target.CertificatesShown, Is.EqualTo(1));
            Assert.That(customer.Link.Sent.Count, Is.EqualTo(sentBefore));
        }

        [Test]
        public void ShowCertificate_CustomerInCall_NoGemRepliesCertificateNoGem()
        {
            var customer = Customer();
            var target = new FakeHelpTarget { HoldsGem = false };
            customer.Session.HelpRequested += m =>
                StaffHelpRule.Apply(m, target, customer.Session.ReplyCertificateNoGem);
            customer.Session.Call();
            customer.Link.Receive(StaffCallMessage.Answer);
            customer.Link.Receive(StaffCallMessage.Arrived);

            customer.Link.Receive(StaffCallMessage.ShowCertificate);

            Assert.That(customer.Link.Sent[customer.Link.Sent.Count - 1],
                Is.EqualTo(StaffCallMessage.CertificateNoGem));
        }

        [Test]
        public void ShowCertificate_CustomerNotInCall_IsIgnored()
        {
            var customer = Customer();
            var target = new FakeHelpTarget();
            customer.Session.HelpRequested += m => StaffHelpRule.Apply(m, target);

            customer.Link.Receive(StaffCallMessage.ShowCertificate); // Idle
            customer.Session.Call();
            customer.Link.Receive(StaffCallMessage.ShowCertificate); // Calling

            Assert.That(target.CertificatesShown, Is.Zero);
        }

        [Test]
        public void CertificateNoGem_StaffServing_RaisesEvent()
        {
            var staff = ServingStaff();
            var raised = 0;
            staff.Session.CertificateNoGem += () => raised++;

            staff.Link.Receive(StaffCallMessage.CertificateNoGem);

            Assert.That(raised, Is.EqualTo(1));
        }

        [Test]
        public void Apply_ShowCertificateWithoutReply_ShowsWithAGemAndDoesNotThrow()
        {
            var target = new FakeHelpTarget();
            StaffHelpRule.Apply(StaffCallMessage.ShowCertificate, target);
            target.HoldsGem = false;
            // No reply wired: must not throw.
            StaffHelpRule.Apply(StaffCallMessage.ShowCertificate, target);

            Assert.That(target.CertificatesShown, Is.EqualTo(1));
        }
    }
}
