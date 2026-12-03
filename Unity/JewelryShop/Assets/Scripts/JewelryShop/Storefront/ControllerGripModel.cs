using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace JewelryShop.Storefront
{
    /// <summary>Places the Controller model at the grip pose; the ray keeps the aim pose.</summary>
    // ADR-0015, #122. While the Controller is untracked the model keeps its last pose on it.
    public sealed class ControllerGripModel : MonoBehaviour
    {
        private const InputTrackingState FullPose =
            InputTrackingState.Position | InputTrackingState.Rotation;

        [SerializeField] private bool _isLeftHand;
        [Tooltip("The Controller at the aim pose. Its parent is the tracking space.")]
        [SerializeField] private Transform _aim;

        private Shortcuts _shortcuts;
        private InputAction _position;
        private InputAction _rotation;
        private InputAction _trackingState;

        /// <summary>The grip pose seen from the aim pose, both given in tracking space.</summary>
        public static Pose GripInAim(Pose aim, Pose grip)
        {
            var inverse = Quaternion.Inverse(aim.rotation);
            return new Pose(inverse * (grip.position - aim.position), inverse * grip.rotation);
        }

        /// <summary>True when both the position and the rotation are valid.</summary>
        public static bool IsTracked(int trackingState) =>
            ((InputTrackingState)trackingState & FullPose) == FullPose;

        private void Awake()
        {
            if (_aim == null)
            {
                Debug.LogWarning("ControllerGripModel: aim not wired; the model stays put.", this);
                enabled = false;
                return;
            }
            _shortcuts = new Shortcuts();
            var map = _shortcuts.ControllerModel;
            _position = _isLeftHand ? map.LeftGripPosition : map.RightGripPosition;
            _rotation = _isLeftHand ? map.LeftGripRotation : map.RightGripRotation;
            _trackingState = _isLeftHand ? map.LeftTrackingState : map.RightTrackingState;
        }

        private void OnEnable()
        {
            _position?.Enable();
            _rotation?.Enable();
            _trackingState?.Enable();
        }

        private void OnDisable()
        {
            _position?.Disable();
            _rotation?.Disable();
            _trackingState?.Disable();
        }

        private void OnDestroy() => _shortcuts?.Dispose();

        // Update sees the aim pose from this same input update, before any re-tracking.
        private void Update()
        {
            // A sleeping Controller reports a zero pose; the aim transform keeps its last.
            if (!IsTracked(_trackingState.ReadValue<int>())) return;

            var pose = GripInAim(new Pose(_aim.localPosition, _aim.localRotation),
                new Pose(_position.ReadValue<Vector3>(), _rotation.ReadValue<Quaternion>()));
            transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
