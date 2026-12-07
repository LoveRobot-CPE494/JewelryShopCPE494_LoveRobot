using System.Collections;
using JewelryShop.ShortcutConfig;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>A left stick click warps the Customer back to the start point, position and
    /// facing (#241, ADR-0026; shortcut in ADR-0028). Storefront only: the Teleop scene never
    /// gets this component. The warp is an XRI teleport request, so it is an instant cut with
    /// no vignette fade (the Storefront vignette listens to the move provider only).</summary>
    public class WarpToStartBehaviour : MonoBehaviour
    {
        private const float EyeHeightMeters = 1.6f; // ADR-0015
        private const float RequiredStableSeconds = 0.3f;
        private const float RecenterTimeoutSeconds = 4f;
        private const float MaxPositionDriftMeters = 0.02f;
        private const float MaxRotationDriftDeg = 3f;
        private const InputTrackingState RequiredTracking =
            InputTrackingState.Position | InputTrackingState.Rotation;

        [Tooltip("Where the Customer spawns: the Storefront's CustomerSpawnPoint.")]
        [SerializeField] private Transform _startPoint;
        [Tooltip("The rig's TeleportationProvider; its delayTime stays untouched.")]
        [SerializeField] private TeleportationProvider _teleportationProvider;

        private Shortcuts _shortcuts;
        private bool _isSubscribed;
        private Coroutine _recenterRoutine;
        private TextMeshPro _recenterHint;

        /// <summary>The Warp action this listens to (tests read whether it is on).</summary>
        public InputAction WarpAction => _shortcuts?.Storefront.Warp;

        private bool IsWired => _startPoint != null && _teleportationProvider != null;

        private void Awake() => _shortcuts = new Shortcuts();

        private void OnDestroy()
        {
            _shortcuts?.Dispose();
            if (_recenterHint != null) Destroy(_recenterHint.gameObject);
        }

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
            _shortcuts.Storefront.Recenter.performed += OnRecenter;
            _shortcuts.Storefront.Recenter.Enable();
            _shortcuts.XRIHead.IsTracked.Enable();
            _shortcuts.XRIHead.TrackingState.Enable();
            _isSubscribed = true;
        }

        private void OnDisable()
        {
            if (!_isSubscribed) return;
            _shortcuts.Storefront.Warp.performed -= OnWarp;
            _shortcuts.Storefront.Warp.Disable();
            _shortcuts.Storefront.Recenter.performed -= OnRecenter;
            _shortcuts.Storefront.Recenter.Disable();
            _shortcuts.XRIHead.IsTracked.Disable();
            _shortcuts.XRIHead.TrackingState.Disable();
            CancelRecenter();
            _isSubscribed = false;
        }

        private void OnWarp(InputAction.CallbackContext context) => Warp();

        private void OnRecenter(InputAction.CallbackContext context)
        {
            var rig = _teleportationProvider.mediator?.xrOrigin;
            if (rig == null || rig.Camera == null || rig.CameraFloorOffsetObject == null)
            {
                Debug.LogWarning(
                    "Storefront Recenter: XR Origin, camera or floor offset is missing.", this);
                return;
            }

            CancelRecenter();
            _recenterRoutine = StartCoroutine(RecenterWhenStable(rig));
        }

        private IEnumerator RecenterWhenStable(XROrigin rig)
        {
            var camera = rig.Camera.transform;
            ShowRecenterHint(camera,
                "Sit or stand as you will play.\nLook forward and hold still.");

            var referencePosition = camera.localPosition;
            var referenceRotation = camera.localRotation;
            var deadlineSeconds = Time.unscaledTime + RecenterTimeoutSeconds;
            var stableSinceSeconds = Time.unscaledTime;
            while (Time.unscaledTime < deadlineSeconds)
            {
                yield return null;
                var trackingState =
                    (InputTrackingState)_shortcuts.XRIHead.TrackingState.ReadValue<int>();
                var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                var isHeadsetOff = head.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.userPresence, out var isWorn) && !isWorn;
                if (isHeadsetOff || !_shortcuts.XRIHead.IsTracked.IsPressed()
                    || (trackingState & RequiredTracking) != RequiredTracking
                    || !HasHorizontalHeading(camera.forward)
                    || Vector3.Distance(camera.localPosition, referencePosition)
                        > MaxPositionDriftMeters
                    || Quaternion.Angle(camera.localRotation, referenceRotation)
                        > MaxRotationDriftDeg)
                {
                    referencePosition = camera.localPosition;
                    referenceRotation = camera.localRotation;
                    stableSinceSeconds = Time.unscaledTime;
                    continue;
                }

                if (Time.unscaledTime - stableSinceSeconds >= RequiredStableSeconds
                    && TryRecenter(rig, _startPoint.forward))
                {
                    _recenterHint.gameObject.SetActive(false);
                    _recenterRoutine = null;
                    yield break;
                }
            }

            ShowRecenterHint(camera, "Look straight ahead and try again.");
            yield return new WaitForSecondsRealtime(3f);
            _recenterHint.gameObject.SetActive(false);
            _recenterRoutine = null;
        }

        private void ShowRecenterHint(Transform camera, string message)
        {
            if (_recenterHint == null)
            {
                _recenterHint = new GameObject("Recenter Hint").AddComponent<TextMeshPro>();
                var hint = _recenterHint.rectTransform;
                hint.SetParent(camera, false);
                hint.localPosition = new Vector3(0f, -0.22f, 0.9f);
                hint.localScale = Vector3.one * 0.08f;
                hint.sizeDelta = new Vector2(14f, 3f);
                _recenterHint.fontSize = 3f;
                _recenterHint.alignment = TextAlignmentOptions.Center;
            }

            _recenterHint.text = message;
            _recenterHint.gameObject.SetActive(true);
        }

        private void CancelRecenter()
        {
            if (_recenterRoutine != null) StopCoroutine(_recenterRoutine);
            _recenterRoutine = null;
            if (_recenterHint != null) _recenterHint.gameObject.SetActive(false);
        }

        private static bool HasHorizontalHeading(Vector3 forward) =>
            Vector3.ProjectOnPlane(forward, Vector3.up).sqrMagnitude >= 0.01f;

        /// <summary>Sets neutral eye height and yaw at the camera's horizontal position.</summary>
        public static bool TryRecenter(XROrigin rig, Vector3 forward)
        {
            if (!HasHorizontalHeading(rig.Camera.transform.forward)
                || !HasHorizontalHeading(forward))
                return false;

            var direction = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (!rig.MatchOriginUpCameraForward(Vector3.up, direction)) return false;

            var floorOffset = rig.CameraFloorOffsetObject.transform;
            var offset = floorOffset.localPosition;
            offset.y += EyeHeightMeters - rig.CameraInOriginSpaceHeight;
            rig.CameraYOffset = offset.y;
            floorOffset.localPosition = offset;
            return true;
        }

        /// <summary>Queues the warp; returns false when unwired or XRI refused it.</summary>
        public bool Warp()
        {
            if (!IsWired) return false;
            CancelRecenter();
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
