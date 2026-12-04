using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// Quest: Staff help (ADR-0033). While In call, the Staff's Return Card sends the Payment
    /// Card to the Card Pocket; in the Editor and Development builds a dev key does the same
    /// locally, with no Staff Call. Both go through <see cref="StaffHelpRule"/>.
    /// </summary>
    public sealed class StaffHelpBehaviour : MonoBehaviour, IStaffHelpTarget
    {
        [Tooltip("The Quest's Staff Call. Unset: only the dev key works, with a warning.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("The Customer's Payment Card. Unset: Return Card does nothing, with a warning.")]
        [SerializeField] private PaymentCard _paymentCard;

        private Shortcuts _shortcuts;
        private StaffCallSession _session;

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            if (_call == null)
                Debug.LogWarning("StaffHelpBehaviour: Staff Call not wired; the Staff cannot "
                    + "return the Payment Card.", this);
            if (_paymentCard == null)
                Debug.LogWarning("StaffHelpBehaviour: Payment Card not wired; Return Card does "
                    + "nothing.", this);
        }

        private void OnEnable()
        {
            // Editor and Development builds only, so the dev key cannot fire during the demo.
            if (Debug.isDebugBuild) _shortcuts.Storefront.DevReturnCard.Enable();
        }

        private void OnDisable()
        {
            _shortcuts.Storefront.DevReturnCard.Disable();
            if (_session != null) _session.HelpRequested -= OnHelpRequested;
            _session = null;
        }

        private void OnDestroy() => _shortcuts.Dispose();

        private void Update()
        {
            // The session exists from StaffCallBehaviour.Start on, which may run after ours.
            if (_session == null && _call != null && _call.Session != null)
            {
                _session = _call.Session;
                _session.HelpRequested += OnHelpRequested;
            }
            if (_shortcuts.Storefront.DevReturnCard.WasPressedThisFrame())
                StaffHelpRule.Apply(StaffCallMessage.ReturnCard, this);
        }

        private void OnHelpRequested(StaffCallMessage request) =>
            StaffHelpRule.Apply(request, this);

        /// <inheritdoc />
        public void ReturnCardToPocket()
        {
            if (_paymentCard != null) _paymentCard.ReturnToPocket();
        }
    }
}
