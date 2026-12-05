using JewelryShop.Core;
using JewelryShop.ShortcutConfig;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Storefront
{
    /// <summary>Shows and positions Gem Details for the held Gem Model (ADR-0031).</summary>
    public class GemDetailsBehaviour : MonoBehaviour
    {
        private const float MinimumPanelDepthM = 0.42f;
        private const float MaximumPanelVerticalOffsetM = 0.08f;

        [SerializeField] private XRBaseInteractor _interactor;
        [Tooltip("World-space panel root, not this GameObject; toggled active. "
            + "Its TMP font asset must contain the baht sign (NotoSansThai SDF).")]
        [SerializeField] private GameObject _panel;
        [Tooltip("The panel's look; unwired = the plain text below is used instead.")]
        [SerializeField] private GemDetailsView _view;
        [Tooltip("Fallback for panels without a tile view.")]
        [SerializeField] private TMP_Text _text;
        [Tooltip("Customer head; empty = Camera.main.")]
        [SerializeField] private Transform _head;
        [Tooltip("Metres to the side of the centre of the Customer's view.")]
        [SerializeField] private float _sideOffsetM = 0.15f;
        [Tooltip("The Viewing Zone near eye level: distances, height, outer scale, "
            + "side switch distance.")]
        [SerializeField] private ViewingZoneSettings _zone = ViewingZoneSettings.Defaults;
        [Tooltip("Farthest the panel sits from the head (m): a Gem held by the ray can be far "
            + "away, behind the Staff Link HUD or the Order Panel. Keep under the HUD's 1.15 m.")]
        [SerializeField, Min(0.01f)] private float _maxHeadDistanceM = 0.6f;
        [Tooltip("Follow speed; higher is snappier.")]
        [SerializeField] private float _smoothing = 12f;

        private readonly GemDetailsFlow _flow = new GemDetailsFlow();
        private Shortcuts _shortcuts;
        private GemModel _gem;
        private bool _isPanelShown;
        private ViewingZoneState _zoneState;
        private Vector3 _panelOffset;
        private Transform _placementHead;

        /// <summary>The rules; subscribe to its Opened event (004-02, 004-03).</summary>
        public GemDetailsFlow Flow => _flow;

        /// <summary>The held Gem Model's transform, or null when nothing is held.</summary>
        public Transform HeldGem => _gem != null ? _gem.transform : null;

        private bool IsWired => _interactor != null && _panel != null;

        private void Awake() => _shortcuts = new Shortcuts();

        private void OnDestroy() => _shortcuts?.Dispose();

        private void OnEnable()
        {
            if (!IsWired)
            {
                Debug.LogWarning(
                    "GemDetailsBehaviour: interactor or panel is unwired; "
                    + "panel stays closed.", this);
                return;
            }
            if (_view == null && _text == null)
                Debug.LogWarning("GemDetailsBehaviour: view and text are unwired; no text.", this);
            _interactor.selectEntered.AddListener(OnGrabbed);
            _interactor.selectExited.AddListener(OnReleased);
            _shortcuts.Storefront.GemDetails.performed += OnToggle;
            _shortcuts.Storefront.GemDetails.Enable();
            _panel.SetActive(false);
            if (_interactor.hasSelection) Hold(_interactor.interactablesSelected[0]);
        }

        private void OnDisable()
        {
            if (!IsWired) return;
            _interactor.selectEntered.RemoveListener(OnGrabbed);
            _interactor.selectExited.RemoveListener(OnReleased);
            _shortcuts.Storefront.GemDetails.performed -= OnToggle;
            _shortcuts.Storefront.GemDetails.Disable();
            LetGo();
        }

        private void OnGrabbed(SelectEnterEventArgs args) => Hold(args.interactableObject);

        private void OnReleased(SelectExitEventArgs args)
        {
            if (args.interactableObject.transform.GetComponentInParent<GemModel>() == _gem) LetGo();
        }

        private void Hold(IXRSelectInteractable interactable)
        {
            var gem = interactable.transform.GetComponentInParent<GemModel>();
            if (gem == null) return;
            var entry = gem.Entry;
            if (entry == null)
            {
                Debug.LogWarning("GemDetailsBehaviour: held Gem Model has no catalog entry.", gem);
                return;
            }
            _gem = gem;
            _zoneState = default;
            _flow.Grabbed(new GemDetails(
                entry.GemName, entry.Key, entry.Carat, entry.Clarity, entry.PriceBaht,
                entry.ColorQuality, entry.ColorGrade, entry.CutGrade, entry.ClarityExplanation));
        }

        private void ShowContent(GemDetailsContent content)
        {
            if (_view != null) _view.Show(content);
            else if (_text != null) _text.text = content.ToPlainText();
        }

        private void LetGo()
        {
            _gem = null;
            _zoneState = default;
            _flow.Released();
        }

        private void OnToggle(InputAction.CallbackContext _) => _flow.Toggle();

        private void LateUpdate()
        {
            if (!IsWired) return;
            var head = Head();
            FeedZone(head);
            bool isOpen = _flow.IsOpen && _gem != null;
            bool isAlreadyShown = _isPanelShown;
            if (isOpen && !isAlreadyShown)
            {
                ShowContent(GemDetailsContent.Build(_flow.Shown));
                _panel.SetActive(true);
            }
            else if (!isOpen && isAlreadyShown) _panel.SetActive(false);
            _isPanelShown = isOpen;
            if (!isOpen) return;

            float sideM = _zoneState.IsPanelOnRight ? _sideOffsetM : -_sideOffsetM;
            var targetM = head != null
                ? TargetOffsetM(head, sideM)
                : _gem.transform.position + Vector3.right * sideM;
            float blend = 1f - Mathf.Exp(-_smoothing * Time.deltaTime);
            // Smooth the side switch in view space so a turn never leaves the panel behind.
            _panelOffset = isAlreadyShown && head == _placementHead
                ? Vector3.Lerp(_panelOffset, targetM, blend) : targetM;
            _placementHead = head;
            if (head == null)
            {
                _panel.transform.position = _panelOffset;
                return;
            }
            var toPanel = head.rotation * _panelOffset;
            _panel.transform.SetPositionAndRotation(
                head.position + toPanel, Quaternion.LookRotation(toPanel, head.up));
        }

        // The flow acts on zone edges only, so an F-opened panel stays until the next change.
        private void FeedZone(Transform head)
        {
            if (_gem == null || head == null) return;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.Cross(head.right, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var toGem = _gem.transform.position - head.position;
            var next = ViewingZone.Next(Vector3.Dot(toGem, right), toGem.y,
                Vector3.Dot(toGem, forward), _zoneState, _zone);
            if (next.IsInZone != _zoneState.IsInZone)
            {
                if (next.IsInZone) _flow.ZoneEntered();
                else _flow.ZoneLeft();
            }
            _zoneState = next;
        }

        private Transform Head() =>
            _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);

        private Vector3 TargetOffsetM(Transform head, float sideM)
        {
            var localGemM = Quaternion.Inverse(head.rotation)
                * (_gem.transform.position - head.position);
            // Keep the panel in front of the head and in front of the Staff Link HUD (#302).
            float depthM = Mathf.Max(MinimumPanelDepthM,
                new Vector2(localGemM.x, localGemM.z).magnitude);
            depthM = Mathf.Min(depthM, _maxHeadDistanceM);
            float upM = Mathf.Clamp(localGemM.y, -MaximumPanelVerticalOffsetM,
                MaximumPanelVerticalOffsetM);
            return Vector3.ClampMagnitude(new Vector3(sideM, upM, depthM), _maxHeadDistanceM);
        }
    }
}
