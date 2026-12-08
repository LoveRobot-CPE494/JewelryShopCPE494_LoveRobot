using System;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelryShop.HandMenus
{
    /// <summary>
    /// The left Hand Menu, the Robot Panel (ADR-0026, #238). It lives in the Teleop scene only (AR
    /// Mode). It reads the left stick click and stick from the Shortcut Config, receives Robot
    /// Status on UDP 9001 and feeds the <see cref="HandMenu"/> model; MG400Teleop sends the
    /// commands it raises to the Robot Address on 9000 and ends Engage when the menu opens.
    /// </summary>
    // Before MG400Teleop (default 0), like the right menu: opening ends Engage first.
    [DefaultExecutionOrder(-10)]
    public sealed class LeftHandMenuBehaviour : MonoBehaviour, IHandMenuSource
    {
        private const ushort FallbackStatusPort = 9001;

        [Tooltip("Robot Status port comes from here (9001). Empty = 9001 with a warning.")]
        [SerializeField] private HostAddressConfig _hostAddressConfig;
        [Tooltip("Keeps Scale and Speed for the app run. Empty = this scene only, with a warning.")]
        [SerializeField] private TeleopChoicesAsset _choicesAsset;
        [Tooltip("The scene's Stock Counts owner; each Robot Status fills it. Empty = Robot "
            + "Status does not change Stock Counts, with a warning.")]
        [SerializeField] private StockCountsBehaviour _stockCounts;
        [Tooltip("Live: change it in Play Mode to tune in the headset.")]
        [SerializeField] private HandMenuTuningSettings _tuning = new HandMenuTuningSettings();

        private RobotPanel _panel;
        private Shortcuts _shortcuts;
        private RobotStatusReceiver _receiver;
        private LeftHandMenu _robotPanelMenu;

        /// <summary>The menu model: MG400Teleop subscribes to its Opened and Closed.</summary>
        public HandMenu Menu { get; private set; }

        /// <summary>The Robot Panel as of now: link, mode, Presets (for a HUD).</summary>
        public RobotPanelView Status => _panel.View(Time.unscaledTimeAsDouble);

        /// <summary>The Scale and Speed picked; MG400Teleop sends Scale with Engage.</summary>
        public TeleopChoices Choices { get; private set; }

        /// <summary>Raised with each command for the Robot Address, on UDP 9000.</summary>
        public event Action<byte[]> CommandRequested;

        private void Awake()
        {
            if (_stockCounts == null)
                Debug.LogWarning("LeftHandMenuBehaviour: Stock Counts not wired; Robot Status "
                    + "leaves the Storefront's Stock Counts alone.", this);
            _panel = new RobotPanel(_stockCounts == null ? null : _stockCounts.StockCounts);
            if (_choicesAsset != null) Choices = _choicesAsset.Choices;
            else
            {
                Choices = new TeleopChoices();   // safe: Scale 1x, lost on the next scene load
                Debug.LogWarning("LeftHandMenuBehaviour: Teleop Choices asset not wired; Scale "
                    + "and Speed reset on each entry to AR Mode.", this);
            }
            _robotPanelMenu = new LeftHandMenu(_panel, Choices,
                bytes => CommandRequested?.Invoke(bytes));
            Menu = new HandMenu(_robotPanelMenu.Root, _tuning.ToTuning());
            Menu.Opened += OnOpened;
            _shortcuts = new Shortcuts();
#if !UNITY_EDITOR
            // The keyboard bindings are for testing in the Editor only.
            _shortcuts.bindingMask = InputBinding.MaskByGroup(_shortcuts.XRScheme.bindingGroup);
#endif
            if (_hostAddressConfig == null)
                Debug.LogWarning("LeftHandMenuBehaviour: Host Address Config not wired; Robot "
                    + "Status listens on UDP " + FallbackStatusPort + ".", this);
            _robotPanelMenu.Refresh(Time.unscaledTimeAsDouble);
        }

        private void OnOpened() => RefreshSlots();

        private void OnEnable()
        {
            _shortcuts.Teleop.LeftHandMenuToggle.Enable();
            _shortcuts.Teleop.LeftHandMenuStick.Enable();
            _receiver = new RobotStatusReceiver(_hostAddressConfig != null
                ? _hostAddressConfig.RobotStatusPort : FallbackStatusPort);
            _receiver.Start();   // warns and carries on when the port is taken
        }

        private void OnDisable()
        {
            _shortcuts.Teleop.LeftHandMenuToggle.Disable();
            _shortcuts.Teleop.LeftHandMenuStick.Disable();
            _receiver?.Dispose();
            _receiver = null;
            Menu.Close();
        }

        private void OnDestroy()
        {
            if (Menu != null) Menu.Opened -= OnOpened;
            _shortcuts?.Dispose();
        }

        private void Update()
        {
            _receiver?.Poll(OnPacket);
            Menu.Tuning = _tuning.ToTuning();
            if (_shortcuts.Teleop.LeftHandMenuToggle.WasPressedThisFrame()) Menu.Toggle();
            if (!Menu.IsOpen) return;
            RefreshSlots();
            var stick = _shortcuts.Teleop.LeftHandMenuStick.ReadValue<Vector2>();
            Menu.Tick(stick.x, stick.y, Time.unscaledDeltaTime);
        }

        private void OnPacket(byte[] packet) => _panel.Apply(packet, Time.unscaledTimeAsDouble);

        private void RefreshSlots()
        {
            if (_robotPanelMenu.Refresh(Time.unscaledTimeAsDouble)) Menu.Refresh();
        }
    }
}
