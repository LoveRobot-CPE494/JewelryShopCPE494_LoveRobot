using UnityEngine.InputSystem;

namespace JewelryShop.ShortcutConfig
{
    /// <summary>The name of a shortcut's key for on-screen hints.</summary>
    public static class ShortcutKeyName
    {
        /// <summary>
        /// The English key name of the first binding, such as "T". Read from the binding path:
        /// GetBindingDisplayString follows the keyboard layout and shows Thai on a Thai one.
        /// </summary>
        public static string EnglishKeyName(this InputAction action) =>
            InputControlPath.ToHumanReadableString(action.bindings[0].effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();
    }
}
