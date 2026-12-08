using JewelryShop.Networking;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// The Music Player in the shop: a Controller select turns the music on or off, on this
    /// machine only. Needs an XRSimpleInteractable and a collider.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class MusicPlayer : MonoBehaviour
    {
        private XRSimpleInteractable _interactable;

        private void Awake() => _interactable = GetComponent<XRSimpleInteractable>();

        private void OnEnable() => _interactable.selectEntered.AddListener(OnSelected);

        private void OnDisable() => _interactable.selectEntered.RemoveListener(OnSelected);

        private void OnSelected(SelectEnterEventArgs args) => Toggle();

        /// <summary>Flip music on or off.</summary>
        public void Toggle() => MusicStore.SetOn(!MusicStore.IsOn);
    }
}
