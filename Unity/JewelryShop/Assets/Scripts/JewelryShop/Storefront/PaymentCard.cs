using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Storefront
{
    /// <summary>The Payment Card (#87, ADR-0033): rides in the Card Pocket and starts there. Once
    /// taken out and let go it stays where it fell. It flies back to the pocket on Approved, when
    /// let go at the pocket, or when it leaves the playable area with no Staff Link connected
    /// (#92). The Card Terminal's zone counts a tap only for this Payment Card.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class PaymentCard : MonoBehaviour, IHandheld
    {
        [Tooltip("The Customer's Card Pocket. Unset: the Payment Card returns to where the scene "
            + "placed it, with a warning.")]
        [SerializeField] private Pocket _pocket;
        [Tooltip("The Staff Link. Unset: counted as not connected, with a warning.")]
        [SerializeField] private StaffLinkBehaviour _staffLink;
        [Tooltip("World-space playable area. Zero size = unset: never out of area.")]
        [SerializeField] private Bounds _playableArea;
        [Tooltip("Metres from the pocket within which letting go puts the Payment Card away.")]
        [SerializeField] private float _putAwayMeters = 0.10f;
        [Tooltip("Seconds the fly back takes.")]
        [SerializeField] private float _flightDurationSeconds = 0.5f;

        [Header("Held movement (#379)")]
        [Tooltip("Per physics step, the most the held Payment Card's linear velocity may change "
            + "(m/s).")]
        [SerializeField] private float _maxLinearVelocityChangeMetersPerSecond = 10f;
        [Tooltip("Per physics step, the most its angular velocity may change (rad/s).")]
        [SerializeField] private float _maxAngularVelocityChangeRadiansPerSecond = 20f;

        private XRGrabInteractable _grab;
        private HeldNeighbors _neighbors;
        private Rigidbody _body;
        private GemReturnTimer _timer;
        private Pose _flightStart;
        private Pose _startPose;
        private bool _isFlying;
        private bool _hasWarnedPocket, _hasWarnedLink;

        /// <summary>True while the Payment Card sits in its pocket.</summary>
        public bool IsHome { get; private set; } = true;

        HeldNeighbors IHandheld.Neighbors => _neighbors;

        /// <summary>True when the area is set (non-zero) and the point is outside it.</summary>
        public static bool IsOutside(Bounds area, Vector3 point) =>
            area.size != Vector3.zero && !area.Contains(point);

        private void Awake()
        {
            _timer = new GemReturnTimer(0f, _flightDurationSeconds);
            _grab = GetComponent<XRGrabInteractable>();
            _body = GetComponent<Rigidbody>();
            _grab.throwOnDetach = false; // the body is kinematic while XRI drops it: no throw
            HeldMovement.Configure(_grab, _maxLinearVelocityChangeMetersPerSecond,
                _maxAngularVelocityChangeRadiansPerSecond);
            HeldMovement.PredictVisuals(_grab);
            // Thin and fast: no tunnelling through a wall. Applies once XRI frees the body for
            // the grab; XRI makes it kinematic in the pocket, where Unity ignores the mode.
            if (_body != null)
                _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _neighbors = new HeldNeighbors(transform, () => _grab != null && _grab.isSelected);
            _startPose = new Pose(transform.position, transform.rotation);
            SetCarried(true);
        }

        private void OnEnable()
        {
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
            _neighbors.Restore();
        }

        private void OnGrabbed(SelectEnterEventArgs _)
        {
            _timer.Grab();
            _isFlying = false;
            IsHome = false;
            if (_body != null) _body.interpolation = RigidbodyInterpolation.Interpolate;
            _neighbors.Ignore();
        }

        private void OnReleased(SelectExitEventArgs _)
        {
            _neighbors.Restore(); // it stays where it fell, or flies home: either way, solid again
            if (_isFlying) return; // the return itself let go
            SetCarried(false); // XRI restored the pocket's kinematic body: drop it for real
            bool isAtPocket = _pocket != null && Vector3.Distance(
                transform.position, _pocket.Pose.position) <= _putAwayMeters;
            Apply(isAtPocket ? PaymentCardEvent.LetGoAtPocket : PaymentCardEvent.LetGo);
        }

        private void Update()
        {
            // Solo fallback: without a pocket the Payment Card returns to where the scene put it.
            var target = _pocket != null ? _pocket.Pose : _startPose;
            if (_isFlying)
            {
                bool hasArrived = _timer.Tick(Time.deltaTime);
                float progress = hasArrived ? 1f : _timer.FlightProgress;
                transform.SetPositionAndRotation(
                    Vector3.Lerp(_flightStart.position, target.position, progress),
                    Quaternion.Slerp(_flightStart.rotation, target.rotation, progress));
                if (!hasArrived) return;
                _isFlying = false;
                IsHome = true;
            }
            else if (IsHome)
                transform.SetPositionAndRotation(target.position, target.rotation);
            else if (IsOutside(_playableArea, transform.position))
                Apply(PaymentCardEvent.LeftPlayableArea);
        }

        /// <summary>The Order was approved, or the Staff returned it (ADR-0033): the Payment Card
        /// flies to the Card Pocket from wherever it is.</summary>
        public void ReturnToPocket() => Apply(PaymentCardEvent.Approved);

        private void Apply(PaymentCardEvent happened)
        {
            if (_pocket == null)
                Warn(ref _hasWarnedPocket, "Card Pocket is unwired; returning to its start pose.");
            if (_staffLink == null)
                Warn(ref _hasWarnedLink, "Staff Link is unwired; counted as not connected.");
            bool isLinked = _staffLink != null && _staffLink.IsConnected;
            if (PaymentCardReturnRule.ShouldReturn(happened, isLinked)) FlyBack();
        }

        private void FlyBack()
        {
            if (_isFlying || IsHome) return;
            _isFlying = true; // set first: letting go below must not re-run the rule
            if (_grab.isSelected && _grab.interactionManager != null)
                _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);
            SetCarried(true);
            _flightStart = new Pose(transform.position, transform.rotation);
            _timer.ReturnNow();
        }

        // Carried (pocket or flight): kinematic and weightless. Otherwise it drops with physics.
        // Interpolation is off while carried: the pocket ride and the flight write the transform.
        private void SetCarried(bool isCarried)
        {
            if (_body == null) return;
            _body.interpolation = isCarried
                ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            if (isCarried && !_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _body.isKinematic = isCarried;
            _body.useGravity = !isCarried;
        }

        private void Warn(ref bool hasWarned, string what)
        {
            if (hasWarned) return;
            hasWarned = true;
            Debug.LogWarning($"PaymentCard: {what}", this);
        }
    }
}
