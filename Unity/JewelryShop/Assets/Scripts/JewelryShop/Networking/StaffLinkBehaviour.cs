using JewelryShop.Core;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.Events;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Scene host of the Staff Call link. Put one on the Staff Console scene (Role = Host) and one
    /// on the Quest scene (Role = Client). It creates its own NetworkManager object at the scene
    /// root at runtime (Netcode forbids nesting it), so do NOT also place a NetworkManager in the
    /// scene: two managers fight over the singleton.
    /// Scene synchronization is switched off, so each end keeps its own scene. Host and client must
    /// run the same build: Netcode compares the NetworkConfig and refuses a mismatch. Do not add
    /// scene-placed NetworkObjects to this link.
    /// </summary>
    public sealed class StaffLinkBehaviour : MonoBehaviour
    {
        /// <summary>Which end of the link this scene is.</summary>
        public enum LinkRole { Host, Client }

        [SerializeField] private LinkRole _role = LinkRole.Client;
        [Tooltip("Client: supplies the default Host Address (ADR-0023); the typed one is saved on "
            + "the headset. Host: supplies the discovery port for the Host Beacon.")]
        [SerializeField] private HostAddressConfig _hostAddressConfig;
        [SerializeField] private ushort _port = 7777;
        [Tooltip("Host only: the address to listen on (0.0.0.0 = every network card).")]
        [SerializeField] private string _hostListenAddress = "0.0.0.0";
        [Tooltip("Seconds of silence before the link counts as lost (transport default is 30).")]
        [SerializeField] private float _disconnectTimeoutSeconds = 3f;
        [Tooltip("One handshake attempt, in ms; it is tried Max Connect Attempts times.")]
        [SerializeField] private int _connectTimeoutMilliseconds = 1000;
        [SerializeField] private int _maxConnectAttempts = 3;
        [Tooltip("Turn ON for the one-PC localhost test, so an unfocused Editor keeps running.")]
        [SerializeField] private bool _isRunningInBackground;
        [Tooltip("Optional; shows 'connected' / 'not connected'.")]
        [SerializeField] private TMP_Text _statusText;
        [Tooltip("Host only, optional: shows the Staff Console's LAN IP to read out and type "
            + "into the headset.")]
        [SerializeField] private TMP_Text _hostAddressText;
        [SerializeField] private UnityEvent<bool> _onConnectionChanged;

        [Header("Cheryll (Staff Avatar)")]
        [Tooltip("Networked prefab (has a NetworkObject). Put it on BOTH ends: "
            + "the Quest must know it to show her.")]
        [SerializeField] private GameObject _cheryllPrefab;
        [Tooltip("Host only: where Answer sends her (the Serving Spot in the Storefront).")]
        [UnityEngine.Serialization.FormerlySerializedAs("_cheryllSpawnPoint")]
        [SerializeField] private Transform _servingSpot;
        [Tooltip("Host only: the Storefront zone box; Answer leaves her put while she is inside.")]
        [SerializeField] private StorefrontZone _storefrontZone;
        [Tooltip("Host only: the Staff Rest Area (Cheryll Room Point); hang-up warps her here.")]
        [SerializeField] private Transform _cheryllRoomPoint;
        [Tooltip("Host only: the Staff's own Cheryll. The copy spawns on link connect and "
            + "follows her; Answer and hang-up warp her.")]
        [SerializeField] private Transform _cheryllSource;

        [Header("Customer pose (Customer Avatar on the Staff Console)")]
        [Tooltip("Networked prefab with a NetworkObject + CustomerPoseNetwork and NO visuals. "
            + "Put it on BOTH ends. Host spawns it when the Quest connects.")]
        [SerializeField] private GameObject _customerPosePrefab;

        private StaffLinkFacade _facade;
        private NetcodeStaffLink _netcodeLink;
        private NetcodeCustomerPoseSpawner _customerPoseSpawner;
        private GameObject _managerObject;
        private NetworkManager _networkManager;
        private bool _isStopped;
        private bool _hasHostAddress;
        private HostBeaconSender _beacon;
        private HostDiscovery _discovery;
        private string _connectedAddress;
        private ICheryllSpawner _cheryllSpawner = new NullCheryllSpawner();
        private IVoiceChannel _voice = new NullVoiceChannel();

        /// <summary>The link's Facade: connect, disconnect and the connection event.</summary>
        public StaffLinkFacade Facade => _facade;

        /// <summary>
        /// Stop the link for good, before the scene is left (AR Mode, ADR-0026): disconnect, stop
        /// retrying and ignore a changed Host Address. Poll <see cref="IsShutDown"/> for the end.
        /// </summary>
        public void ShutDown()
        {
            _isStopped = true;
            _facade?.Disconnect();
        }

        /// <summary>True when the Facade exists and the link is connected.</summary>
        public bool IsConnected => _facade != null && _facade.IsConnected;

        /// <summary>
        /// Host: while a Staff Call is held the Customer Avatar keeps standing at its last pose
        /// after the link drops. No-op on the Client or without the pose prefab.
        /// </summary>
        public void SetCustomerPoseHeld(bool isHeld) => _customerPoseSpawner?.SetHeld(isHeld);

        /// <summary>True once Netcode is fully stopped (also true if it never started).</summary>
        public bool IsShutDown => _networkManager == null
            || (!_networkManager.IsListening && !_networkManager.ShutdownInProgress);

        /// <summary>The Customer's latest pose: the Quest scene writes it, the Staff Console reads it.</summary>
        public CustomerPoseMailbox CustomerPose { get; } = new CustomerPoseMailbox();

        /// <summary>
        /// Unreliable voice packets over the same link; a no-op until Awake has run.
        /// </summary>
        public IVoiceChannel Voice => _voice;

        /// <summary>True on the Staff Console.</summary>
        public bool IsHost => _role == LinkRole.Host;

        public event System.Action<string> CertificateReceived;

        public void SendCertificate(string text) => _netcodeLink?.SendCertificate(text);

        /// <summary>The IPv4 the Host announces; null on the Client or if none found.</summary>
        public string LocalAddress => _beacon?.LocalAddress;

        /// <summary>Spawns Cheryll on the host; a no-op when the prefab is not wired.</summary>
        public ICheryllSpawner CheryllSpawner => _cheryllSpawner;

        private void Awake()
        {
            if (_statusText == null)
                Debug.LogWarning("StaffLinkBehaviour: status text not wired; state is only logged.", this);
            // The Host must keep broadcasting its beacon while its window is unfocused.
            if (_isRunningInBackground || _role == LinkRole.Host)
                Application.runInBackground = true;

            // Inactive while assembling so NetworkManager.Awake sees its transport.
            // Stays at the scene root: Netcode refuses a NetworkManager nested under a parent.
            _managerObject = new GameObject("StaffLinkNetworkManager");
            _managerObject.SetActive(false);
            var transport = _managerObject.AddComponent<UnityTransport>();
            var networkManager = _managerObject.AddComponent<NetworkManager>();
            _networkManager = networkManager;
            // Scene sync off: otherwise a connecting client loads the host's scene over its own.
            networkManager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
            };
            if (_cheryllPrefab == null)
                Debug.LogWarning(
                    "StaffLinkBehaviour: Cheryll prefab not wired; she will not appear.", this);
            else if (_cheryllPrefab.GetComponent<NetworkObject>() == null)
                Debug.LogError("StaffLinkBehaviour: Cheryll prefab has no NetworkObject.", this);
            else
            {
                networkManager.AddNetworkPrefab(_cheryllPrefab);
                if (_role == LinkRole.Host)
                {
                    if (_servingSpot == null || _cheryllRoomPoint == null
                        || _cheryllSource == null)
                        Debug.LogWarning("StaffLinkBehaviour: Cheryll Serving Spot, room point or "
                            + "source not wired; Answer or hang-up will not move her.", this);
                    var runner = _cheryllSource != null
                        ? _cheryllSource.GetComponent<ICheryllRunner>() : null;
                    _cheryllSpawner = new NetcodeCheryllSpawner(_cheryllPrefab, _servingSpot,
                        _cheryllRoomPoint, _cheryllSource, _storefrontZone, runner);
                }
            }
            // Loud on both ends: a client without the prefab registered cannot take the Host's spawn.
            if (_customerPosePrefab == null)
                Debug.LogError(
                    "StaffLinkBehaviour: Customer pose prefab not wired; the Customer Avatar will not appear.", this);
            else if (_customerPosePrefab.GetComponent<NetworkObject>() == null
                || _customerPosePrefab.GetComponent<CustomerPoseNetwork>() == null)
                Debug.LogError(
                    "StaffLinkBehaviour: Customer pose prefab needs a NetworkObject and a CustomerPoseNetwork.", this);
            else
            {
                networkManager.AddNetworkPrefab(_customerPosePrefab);
                if (_role == LinkRole.Host)
                    _customerPoseSpawner = new NetcodeCustomerPoseSpawner(
                        networkManager, _customerPosePrefab, CustomerPose);
            }
            _managerObject.SetActive(true);

            if (_role == LinkRole.Client)
            {
                _discovery = new HostDiscovery(_hostAddressConfig);
                _discovery.Refresh(Time.realtimeSinceStartupAsDouble);
            }
            var serverAddress = _role == LinkRole.Client ? ResolveHostAddress() : null;
            _hasHostAddress = serverAddress != null;
            _connectedAddress = serverAddress;
            var link = _netcodeLink = new NetcodeStaffLink(networkManager, transport, new StaffLinkSettings
            {
                IsHost = _role == LinkRole.Host,
                ServerAddress = serverAddress,
                ListenAddress = _hostListenAddress,
                Port = _port,
                DisconnectTimeoutMilliseconds = (int)(_disconnectTimeoutSeconds * 1000f),
                ConnectTimeoutMilliseconds = _connectTimeoutMilliseconds,
            });
            _voice = link;
            link.CertificateReceived += OnCertificateReceived;
            link.Failed += OnFailed;
            var attemptBudgetSeconds = _connectTimeoutMilliseconds * _maxConnectAttempts / 1000.0;
            var reconnectSeconds = _hostAddressConfig != null ? _hostAddressConfig.ReconnectSeconds
                : HostAddressConfig.DefaultReconnectSeconds;
            _facade = new StaffLinkFacade(link, reconnectSeconds, attemptBudgetSeconds);
            _facade.ConnectionChanged += Show;
            if (_customerPoseSpawner != null) _facade.ConnectionChanged += _customerPoseSpawner.SetConnected;
            if (_role == LinkRole.Host) _facade.ConnectionChanged += SetCheryllPresent;
            Show(false);
            if (_role == LinkRole.Client) _discovery.Changed += OnHostAddressChanged;
            if (_role == LinkRole.Host) StartBeacon();
        }

        private void StartBeacon()
        {
            ShowHostAddress(null);
            // Port 0 keeps the sender quiet, but it still finds the address for the label.
            ushort discoveryPort = 0;
            if (_hostAddressConfig == null)
                Debug.LogWarning("StaffLinkBehaviour: Host Address Config not wired; no Host "
                    + "Beacon is broadcast, so the Quest cannot find this PC by itself.", this);
            else if (_hostAddressConfig.DiscoveryPort == 0)
                Debug.LogWarning("StaffLinkBehaviour: Host Address Config has Discovery Port 0; "
                    + "no Host Beacon is broadcast. Set a port such as 7778.", this);
            else discoveryPort = _hostAddressConfig.DiscoveryPort;
            _beacon = new HostBeaconSender(_port, discoveryPort);
            _beacon.LocalAddressChanged += ShowHostAddress;
        }

        private void ShowHostAddress(string address)
        {
            if (_hostAddressText != null) _hostAddressText.text = address ?? "no LAN IP";
        }

        private void Start()
        {
            // She starts Seated on the Rest Seat, link or not; without one, at the Room Point.
            // An unwired point or source leaves her put (Awake already warned).
            var runner = _cheryllSource != null ? _cheryllSource.GetComponent<ICheryllRunner>() : null;
            if (_role == LinkRole.Host && (runner == null || !runner.SitAtRestSeat()))
                NetcodeCheryllSpawner.Warp(_cheryllSource, _cheryllRoomPoint);
            if (_role == LinkRole.Host || _hasHostAddress) _facade.Connect();
        }

        private string ResolveHostAddress()
        {
            var address = _discovery.HostAddress;
            if (address == null)
                Debug.LogWarning("StaffLinkBehaviour: no valid Host Address (wire a Host "
                    + "Address Config or type one); the Staff Link will not connect.", this);
            return address;
        }

        private void OnHostAddressChanged()
        {
            if (_isStopped) return;
            var address = ResolveHostAddress();
            // A state-only change (same address) must not drop a working link.
            if (address == null || address == _connectedAddress) return;
            _hasHostAddress = true;
            _connectedAddress = address;
            _facade.Reconnect(address);
        }

        private void Update()
        {
#if UNITY_EDITOR
            // Stop leaves one more Update after Netcode has shut down and emptied its message
            // table; reconnecting there throws (#182).
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
#endif
            _facade.Tick(Time.realtimeSinceStartupAsDouble);
            _customerPoseSpawner?.Tick();
            _beacon?.Tick(Time.realtimeSinceStartupAsDouble);
            _discovery?.Tick(Time.realtimeSinceStartupAsDouble);
        }

        private void OnDestroy()
        {
            if (_netcodeLink != null) _netcodeLink.CertificateReceived -= OnCertificateReceived;
            if (_discovery != null) _discovery.Changed -= OnHostAddressChanged;
            _discovery?.Dispose();
            _beacon?.Dispose();
            if (_facade == null) return;
            _facade.ConnectionChanged -= Show;
            _facade.ConnectionChanged -= SetCheryllPresent;
            if (_customerPoseSpawner != null) _facade.ConnectionChanged -= _customerPoseSpawner.SetConnected;
            _facade.Disconnect();
            Destroy(_managerObject); // it is a scene root, so it would outlive this object
        }

        private void OnCertificateReceived(string text) => CertificateReceived?.Invoke(text);

        private void OnFailed(string message)
        {
            Debug.LogError($"Staff link ({_role}): {message}", this);
            if (_statusText != null) _statusText.text = message;
            _facade.Disconnect(); // retrying a port that is taken never helps
        }

        // Cheryll's copy exists exactly while a Customer is linked (ADR-0022).
        private void SetCheryllPresent(bool isConnected)
        {
            if (isConnected) _cheryllSpawner.Spawn();
            else _cheryllSpawner.Despawn();
        }

        private void Show(bool isConnected)
        {
            var text = isConnected ? "connected" : "not connected";
            if (_statusText != null) _statusText.text = text;
            Debug.Log($"Staff link ({_role}): {text}");
            _onConnectionChanged?.Invoke(isConnected);
        }
    }
}
