using System;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// Quest: Staff help (ADR-0033). While In call, the Staff's Return Card sends the Payment
    /// Card to the Card Pocket and Show Certificate floats the held Gem's Certificate at
    /// Cheryll's hand; in the Editor and Development builds dev keys do the same locally, with
    /// no Staff Call. All go through <see cref="StaffHelpRule"/>.
    /// </summary>
    public sealed class StaffHelpBehaviour : MonoBehaviour, IStaffHelpTarget
    {
        [Tooltip("The Quest's Staff Call. Unset: only the dev key works, with a warning.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("The Customer's Payment Card. Unset: Return Card does nothing, with a warning.")]
        [SerializeField] private PaymentCard _paymentCard;

        [Header("Certificate")]
        [Tooltip("Where the Certificate floats, e.g. Cheryll's hand bone. Unset: her hand on the "
            + "Quest copy, else a spot in front of her, else in front of the Customer.")]
        [SerializeField] private Transform _certificateAnchor;
        [Tooltip("Seconds the Certificate stays before it hides.")]
        [SerializeField, Min(0.1f)] private float _certificateSeconds = 10f;
        [Tooltip("Size of the Certificate hologram (1 = about 0.4 m wide).")]
        [SerializeField, Min(0.1f)] private float _certificateScale = 1f;

        private Shortcuts _shortcuts;
        private StaffCallSession _session;
        private CertificateHologram _hologram;
        private GemCatalogEntry _shownEntry;
        private bool _hasWarnedNoHand;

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
            if (!Debug.isDebugBuild) return;
            _shortcuts.Storefront.DevReturnCard.Enable();
            _shortcuts.Storefront.DevCertificate.Enable();
        }

        private void OnDisable()
        {
            _shortcuts.Storefront.DevReturnCard.Disable();
            _shortcuts.Storefront.DevCertificate.Disable();
            if (_session != null)
            {
                _session.HelpRequested -= OnHelpRequested;
                _session.StateChanged -= OnStateChanged;
            }
            _session = null;
            HideCertificate();
        }

        private void OnDestroy()
        {
            _shortcuts.Dispose();
            if (_hologram != null) Destroy(_hologram.gameObject);
        }

        private void Update()
        {
            // The session exists from StaffCallBehaviour.Start on, which may run after ours.
            if (_session == null && _call != null && _call.Session != null)
            {
                _session = _call.Session;
                _session.HelpRequested += OnHelpRequested;
                _session.StateChanged += OnStateChanged;
            }
            if (_shortcuts.Storefront.DevReturnCard.WasPressedThisFrame())
                StaffHelpRule.Apply(StaffCallMessage.ReturnCard, this);
            // The dev key shows the Certificate only: no Staff Call, so no reply and no gesture.
            if (_shortcuts.Storefront.DevCertificate.WasPressedThisFrame())
                StaffHelpRule.Apply(StaffCallMessage.ShowCertificate, this);
        }

        private void OnHelpRequested(StaffCallMessage request) =>
            StaffHelpRule.Apply(request, this, _session.ReplyCertificateNoGem);

        private void OnStateChanged(StaffCallState state)
        {
            if (state != StaffCallState.InCall) HideCertificate();
        }

        /// <inheritdoc />
        public void ReturnCardToPocket()
        {
            if (_paymentCard != null) _paymentCard.ReturnToPocket();
        }

        /// <inheritdoc />
        /// <remarks>A request while a Certificate shows hides it, unless the Customer now holds
        /// a different Gem, which replaces it. With none showing and no Gem held: false.
        /// </remarks>
        public bool ShowCertificate()
        {
            var entry = FindHeldEntry();
            var isShown = _hologram != null && _hologram.IsShown;
            if (isShown && (entry == null || entry == _shownEntry))
            {
                HideCertificate();
                return true;
            }
            if (entry == null) return false;
            _hologram ??= CertificateHologram.Create(_certificateScale);
            _shownEntry = entry;
            _hologram.Show(CertificateContent.Build(entry.Details, DateTime.Now).ToPlainText(),
                _certificateSeconds, Anchor);
            return true;
        }

        private void HideCertificate()
        {
            if (_hologram != null) _hologram.Hide();
            _shownEntry = null;
        }

        // Either hand: a Gem Model is held when any hand or ray has selected it.
        private static GemCatalogEntry FindHeldEntry()
        {
            foreach (var gem in FindObjectsByType<GemModel>(FindObjectsSortMode.None))
                if (gem.IsHeld && gem.Entry != null) return gem.Entry;
            return null;
        }

        // Followed every frame so the Certificate moves with her hand.
        private Vector3 Anchor()
        {
            if (_certificateAnchor != null) return _certificateAnchor.position;
            if (StaffAvatarSpot.Hand != null) return StaffAvatarSpot.Hand.position;
            if (!_hasWarnedNoHand)
                Debug.LogWarning("StaffHelpBehaviour: Staff Avatar hand not found and no "
                    + "Certificate anchor wired; the Certificate floats at a fallback spot.", this);
            _hasWarnedNoHand = true;
            var staff = StaffAvatarSpot.Root;
            if (staff != null)
                return staff.position + staff.forward * 0.5f
                    + Vector3.up * 1.2f;
            var head = Camera.main != null ? Camera.main.transform : null;
            return head != null
                ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized
                : Vector3.forward;
        }
    }
}
