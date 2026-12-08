using System;
using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GiftBagPrepTests
    {
        private static readonly GemKey RedRound = new GemKey(GemCut.Round, GemColor.Red);
        private static readonly GemKey BlueEmerald = new GemKey(GemCut.Emerald, GemColor.Blue);

        private class FakeSubmitter : IOrderSubmitter
        {
            public int Submitted;
            public Action<SubmitReply> Reply;
            public void Submit(Order order, Action<SubmitReply> onReply)
            {
                Submitted++;
                Reply = onReply;
            }
        }

        private Order _order;
        private FakeSubmitter _submitter;
        private Dictionary<GemKey, int> _stock;
        private CheckoutFlow _flow;
        private GiftBagPrep _bag;

        [SetUp]
        public void SetUp()
        {
            _order = new Order();
            _submitter = new FakeSubmitter();
            _stock = new Dictionary<GemKey, int> { { RedRound, 3 }, { BlueEmerald, 3 } };
            _flow = new CheckoutFlow(_order, _submitter, () => _order.CheckoutSucceeded(_stock),
                minProcessingSeconds: 1.5f, approvedSeconds: 2f);
            _bag = new GiftBagPrep(_flow);
        }

        private void AddGem(GemKey key) => _order.Add(key, 100, 3);

        private void TapToProcessing() { AddGem(RedRound); _flow.Tap(); }

        private void Approve()
        {
            _submitter.Reply(SubmitReply.Accepted);
            _flow.Tick(1.5f);
        }

        private void DeclineAndWaitForRetry()
        {
            _submitter.Reply(SubmitReply.Declined);
            _flow.Tick(1.5f);
            _flow.Tick(2f);
        }

        [Test]
        public void NewFlow_NoTap_BagIsHidden()
        {
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Hidden));
            Assert.That(_bag.OpenedCount, Is.EqualTo(0));
        }

        [Test]
        public void Tap_OrderHasGems_OpensOneBagInProcessing()
        {
            TapToProcessing();
            Assert.That(_flow.State, Is.EqualTo(CheckoutState.Processing));
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Preparing));
            Assert.That(_bag.OpenedCount, Is.EqualTo(1));
        }

        [Test]
        public void Tap_OrderEmpty_BagHiddenAndHintShown()
        {
            _flow.Tap();
            Assert.That(_flow.ScreenText, Is.EqualTo(CheckoutFlow.EmptyOrderHintText));
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Hidden));
            Assert.That(_bag.OpenedCount, Is.EqualTo(0));
        }

        [Test]
        public void RepeatedTaps_InProcessing_KeepOneSequence()
        {
            TapToProcessing();
            _flow.Tap();
            _flow.Tap();
            _flow.Tick(0.5f);
            Assert.That(_bag.OpenedCount, Is.EqualTo(1));
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Preparing));
            Assert.That(_submitter.Submitted, Is.EqualTo(1));
        }

        [Test]
        public void Declined_ReplyReceived_BagHiddenAndOrderAndStockIntact()
        {
            TapToProcessing();
            DeclineAndWaitForRetry();
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Hidden));
            Assert.That(_order.Lines.Count, Is.EqualTo(1));
            Assert.That(_stock[RedRound], Is.EqualTo(3));
        }

        [Test]
        public void Tap_AfterDecline_OpensAFreshBag()
        {
            TapToProcessing();
            DeclineAndWaitForRetry();
            _flow.Tap();
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Preparing));
            Assert.That(_bag.OpenedCount, Is.EqualTo(2));
        }

        [Test]
        public void Approved_ReplyAccepted_BagReadyWithSoldLines()
        {
            AddGem(RedRound);
            AddGem(BlueEmerald);
            _flow.Tap();
            Approve();
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.ReadyToFill));
            Assert.That(_bag.FillLines.Count, Is.EqualTo(2));
            Assert.That(_bag.FillLines[0].Key, Is.EqualTo(RedRound));
            Assert.That(_bag.FillLines[1].Key, Is.EqualTo(BlueEmerald));
            Assert.That(_order.Lines.Count, Is.EqualTo(0));
        }

        [Test]
        public void Approved_RepeatedCutAndColor_KeepsEveryLine()
        {
            AddGem(RedRound);
            AddGem(RedRound);
            AddGem(RedRound);
            _flow.Tap();
            Approve();
            Assert.That(_bag.FillLines.Count, Is.EqualTo(3));
        }

        [Test]
        public void Approved_ReceiptRaised_FillLinesMatchReceiptLines()
        {
            IReadOnlyList<OrderLine> receiptLines = null;
            _flow.Approved += lines => receiptLines = lines;
            AddGem(RedRound);
            AddGem(BlueEmerald);
            _flow.Tap();
            Approve();
            Assert.That(_bag.FillLines.Count, Is.EqualTo(receiptLines.Count));
            for (var i = 0; i < receiptLines.Count; i++)
                Assert.That(_bag.FillLines[i].Key, Is.EqualTo(receiptLines[i].Key));
        }

        [Test]
        public void Tap_AfterApprovedAndIdle_BagStaysReady()
        {
            TapToProcessing();
            Approve();
            _flow.Tick(2f);
            _flow.Tap();
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.ReadyToFill));
            Assert.That(_bag.FillLines.Count, Is.EqualTo(1));
        }

        [Test]
        public void Approved_NextDraftOrderChanges_BagStaysReadyUnchanged()
        {
            var changes = 0;
            TapToProcessing();
            Approve();
            _bag.Changed += () => changes++;
            _flow.Tick(2f);
            AddGem(BlueEmerald);
            _flow.Tick(10f);
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.ReadyToFill));
            Assert.That(_bag.FillLines.Count, Is.EqualTo(1));
            Assert.That(_bag.FillLines[0].Key, Is.EqualTo(RedRound));
            Assert.That(changes, Is.EqualTo(0));
        }

        [Test]
        public void Approved_OrderEditedInProcessing_FillLinesMatchReceiptLines()
        {
            IReadOnlyList<OrderLine> receiptLines = null;
            _flow.Approved += lines => receiptLines = lines;
            TapToProcessing();
            AddGem(BlueEmerald);
            Approve();
            Assert.That(_bag.FillLines.Count, Is.EqualTo(receiptLines.Count));
            Assert.That(_order.Lines.Count, Is.EqualTo(0));
        }

        [Test]
        public void Tap_NextCheckoutAfterApproved_OpensAFreshBag()
        {
            TapToProcessing();
            Approve();
            _flow.Tick(2f);
            AddGem(BlueEmerald);
            _flow.Tap();
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Preparing));
            Assert.That(_bag.OpenedCount, Is.EqualTo(2));
            Assert.That(_bag.FillLines.Count, Is.EqualTo(0));
        }

        [Test]
        public void Changed_BagOpensThenHides_RaisedTwice()
        {
            var changes = 0;
            _bag.Changed += () => changes++;
            TapToProcessing();
            Assert.That(changes, Is.EqualTo(1));
            DeclineAndWaitForRetry();
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void Detach_ThenTap_BagStaysHidden()
        {
            _bag.Detach();
            TapToProcessing();
            Assert.That(_bag.State, Is.EqualTo(GiftBagState.Hidden));
        }
    }
}
