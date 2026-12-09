using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// Quest scene: publishes the Customer's head, right controller, held Gem Model and the
    /// Payment Card's position (while out of the Card Pocket) to the link's pose mailbox, so the
    /// Staff Console can show the Customer Avatar and the card marker. Warns when unwired.
    /// </summary>
    public sealed class CustomerPoseSource : MonoBehaviour
    {
        [Tooltip("The scene's StaffLinkBehaviour, which owns the pose mailbox.")]
        [SerializeField] private StaffLinkBehaviour _link;
        [Tooltip("The headset camera. Falls back to Camera.main.")]
        [SerializeField] private Transform _head;
        [Tooltip("The right Controller's grip pose (the Customer Avatar's reach target).")]
        [SerializeField] private Transform _rightController;
        [Tooltip("The rig's TeleportationProvider, including warp to the start point.")]
        [SerializeField] private TeleportationProvider _teleportationProvider;
        [Tooltip("The Storefront's WarpToStartBehaviour; its completed manual Warps cue the Staff "
            + "Console (#600). Falls back to the one found in the scene.")]
        [SerializeField] private WarpToStartBehaviour _warp;
        [Tooltip("The rig's JumpProvider. Falls back to the one found in the scene.")]
        [SerializeField] private JumpProvider _jumpProvider;
        [Tooltip("The rig's GravityProvider (tells when she lands). Falls back to the one found "
            + "in the scene.")]
        [SerializeField] private GravityProvider _gravityProvider;
        [Tooltip("The right hand's interactor; its selected Gem Model is shown in the Customer "
            + "Avatar's hand.")]
        [SerializeField] private XRBaseInteractor _rightInteractor;
        [Tooltip("The Customer's Payment Card; the Staff Console marks it while it is out of "
            + "the Card Pocket.")]
        [SerializeField] private PaymentCard _paymentCard;

        private ushort _teleportSequence;
        private bool _isAirborne;

        private void OnEnable()
        {
            if (_teleportationProvider != null)
                _teleportationProvider.locomotionEnded += OnTeleportApplied;
        }

        private void Start()
        {
            if (_warp == null) _warp = FindAnyObjectByType<WarpToStartBehaviour>();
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
            if (_rightController == null)
                Debug.LogWarning("CustomerPoseSource: right controller not wired; "
                    + "her hand will not follow.", this);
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
            if (_link != null) _link.CustomerPose.Clear();
        }

        private void OnTeleportApplied(LocomotionProvider provider) => _teleportSequence++;

        private bool TryGetPose(out CustomerPose pose)
        {
            pose = default;
            var head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
            if (head == null || _rightController == null) return false;

            pose.HeadX = head.position.x;
            pose.HeadY = head.position.y;
            pose.HeadZ = head.position.z;
            pose.HeadYawDegrees = head.eulerAngles.y;
            pose.TeleportSequence = _teleportSequence;
            pose.WarpSequence = _warp != null ? _warp.WarpSequence : (ushort)0;
            // isJumping ends with the upward push; the air time lasts until the gravity cast
            // hits the floor.
            _isAirborne = _jumpProvider != null
                && (_jumpProvider.isJumping
                    || (_isAirborne && _gravityProvider != null && !_gravityProvider.isGrounded));
            pose.IsAirborne = _isAirborne;
            var hand = _rightController;
            pose.HandX = hand.position.x;
            pose.HandY = hand.position.y;
            pose.HandZ = hand.position.z;
            pose.HandRotX = hand.rotation.x;
            pose.HandRotY = hand.rotation.y;
            pose.HandRotZ = hand.rotation.z;
            pose.HandRotW = hand.rotation.w;
            pose.GemCode = GemKeyCode.None;
            if (_rightInteractor != null && _rightInteractor.hasSelection
                && _rightInteractor.firstInteractableSelected is Component held
                && held.GetComponentInParent<GemModel>() is { } gem && gem.TryGetKey(out var key))
                pose.GemCode = GemKeyCode.Encode(key);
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
    }
}
