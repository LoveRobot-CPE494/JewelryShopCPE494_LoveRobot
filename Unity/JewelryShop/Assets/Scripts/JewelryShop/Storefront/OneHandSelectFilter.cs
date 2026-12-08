using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Storefront
{
    /// <summary>A handheld stays with the first Controller that holds it until release: the other
    /// hand cannot take it (ADR-0044).</summary>
    public sealed class OneHandSelectFilter : IXRSelectFilter
    {
        public bool canProcess => true;

        // XRI asks again every frame while held.
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) =>
            interactor.IsSelecting(interactable) || !interactable.isSelected;
    }
}
