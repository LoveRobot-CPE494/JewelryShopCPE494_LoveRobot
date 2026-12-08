using System.Collections.Generic;
using System.Text;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>Checkout to the Teleop Bridge (#581): a fake Bridge on the send seam.</summary>
    [TestFixture]
    public class OrderBridgeLinkTests
    {
        private static readonly GemKey RedRound = new GemKey(GemCut.Round, GemColor.Red);

        private List<string> _sent;
        private List<int> _holes;
        private int _ids;
        private OrderBridgeLink _link;
        private Order _order;
        private readonly List<SubmitReply> _replies = new List<SubmitReply>();

        [SetUp]
        public void SetUp()
        {
            _sent = new List<string>();
            _holes = new List<int> { 3 };
            _ids = 0;
            _replies.Clear();
            _link = new OrderBridgeLink(b => _sent.Add(Encoding.UTF8.GetString(b)),
                o => _holes == null ? null : new List<int>(_holes), () => "id" + (++_ids));
            _order = new Order();
            _order.Add(RedRound, 100, 5);
        }

        private void Submit() => _link.Submit(_order, _replies.Add);

        private void Run(double seconds)
        {
            for (var t = 0.0; t < seconds - 1e-9; t += 0.25) _link.Tick(0.25);
        }

        [Test]
        public void Submit_Called_SendsOrderAtOnceWithIdAndHoles()
        {
            Submit();
            Assert.That(_sent, Is.EqualTo(new[]
                { "{\"type\": \"order\", \"order_id\": \"id1\", \"gems\": [3]}" }));
        }

        [Test]
        public void Submit_NoAnswer_ResendsEveryHalfSecondThenDeclinesAtFive()
        {
            Submit();
            Run(4.75);
            Assert.That(_sent.Count, Is.EqualTo(10)); // 0.0, 0.5 ... 4.5
            Assert.That(_replies, Is.Empty);
            Run(0.25);
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined }));
            Run(2);
            Assert.That(_sent.FindAll(s => s.Contains("order_id")).Count, Is.EqualTo(10));
        }

        [TestCase("packing")]
        [TestCase("closing")]
        [TestCase("done")]
        [TestCase("failed")]
        public void OnStatus_AnyStateOfTheId_AcceptsOnce(string state)
        {
            Submit();
            _link.OnStatus("id1", state);
            _link.OnStatus("id1", "declined"); // a repeat changes nothing
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Accepted }));
        }

        [Test]
        public void OnStatus_DeclinedState_Declines()
        {
            Submit();
            _link.OnStatus("id1", "declined");
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined }));
        }

        [Test]
        public void OnStatus_AnotherOrderId_IsIgnored()
        {
            Submit();
            _link.OnStatus("other", "packing");
            Assert.That(_replies, Is.Empty);
        }

        [Test]
        public void OnStatus_AfterTimeout_IsIgnored()
        {
            Submit();
            Run(5);
            _link.OnStatus("id1", "packing");
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined }));
        }

        [Test]
        public void OnStatus_PreviousCheckoutId_DoesNotTouchTheNextOne()
        {
            Submit();
            Run(5); // declined
            Submit();
            _link.OnStatus("id1", "packing");
            Assert.That(_replies.Count, Is.EqualTo(1));
            _link.OnStatus("id2", "packing");
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined, SubmitReply.Accepted }));
            Assert.That(_sent[_sent.Count - 1], Does.Contain("id2"));
        }

        [Test]
        public void Tick_HolesNotChosenYet_RetriesThenFixesGemsForTheId()
        {
            _holes = null;
            Submit();
            Run(1);
            Assert.That(_sent, Is.Empty);
            _holes = new List<int> { 4 };
            Run(0.25);
            Assert.That(_sent, Has.Count.EqualTo(1));
            _holes = new List<int> { 9 };
            Run(1);
            Assert.That(_sent.TrueForAll(s => s.EndsWith("\"gems\": [4]}")), Is.True);
        }

        [Test]
        public void Tick_HolesNeverChosen_DeclinesAfterFiveSendingNothing()
        {
            _holes = null;
            Submit();
            Run(5);
            Assert.That(_sent, Is.Empty);
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined }));
        }

        [Test]
        public void Tick_Idle_SendsHelloOncePerSecondButNotWhileOrderPending()
        {
            Run(3);
            Assert.That(_sent, Is.EqualTo(new[]
                { "{\"type\": \"hello\"}", "{\"type\": \"hello\"}", "{\"type\": \"hello\"}" }));
            _sent.Clear();
            Submit();
            Run(2);
            Assert.That(_sent.TrueForAll(s => s.Contains("order_id")), Is.True);
        }

        [Test]
        public void Submit_WhilePending_DeclinesTheEarlierOneOnceAndTracksTheNew()
        {
            Submit();
            Submit();
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined }));
            _link.OnStatus("id1", "packing"); // the old id is dead
            Assert.That(_replies.Count, Is.EqualTo(1));
            _link.OnStatus("id2", "packing");
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined, SubmitReply.Accepted }));
        }

        private static byte[] Status(string extra) => Encoding.UTF8.GetBytes(
            "{\"type\":\"status\",\"mode\":\"enabled\",\"error_id\":0,\"x\":1,\"y\":2,"
            + "\"z\":3,\"r\":4,\"suction\":false,\"stop_latched\":false,"
            + "\"last_command\":\"\",\"result\":\"\",\"reason\":\"\"" + extra + "}");

        [Test]
        public void ApplyStatus_PacketForPendingOrder_AnswersIt()
        {
            var panel = new RobotPanel();
            Submit();
            Assert.That(_link.ApplyStatus(panel, Status(",\"order\":{\"id\":\"other\","
                + "\"state\":\"packing\"}"), 0), Is.True);
            Assert.That(_replies, Is.Empty);
            _link.ApplyStatus(panel,
                Status(",\"order\":{\"id\":\"id1\",\"state\":\"packing\"}"), 1);
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Accepted }));
        }

        [Test]
        public void ApplyStatus_DeclinedPacketOrGarbage_DeclinesOrChangesNothing()
        {
            var panel = new RobotPanel();
            Submit();
            Assert.That(_link.ApplyStatus(panel, new byte[] { 1, 2 }, 0), Is.False);
            Assert.That(_replies, Is.Empty);
            _link.ApplyStatus(panel,
                Status(",\"order\":{\"id\":\"id1\",\"state\":\"declined\"}"), 1);
            Assert.That(_replies, Is.EqualTo(new[] { SubmitReply.Declined }));
        }
    }
}
