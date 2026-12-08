using System;
using System.Collections.Generic;
using System.Text;

namespace JewelryShop.Core
{
    /// <summary>
    /// Checkout's link to the Teleop Bridge (ADR-0045, ADR-0012): sends the Order with a fresh
    /// <c>order_id</c> and its Tray Hole ids, resends every <see cref="ResendSeconds"/> until
    /// Robot Status answers for that id, and declines after <see cref="TimeoutSeconds"/> of
    /// silence. Also sends the idle <c>hello</c> keepalive so the Bridge keeps sending Robot
    /// Status. Plain C#: the caller passes the packet sender, the hole picker and the time.
    /// </summary>
    public sealed class OrderBridgeLink : IOrderSubmitter
    {
        /// <summary>Seconds between resends of an unanswered Order.</summary>
        public const double ResendSeconds = 0.5;
        /// <summary>Seconds without an answer after which the Order is declined.</summary>
        public const double TimeoutSeconds = 5.0;
        /// <summary>Seconds between idle hello keepalives.</summary>
        public const double HelloSeconds = 1.0;

        /// <summary>The idle keepalive packet.</summary>
        public static readonly byte[] Hello = Encoding.UTF8.GetBytes("{\"type\": \"hello\"}");

        private readonly Action<byte[]> _send;
        private readonly Func<Order, List<int>> _pickHoles;
        private readonly Func<string> _newId;

        private string _id;
        private byte[] _packet;       // fixed once the holes are chosen: gems never change for an id
        private Order _order;
        private Action<SubmitReply> _onReply;
        private double _elapsedSeconds, _sinceSendSeconds;
        private double _sinceHelloSeconds;

        /// <param name="send">One UDP packet to the Robot Address; must not throw.</param>
        /// <param name="pickHoles">The Tray Hole ids of an Order, or null when not yet
        /// possible (<see cref="StockCounts.TryOrderHoles"/>).</param>
        /// <param name="newId">A new non-empty order id; defaults to a GUID.</param>
        public OrderBridgeLink(Action<byte[]> send, Func<Order, List<int>> pickHoles,
            Func<string> newId = null)
        {
            _send = send;
            _pickHoles = pickHoles;
            _newId = newId ?? (() => Guid.NewGuid().ToString("N"));
        }

        /// <summary>Sends the Order and calls <paramref name="onReply"/> once with the answer.
        /// A Submit still pending is declined first, so every Submit gets exactly one
        /// reply.</summary>
        public void Submit(Order order, Action<SubmitReply> onReply)
        {
            if (_id != null) Finish(SubmitReply.Declined);
            _id = _newId();
            _order = order;
            _onReply = onReply;
            _packet = null;
            _elapsedSeconds = 0;
            _sinceSendSeconds = ResendSeconds; // send on the first step
            Step();
        }

        /// <summary>Advances the clock: resends, the keepalive and the timeout.</summary>
        public void Tick(double deltaSeconds)
        {
            if (_id != null)
            {
                _elapsedSeconds += deltaSeconds;
                _sinceSendSeconds += deltaSeconds;
                Step();
                return;
            }
            _sinceHelloSeconds += deltaSeconds;
            if (_sinceHelloSeconds < HelloSeconds) return;
            _sinceHelloSeconds = 0;
            _send(Hello);
        }

        /// <summary>Applies one Robot Status packet to <paramref name="panel"/>, then answers
        /// the pending Order from its <c>order</c>. False for a packet that is not a status.
        /// </summary>
        public bool ApplyStatus(RobotPanel panel, byte[] packet, double nowSeconds)
        {
            if (!panel.Apply(packet, nowSeconds)) return false;
            if (panel.OrderId != null) OnStatus(panel.OrderId, panel.OrderState);
            return true;
        }

        /// <summary>The order in the latest Robot Status. Another id is ignored; "declined"
        /// declines; any other state means the Bridge took it.</summary>
        public void OnStatus(string orderId, string state)
        {
            if (_id == null || orderId != _id || string.IsNullOrEmpty(state)) return;
            Finish(state == "declined" ? SubmitReply.Declined : SubmitReply.Accepted);
        }

        private void Step()
        {
            if (_elapsedSeconds >= TimeoutSeconds) { Finish(SubmitReply.Declined); return; }
            if (_packet == null)
            {
                var gems = _pickHoles(_order);
                if (gems == null) return;
                _packet = Encode(_id, gems);
            }
            if (_sinceSendSeconds < ResendSeconds) return;
            _sinceSendSeconds = 0;
            _send(_packet);
        }

        // Clears first, so a late reply or a second call cannot answer twice.
        private void Finish(SubmitReply reply)
        {
            var onReply = _onReply;
            _id = null; _order = null; _onReply = null; _packet = null;
            _sinceHelloSeconds = 0;
            onReply?.Invoke(reply);
        }

        private static byte[] Encode(string id, List<int> gems)
        {
            var text = new StringBuilder("{\"type\": \"order\", \"order_id\": \"");
            foreach (var letter in id) // ids are ours; escape anyway
            {
                var isEscaped = letter == '"' || letter == (char)92;
                text.Append(isEscaped ? "\\" + letter : letter.ToString());
            }
            text.Append("\", \"gems\": [").Append(string.Join(", ", gems)).Append("]}");
            return Encoding.UTF8.GetBytes(text.ToString());
        }
    }
}
