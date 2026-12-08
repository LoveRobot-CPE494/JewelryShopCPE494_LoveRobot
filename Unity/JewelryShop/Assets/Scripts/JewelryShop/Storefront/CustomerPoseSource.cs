using System.Collections.Generic;
using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>Publishes the three tracked poses, held Gem, and Payment Card to Staff Link.</summary>
    public sealed class CustomerPoseSource : MonoBehaviour
    {
        private const float LeanRadiusMeters = 0.20f;

        [Tooltip("The scene's StaffLinkBehaviour, which owns the pose mailbox.")]
        [SerializeField] private StaffLinkBehaviour _link;
        [Tooltip("The headset camera. Falls back to Camera.main.")]
        [SerializeField] private Transform _head;
        [Tooltip("The left Controller's grip model, which reads its OpenXR grip actions.")]
        [SerializeField] private ControllerGripModel _leftGrip;
        [Tooltip("The right Controller's grip model, which reads its OpenXR grip actions.")]
        [SerializeField] private ControllerGripModel _rightGrip;
        [Tooltip("The rig's TeleportationProvider, including warp to the start point.")]
        [SerializeField] private TeleportationProvider _teleportationProvider;
        [Tooltip("The rig's JumpProvider. Falls back to the one found in the scene.")]
        [SerializeField] private JumpProvider _jumpProvider;
        [Tooltip("The rig's GravityProvider (tells when she lands). Falls back to the one found "
            + "in the scene.")]
        [SerializeField] private GravityProvider _gravityProvider;
        [Tooltip("The left hand's interactor; its selected Gem Model is shown in Alice's hand.")]
        [SerializeField] private XRBaseInteractor _leftInteractor;
        [Tooltip("The right hand's interactor; its selected Gem Model is shown in the Customer "
            + "Avatar's hand.")]
        [SerializeField] private XRBaseInteractor _rightInteractor;
        [Tooltip("The Customer's Payment Card; the Staff Console marks it while it is out of "
            + "the Card Pocket.")]
        [SerializeField] private PaymentCard _paymentCard;

        private readonly List<XRInputSubsystem> _inputSubsystems = new();
        private InputAction _headTrackingState;
        private Vector3 _bodyAnchor;
        private float _headYawDegrees;
        private ushort _resetSequence;
        private CustomerHand _gemHand;
        private bool _hasBodyAnchor;
        private bool _needsAnchorReset;
        private bool _hasPublishedUntrackedReset;
        private bool _isAirborne;

        private void OnEnable()
        {
            if (_teleportationProvider != null)
                _teleportationProvider.locomotionEnded += OnTeleportApplied;

            SubsystemManager.GetSubsystems(_inputSubsystems);
            foreach (var subsystem in _inputSubsystems)
                subsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
            ResetPlacement();
        }

        private void Start()
        {
            if (_head == null && Camera.main != null) _head = Camera.main.transform;
            if (_head != null && _head.TryGetComponent(out TrackedPoseDriver driver))
                _headTrackingState = driver.trackingStateInput.action;
            if (_headTrackingState == null)
                Debug.LogWarning("CustomerPoseSource: headset tracking action not wired.", this);
            if (_jumpProvider == null) _jumpProvider = FindAnyObjectByType<JumpProvider>();
            if (_gravityProvider == null)
                _gravityProvider = FindAnyObjectByType<GravityProvider>();
            if (_jumpProvider == null)
                Debug.LogWarning("CustomerPoseSource: no JumpProvider found; "
                    + "the Customer Avatar will not jump.", this);
            else if (_gravityProvider == null)
                Debug.LogWarning("CustomerPoseSource: no GravityProvider found; "
                    + "the Customer Avatar leaves the air when the jump push ends, "
                    + "not when she lands.", this);
            if (_link == null)
                Debug.LogWarning("CustomerPoseSource: link not wired; "
                    + "the Staff Console sees no Customer Avatar.", this);
            if (_leftGrip == null || _leftInteractor == null)
                Debug.LogWarning("CustomerPoseSource: left grip or interactor not wired.", this);
            if (_rightGrip == null || _rightInteractor == null)
                Debug.LogWarning("CustomerPoseSource: right grip or interactor not wired.", this);
            if (_teleportationProvider == null)
                Debug.LogWarning("CustomerPoseSource: teleport provider not wired.", this);
            if (_paymentCard == null)
                Debug.LogWarning("CustomerPoseSource: Payment Card not wired; the Staff Console "
                    + "shows no card marker.", this);
        }

        private void LateUpdate()
        {
            if (_link == null) return;
            if (TryGetPose(out var pose)) _link.CustomerPose.Publish(pose);
            else _link.CustomerPose.Clear();
        }

        private void OnDisable()
        {
            if (_teleportationProvider != null)
                _teleportationProvider.locomotionEnded -= OnTeleportApplied;
            foreach (var subsystem in _inputSubsystems)
                subsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
            _inputSubsystems.Clear();
            if (_link != null) _link.CustomerPose.Clear();
        }

        private void OnTeleportApplied(LocomotionProvider provider) => ResetPlacement();

        private void OnTrackingOriginUpdated(XRInputSubsystem subsystem) => ResetPlacement();

        private void ResetPlacement()
        {
            _resetSequence++;
            _needsAnchorReset = true;
        }

        private bool TryGetPose(out CustomerPose pose)
        {
            pose = default;
            if (_head == null) return false;

            var isHeadTracked = _headTrackingState != null
                && ControllerGripModel.IsTracked(_headTrackingState.ReadValue<int>());
            if (!_hasBodyAnchor && !isHeadTracked) return false;

            _head.GetPositionAndRotation(out var headPosition, out var headRotation);
            if (isHeadTracked)
            {
                UpdateBodyAnchor();
                var forward = headRotation * Vector3.forward;
                if (forward.x * forward.x + forward.z * forward.z > 0.01f)
                    _headYawDegrees = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }
            else if (_needsAnchorReset)
            {
                _hasPublishedUntrackedReset = true;
            }
            var trackingSpace = _head.parent;
            var bodyPosition = trackingSpace != null
                ? trackingSpace.TransformPoint(_bodyAnchor) : _bodyAnchor;
            pose.Head = ToTrackedPose(new Pose(headPosition, headRotation), isHeadTracked);
            pose.BodyX = bodyPosition.x;
            pose.BodyZ = bodyPosition.z;
            pose.HeadYawDegrees = _headYawDegrees;
            pose.ResetSequence = _resetSequence;
            // isJumping ends with the upward push; the air time lasts until the gravity cast
            // hits the floor.
            _isAirborne = _jumpProvider != null
                && (_jumpProvider.isJumping
                    || (_isAirborne && _gravityProvider != null && !_gravityProvider.isGrounded));
            pose.IsAirborne = _isAirborne;
            pose.LeftGrip = ReadGrip(_leftGrip);
            pose.RightGrip = ReadGrip(_rightGrip);
            ReadHeldGem(ref pose);
            // In the pocket it follows the Customer, so its position is left at zero: no resends.
            if (_paymentCard != null && !_paymentCard.IsHome)
            {
                _paymentCard.transform.GetPositionAndRotation(out var card, out var cardRotation);
                pose.IsCardOut = true;
                pose.CardX = card.x;
                pose.CardY = card.y;
                pose.CardZ = card.z;
                pose.CardRotX = cardRotation.x;
                pose.CardRotY = cardRotation.y;
                pose.CardRotZ = cardRotation.z;
                pose.CardRotW = cardRotation.w;
            }
            return true;
        }

        private void UpdateBodyAnchor()
        {
            var headOnFloor = _head.localPosition;
            headOnFloor.y = 0f;
            if (_needsAnchorReset)
            {
                // If the reset went out before the headset returned, snap once more at reanchor.
                if (_hasPublishedUntrackedReset) _resetSequence++;
                _hasPublishedUntrackedReset = false;
                _bodyAnchor = headOnFloor;
                _needsAnchorReset = false;
                _hasBodyAnchor = true;
                return;
            }

            // The rig carries the anchor during locomotion. A small lean within it leaves
            // the feet planted, while a room-scale step moves the anchor beyond that radius.
            var distance = Vector3.Distance(_bodyAnchor, headOnFloor);
            if (distance > LeanRadiusMeters)
                _bodyAnchor = Vector3.MoveTowards(_bodyAnchor, headOnFloor,
                    distance - LeanRadiusMeters);
        }

        private static CustomerTrackedPose ReadGrip(ControllerGripModel model) =>
            model != null && model.TryGetWorldGrip(out var grip)
                ? ToTrackedPose(grip, true) : default;

        private static CustomerTrackedPose ToTrackedPose(Pose pose, bool isTracked) => new()
        {
            IsTracked = isTracked,
            X = pose.position.x, Y = pose.position.y, Z = pose.position.z,
            RotationX = pose.rotation.x, RotationY = pose.rotation.y,
            RotationZ = pose.rotation.z, RotationW = pose.rotation.w,
        };

        private void ReadHeldGem(ref CustomerPose pose)
        {
            // Keep the current hand if both report selection in the same frame.
            if (_gemHand == CustomerHand.Left && TryGetGem(_leftInteractor, out pose.GemCode))
            {
                pose.GemHand = CustomerHand.Left;
                return;
            }
            if (TryGetGem(_rightInteractor, out pose.GemCode))
                _gemHand = CustomerHand.Right;
            else
                _gemHand = TryGetGem(_leftInteractor, out pose.GemCode)
                    ? CustomerHand.Left : CustomerHand.None;
            pose.GemHand = _gemHand;
        }

        private static bool TryGetGem(XRBaseInteractor interactor, out byte code)
        {
            code = GemKeyCode.None;
            if (interactor == null || !interactor.hasSelection
                || interactor.firstInteractableSelected is not Component held
                || held.GetComponentInParent<GemModel>() is not { } gem
                || !gem.TryGetKey(out var key))
                return false;
            code = GemKeyCode.Encode(key);
            return true;
        }
    }
}
