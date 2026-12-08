using JewelryShop.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Storefront
{
    /// <summary>An item carried in a <see cref="Pocket"/> (the Loupe): a grabbable that rides in
    /// the pocket, and once let go anywhere flies back to it on the Gem Model's return timing.
    /// It is not a Gem Model, so the Order Tray ignores it.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class PocketItem : MonoBehaviour, IHandheld
    {
        [SerializeField] private Pocket _pocket;
        [Tooltip("Seconds after release before the item flies back. Keep at zero for the Loupe.")]
        [SerializeField] private float _returnDelaySeconds;
        [Tooltip("Seconds the fly back takes.")]
        [SerializeField] private float _flightDurationSeconds = 0.5f;

        [Header("Held movement (#379)")]
        [Tooltip("Per physics step, the most the held item's linear velocity may change (m/s).")]
        [SerializeField] private float _maxLinearVelocityChangeMetersPerSecond = 10f;
        [Tooltip("Per physics step, the most its angular velocity may change (rad/s).")]
        [SerializeField] private float _maxAngularVelocityChangeRadiansPerSecond = 20f;

        private XRGrabInteractable _grab;
        private Rigidbody _body;
        private HeldNeighbors _neighbors;
        private GemReturnTimer _timer;
        private Pose _flightStart;
        private bool _isFlying;
        private bool _hasWarned;

        /// <summary>True while the item sits in its pocket.</summary>
        public bool IsHome { get; private set; } = true;

        /// <summary>True while a hand holds the item (not in the pocket or flying back).
        /// </summary>
        public bool IsHeld => _grab != null && _grab.isSelected;

        HeldNeighbors IHandheld.Neighbors => _neighbors;

        private void Awake()
        {
            _timer = new GemReturnTimer(_returnDelaySeconds, _flightDurationSeconds);
            _grab = GetComponent<XRGrabInteractable>();
            // Kinematic and weightless: it only ever rides the pocket, is carried, or flies back.
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            // Held like a Gem Model, but it never throws: it flies back to its pocket.
            HeldMovement.Configure(_grab, _maxLinearVelocityChangeMetersPerSecond,
                _maxAngularVelocityChangeRadiansPerSecond);
            HeldMovement.PredictVisuals(_grab);
            // Interpolation would fight the pocket ride and the fly back, which write the
            // transform; it is on only while held.
            body.interpolation = RigidbodyInterpolation.None;
            // Thin and fast (the Payment Card too): no tunnelling through a wall once held.
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body = body;
            _grab.throwOnDetach = false;
            _neighbors = new HeldNeighbors(transform, () => IsHeld);
        }

        private void OnEnable()
        {
            // Keep the grab collider from blocking the customer carrying the Loupe.
            var controller = _pocket != null
                ? _pocket.GetComponentInParent<CharacterController>()
                : null;
            if (controller != null && TryGetComponent<Collider>(out var collider))
                Physics.IgnoreCollision(controller, collider);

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
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _neighbors.Ignore();
        }

        private void OnReleased(SelectExitEventArgs _)
        {
            _timer.Release();
            _body.interpolation = RigidbodyInterpolation.None;
        }

        private void Update()
        {
            if (_pocket == null)
            {
                Warn("no pocket wired; it stays put.");
                return;
            }
            var target = _pocket.Pose;
            if (IsHome)
            {
                transform.SetPositionAndRotation(target.position, target.rotation);
                return;
            }
            if (_timer.Phase == GemReturnTimer.PhaseKind.Idle) return; // held

            bool hasArrived = _timer.Tick(Time.deltaTime);
            if (_timer.Phase != GemReturnTimer.PhaseKind.Flying && !hasArrived) return;
            if (!_isFlying)
            {
                _isFlying = true;
                _flightStart = new Pose(transform.position, transform.rotation);
            }
            float progress = hasArrived ? 1f : _timer.FlightProgress;
            transform.SetPositionAndRotation(
                Vector3.Lerp(_flightStart.position, target.position, progress),
                Quaternion.Slerp(_flightStart.rotation, target.rotation, progress));
            if (!hasArrived) return;
            _isFlying = false;
            IsHome = true;
            _neighbors.Restore();
        }

        private void Warn(string what)
        {
            if (_hasWarned) return;
            _hasWarned = true;
            Debug.LogWarning($"PocketItem: {what}", this);
        }
    }
}
