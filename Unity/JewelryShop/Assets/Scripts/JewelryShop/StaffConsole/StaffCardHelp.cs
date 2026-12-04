using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Staff Console (ADR-0033): while Serving, a target marker shows where the Customer's
    /// Payment Card lies whenever it is out of the Card Pocket, and the Return Card key sends it
    /// back. Outside Serving the key does nothing and the Staff Call status line says why.
    /// </summary>
    public sealed class StaffCardHelp : MonoBehaviour
    {
        [Tooltip("The Staff Console's Staff Call; its link carries the Customer's pose.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("Optional: the marker's shape and colour. Unset: target marker defaults.")]
        [SerializeField] private StaffTargetMarkerConfig _markerConfig;

        private Shortcuts _shortcuts;
        private StaffConsoleTargetMarker _marker;

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            if (_call == null)
                Debug.LogWarning("StaffCardHelp: Staff Call not wired; no card marker and Return "
                    + "Card does nothing.", this);
        }

        private void OnEnable() => _shortcuts.Staff.ReturnCard.Enable();

        private void OnDisable()
        {
            _shortcuts.Staff.ReturnCard.Disable();
            if (_marker != null) _marker.Hide();
        }

        private void OnDestroy()
        {
            _shortcuts.Dispose();
            if (_marker != null) Destroy(_marker.gameObject);
        }

        private void Update()
        {
            if (_call == null) return;
            if (_shortcuts.Staff.ReturnCard.WasPressedThisFrame()) _call.ReturnCard();
            var mailbox = _call.Link != null ? _call.Link.CustomerPose : null;
            var isServing = _call.Session != null && _call.Session.State == StaffCallState.Serving;
            if (isServing && mailbox != null && mailbox.IsAvailable && mailbox.Latest.IsCardOut)
            {
                var pose = mailbox.Latest;
                _marker ??= CreateMarker();
                _marker.Show(new Vector3(pose.CardX, pose.CardY, pose.CardZ));
            }
            else if (_marker != null) _marker.Hide();
        }

        private StaffConsoleTargetMarker CreateMarker() => _markerConfig != null
            ? StaffConsoleTargetMarker.Create(_markerConfig.Settings, _markerConfig.Color)
            : StaffConsoleTargetMarker.Create(TargetMarkerSettings.Defaults,
                StaffTargetMarkerConfig.DefaultColor);
    }
}
