namespace JewelryShop.Core
{
    /// <summary>Decides when the Storefront asks the Teleop Bridge to refill the Gem Tray:
    /// once per app run, when the first Robot Status arrives, and never again (a refusal is
    /// only logged). Off by default.</summary>
    public sealed class RefillOnce
    {
        private readonly bool _enabled;
        private bool _done;

        public RefillOnce(bool enabled) { _enabled = enabled; }

        /// <summary>True exactly once: the first time it is asked after a status arrived.</summary>
        public bool ShouldSend(bool statusArrived)
        {
            if (!_enabled || _done || !statusArrived) return false;
            _done = true;
            return true;
        }
    }
}
