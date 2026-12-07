using System;
using JewelryShop.Core;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace JewelryShop.Networking
{
    /// <summary>Everything the link needs from the Inspector, bundled.</summary>
    internal struct StaffLinkSettings
    {
        /// <summary>True on the Staff Console, false on the Quest.</summary>
        public bool IsHost;
        /// <summary>Client: the host's address.</summary>
        public string ServerAddress;
        /// <summary>Host: the address to listen on.</summary>
        public string ListenAddress;
        public ushort Port;
        public int DisconnectTimeoutMilliseconds;
        public int ConnectTimeoutMilliseconds;
    }

    /// <summary>
    /// The only class that drives Netcode: the Staff Console hosts, the Quest connects as a client.
    /// The host counts as connected only while a client is attached, never merely for listening.
    /// </summary>
    internal sealed class NetcodeStaffLink : IStaffLink, IVoiceChannel
    {
        private const string MessageName = "StaffCall";
        private const string OrderMessageName = "StaffCallOrder";
        private const string MusicMessageName = "StaffMusicTrack";
        private const string CertificateMessageName = "StaffCertificate";
        private const int MaxCertificateBytes = 1024;
        private const string VoiceMessageName = "StaffVoice";
        private byte[] _voiceBuffer = new byte[OpusVoiceCodec.MaxPacketBytes];
        private readonly NetworkManager _networkManager;
        private readonly UnityTransport _transport;
        private StaffLinkSettings _settings;

        public NetcodeStaffLink(
            NetworkManager networkManager, UnityTransport transport, StaffLinkSettings settings)
        {
            _networkManager = networkManager;
            _transport = transport;
            _settings = settings;
            // Transport default is 30 s; "not connected within a few seconds" needs it short.
            _transport.DisconnectTimeoutMS = settings.DisconnectTimeoutMilliseconds;
            _transport.ConnectTimeoutMS = settings.ConnectTimeoutMilliseconds;
            // Our Facade ends an attempt. The transport's own give-up logs a Console error, and no
            // Staff Console running is normal.
            _transport.MaxConnectAttempts = int.MaxValue;
        }

        /// <inheritdoc />
        public void SetServerAddress(string address) => _settings.ServerAddress = address;

        /// <summary>Raised when the host cannot start (e.g. port in use).</summary>
        public event Action<string> Failed;

        public bool IsConnected => _settings.IsHost
            ? _networkManager.IsListening && _networkManager.ConnectedClientsIds.Count > 1
            : _networkManager.IsConnectedClient;

        public bool IsConnecting => !_settings.IsHost
            && _networkManager.IsListening
            && !_networkManager.IsConnectedClient
            && !_networkManager.ShutdownInProgress;

        /// <inheritdoc />
        public event Action<StaffCallMessage> MessageReceived;

        /// <inheritdoc />
        public event Action<byte[]> OrderReceived;

        /// <inheritdoc />
        public event Action<byte[]> MusicTrackReceived;
        public event Action<string> CertificateReceived;

        public void Connect()
        {
            // Listening already means hosting, connected, or a client attempt still in flight.
            if (_networkManager.ShutdownInProgress || _networkManager.IsListening) return;
            if (_settings.IsHost)
            {
                _transport.SetConnectionData(
                    _settings.ListenAddress, _settings.Port, _settings.ListenAddress);
                if (!_networkManager.StartHost())
                    Failed?.Invoke($"Cannot host on port {_settings.Port} (port in use?)");
                else RegisterMessageHandler();
                return;
            }
            _transport.SetConnectionData(_settings.ServerAddress, _settings.Port);
            if (_networkManager.StartClient()) RegisterMessageHandler();
        }

        public void Send(StaffCallMessage message)
        {
            // No peer: drop the message, never loop it back to ourselves.
            if (!IsConnected || !TryGetPeerId(out var target)) return;
            using var writer = new FastBufferWriter(1, Allocator.Temp);
            writer.WriteByteSafe(StaffCallMessageCodec.Encode(message));
            _networkManager.CustomMessagingManager.SendNamedMessage(MessageName, target, writer);
        }

        public void SendOrder(byte[] payload) => SendBytes(OrderMessageName, payload);

        public void SendMusicTrack(byte[] payload) => SendBytes(MusicMessageName, payload);

        public void SendCertificate(string text)
        {
            if (_settings.IsHost) return;
            var payload = System.Text.Encoding.UTF8.GetBytes(text);
            if (payload.Length <= MaxCertificateBytes) SendBytes(CertificateMessageName, payload);
        }

        private void SendBytes(string messageName, byte[] payload)
        {
            if (!IsConnected || !TryGetPeerId(out var target)) return;
            // Room for the length prefix WriteValueSafe adds.
            using var writer = new FastBufferWriter(payload.Length + 16, Allocator.Temp);
            writer.WriteValueSafe(payload);
            _networkManager.CustomMessagingManager
                .SendNamedMessage(messageName, target, writer);
        }

        /// <inheritdoc />
        public event Action<byte[], int> PacketReceived;

        /// <inheritdoc />
        public void Send(byte[] packet, int length)
        {
            if (!IsConnected || !TryGetPeerId(out var target)) return;
            using var writer = new FastBufferWriter(length + 2, Allocator.Temp);
            writer.WriteValueSafe((ushort)length);
            writer.WriteBytesSafe(packet, length);
            // Unreliable: a late voice packet is worthless, so never retransmit.
            _networkManager.CustomMessagingManager.SendNamedMessage(
                VoiceMessageName, target, writer, NetworkDelivery.Unreliable);
        }

        // The messaging manager is rebuilt on every start, so register after each one.
        private void RegisterMessageHandler()
        {
            var messaging = _networkManager.CustomMessagingManager;
            messaging.RegisterNamedMessageHandler(MessageName, OnMessage);
            messaging.RegisterNamedMessageHandler(OrderMessageName, OnOrder);
            messaging.RegisterNamedMessageHandler(MusicMessageName, OnMusicTrack);
            messaging.RegisterNamedMessageHandler(CertificateMessageName, OnCertificate);
            messaging.RegisterNamedMessageHandler(VoiceMessageName, OnVoice);
        }

        private void OnOrder(ulong senderId, FastBufferReader reader) =>
            ReadBytes(reader, "Order", OrderReceived);

        private void OnMusicTrack(ulong senderId, FastBufferReader reader) =>
            ReadBytes(reader, "music track", MusicTrackReceived);

        private void OnCertificate(ulong senderId, FastBufferReader reader)
        {
            if (!_settings.IsHost || !TryGetPeerId(out var peerId) || senderId != peerId ||
                reader.Length > MaxCertificateBytes + sizeof(int)) return;
            ReadBytes(reader, "certificate", payload =>
                CertificateReceived?.Invoke(System.Text.Encoding.UTF8.GetString(payload)));
        }

        private static void ReadBytes(
            FastBufferReader reader, string label, Action<byte[]> received)
        {
            // Trust boundary: a truncated or oversized payload throws while reading; drop it.
            try
            {
                reader.ReadValueSafe(out byte[] data);
                received?.Invoke(data);
            }
            catch (OverflowException e)
            {
                UnityEngine.Debug.LogWarning(
                    $"Staff link: dropped a malformed {label} message ({e.Message}).");
            }
        }

        private void OnVoice(ulong senderId, FastBufferReader reader)
        {
            // Trust boundary: a truncated or hostile packet is dropped, never thrown on.
            try
            {
                const int headerBytes = sizeof(ushort);
                if (reader.Length - reader.Position < headerBytes) return;
                reader.ReadValueSafe(out ushort length);
                if (length == 0 || length > _voiceBuffer.Length
                    || reader.Length - reader.Position < length) return;
                reader.ReadBytesSafe(ref _voiceBuffer, length);
                PacketReceived?.Invoke(_voiceBuffer, length);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"Staff voice: dropped a bad packet: {e.Message}");
            }
        }

        private void OnMessage(ulong senderId, FastBufferReader reader)
        {
            reader.ReadByteSafe(out var value);
            // Trust boundary: ignore a value this build does not know.
            if (StaffCallMessageCodec.TryDecode(value, out var message))
                MessageReceived?.Invoke(message);
        }

        private bool TryGetPeerId(out ulong peerId)
        {
            if (!_settings.IsHost) { peerId = NetworkManager.ServerClientId; return true; }
            foreach (var id in _networkManager.ConnectedClientsIds)
            {
                if (id == _networkManager.LocalClientId) continue;
                peerId = id;
                return true;
            }
            peerId = default;
            return false;
        }

        public void Disconnect()
        {
            if (!_networkManager.IsListening) return;
            _networkManager.CustomMessagingManager?.UnregisterNamedMessageHandler(MessageName);
            _networkManager.CustomMessagingManager?.UnregisterNamedMessageHandler(OrderMessageName);
            _networkManager.CustomMessagingManager?.UnregisterNamedMessageHandler(MusicMessageName);
            _networkManager.CustomMessagingManager?.UnregisterNamedMessageHandler(CertificateMessageName);
            _networkManager.CustomMessagingManager?.UnregisterNamedMessageHandler(VoiceMessageName);
            _networkManager.Shutdown();
        }
    }
}
