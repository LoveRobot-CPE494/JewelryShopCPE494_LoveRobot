using JewelryShop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Storefront
{
    /// <summary>The paper Receipt (#91, #550): after an Approved Checkout it slides out of the Card
    /// Terminal's slot and waits there until the Customer pulls it. A pulled Receipt is held like
    /// paper and disappears when let go (until the Receipt Pocket, 044-03). CheckoutBehaviour
    /// drives it. Put this on the paper object: a Rigidbody, a BoxCollider and an
    /// XRGrabInteractable. Its scene position is where it hides inside the terminal; it slides by
    /// <c>_slideOffset</c> (local) from there. The paper hangs down from its pivot (the slot edge); its length follows the
    /// number of text lines.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ReceiptSlip : MonoBehaviour, IHandheld
    {
        [Tooltip("The TMP text; its RectTransform is sized to the paper.")]
        [SerializeField] private TMP_Text _text;
        [Tooltip("The white paper quad (unit size, pivot centred); scaled to the paper. Optional.")]
        [SerializeField] private Transform _background;
        [Tooltip("The grab collider; sized to the paper. Optional.")]
        [SerializeField] private BoxCollider _collider;
        [Tooltip("Paper width (m): about 9 cm, thermal-receipt narrow.")]
        [SerializeField] private float _widthMeters = 0.09f;
        [Tooltip("Paper length per text line (m).")]
        [SerializeField] private float _lineHeightMeters = 0.011f;
        [Tooltip("Blank paper added top and bottom (m).")]
        [SerializeField] private float _marginMeters = 0.008f;
        [Tooltip("Local-space move from the hidden spot to the shown spot (out of the slot).")]
        [SerializeField] private Vector3 _slideOffset = new Vector3(0f, -0.04f, 0f);
        [SerializeField] private float _slideSeconds = 0.5f;

        [Header("Held movement (#379)")]
        [Tooltip("Per physics step, the most the held Receipt's linear velocity may change (m/s).")]
        [SerializeField] private float _maxLinearVelocityChangeMetersPerSecond = 10f;
        [Tooltip("Per physics step, the most its angular velocity may change (rad/s).")]
        [SerializeField] private float _maxAngularVelocityChangeRadiansPerSecond = 20f;

        private XRGrabInteractable _grab;
        private Rigidbody _body;
        private HeldNeighbors _neighbors;
        private Vector3 _hiddenLocalPos;
        private Quaternion _hiddenLocalRot;
        private float _elapsed;
        private bool _isSliding;

        /// <summary>True while a Receipt sticks out of the slot, not yet pulled.</summary>
        public bool IsInSlot { get; private set; }

        HeldNeighbors IHandheld.Neighbors => _neighbors;

        private void Awake()
        {
            if (_text == null)
            {
                Debug.LogWarning("ReceiptSlip: text is unwired; no Receipt will show.", this);
                return;
            }
            _grab = GetComponent<XRGrabInteractable>();
            _body = GetComponent<Rigidbody>();
            if (_body != null)
            {
                _body.isKinematic = true; // in the slot, or until XRI frees it for a grab
                _body.useGravity = false;
            }
            _grab.throwOnDetach = false;
            HeldMovement.Configure(_grab, _maxLinearVelocityChangeMetersPerSecond,
                _maxAngularVelocityChangeRadiansPerSecond);
            HeldMovement.PredictVisuals(_grab);
            _neighbors = new HeldNeighbors(transform, () => _grab != null && _grab.isSelected);
            _hiddenLocalPos = transform.localPosition;
            _hiddenLocalRot = transform.localRotation;
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (_grab == null) return;
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            if (_grab == null) return;
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
            _neighbors?.Restore();
        }

        /// <summary>Puts a fresh Receipt in the slot showing <paramref name="receipt"/>, replacing
        /// any still there. There is one paper object, so a Receipt still held is let go first and
        /// disappears as on release (until the Receipt Pocket, 044-03, keeps it).</summary>
        public void Show(string receipt)
        {
            if (_text == null) return;
            if (_grab.isSelected && _grab.interactionManager != null)
                _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);
            _text.text = receipt;
            SizePaper(ReceiptText.LineCount(receipt));
            transform.SetLocalPositionAndRotation(_hiddenLocalPos, _hiddenLocalRot);
            _elapsed = 0f;
            _isSliding = true;
            IsInSlot = true;
            gameObject.SetActive(true);
        }

        /// <summary>Removes the Receipt still in the slot; one already pulled and held
        /// stays.</summary>
        public void Hide()
        {
            if (!IsInSlot) return;
            Remove();
        }

        private void Remove()
        {
            IsInSlot = false;
            _isSliding = false;
            gameObject.SetActive(false);
        }

        private void SizePaper(float lineCount)
        {
            float height = lineCount * _lineHeightMeters + 2f * _marginMeters;
            float midY = -height * 0.5f; // the paper hangs down from its top edge
            var rect = _text.rectTransform;
            float margins = 2f * _marginMeters;
            rect.sizeDelta = new Vector2(_widthMeters - margins, height - margins);
            rect.localPosition = new Vector3(0f, midY, rect.localPosition.z);
            if (_background != null)
            {
                _background.localScale = new Vector3(_widthMeters, height, 1f);
                _background.localPosition = new Vector3(0f, midY, _background.localPosition.z);
            }
            if (_collider != null)
            {
                _collider.size = new Vector3(_widthMeters, height, _collider.size.z);
                _collider.center = new Vector3(0f, midY, _collider.center.z);
            }
        }

        private void OnGrabbed(SelectEnterEventArgs _)
        {
            IsInSlot = false; // pulled: the next Checkout no longer takes it back
            _isSliding = false;
            if (_body != null) _body.interpolation = RigidbodyInterpolation.Interpolate;
            _neighbors.Ignore();
        }

        private void OnReleased(SelectExitEventArgs _)
        {
            _neighbors.Restore();
            Remove(); // until the Receipt Pocket (044-03), a let-go Receipt just disappears
        }

        private void Update()
        {
            if (!_isSliding) return;
            _elapsed += Time.deltaTime;
            var t = _slideSeconds <= 0f ? 1f : Mathf.Clamp01(_elapsed / _slideSeconds);
            transform.localPosition = _hiddenLocalPos + _slideOffset * (1f - (1f - t) * (1f - t));
            if (t >= 1f) _isSliding = false;
        }
    }
}
