using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Storefront
{
    // The Trigger both grabs and clicks UI (ADR-0028, amended 2026-12-05), so a press made while a
    // Gem Model is aimed at or held is a pickup and never a click, until released (#355). XRI
    // blocks UI only once something is selected, a frame after the XR UI Input Module read it.
    /// <summary>Gates a ray's UI Press while a Gem Model is aimed at or held.</summary>
    public sealed class GemUiPressGate : IXRInputButtonReader
    {
        private static readonly List<IXRInteractable> s_targets = new List<IXRInteractable>();

        private readonly XRBaseInputInteractor _interactor;
        private readonly XRInputButtonReader _press;
        private bool _isPressTaken;

        private GemUiPressGate(NearFarInteractor ray)
        {
            _interactor = ray;
            _press = ray.uiPressInput;
        }

        /// <summary>Puts the gate on a ray's UI Press once; another bypass is kept, warned.</summary>
        public static void Install(XRBaseInputInteractor interactor)
        {
            if (!(interactor is NearFarInteractor ray)) return;
            var press = ray.uiPressInput;
            if (press.bypass is GemUiPressGate) return;
            if (press.bypass != null)
            {
                Debug.LogWarning("GemUiPressGate: UI Press already has a bypass; "
                    + "the Trigger may click UI behind a Gem Model.", ray);
                return;
            }
            press.bypass = new GemUiPressGate(ray);
        }

        // A Gem Model rules: the held one, else the first thing aimed at.
        private bool IsGemMode()
        {
            if (_interactor.hasSelection) return IsGem(_interactor.firstInteractableSelected);
            s_targets.Clear();
            _interactor.GetValidTargets(s_targets);
            // XRI makes no Gem Model a target while UI is nearer on the ray: UI keeps the press.
            return s_targets.Count > 0 && IsGem(s_targets[0]);
        }

        private static bool IsGem(object interactable) =>
            interactable is Component component && component.GetComponent<GemModel>() != null;

        // Outlives gem mode: the Order Tray can take the Gem Model with the Trigger still down.
        private bool IsBlocked()
        {
            if (IsGemMode())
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
