using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Storefront
{
    /// <summary>A Gem Model keeps its first hand until release, and a physical Grip alone never
    /// takes it (#355). GemPickupInput is the main gate; this holds the line on the frame before
    /// it is installed.</summary>
    public sealed class GemSelectFilter : IXRSelectFilter
    {
        public bool canProcess => true;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            // XRI asks again every frame while held.
            if (interactor.IsSelecting(interactable)) return true;
            if (interactable.isSelected) return false;
            return !(interactor is XRBaseInputInteractor input
                && GemPickupInput.IsGripOnly(input));
        }
    }
}
