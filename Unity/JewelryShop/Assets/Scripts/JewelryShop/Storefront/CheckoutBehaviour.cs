using System.Collections.Generic;
using JewelryShop.Core;
using JewelryShop.Networking;
using TMPro;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Composition root of the Checkout (ADR-0008): builds the CheckoutFlow for the
    /// Order Tray's Order, wires the tap zone and the Card Terminal screen to it, and feeds
    /// it time. With a Host Address Config and a Robot Address, Orders go to the Teleop Bridge
    /// (ADR-0045) and it listens for Robot Status; otherwise the local stand-in answers.</summary>
    public class CheckoutBehaviour : MonoBehaviour, IOrderSubmitter
    {
        [SerializeField] private OrderTray _tray;
        [SerializeField] private CardTerminalZone _tapZone;
        [SerializeField] private TMP_Text _screen;
        [Tooltip("Optional: spinner, Approved animation, beep and haptic.")]
        [SerializeField] private CheckoutFeedback _feedback;
        [Tooltip("Optional: the Receipt slip that slides out on Approved.")]
        [SerializeField] private ReceiptSlip _receipt;
        [Tooltip("Optional: the Payment Card that flies back to the Card Pocket on Approved.")]
        [SerializeField] private PaymentCard _card;
        [Tooltip("Optional: the virtual Gift Bag that opens while Processing.")]
        [SerializeField] private GiftBagView _giftBag;
        [Tooltip("Least seconds Processing… shows, even when the reply is instant.")]
        [SerializeField] private float _minProcessingSeconds = 1.5f;
        [Tooltip("Seconds Approved ✓ shows before the screen goes idle.")]
        [SerializeField] private float _approvedSeconds = 2f;

        [Tooltip("Seconds the empty-Order hint and Declined show.")]
        [SerializeField] private float _noticeSeconds = 2f;
        [Tooltip("Stand-in submitter declines every Order (to try the Declined path). "
            + "Changeable in play.")]
        [SerializeField] private bool _declineOrders;

        [Tooltip("Ports and Robot Address. Empty = the local stand-in answers every Order, "
            + "with a warning.")]
        [SerializeField] private HostAddressConfig _hostAddressConfig;
        [Tooltip("The scene's Stock Counts owner; Robot Status holes feed it and Orders pick "
            + "holes from it.")]
        [SerializeField] private StockCountsBehaviour _stockCounts;
        [Tooltip("Use Local Stand-in: answer every Order locally, even with a Host Address "
            + "Config (no Bridge needed).")]
        [SerializeField] private bool _isLocalStandIn;

        private CheckoutFlow _flow;
        private GiftBagPrep _giftBagPrep;
        private RobotBridgeLink _bridge;
        private readonly LocalOrderSubmitter _local = new LocalOrderSubmitter();

        // The stand-in only when no config is wired or the toggle is on. With no Robot Address
        // the Bridge path drops the sends and declines at the timeout: never Approve with no robot.
        void IOrderSubmitter.Submit(Order order, System.Action<SubmitReply> onReply)
        {
            IOrderSubmitter chosen = _bridge == null || _isLocalStandIn ? _local : _bridge.Orders;
            chosen.Submit(order, onReply);
        }

        private List<int> PickHoles(Order order) =>
            _stockCounts != null && _tray != null
            && _stockCounts.StockCounts.TryOrderHoles(order, _tray.TrayHolesOf, out var ids)
                ? ids : null;

        private void OnEnable()
        {
            if (_tray == null || _tapZone == null || _screen == null)
            {
                Debug.LogWarning("CheckoutBehaviour: tray, tap zone or screen is unwired; "
                    + "Checkout is off.", this);
                return;
            }
            StartBridge();
            _flow = new CheckoutFlow(_tray.Order, this, _tray.CheckoutSucceeded,
                _minProcessingSeconds, _approvedSeconds, _noticeSeconds);
            _flow.Changed += ShowScreen;
            _flow.Approved += OnApproved;
            _tapZone.Tapped += _flow.Tap;
            _giftBagPrep = new GiftBagPrep(_flow);
            if (_giftBag != null) _giftBag.Bind(_giftBagPrep);
            else Debug.LogWarning("CheckoutBehaviour: Gift Bag view not wired; no bag shows.",
                this);
            ShowScreen();
        }

        private void StartBridge()
        {
            if (_hostAddressConfig == null)
            {
                Debug.LogWarning("CheckoutBehaviour: Host Address Config not wired; Orders use "
                    + "the local stand-in and Robot Status is not heard.", this);
                return;
            }
            if (_stockCounts == null)
                Debug.LogWarning("CheckoutBehaviour: Stock Counts not wired; Orders cannot pick "
                    + "Tray Holes and will be declined.", this);
            _bridge = new RobotBridgeLink(_hostAddressConfig,
                _stockCounts != null ? _stockCounts.StockCounts : null, PickHoles);
        }

        private void OnDisable()
        {
            _bridge?.Dispose();
            _bridge = null;
            if (_flow == null) return;
            _flow.Changed -= ShowScreen;
            _flow.Approved -= OnApproved;
            _tapZone.Tapped -= _flow.Tap;
            _giftBagPrep.Detach();
            if (_giftBag != null) _giftBag.Bind(null);
            _giftBagPrep = null;
            _flow.Detach();
            _flow = null;
        }

        private void Update()
        {
            _local.Decline = _declineOrders;
            _bridge?.Tick(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime);
            _flow?.Tick(Time.deltaTime);
        }

        private void OnApproved(IReadOnlyList<OrderLine> sold)
        {
            if (_feedback != null) _feedback.PlayApproved();
            if (_receipt != null) _receipt.Show(ReceiptText.Build(sold, _tray.NameOf));
            if (_card != null) _card.ReturnToPocket();
        }

        private void ShowScreen()
        {
            _screen.text = _flow.ScreenText;
            if (_feedback != null) _feedback.StateChanged(_flow.State);
            // The next Checkout begins.
            if (_receipt != null && _flow.State == CheckoutState.Processing) _receipt.Hide();
        }
    }
}
