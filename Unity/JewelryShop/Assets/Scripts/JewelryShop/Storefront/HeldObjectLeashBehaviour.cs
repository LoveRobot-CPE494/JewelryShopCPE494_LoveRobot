using JewelryShop.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Storefront
{
    /// <summary>Snaps the held object back to its stuck-away Controller (#377).</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class HeldObjectLeashBehaviour : MonoBehaviour
    {
        [Tooltip("Farther than Distance M (m) from the Controller for Stuck Seconds snaps the "
            + "held object back. Distance 0 or less: off; Stuck Seconds 0 or less: at once.")]
        [SerializeField]
        private HeldObjectLeashSettings _settings = HeldObjectLeashSettings.Defaults;

        private XRGrabInteractable _grab;
        private Rigidbody _body;
        private float _secondsBeyond;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _body = GetComponent<Rigidbody>();
        }

        private void Update()
        {
            if (!_grab.isSelected)
            {
                _secondsBeyond = 0f;
                return;
            }
            var controllerPosition = _grab.firstInteractorSelecting.transform.position;
            var distanceM = Vector3.Distance(transform.position, controllerPosition);
            var step = HeldObjectLeash.Next(distanceM, _secondsBeyond, Time.deltaTime, _settings);
            _secondsBeyond = step.SecondsBeyond;
            if (step.IsSnapDue) SnapTo(controllerPosition);
        }

        private void SnapTo(Vector3 controllerPosition)
        {
            transform.position = controllerPosition;
            if (_body == null) return;
            _body.position = controllerPosition;
            _body.linearVelocity = Vector3.zero;
        }
    }
}
