using JewelryShop.Core;
using JewelryShop.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Storefront
{
    /// <summary>A Gem Model in the Display Case; flies home to it once released (#77).</summary>
    public class GemModel : MonoBehaviour, IHandheld
    {
        // The visible child: "Visual" in the shipped prefabs, "Greybox" in the base prefab.
        private const string BaseVisualChildName = "Greybox";

        [SerializeField] private GemCatalogEntry _entry;
        [Tooltip("The scene's Stock Counts owner. Empty = the catalog's starting number, with "
            + "a warning.")]
        [SerializeField] private StockCountsBehaviour _stockCounts;
        [Tooltip("The Order Tray whose Order counts against the Stock Count for the Sold out "
            + "tag. Empty = the scene's Order Tray, found at start.")]
        [SerializeField] private OrderTray _orderTray;
        [Tooltip("Seconds after release before the Gem Model flies home.")]
        [SerializeField] private float _returnDelaySeconds = 3f;
        [Tooltip("Seconds the fly home takes.")]
        [SerializeField] private float _flightDurationSeconds = 0.5f;

        [Tooltip("Metres above the Display Case position where the Sold out tag floats.")]
        [SerializeField] private float _soldOutTagHeightM = 0.08f;
        [Tooltip("Sold out tag text size.")]
        [SerializeField] private float _soldOutTagFontSize = 0.1f;

        [Header("Held movement (#375)")]
        [Tooltip("Per physics step, the most the held Gem Model's linear velocity may change "
            + "(m/s). A cap on the change, not on speed.")]
        [SerializeField] private float _maxLinearVelocityChangeMetersPerSecond = 10f;
        [Tooltip("Per physics step, the most its angular velocity may change (rad/s). A cap on "
            + "the change, not on speed.")]
        [SerializeField] private float _maxAngularVelocityChangeRadiansPerSecond = 20f;
        [Tooltip("The visible child XRI moves every frame while the body is held. Unset: the "
            + "child named Visual (else Greybox); none found: a warning, and only Rigidbody "
            + "interpolation.")]
        [SerializeField] private Transform _visuals;

        private readonly GemSelectFilter _selectFilter = new GemSelectFilter();
        private XRGrabInteractable _grab;
        private TextMeshPro _soldOutTag;
        private Rigidbody _body;
        private GemReturnTimer _timer;
        private Pose _home;
        private Pose _flightStart;
        private bool _isBodyKinematic;
        private bool _isGravityOn;
        private bool _isFlying;
        private bool _isBodyRestorePending;
        private bool _isAtHome = true;
        private bool _isHomeSettled;
        private HeldNeighbors _neighbors;

        HeldNeighbors IHandheld.Neighbors => _neighbors;

        /// <summary>The catalog entry wired in the Inspector; null until wired.</summary>
        public GemCatalogEntry Entry => _entry;

        /// <summary>Whether a hand (or ray) holds this Gem Model right now.</summary>
        public bool IsHeld => _grab != null && _grab.isSelected;

        /// <summary>Cut + Color via the catalog entry; false (and a warning) while the
        /// entry is unwired.</summary>
        public bool TryGetKey(out GemKey key)
        {
            key = default;
            if (_entry == null)
            {
                Debug.LogWarning("GemModel: no catalog entry wired.", this);
                return false;
            }
            key = _entry.Key;
            return true;
        }

        /// <summary>Fly home now, with no delay (the Order Tray uses this).</summary>
        public void ReturnHomeNow()
        {
            if (_timer == null)
            {
                Debug.LogWarning("GemModel: ReturnHomeNow before Awake; ignored.", this);
                return;
            }
            _timer.ReturnNow();
            BeginFlight();
        }

        private void Awake()
        {
            if (_stockCounts == null)
                Debug.LogWarning("GemModel: Stock Counts not wired; the Sold out tag uses the "
                    + "catalog's starting number.", this);
            if (_orderTray == null) _orderTray = FindAnyObjectByType<OrderTray>();
            _timer = new GemReturnTimer(_returnDelaySeconds, _flightDurationSeconds);
            _neighbors = new HeldNeighbors(transform, () => _grab != null && _grab.isSelected);
            _home = new Pose(transform.position, transform.rotation);
            _soldOutTag = MakeSoldOutTag();
            _body = GetComponent<Rigidbody>();
            if (_body != null)
            {
                _isBodyKinematic = _body.isKinematic;
                _isGravityOn = _body.useGravity;
            }
            _grab = GetComponent<XRGrabInteractable>();
            if (_grab == null)
                Debug.LogWarning("GemModel: no XRGrabInteractable; it will never return.", this);
            else
                ConfigureHeldMovement();
        }

        // Physics moves the held Gem Model to the Controller, so walls and furniture stop it.
        private void ConfigureHeldMovement()
        {
            if (!TryGetComponent(out HeldObjectLeashBehaviour _))
                Debug.LogWarning("GemModel: no HeldObjectLeashBehaviour; added one with default "
                    + "settings. Add it to the prefab to tune them.", this);
            HeldMovement.Configure(_grab, _maxLinearVelocityChangeMetersPerSecond,
                _maxAngularVelocityChangeRadiansPerSecond);
            if (_body != null) _body.interpolation = RigidbodyInterpolation.Interpolate;
            if (_visuals == null) _visuals = transform.Find(HeldMovement.VisualChildName);
            if (_visuals == null) _visuals = transform.Find(BaseVisualChildName);
            if (_visuals == null)
                Debug.LogWarning("GemModel: no Visual child; held motion may stutter.", this);
            else
                _grab.predictedVisualsTransform = _visuals;
        }

        private void OnEnable()
        {
            if (_grab == null) return;
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
            _grab.hoverEntered.AddListener(OnHovered);
            _grab.selectFilters.Add(_selectFilter);
        }

        private void OnDisable()
        {
            if (_grab != null)
            {
                _grab.selectEntered.RemoveListener(OnGrabbed);
                _grab.selectExited.RemoveListener(OnReleased);
                _grab.hoverEntered.RemoveListener(OnHovered);
                _grab.selectFilters.Remove(_selectFilter);
            }
            _timer.Grab();
            if (_isFlying) Fly(1f, true); // land it home, not locked in mid-air
            _neighbors.Restore(); // disabled while held: no select exit may reach us
        }

        // #355: the Trigger that picks it up must not also click UI behind it. Installed on first
        // hover; a press on that very frame is not gated.
        private static void OnHovered(HoverEnterEventArgs args)
        {
            if (args.interactorObject is XRBaseInputInteractor interactor)
                GemUiPressGate.Install(interactor);
        }

        // Leave the body to XRI: it has already set up the held Rigidbody.
        private void OnGrabbed(SelectEnterEventArgs _)
        {
            _timer.Grab();
            _isFlying = false;
            _isAtHome = false;
            _neighbors.Ignore();
        }

        private void OnReleased(SelectExitEventArgs _)
        {
            _timer.Release();
            // XRI restored the at-home lock; free the body before XRI's detach throws it.
            if (!_isFlying) ApplyRestingBodyState();
            _isBodyRestorePending = true; // XRI may restore our saved mid-flight state
        }

        // The tag stays at the Display Case position (a sibling, not a child) while the Gem is held.
        private TextMeshPro MakeSoldOutTag()
        {
            var tagObject = new GameObject(name + " SoldOutTag");
            tagObject.transform.SetParent(transform.parent, false);
            tagObject.transform.position = _home.position + Vector3.up * _soldOutTagHeightM;
            var tag = tagObject.AddComponent<TextMeshPro>();
            tag.text = OrderFeedback.SoldOutMessage;
            tag.fontSize = _soldOutTagFontSize;
            tag.alignment = TextAlignmentOptions.Center;
            tag.color = Color.red;
            tagObject.SetActive(false);
            return tag;
        }

        // Polled so a Stock Count edited at run time (Simulator check), or a Gem put into or
        // taken out of the Order, shows at once.
        private void UpdateSoldOutTag()
        {
            if (_entry == null) return;
            int inOrder = _orderTray == null ? 0 : _orderTray.Order.CountOf(_entry.Key);
            bool isSoldOut = OrderFeedback.ShowsSoldOutTag(
                _entry.StockCountIn(_stockCounts == null ? null : _stockCounts.StockCounts), inOrder);
            if (_soldOutTag.gameObject.activeSelf != isSoldOut) _soldOutTag.gameObject.SetActive(isSoldOut);
            var cam = Camera.main;
            if (isSoldOut && cam != null)
                _soldOutTag.transform.rotation = Quaternion.LookRotation(
                    _soldOutTag.transform.position - cam.transform.position);
        }

        private void OnDestroy()
        {
            if (_soldOutTag != null) Destroy(_soldOutTag.gameObject);
        }

        private void Update()
        {
            UpdateSoldOutTag();
            if (_isBodyRestorePending)
            {
                _isBodyRestorePending = false;
                if (!_isFlying) ApplyRestingBodyState(); // keeps the throw velocity
            }
            SettleHomeOnce();
            if (_timer.Phase == GemReturnTimer.PhaseKind.Idle) return;
            bool hasArrived = _timer.Tick(Time.deltaTime);
            if (_timer.Phase == GemReturnTimer.PhaseKind.Flying || hasArrived)
                Fly(hasArrived ? 1f : _timer.FlightProgress, hasArrived);
        }

        private void Fly(float progress, bool hasArrived)
        {
            BeginFlight();
            transform.SetPositionAndRotation(
                Vector3.Lerp(_flightStart.position, _home.position, progress),
                Quaternion.Slerp(_flightStart.rotation, _home.rotation, progress));
            if (hasArrived) EndFlight();
        }

        private void BeginFlight()
        {
            if (_isFlying) return;
            _isFlying = true;
            _flightStart = new Pose(transform.position, transform.rotation);
            if (_body == null) return;
            _body.isKinematic = true;
            // The flight writes the transform: interpolation would smear the first frame.
            _body.interpolation = RigidbodyInterpolation.None;
        }

        /// <summary>Back to the at-rest Rigidbody state with no leftover motion.</summary>
        private void EndFlight()
        {
            _isFlying = false;
            ApplyRestingBodyState();
            _neighbors.Restore();
            if (_body != null) _body.interpolation = RigidbodyInterpolation.Interpolate;
            if (_body != null && !_isBodyKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _isAtHome = true;
            _isHomeSettled = true; // grabbed before it came to rest: the placed pose stays home
            LockAtHome();
        }

        // Placed a little above the Display Case, it drops onto it at the start. Where it comes
        // to rest is home: from then on the flight ends there, with no drop to tip it.
        private void SettleHomeOnce()
        {
            if (_isHomeSettled || !_isAtHome || _isFlying || _body == null) return;
            if (!_body.isKinematic && !_body.IsSleeping()) return;
            _home = new Pose(transform.position, transform.rotation);
            _isHomeSettled = true;
            LockAtHome();
        }

        // At home nothing may knock it off its spot (a neighbor, the Loupe, a thrown Gem
        // Model). XRI frees the body on grab; a release drops it with its resting state.
        private void LockAtHome()
        {
            if (_body != null) _body.isKinematic = true;
        }

        private void ApplyRestingBodyState()
        {
            if (_body == null) return;
            _body.isKinematic = _isBodyKinematic;
            _body.useGravity = _isGravityOn;
        }
    }
}
