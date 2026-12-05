using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Staff Console (ADR-0033): while Serving, the Certificate key asks the Customer to show the
    /// held Gem's Certificate and plays Cheryll's "present" gesture; a second press hides it.
    /// Outside Serving the key does nothing and the Staff Call status line says why.
    /// </summary>
    public sealed class StaffCertificateHelp : MonoBehaviour
    {
        [Tooltip("The Staff Console's Staff Call.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("Cheryll's movement, which plays the present gesture. Unset: no gesture.")]
        [SerializeField] private StaffConsoleMovement _movement;

        private Shortcuts _shortcuts;

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            if (_call == null)
                Debug.LogWarning("StaffCertificateHelp: Staff Call not wired; the Certificate "
                    + "key does nothing.", this);
            if (_movement == null)
                Debug.LogWarning("StaffCertificateHelp: movement not wired; Cheryll plays no "
                    + "present gesture.", this);
        }

        private void OnEnable() => _shortcuts.Staff.Certificate.Enable();

        private void OnDisable() => _shortcuts.Staff.Certificate.Disable();

        private void OnDestroy() => _shortcuts.Dispose();

        private void Update()
        {
            if (_call == null || !_shortcuts.Staff.Certificate.WasPressedThisFrame()) return;
            if (_call.ShowCertificate() && _movement != null) _movement.PlayPresent();
        }
    }
}
