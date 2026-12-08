using JewelryShop.Core;
using JewelryShop.HandMenus;
using JewelryShop.Networking;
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
        private const float GemClearanceM = 0.07f;
        private const float SideFadeSeconds = 0.1f;

        [SerializeField] private XRBaseInteractor _interactor;
        [Tooltip("World-space panel root, not this GameObject; toggled active. "
            + "Its TMP font asset must contain the baht sign (NotoSansThai SDF).")]
        [SerializeField] private GameObject _panel;
        [Tooltip("The panel's look; unwired = the plain text below is used instead.")]
        [SerializeField] private GemDetailsView _view;
        [Tooltip("Fallback for panels without a tile view.")]
        [SerializeField] private TMP_Text _text;
        [Tooltip("The scene's Stock Counts owner for the \"In stock\" line. Empty = the "
            + "catalog's starting number, with a warning.")]
        [SerializeField] private StockCountsBehaviour _stockCounts;
        [Tooltip("Customer head; empty = Camera.main.")]
        [SerializeField] private Transform _head;
        [Tooltip("Minimum offset from the centre of the held Gem, in metres.")]
        [SerializeField] private float _sideOffsetM = 0.15f;
        [Tooltip("The Viewing Zone near eye level: distances, height, outer scale, "
            + "side switch distance.")]
        [SerializeField] private ViewingZoneSettings _zone = ViewingZoneSettings.Defaults;
        [Tooltip("Farthest the panel sits from the head (m): a Gem held by the ray can be far "
            + "away, behind the Staff Link HUD or the Order Panel. Keep under the HUD's 1.15 m.")]
        [SerializeField, Min(0.01f)] private float _maxHeadDistanceM = 0.6f;

        private readonly GemDetailsFlow _flow = new GemDetailsFlow();
        private Shortcuts _shortcuts;
        private GemModel _gem;
        private bool _isPanelShown;
        private ViewingZoneState _zoneState;
        private Vector3 _panelRight;
        private bool _isPanelOnRight;
        private bool _isRequestedRight;
        private bool _isStickCentered = true;
        private RightHandMenuBehaviour _handMenu;
        private CanvasGroup _panelFade;
        private PanelHeightHold _height;
        private Vector3 _anchor;
        private float _sideOffsetUsedM;

        /// <summary>The rules; subscribe to its Opened event (004-02, 004-03).</summary>
        public GemDetailsFlow Flow => _flow;

        /// <summary>The held Gem Model's transform, or null when nothing is held.</summary>
        public Transform HeldGem => _gem != null ? _gem.transform : null;

        /// <summary>True while the panel is shown for the held Gem Model.</summary>
        public bool IsShown => _isPanelShown && isActiveAndEnabled;

        /// <summary>True when the panel sits right of the Gem; false when left or hidden.</summary>
        public bool IsOnRight => IsShown && _isPanelOnRight;

        /// <summary>
        /// The point next to the held Gem the panel is placed from, already clamped to the
        /// maximum head distance (#302); Vector3.zero when not shown.
        /// </summary>
        public Vector3 Anchor => IsShown ? _anchor : Vector3.zero;

        /// <summary>The head-facing right the panel is offset along; zero when hidden.</summary>
        public Vector3 Right => IsShown ? _panelRight : Vector3.zero;

        /// <summary>Sideways distance from the anchor to the panel (m); 0 when hidden.</summary>
        public float SideOffsetM => IsShown ? _sideOffsetUsedM : 0f;

        /// <summary>The side-fade opacity (1 with no fade); 0 when hidden.</summary>
        public float SideFadeAlpha => !IsShown ? 0f : _panelFade != null ? _panelFade.alpha : 1f;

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
            if (_stockCounts == null)
                Debug.LogWarning("GemDetailsBehaviour: Stock Counts not wired; In stock shows "
                    + "the catalog's starting number.", this);
            if (_view == null && _text == null)
                Debug.LogWarning("GemDetailsBehaviour: view and text are unwired; no text.", this);
            _interactor.selectEntered.AddListener(OnGrabbed);
            _interactor.selectExited.AddListener(OnReleased);
            _shortcuts.Storefront.GemDetails.performed += OnToggle;
            _shortcuts.Storefront.GemDetails.Enable();
            _shortcuts.Storefront.HandMenuStick.Enable();
            _handMenu = FindFirstObjectByType<RightHandMenuBehaviour>();
            if (_view != null && !_view.TryGetComponent(out _panelFade))
                _panelFade = _view.gameObject.AddComponent<CanvasGroup>();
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
            _shortcuts.Storefront.HandMenuStick.Disable();
            _isStickCentered = true;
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
            _flow.Grabbed(entry.Details);
        }

        private void ShowContent(GemDetailsContent content)
        {
            if (_view != null) _view.Show(content);
            else if (_text != null)
                _text.text = content.ToPlainText() + "\n" + OrderFeedback.InStockText(StockNow());
        }

        private int StockNow() => _gem.Entry.StockCountIn(
            _stockCounts == null ? null : _stockCounts.StockCounts);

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
            ReadSideGesture(isOpen && isAlreadyShown);
            if (isOpen && !isAlreadyShown)
            {
                ShowContent(GemDetailsContent.Build(_flow.Shown));
                _panelRight = head != null ? Vector3.Cross(Vector3.up, LevelForward(head))
                    : Vector3.right;
                _isPanelOnRight = _zoneState.IsPanelOnRight;
                _isRequestedRight = _isPanelOnRight;
                if (_panelFade != null) _panelFade.alpha = 1f;
                _panel.SetActive(true);
            }
            else if (!isOpen && isAlreadyShown) _panel.SetActive(false);
            _isPanelShown = isOpen;
            if (!isOpen) return;
            UpdateSideFade();
            if (_view != null) _view.ShowStock(StockNow()); // live, like the Sold out tag

            var anchor = _gem.transform.position;
            if (head != null)
            {
                var toGem = anchor - head.position;
                // Bring a ray-held Gem's panel nearer than the Staff Link HUD (#302).
                anchor = head.position + Vector3.ClampMagnitude(toGem, _maxHeadDistanceM);
            }
            float offsetM = _view != null
                ? Mathf.Max(_sideOffsetM, _view.WidthM * 0.5f + GemClearanceM)
                : _sideOffsetM;
            _anchor = anchor;
            _sideOffsetUsedM = offsetM;
            float sideM = _isPanelOnRight ? offsetM : -offsetM;
            var panel = _panel.transform;
            var position = anchor + _panelRight * sideM;
            // Left, right and depth follow the Gem; height holds unless the Gem moves far.
            if (!isAlreadyShown) _height.Reset(position.y);
            position.y = _height.Next(position.y, Time.unscaledDeltaTime);
            panel.position = position;
            if (head == null) return;
            var toPanel = panel.position - head.position;
            if (toPanel != Vector3.zero) panel.rotation = Quaternion.LookRotation(toPanel);
        }

        private void ReadSideGesture(bool canSwitchSide)
        {
            var stick = _shortcuts.Storefront.HandMenuStick.ReadValue<Vector2>();
            if (stick.sqrMagnitude <= 0.25f * 0.25f)
            {
                _isStickCentered = true;
                return;
            }
            if (!_isStickCentered || Mathf.Abs(stick.x) < 0.65f
                || Mathf.Abs(stick.x) <= Mathf.Abs(stick.y)) return;
            _isStickCentered = false;
            if (canSwitchSide && _handMenu?.Menu?.IsOpen != true)
                _isRequestedRight = stick.x > 0f;
        }

        private void UpdateSideFade()
        {
            if (_panelFade == null)
            {
                _isPanelOnRight = _isRequestedRight;
                return;
            }
            bool isChangingSide = _isPanelOnRight != _isRequestedRight;
            _panelFade.alpha = Mathf.MoveTowards(_panelFade.alpha, isChangingSide ? 0f : 1f,
                Time.unscaledDeltaTime / SideFadeSeconds);
            // Change position at zero opacity so the panel never sweeps across the Gem.
            if (_panelFade.alpha == 0f) _isPanelOnRight = _isRequestedRight;
        }

        // The flow acts on zone edges only, so an F-opened panel stays until the next change.
        private void FeedZone(Transform head)
        {
            if (_gem == null || head == null) return;
            var forward = LevelForward(head);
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

        private static Vector3 LevelForward(Transform head)
        {
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            return forward != Vector3.zero ? forward
                : Vector3.Cross(head.right, Vector3.up).normalized;
        }
    }
}
