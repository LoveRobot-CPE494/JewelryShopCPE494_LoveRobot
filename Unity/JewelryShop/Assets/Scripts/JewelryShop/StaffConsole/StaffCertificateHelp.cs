using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using JewelryShop.Storefront;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Requests the held Gem's Certificate and mirrors the card the Customer actually sees.
    /// </summary>
    public sealed class StaffCertificateHelp : MonoBehaviour
    {
        [Tooltip("The Staff Console's Staff Call.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("Cheryll's movement, used to locate her avatar.")]
        [SerializeField] private StaffConsoleMovement _movement;
        [SerializeField] private StaffCertificateConfig _config;

        private Shortcuts _shortcuts;
        private CertificateHologram _certificate;
        private Animator _presenter;
        private Transform _hand;
        private bool _previewing;

        private void Awake()
        {
            _shortcuts = StaffShortcuts.Create();
            if (_call == null)
                Debug.LogWarning("StaffCertificateHelp: Staff Call not wired; the Certificate "
                    + "key is available only for the offline preview.", this);
            if (_movement == null)
                Debug.LogWarning("StaffCertificateHelp: movement not wired; Cheryll plays no "
                    + "present gesture.", this);
            else if (_movement.TryGetComponent(out _presenter) && _presenter.isHuman)
                _hand = _presenter.GetBoneTransform(HumanBodyBones.RightHand);
        }

        private void OnEnable()
        {
            _shortcuts.Staff.Certificate.Enable();
            if (_call != null && _call.Link != null) _call.Link.CertificateReceived += ShowCertificate;
        }

        private void OnDisable()
        {
            _shortcuts.Staff.Certificate.Disable();
            if (_call != null && _call.Link != null) _call.Link.CertificateReceived -= ShowCertificate;
            HideCertificate();
        }

        private void OnDestroy()
        {
            _shortcuts.Dispose();
            if (_certificate != null) Destroy(_certificate.gameObject);
        }

        private void Update()
        {
            var state = _call?.Session?.State ?? StaffCallState.Idle;
            var canPreview = state == StaffCallState.Idle && _config != null && _config.DebugOfflinePreview;
            if (_certificate != null && _certificate.IsShown &&
                (_previewing ? !canPreview : state != StaffCallState.Serving || _call?.Link?.IsConnected != true))
                HideCertificate();

            if (!_shortcuts.Staff.Certificate.WasPressedThisFrame()) return;
            if (canPreview)
            {
                if (_previewing) HideCertificate();
                else if (_movement != null)
                {
                    _previewing = true;
                    ShowLocalCertificate(string.Empty);
                }
            }
            else _call?.ShowCertificate();
        }

        private void ShowCertificate(string text)
        {
            if (_call.Session?.State != StaffCallState.Serving || _movement == null) return;
            if (string.IsNullOrEmpty(text))
            {
                HideCertificate();
                return;
            }
            _previewing = false;
            ShowLocalCertificate(text);
            _call.SetCertificatePresented(true);
        }

        private void ShowLocalCertificate(string text)
        {
            _certificate ??= CertificateHologram.Create(1f);
            if (!_certificate.IsShown) _movement.PrepareCertificatePose();
            _certificate.Show(text, CertificateAnchor, _presenter);
        }

        private void HideCertificate()
        {
            _previewing = false;
            if (_certificate != null) _certificate.Hide();
            if (_call != null) _call.SetCertificatePresented(false);
        }

        private Vector3 CertificateAnchor() => _hand != null ? CertificateHologram.HandAnchor(_hand)
            : _movement.transform.position + _movement.transform.forward * 0.5f + Vector3.up * 1.2f;
    }
}
