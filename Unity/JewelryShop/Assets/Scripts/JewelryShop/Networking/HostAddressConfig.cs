using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>Data-only Host Address default and ports (ADR-0018, ADR-0023).</summary>
    [CreateAssetMenu(fileName = "HostAddressConfig",
        menuName = "JewelryShop/Networking/Host Address Config")]
    public sealed class HostAddressConfig : ScriptableObject
    {
        [Tooltip("Used until the Customer types one (and by Reset to Default IP). "
            + "127.0.0.1 is this device itself.")]
        [SerializeField] private string _defaultHostAddress = "127.0.0.1";
        [Tooltip("Robot PC (Teleop and Robot Panel); also what Reset to Default IP sets.")]
        [SerializeField] private string _defaultRobotAddress = "127.0.0.1";
        [SerializeField] private ushort _teleopPort = 9000;
        [SerializeField] private ushort _robotStatusPort = 9001;
        // shortcut: Staff Link port unread, StaffLinkBehaviour._port drives it; upgrade by
        // reading it there. The discovery port is read by the Host Beacon.
        [SerializeField] private ushort _staffLinkPort = 7777;
        [SerializeField] private ushort _discoveryPort = 7778;
        [Tooltip("Seconds between Staff Link connection attempts while the Staff Console is not "
            + "found.")]
        [SerializeField, Min(1f)] private float _reconnectSeconds = DefaultReconnectSeconds;

        /// <summary>Used when no config is wired.</summary>
        public const float DefaultReconnectSeconds = 5f;

        public string DefaultHostAddress => _defaultHostAddress;
        public string DefaultRobotAddress => _defaultRobotAddress;
        public ushort TeleopPort => _teleopPort;
        public ushort RobotStatusPort => _robotStatusPort;
        public ushort StaffLinkPort => _staffLinkPort;
        public ushort DiscoveryPort => _discoveryPort;
        public float ReconnectSeconds => _reconnectSeconds;
    }
}
