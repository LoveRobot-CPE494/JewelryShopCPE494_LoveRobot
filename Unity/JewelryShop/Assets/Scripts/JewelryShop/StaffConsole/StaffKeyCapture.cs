using System;
using UnityEngine.InputSystem;

namespace JewelryShop.StaffConsole
{
    /// <summary>Waits for the next keyboard key and hands back its control path.</summary>
    internal sealed class StaffKeyCapture
    {
        private InputActionRebindingExtensions.RebindingOperation _operation;
        private string _path;

        /// <summary>True while a key is awaited.</summary>
        internal bool IsListening => _operation != null;

        /// <summary>
        /// Listens for a key to replace the binding at <paramref name="bindingIndex"/> of
        /// <paramref name="action"/>; <paramref name="onKey"/> gets the path. Nothing is applied
        /// here: the caller judges the key first. Escape never arrives, the menu owns it.
        /// </summary>
        internal void Start(InputAction action, int bindingIndex, Action<string> onKey)
        {
            Cancel();
            _path = null;
            _operation = action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsExcluding("<Keyboard>/escape")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .OnApplyBinding((operation, path) => _path = path)
                .OnComplete(operation =>
                {
                    Cancel();
                    onKey(_path);
                })
                .Start();
        }

        /// <summary>Stops listening; no key is reported.</summary>
        internal void Cancel()
        {
            var operation = _operation;
            _operation = null;
            operation?.Dispose();
        }
    }
}
