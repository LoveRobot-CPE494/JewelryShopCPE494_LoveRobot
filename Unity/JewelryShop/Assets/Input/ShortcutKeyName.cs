using System.Collections.Generic;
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

        /// <summary>The English names of every binding in <paramref name="controlScheme"/>, in
        /// order; a composite shows as its name, such as "WASD".</summary>
        public static string[] EnglishKeyNames(this InputAction action, string controlScheme)
        {
            var names = new List<string>();
            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isPartOfComposite) continue;
                // A composite has no group of its own; its first part's decides.
                var groups = binding.isComposite && i + 1 < bindings.Count
                    ? bindings[i + 1].groups : binding.groups;
                if (groups == null || !groups.Split(';').Contains(controlScheme)) continue;
                names.Add(binding.isComposite
                    ? binding.name : EnglishKeyName(binding.effectivePath));
            }
            return names.ToArray();
        }

        // The Quest face buttons are named by their printed letter, not by the XR usage.
        private static string EnglishKeyName(string path) => path switch
        {
            "<XRController>{RightHand}/primaryButton" => "A",
            "<XRController>{RightHand}/secondaryButton" => "B",
            "<XRController>{LeftHand}/primaryButton" => "X",
            "<XRController>{LeftHand}/secondaryButton" => "Y",
            // "Right Button" alone does not say it is the mouse.
            _ when path.StartsWith("<Mouse>/") => "MOUSE " + InputControlPath.ToHumanReadableString(
                path, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant(),
            _ => InputControlPath.ToHumanReadableString(path,
                InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant()
        };
    }
}
