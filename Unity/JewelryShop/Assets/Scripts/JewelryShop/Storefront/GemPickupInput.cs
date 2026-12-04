using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using PhysicalController = UnityEngine.InputSystem.XR.XRController;

namespace JewelryShop.Storefront
{
    /// <summary>Sits on an Interactor's Select reader so a Gem Model is picked up with the index
    /// Trigger (#355) while everything else keeps the Select action (Grip). Aimed at or holding a
    /// Gem Model, it answers from Trigger, a Simulator Grip or a hand pinch and ignores a physical
    /// Grip; any other target gets the raw Select. On a ray it also installs GemUiPressGate.
    /// GemModel installs it on first hover.</summary>
    public sealed class GemPickupInput : IXRInputButtonReader
    {
        private static readonly List<IXRInteractable> s_targets = new List<IXRInteractable>();

        private readonly XRBaseInputInteractor _interactor;
        private readonly XRInputButtonReader _select;
        private int _frame = -1;
        private bool _wasHeld;
        private bool _isHeld;
        private bool _wasPerformed;
        private bool _wasCompleted;

        private GemPickupInput(XRBaseInputInteractor interactor)
        {
            _interactor = interactor;
            _select = interactor.selectInput;
        }

        /// <summary>Puts the reader on this Interactor's Select input; once is enough. Another
        /// bypass already there is left alone, with a warning.</summary>
        public static void Install(XRBaseInputInteractor interactor)
        {
            var select = interactor.selectInput;
            if (select.bypass is GemPickupInput) return;
            if (select.bypass != null)
            {
                Debug.LogWarning(
                    "GemPickupInput: Select input already has a bypass; Gem Models keep Grip here.",
                    interactor);
                return;
            }
            var pickup = new GemPickupInput(interactor);
            select.bypass = pickup;
            if (!(interactor is NearFarInteractor farRay)) return;
            if (farRay.uiPressInput.bypass != null)
                Debug.LogWarning("GemPickupInput: UI Press already has a bypass; "
                    + "the Trigger may click UI behind a Gem Model.", interactor);
            else
                farRay.uiPressInput.bypass = new GemUiPressGate(pickup, farRay.uiPressInput);
        }

        /// <summary>A Gem Model is picked up by a Trigger, a Simulator Grip or a hand pinch; a
        /// physical Grip does not count.</summary>
        public static bool IsPickupHeld(XRBaseInputInteractor interactor) =>
            interactor.activateInput.ReadIsPerformed()
            || IsSelectHeld(interactor, physicalGrip: false);

        /// <summary>The physical Quest Grip is down and nothing that may pick up a Gem Model
        /// is.</summary>
        public static bool IsGripOnly(XRBaseInputInteractor interactor) =>
            IsSelectHeld(interactor, physicalGrip: true) && !IsPickupHeld(interactor);

        // Asks the bound controls, not the action: a Grip and a pinch share one action.
        // shortcut: the "GripButton" usage is named here, not read from the Shortcut Config; the
        // Select binding owns which button it is; this only tells a Quest Grip from the rest.
        private static bool IsSelectHeld(XRBaseInputInteractor interactor, bool physicalGrip)
        {
            var reader = interactor.selectInput;
            var action = reader.inputSourceMode == XRInputButtonReader.InputSourceMode.InputAction
                ? reader.inputActionPerformed
                : reader.inputSourceMode == XRInputButtonReader.InputSourceMode.InputActionReference
                    ? reader.inputActionReferencePerformed?.action
                    : null;
            if (action == null) return false;
            foreach (var control in action.controls)
                if (control is ButtonControl button && button.isPressed
                    && IsPhysicalGrip(control) == physicalGrip)
                    return true;
            return false;
        }

        private static bool IsPhysicalGrip(InputControl control)
        {
            if (!(control.device is PhysicalController) || control.device is XRSimulatedController)
                return false;
            foreach (var usage in control.usages)
                if (usage == "GripButton") return true;
            return false;
        }

        /// <summary>Whether a Gem Model rules: the held one, else the first thing aimed at.
        /// </summary>
        internal bool IsGemMode()
        {
            if (_interactor.hasSelection) return IsGem(_interactor.firstInteractableSelected);
            s_targets.Clear();
            _interactor.GetValidTargets(s_targets);
            // XRI makes no Gem Model a target while UI is nearer on the ray: UI keeps the press.
            return s_targets.Count > 0 && IsGem(s_targets[0]);
        }

        private static bool IsGem(object interactable) =>
            interactable is Component component && component.GetComponent<GemModel>() != null;

        // Edges come from our own previous frame, kept whatever the mode, so a Trigger already
        // down when the ray sweeps onto a Gem Model is not a new press.
        private void Refresh()
        {
            if (_frame == Time.frameCount) return;
            var wasSkipped = _frame >= 0 && Time.frameCount - _frame > 1;
            _frame = Time.frameCount;
            _isHeld = IsPickupHeld(_interactor);
            if (wasSkipped) _wasHeld = _isHeld; // not polled: a held Trigger is no new press
            _wasPerformed = _isHeld && !_wasHeld;
            _wasCompleted = !_isHeld && _wasHeld;
            _wasHeld = _isHeld;
        }

        public bool ReadIsPerformed()
        {
            Refresh();
            return IsGemMode() ? _isHeld : _select.ReadIsPerformed();
        }

        public bool ReadWasPerformedThisFrame()
        {
            Refresh();
            return IsGemMode() ? _wasPerformed : _select.ReadWasPerformedThisFrame();
        }

        public bool ReadWasCompletedThisFrame()
        {
            Refresh();
            return IsGemMode() ? _wasCompleted : _select.ReadWasCompletedThisFrame();
        }

        public float ReadValue()
        {
            Refresh();
            return IsGemMode() ? (_isHeld ? 1f : 0f) : _select.ReadValue();
        }

        public bool TryReadValue(out float value)
        {
            Refresh();
            if (!IsGemMode()) return _select.TryReadValue(out value);
            value = _isHeld ? 1f : 0f;
            return true;
        }
    }
}
