using System;
using System.Collections.Generic;
using System.Net.Sockets;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// The Storefront's UDP side of the Teleop Bridge (ADR-0045): sends Orders and the idle
    /// hello to the resolved Robot Address on the Teleop port, listens for Robot Status on the
    /// status port, feeds holes into the Stock Counts and order answers into the
    /// <see cref="OrderBridgeLink"/>. Plain C#: the owner calls <see cref="Tick"/> from Update.
    /// Never throws; socket trouble logs a warning.
    /// </summary>
    public sealed class RobotBridgeLink : IDisposable
    {
        private const ushort FallbackTeleopPort = 9000;

        private readonly HostAddressConfig _config;
        private readonly HostDiscovery _discovery;
        private readonly RobotStatusReceiver _receiver;
        private readonly RobotPanel _panel;
        private UdpClient _udp;
        private string _address;
        private bool _hasWarnedSend;
        private readonly RefillOnce _refill;
        private bool _hasWarnedRefill;

        private readonly List<byte[]> _packets = new List<byte[]>();

        /// <summary>The Order submitter; Submit sends to the Bridge.</summary>
        public OrderBridgeLink Orders { get; }

        /// <summary>Resolved Robot Address, or null when none is valid.</summary>
        public string RobotAddress => _address;

        /// <summary>Binds the status port and prepares the send socket.</summary>
        public RobotBridgeLink(HostAddressConfig config, StockCounts stockCounts,
            Func<Order, List<int>> pickHoles, bool autoRefill = false)
        {
            _refill = new RefillOnce(autoRefill);
            _config = config;
            _discovery = new HostDiscovery(config);
            _panel = new RobotPanel(stockCounts);
            _receiver = new RobotStatusReceiver(config.RobotStatusPort);
            _receiver.Start(); // warns and carries on when the port is taken
            Orders = new OrderBridgeLink(Send, pickHoles);
        }

        /// <summary>Re-targets, applies waiting Robot Status, resends and times out Orders.</summary>
        public void Tick(double nowSeconds, double deltaSeconds)
        {
            _discovery.Tick(nowSeconds);
            Retarget();
            // Collect first: a reply handler that throws must not land inside the receiver's catch.
            _packets.Clear();
            _receiver.Poll(_packets.Add);
            var gotStatus = false;
            foreach (var packet in _packets)
                gotStatus |= Orders.ApplyStatus(_panel, packet, nowSeconds);
            if (_refill.ShouldSend(gotStatus)) Send(RobotPanelCommands.Refill());
            WarnIfRefillRefused(nowSeconds);
            Orders.Tick(deltaSeconds);
        }

        // The Bridge reports the refill result in the next status; log it once, never resend.
        private void WarnIfRefillRefused(double nowSeconds)
        {
            var view = _panel.View(nowSeconds);
            if (_hasWarnedRefill || view.LastCommand != "refill" || view.LastResult != "refused")
                return;
            _hasWarnedRefill = true;
            Debug.LogWarning($"RobotBridgeLink: the Bridge refused refill ({view.LastReason}).");
        }

        private void Retarget()
        {
            var address = _discovery.RobotAddress;
            if (address == _address) return;
            _address = address;
            _hasWarnedSend = false;
            _udp?.Close();
            _udp = null;
            if (address == null) return;
            var port = _config.TeleopPort != 0 ? _config.TeleopPort : FallbackTeleopPort;
            try
            {
                _udp = new UdpClient();
                _udp.Connect(address, port);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"RobotBridgeLink: cannot send to {address}:{port} "
                    + $"({e.GetType().Name}: {e.Message}); Orders will time out.");
                _udp?.Close();
                _udp = null;
            }
        }

        private void Send(byte[] packet)
        {
            if (_udp == null) return;
            try { _udp.Send(packet, packet.Length); }
            catch (Exception e)
            {
                if (_hasWarnedSend) return; // once per address, not every resend
                _hasWarnedSend = true;
                Debug.LogWarning($"RobotBridgeLink: send to {_address} failed "
                    + $"({e.GetType().Name}: {e.Message}).");
            }
        }

        /// <summary>Closes the sockets.</summary>
        public void Dispose()
        {
            _udp?.Close();
            _udp = null;
            _receiver.Dispose();
            _discovery.Dispose();
        }
    }
}
