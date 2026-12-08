using System;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Receives Robot Status packets on UDP (the Robot Status port, 9001; ADR-0024). Plain C#: the
    /// owner calls <see cref="Poll"/> from Update. It polls with Available, so it never blocks the
    /// main thread, and it never throws: a port in use or a socket error logs a warning and the
    /// receiver stays down, which the Robot Panel shows as "link not alive".
    /// </summary>
    public sealed class RobotStatusReceiver : IDisposable
    {
        // A flood must not stall a frame; the rest wait for the next Poll.
        private const int MaxPacketsPerPoll = 32;

        private readonly ushort _port;
        private UdpClient _socket;

        public RobotStatusReceiver(ushort port) => _port = port;

        public bool IsActive => _socket != null;

        /// <summary>Binds the port; false (logged) when it cannot.</summary>
        public bool Start()
        {
            if (_socket != null) return true;
            if (_port == 0) return false;
            try
            {
                _socket = new UdpClient(_port);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"RobotStatusReceiver: cannot listen on UDP {_port} "
                    + $"({e.GetType().Name}: {e.Message}). The Robot Panel shows the link as not "
                    + "alive. Is another program using the port, or a firewall blocking it?");
                Dispose();
                return false;
            }
        }

        /// <summary>Hands each waiting packet (at most 32) to <paramref name="onPacket"/>.</summary>
        public void Poll(Action<byte[]> onPacket)
        {
            if (_socket == null) return;
            try
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                for (var i = 0; i < MaxPacketsPerPoll && _socket.Available > 0; i++)
                    onPacket(_socket.Receive(ref from));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"RobotStatusReceiver: receive failed ({e.GetType().Name}: "
                    + $"{e.Message}); no more status until it is restarted.");
                Dispose();
            }
        }

        public void Dispose()
        {
            _socket?.Close();
            _socket = null;
        }
    }
}
