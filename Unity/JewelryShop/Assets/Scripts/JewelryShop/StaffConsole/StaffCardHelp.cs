using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Staff Console (ADR-0033): while Serving, a replica of the Customer's Payment Card, a
    /// target ring and a label naming the Return Card key show where it lies whenever it is
    /// out of the Card Pocket, and the Return Card key sends it back. Outside Serving the key
    /// does nothing and the Staff Call status line says why.
    /// </summary>
    public sealed class StaffCardHelp : MonoBehaviour
    {
        [Tooltip("The Staff Console's Staff Call; its link carries the Customer's pose.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("Optional: the marker's shape and colour. Unset: target marker defaults.")]
        [SerializeField] private StaffTargetMarkerConfig _markerConfig;
        [Tooltip("The Payment Card's material (Assets/Materials/PaymentCard.mat) for the replica. "
            + "Unset: a plain grey card.")]
        [SerializeField] private Material _cardMaterial;
        [Tooltip("The Staff Camera the card label faces. Unset: the MainCamera-tagged camera.")]
        [SerializeField] private Transform _staffCamera;

        private Shortcuts _shortcuts;
        private StaffConsoleTargetMarker _marker;
        private StaffCardView _view;

        private void Awake()
        {
            _shortcuts = StaffShortcuts.Create();
            if (_call == null)
                Debug.LogWarning("StaffCardHelp: Staff Call not wired; no card marker and Return "
                    + "Card does nothing.", this);
            if (_cardMaterial == null)
                Debug.LogWarning("StaffCardHelp: Payment Card material not wired; the card "
                    + "replica is a plain grey box.", this);
        }

        private void OnEnable() => _shortcuts.Staff.ReturnCard.Enable();

        private void OnDisable()
        {
            _shortcuts.Staff.ReturnCard.Disable();
            if (_marker != null) _marker.Hide();
            if (_view != null) _view.Hide();
        }

        private void OnDestroy()
        {
            _shortcuts.Dispose();
            if (_marker != null) Destroy(_marker.gameObject);
            if (_view != null) Destroy(_view.gameObject);
        }

        private void Update()
        {
            if (_call == null) return;
            if (_shortcuts.Staff.ReturnCard.WasPressedThisFrame()) _call.ReturnCard();
            var mailbox = _call.Link != null ? _call.Link.CustomerPose : null;
            var isServing = _call.Session != null && _call.Session.State == StaffCallState.Serving;
            var isPoseAvailable = mailbox != null && mailbox.IsAvailable;
            if (StaffCardHint.IsShown(isServing, isPoseAvailable,
                    isPoseAvailable && mailbox.Latest.IsCardOut))
            {
                var pose = mailbox.Latest;
                var position = new Vector3(pose.CardX, pose.CardY, pose.CardZ);
                _marker ??= CreateMarker();
                _marker.Show(position);
                _view ??= StaffCardView.Create(_cardMaterial, StaffCardHint.Label(
                    _shortcuts.Staff.ReturnCard.GetBindingDisplayString()));
                // Read each time: the Staff may rebind the key while the card lies there.
                _view.Label.text = StaffCardHint.Label(
                    _shortcuts.Staff.ReturnCard.GetBindingDisplayString());
                _view.FacingCamera = _staffCamera;
                _view.Show(position, new Quaternion(pose.CardRotX, pose.CardRotY, pose.CardRotZ,
                    pose.CardRotW));
            }
            else
            {
                if (_marker != null) _marker.Hide();
                if (_view != null) _view.Hide();
            }
        }

        private StaffConsoleTargetMarker CreateMarker() => _markerConfig != null
            ? StaffConsoleTargetMarker.Create(_markerConfig.Settings, _markerConfig.Color)
            : StaffConsoleTargetMarker.Create(TargetMarkerSettings.Defaults,
                StaffTargetMarkerConfig.DefaultColor);
    }
}
