namespace JewelryShop.Core
{
    /// <summary>
    /// Remembers whether we switched something off, so we switch back on only what we switched
    /// off: a component already disabled for another reason stays disabled.
    /// </summary>
    public sealed class DisableLatch
    {
        private bool _didDisable;

        /// <summary>True when the caller should disable it now; false when it already is off.</summary>
        public bool ShouldDisable(bool isEnabled)
        {
            if (_didDisable || !isEnabled) return false;
            _didDisable = true;
            return true;
        }

        /// <summary>True once per disable: the caller should enable it again.</summary>
        public bool ShouldRestore()
        {
            if (!_didDisable) return false;
            _didDisable = false;
            return true;
        }
    }
}
