using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace JewelryShop.Storefront
{
    /// <summary>Sits on a ray's UI Press reader: a press made while a Gem Model is aimed at or held
    /// is a pickup and never a click, until it is released (#355). XRI only blocks UI once something
    /// is selected, a frame after the XR UI Input Module has already read the press; any other press
    /// is the raw UI Press.</summary>
    public sealed class GemUiPressGate : IXRInputButtonReader
    {
        private readonly GemPickupInput _pickup;
        private readonly XRInputButtonReader _press;
        private bool _isPressTaken;

        public GemUiPressGate(GemPickupInput pickup, XRInputButtonReader press)
        {
            _pickup = pickup;
            _press = press;
        }

        // Outlives gem mode: the Order Tray can take the Gem Model with the Trigger still down.
        private bool IsBlocked()
        {
            if (_pickup.IsGemMode())
            {
                _isPressTaken = _press.ReadIsPerformed();
                return true;
            }
            // XRI does not poll while a Gem Model is held, so a new press also ends the old one.
            if (!_press.ReadIsPerformed() || _press.ReadWasPerformedThisFrame())
                _isPressTaken = false;
            return _isPressTaken;
        }

        public bool ReadIsPerformed() => !IsBlocked() && _press.ReadIsPerformed();

        public bool ReadWasPerformedThisFrame() =>
            !IsBlocked() && _press.ReadWasPerformedThisFrame();

        public bool ReadWasCompletedThisFrame() =>
            !IsBlocked() && _press.ReadWasCompletedThisFrame();

        public float ReadValue() => IsBlocked() ? 0f : _press.ReadValue();

        public bool TryReadValue(out float value)
        {
            if (!IsBlocked()) return _press.TryReadValue(out value);
            value = 0f;
            return true;
        }
    }
}
