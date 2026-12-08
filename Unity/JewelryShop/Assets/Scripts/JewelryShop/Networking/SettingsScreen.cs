using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.Networking
{
    /// <summary>
    /// The headset Settings screen (ADR-0023, ADR-0024): two address fields with a numeric
    /// keypad, the Automatic IP in LAN checkbox, one status line per link. Thin: the rules are
    /// <see cref="IpKeypad"/> and <see cref="SettingsScreenText"/> in Core. Buttons and the
    /// toggle are bound here by code. It owns a HostDiscovery (shared port) to know whether a
    /// beacon was found. Robot Status is received by the future Robot Panel owner, which calls
    /// <see cref="SetRobotPanel"/>; until then the Robot line honestly says "no".
    /// </summary>
    public sealed class SettingsScreen : MonoBehaviour
    {
        [SerializeField] private HostAddressConfig _config;
        [Tooltip("Its Facade gives the real Staff Link state.")]
        [SerializeField] private StaffLinkBehaviour _staffLink;
        [Header("Fields")]
        [SerializeField] private Button _hostFieldButton;
        [SerializeField] private TMP_Text _hostFieldText;
        [SerializeField] private Button _robotFieldButton;
        [SerializeField] private TMP_Text _robotFieldText;
        [SerializeField] private Toggle _automaticToggle;
        [Header("Keypad")]
        [Tooltip("Ten buttons, index = digit (0 to 9).")]
        [SerializeField] private Button[] _digitButtons = new Button[10];
        [SerializeField] private Button _dotButton;
        [SerializeField] private Button _backspaceButton;
        [SerializeField] private Button _clearButton;
        [SerializeField] private Button _okButton;
        [Header("Status")]
        [SerializeField] private TMP_Text _staffLine;
        [SerializeField] private TMP_Text _robotLine;
        [Tooltip("Rejected / saved message.")]
        [SerializeField] private TMP_Text _entryMessage;
        [SerializeField] private TMP_Text _firewallLine;
        [Header("Default IP and own IP")]
        [SerializeField] private Button _resetButton;
        [Tooltip("Shows \"This headset: x.x.x.x\".")]
        [SerializeField] private TMP_Text _ownAddressLine;

        private readonly IpKeypad _keypad = new IpKeypad();
        private HostDiscovery _discovery;
        private RobotPanel _robotPanel;
        private bool _editing;
        private string _message = "";
        // Enumerating network cards can hitch the frame, so the own IP is re-read slowly.
        private const double OwnAddressSeconds = 5.0;
        private double _nextOwnAddressAt;
        private string _ownAddress;

        /// <summary>Set by the Robot Panel owner; its status feeds the Robot line. Pass the
        /// same clock (Time.realtimeSinceStartupAsDouble) that feeds Apply.</summary>
        public void SetRobotPanel(RobotPanel panel) => _robotPanel = panel;

        private void Awake()
        {
            if (_config == null)
                Debug.LogWarning("SettingsScreen: Host Address Config not wired; ports in the "
                    + "firewall hint and the typed defaults are missing.", this);
            if (_staffLink == null)
                Debug.LogWarning("SettingsScreen: Staff Link not wired; the Staff Link line "
                    + "says not connected.", this);
            _discovery = new HostDiscovery(_config);
            _discovery.Refresh(Time.realtimeSinceStartupAsDouble);
            BindUi();
            SelectField(AddressField.Host);
            _editing = false;
        }

        private void OnDestroy() => _discovery?.Dispose();

        private void BindUi()
        {
            var missing = new List<string>();
            Bind(_hostFieldButton, "host field", () => SelectField(AddressField.Host), missing);
            Bind(_robotFieldButton, "robot field", () => SelectField(AddressField.Robot), missing);
            Bind(_dotButton, "dot", () => PressKey('.'), missing);
            Bind(_backspaceButton, "backspace", Backspace, missing);
            Bind(_clearButton, "clear", Clear, missing);
            Bind(_okButton, "ok", Commit, missing);
            Bind(_resetButton, "reset button", ResetToDefaultIp, missing);
            for (var i = 0; i < 10; i++)
            {
                var digit = (char)('0' + i);
                var button = _digitButtons != null && i < _digitButtons.Length
                    ? _digitButtons[i] : null;
                Bind(button, "digit " + i, () => PressKey(digit), missing);
            }
            if (_hostFieldText == null) missing.Add("host field text");
            if (_robotFieldText == null) missing.Add("robot field text");
            if (_staffLine == null) missing.Add("staff line");
            if (_robotLine == null) missing.Add("robot line");
            if (_entryMessage == null) missing.Add("entry message");
            if (_firewallLine == null) missing.Add("firewall line");
            if (_ownAddressLine == null) missing.Add("own address line");
            if (_automaticToggle == null) missing.Add("automatic toggle");
            else
            {
                _automaticToggle.SetIsOnWithoutNotify(HostAddressStore.Automatic);
                _automaticToggle.onValueChanged.AddListener(SetAutomatic);
            }
            if (missing.Count > 0)
                Debug.LogWarning("SettingsScreen: unwired: " + string.Join(", ", missing)
                    + ". The rest works.", this);
        }

        private static void Bind(Button button, string name, UnityEngine.Events.UnityAction action,
            List<string> missing)
        {
            if (button == null) missing.Add(name);
            else button.onClick.AddListener(action);
        }

        /// <summary>Starts editing a field from its saved value.</summary>
        public void SelectField(AddressField field)
        {
            var current = field == AddressField.Host
                ? HostAddressStore.Typed(_config) : HostAddressStore.TypedRobot(_config);
            _keypad.Select(field, current);
            _editing = true;
            _message = "";
        }

        /// <summary>Keypad: a digit or dot.</summary>
        public void PressKey(char c)
        {
            _editing = true;
            _keypad.Press(c);
        }

        /// <summary>Keypad: backspace.</summary>
        public void Backspace()
        {
            _editing = true;
            _keypad.Backspace();
        }

        /// <summary>Keypad: clear.</summary>
        public void Clear()
        {
            _editing = true;
            _keypad.Clear();
        }

        /// <summary>Keypad: OK. Saves a valid IPv4 to the field; else shows the rejection.</summary>
        public void Commit()
        {
            var saved = _keypad.TryCommit(out var address)
                && (_keypad.Field == AddressField.Host
                    ? HostAddressStore.TrySetTyped(address)
                    : HostAddressStore.TrySetTypedRobot(address));
            _message = SettingsScreenText.EntryMessage(_keypad.Field, saved);
            if (!saved) return;
            _editing = false;
            _discovery.Refresh(Time.realtimeSinceStartupAsDouble);
        }

        /// <summary>Reset to Default IP: saves both config defaults and ends a keypad edit.</summary>
        public void ResetToDefaultIp()
        {
            HostAddressStore.ResetToDefaults(_config);
            _editing = false;
            _message = _config == null ? "" : SettingsScreenText.ResetMessage;
            _discovery.Refresh(Time.realtimeSinceStartupAsDouble);
        }

        /// <summary>Checkbox: saves the Automatic IP in LAN flag.</summary>
        public void SetAutomatic(bool on)
        {
            HostAddressStore.SetAutomatic(on);
            _discovery.Refresh(Time.realtimeSinceStartupAsDouble);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartupAsDouble >= _nextOwnAddressAt)
            {
                _nextOwnAddressAt = Time.realtimeSinceStartupAsDouble + OwnAddressSeconds;
                _ownAddress = LocalAddressReader.Pick();
            }
            Show(_ownAddressLine, SettingsScreenText.OwnAddressLine(_ownAddress));
            var now = Time.realtimeSinceStartupAsDouble;
            _discovery.Tick(now);
            var staff = _staffLink != null && _staffLink.Facade != null
                && _staffLink.Facade.IsConnected;
            var robot = _robotPanel != null && _robotPanel.View(now).LinkAlive;
            Show(_staffLine, SettingsScreenText.StaffLine(staff, _discovery.HostState));
            Show(_robotLine, SettingsScreenText.RobotLine(robot, _discovery.RobotState));
            Show(_entryMessage, _message);
            Show(_firewallLine, _config == null ? "" : SettingsScreenText.FirewallHint(staff,
                robot, _config.StaffLinkPort, _config.TeleopPort, _config.RobotStatusPort,
                _config.DiscoveryPort));
            ShowField(_hostFieldText, AddressField.Host, _discovery.HostAddress);
            ShowField(_robotFieldText, AddressField.Robot, _discovery.RobotAddress);
        }

        // Not editing: the address in force, so Automatic shows the beacon's address.
        private void ShowField(TMP_Text text, AddressField field, string inForce) =>
            Show(text, _editing && _keypad.Field == field ? _keypad.Text + "_" : inForce);

        private static void Show(TMP_Text text, string value)
        {
            value = value ?? "";
            if (text != null && text.text != value) text.text = value;
        }
    }
}
