using System.Linq;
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
            EnglishKeyName(action.bindings[0].effectivePath);

        /// <summary>The English key name of the first binding in <paramref name="controlScheme"/>,
        /// such as "Keyboard&amp;Mouse" or "XR"; null when the action has none there.</summary>
        public static string EnglishKeyName(this InputAction action, string controlScheme)
        {
            foreach (var binding in action.bindings)
                if (binding.groups != null && binding.groups.Split(';').Contains(controlScheme))
                    return EnglishKeyName(binding.effectivePath);
            return null;
        }

        /// <summary>The English key name of a control path, such as "W" for
        /// "&lt;Keyboard&gt;/w"; the Quest face buttons read as their printed letter.</summary>
        public static string EnglishKeyName(string path) => path switch
        {
            "<XRController>{RightHand}/primaryButton" => "A",
            "<XRController>{RightHand}/secondaryButton" => "B",
            "<XRController>{LeftHand}/primaryButton" => "X",
            "<XRController>{LeftHand}/secondaryButton" => "Y",
            _ => InputControlPath.ToHumanReadableString(path,
                InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant()
        };
    }
}
