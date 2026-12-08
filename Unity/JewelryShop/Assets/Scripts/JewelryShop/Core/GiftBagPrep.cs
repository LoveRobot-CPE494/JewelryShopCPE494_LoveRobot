using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>Where the virtual Gift Bag stands during a Checkout.</summary>
    public enum GiftBagState { Hidden, Preparing, ReadyToFill }

    /// <summary>Opens, hides or readies the Gift Bag as the Checkout changes state.</summary>
    public class GiftBagPrep
    {
        private readonly CheckoutFlow _flow;
        private CheckoutState _lastState;
        private IReadOnlyList<OrderLine> _fillLines = Array.Empty<OrderLine>();

        /// <summary>Follows <paramref name="flow"/> until <see cref="Detach"/>.</summary>
        public GiftBagPrep(CheckoutFlow flow)
        {
            _flow = flow;
            _lastState = flow.State;
            _flow.Changed += OnFlowChanged;
            _flow.Approved += OnApproved;
        }

        /// <summary>Hidden, preparing in Processing, or open and ready after Approved.</summary>
        public GiftBagState State { get; private set; }

        /// <summary>How many bags have been opened; a new value means a fresh bag.</summary>
        public int OpenedCount { get; private set; }

        /// <summary>The sold Order lines, repeats kept; empty before Approved.</summary>
        public IReadOnlyList<OrderLine> FillLines => _fillLines;

        /// <summary>Raised when State changes.</summary>
        public event Action Changed;

        /// <summary>Stop listening to the Checkout.</summary>
        public void Detach()
        {
            _flow.Changed -= OnFlowChanged;
            _flow.Approved -= OnApproved;
        }

        private void OnFlowChanged()
        {
            var now = _flow.State;
            if (now == _lastState) return;
            _lastState = now;
            if (now == CheckoutState.Processing)
            {
                OpenedCount++;
                _fillLines = Array.Empty<OrderLine>();
                Set(GiftBagState.Preparing);
            }
            else if (now == CheckoutState.Declined) Set(GiftBagState.Hidden);
        }

        private void OnApproved(IReadOnlyList<OrderLine> sold)
        {
            _fillLines = new List<OrderLine>(sold);
            Set(GiftBagState.ReadyToFill);
        }

        private void Set(GiftBagState state)
        {
            State = state;
            Changed?.Invoke();
        }
    }
}
