namespace JewelryShop.Core
{
    /// <summary>
    /// Which Staff Console panels the Staff sees (spec 022). The Staff chooses with keys; the
    /// Header also shows when a Staff Link that was up is lost (X hides it again until the next
    /// loss), and the Call Panel while a Staff Call is Incoming. Otherwise keys and Tab change
    /// and read only the chosen state, so a panel that shows on its own is hidden again when its
    /// reason ends, unless the Staff chose it. Everything is chosen to be shown at start; nothing
    /// is saved.
    /// </summary>
    public sealed class ConsolePanelVisibility
    {
        private bool _isOrderPanelChosen = true;
        private bool _isHeaderChosen = true;
        private bool _isOperatorPanelChosen = true;
        private bool _isCallPanelChosen = true;
        private bool _hasLinkBeenUp;
        private bool _isLinkLost;
        private bool _isLossShowing;
        private bool _isIncoming;

        /// <summary>Whether the Order Panel shows.</summary>
        public bool IsOrderPanelVisible => _isOrderPanelChosen;

        /// <summary>
        /// Whether the Header shows: chosen, or the Staff Link is lost and X has not hidden it.
        /// </summary>
        public bool IsHeaderVisible => _isHeaderChosen || _isLossShowing;

        /// <summary>Whether the Operator Panel shows.</summary>
        public bool IsOperatorPanelVisible => _isOperatorPanelChosen;

        /// <summary>Whether the Call Panel shows: chosen, or a Staff Call is Incoming.</summary>
        public bool IsCallPanelVisible => _isCallPanelChosen || _isIncoming;

        /// <summary>The Tab hint shows exactly when all three Console Panels are hidden.</summary>
        public bool IsTabHintVisible =>
            !_isOrderPanelChosen && !_isHeaderChosen && !_isOperatorPanelChosen;

        /// <summary>The Preview Caption shows unless the Tab hint does.</summary>
        public bool IsPreviewCaptionVisible => !IsTabHintVisible;

        /// <summary>Z: choose the Order Panel hidden or shown.</summary>
        public void ToggleOrderPanel() => _isOrderPanelChosen = !_isOrderPanelChosen;

        /// <summary>X: hide the Header if it shows, for any reason; else choose it shown.</summary>
        public void ToggleHeader()
        {
            if (IsHeaderVisible) _isHeaderChosen = _isLossShowing = false;
            else _isHeaderChosen = true;
        }

        /// <summary>C: choose the Operator Panel hidden or shown.</summary>
        public void ToggleOperatorPanel() => _isOperatorPanelChosen = !_isOperatorPanelChosen;

        /// <summary>
        /// Tab: hide every panel, Call Panel included, if any is chosen to be shown; else show all.
        /// </summary>
        public void ToggleAll()
        {
            var isAnyChosen = _isOrderPanelChosen || _isHeaderChosen || _isOperatorPanelChosen
                || _isCallPanelChosen;
            _isOrderPanelChosen = _isHeaderChosen = _isOperatorPanelChosen
                = _isCallPanelChosen = !isAnyChosen;
        }

        /// <summary>
        /// The Staff Link state; a drop counts as lost only once it has been up, and each new loss
        /// shows the Header again.
        /// </summary>
        public void SetLinkConnected(bool isConnected)
        {
            if (isConnected) _hasLinkBeenUp = true;
            var isLost = _hasLinkBeenUp && !isConnected;
            if (isLost != _isLinkLost) _isLossShowing = isLost;
            _isLinkLost = isLost;
        }

        /// <summary>Whether a Staff Call is Incoming now.</summary>
        public void SetIncoming(bool isIncoming) => _isIncoming = isIncoming;

        /// <summary>The Operator Panel's key list; each key is its English binding name.</summary>
        public static string KeyListText(
            string orderPanelKey, string headerKey, string operatorPanelKey, string allKey) =>
            $"{orderPanelKey}  Order Panel   \u00B7   {headerKey}  Header   \u00B7   "
            + $"{operatorPanelKey}  Operator Panel   \u00B7   {allKey}  All panels";

        /// <summary>The hint shown while every Console Panel is hidden.</summary>
        public static string TabHintText(string allKey) => $"{allKey}  Show panels";
    }
}
