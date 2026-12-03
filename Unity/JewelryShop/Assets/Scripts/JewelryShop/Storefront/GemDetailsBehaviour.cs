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
    /// <summary>Bringing the held Gem Model up in front of the eyes (the Viewing Zone) opens the
    /// Gem Details Panel beside it (#98, ADR-0031); F toggles it in the Simulator. Glue between
    /// the XR interactor, the zone rule and <see cref="GemDetailsFlow"/>; the panel floats to
    /// the side opposite the Gem, faces the head and follows with damped smoothing.</summary>
    public class GemDetailsBehaviour : MonoBehaviour
    {
        [SerializeField] private XRBaseInteractor _interactor;
        [Tooltip("World-space panel root, not this GameObject; toggled active. "
            + "Its TMP font asset must contain the baht sign (NotoSansThai SDF).")]
        [SerializeField] private GameObject _panel;
        [Tooltip("The panel's look; unwired = the plain text below is used instead.")]
        [SerializeField] private GemDetailsView _view;
        // TODO(#341): remove the _text fallback once the tile prefab is wired.
        [Tooltip("Fallback one-text panel, used while the view is unwired.")]
        [SerializeField] private TMP_Text _text;
        [Tooltip("Customer head; empty = Camera.main.")]
        [SerializeField] private Transform _head;
        [Tooltip("Metres from the Gem to the panel, on the side opposite the Gem.")]
        [SerializeField] private float _sideOffsetM = 0.15f;
        [Tooltip("The Viewing Zone in front of the eyes: sizes, outer scale, "
            + "side switch distance.")]
        [SerializeField] private ViewingZoneSettings _zone = ViewingZoneSettings.Defaults;
        [Tooltip("Farthest the panel sits from the head (m): a Gem held by the ray can be far "
            + "away, behind the Staff Link HUD or the Order Panel. Keep under the HUD's 1.15 m.")]
        [SerializeField] private float _maxHeadDistanceM = 0.6f;
        [Tooltip("Follow speed; higher is snappier.")]
        [SerializeField] private float _smoothing = 12f;

        private readonly GemDetailsFlow _flow = new GemDetailsFlow();
        private Shortcuts _shortcuts;
        private GemModel _gem;
        private bool _isPanelShown;
        private ViewingZoneState _zoneState;

        /// <summary>The rules; subscribe to its Opened event (004-02, 004-03).</summary>
        public GemDetailsFlow Flow => _flow;

        /// <summary>The held Gem Model's transform, or null when nothing is held.</summary>
        public Transform HeldGem => _gem != null ? _gem.transform : null;

        /// <summary>The panel's transform, or null when unwired; the Loupe View sits beside it.
        /// </summary>
        public Transform Panel => _panel != null ? _panel.transform : null;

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
            FeedZone();
            bool isOpen = _flow.IsOpen && _gem != null;
            var panelTransform = _panel.transform;
            if (isOpen && !_isPanelShown)
            {
                ShowContent(GemDetailsContent.Build(_flow.Shown));
                _panel.SetActive(true);
                panelTransform.position = Target(); // snap, no fly-in
            }
            else if (!isOpen && _isPanelShown) _panel.SetActive(false);
            _isPanelShown = isOpen;
            if (!isOpen) return;

            float blend = 1f - Mathf.Exp(-_smoothing * Time.deltaTime);
            panelTransform.position = Vector3.Lerp(panelTransform.position, Target(), blend);
            var head = Head();
            var toPanel = head != null ? panelTransform.position - head.position : Vector3.zero;
            if (toPanel != Vector3.zero) panelTransform.rotation = Quaternion.LookRotation(toPanel);
        }

        // The flow acts on zone edges only, so an F-opened panel stays until the next change.
        private void FeedZone()
        {
            var head = Head();
            if (_gem == null || head == null) return;
            // Not InverseTransformPoint: the head's scale must not stretch the zone (metres).
            var p = Quaternion.Inverse(head.rotation)
                * (_gem.transform.position - head.position);
            var next = ViewingZone.Next(p.x, p.y, p.z, _zoneState, _zone);
            if (next.IsInZone != _zoneState.IsInZone)
            {
                if (next.IsInZone) _flow.ZoneEntered();
                else _flow.ZoneLeft();
            }
            _zoneState = next;
        }

        private Transform Head() =>
            _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);

        private Vector3 Target()
        {
            var head = Head();
            var right = head != null
                ? Vector3.ProjectOnPlane(head.right, Vector3.up).normalized
                : Vector3.right;
            var side = _zoneState.IsPanelOnRight ? right : -right;
            var anchor = _gem.transform.position;
            if (head != null) // pulled towards the head along the line of sight (#302)
                anchor = head.position
                    + Vector3.ClampMagnitude(anchor - head.position, _maxHeadDistanceM);
            return anchor + side * _sideOffsetM;
        }
    }
}
