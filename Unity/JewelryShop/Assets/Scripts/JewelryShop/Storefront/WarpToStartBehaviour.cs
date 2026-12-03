using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>A left stick click warps the Customer back to the start point, position and
    /// facing (#241, ADR-0026; shortcut in ADR-0028). Storefront only: the Teleop scene never
    /// gets this component. The warp is an XRI teleport request, so it is an instant cut with
    /// no vignette fade (the Storefront vignette listens to the move provider only).</summary>
    public class WarpToStartBehaviour : MonoBehaviour
    {
        [Tooltip("Where the Customer spawns: the Storefront's CustomerSpawnPoint.")]
        [SerializeField] private Transform _startPoint;
        [Tooltip("The rig's TeleportationProvider; its delayTime stays untouched.")]
        [SerializeField] private TeleportationProvider _teleportationProvider;

        private Shortcuts _shortcuts;
        private bool _isSubscribed;

        /// <summary>The Warp action this listens to (tests read whether it is on).</summary>
        public InputAction WarpAction => _shortcuts?.Storefront.Warp;

        private bool IsWired => _startPoint != null && _teleportationProvider != null;

        private void Awake() => _shortcuts = new Shortcuts();

        private void OnDestroy() => _shortcuts?.Dispose();

        private void OnEnable()
        {
            if (!IsWired)
            {
                Debug.LogWarning(
                    "WarpToStartBehaviour: start point or TeleportationProvider is unwired; "
                    + "the left stick click does nothing.", this);
                return;
            }
            _shortcuts.Storefront.Warp.performed += OnWarp;
            _shortcuts.Storefront.Warp.Enable();
            _isSubscribed = true;
        }

        private void OnDisable()
        {
            if (!_isSubscribed) return;
            _shortcuts.Storefront.Warp.performed -= OnWarp;
            _shortcuts.Storefront.Warp.Disable();
            _isSubscribed = false;
        }

        private void OnWarp(InputAction.CallbackContext context) => Warp();

        /// <summary>Queues the warp; returns false when unwired or XRI refused it.</summary>
        public bool Warp()
        {
            if (!IsWired) return false;
            return _teleportationProvider.QueueTeleportRequest(
                BuildRequest(_startPoint.position, _startPoint.forward));
        }

        /// <summary>The teleport request for a start point: its position and yaw only, so a
        /// tilted start Transform cannot tilt the rig or the Customer's view.</summary>
        public static TeleportRequest BuildRequest(Vector3 position, Vector3 forward)
        {
            var flat = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            return new TeleportRequest
            {
                destinationPosition = position,
                destinationRotation = Quaternion.LookRotation(flat.normalized, Vector3.up),
                matchOrientation = MatchOrientation.TargetUpAndForward,
            };
        }
    }
}
