using System;
using System.Linq;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.Storefront;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// The Customer Avatar (the Alice prefab) on the Staff Console. While the Customer is connected
    /// it stands where the Customer stands, faces where they face (snapping on a teleport), reaches
    /// the right controller with Humanoid IK and shows the held Gem Model. The left arm just plays
    /// the idle clip. Needs a Humanoid Animator on this object whose controller has IK Pass ticked
    /// on the layer.
    /// Staff Console scene ONLY: never put this in the Quest scene or a prefab the Quest loads
    /// (nothing enforces it; the Cheryll prefab is shared with the Quest, so an asmdef platform
    /// exclusion is not safe).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CustomerAvatarDriver : MonoBehaviour
    {
        private const float IkBlendSeconds = 0.25f;
        private const float JumpBlendSeconds = 0.1f;
        // Held Gem sits this fraction of the way from the wrist to the middle finger's base.
        private const float PalmBlendFraction = 0.5f;
        // Same Animator parameters the Staff Avatar's controller (CheryllPreview) uses.
        private static readonly int s_idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int s_isMoving = Animator.StringToHash("IsMoving");
        private static readonly int s_walkHorizontal = Animator.StringToHash("WalkHorizontal");
        private static readonly int s_walkForward = Animator.StringToHash("WalkForward");
        private static readonly int s_gaitPlaybackRate = Animator.StringToHash("GaitPlaybackRate");
        private static readonly int s_jump = Animator.StringToHash("Base Layer.Jump");
        private static readonly int s_isGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int s_jumpPose = Animator.StringToHash("JumpPose");

        [Serializable]
        private struct HeldGem
        {
            [Tooltip("Cut of the Gem this prefab shows.")]
            public GemCut CutKind;
            [Tooltip("Color of the Gem this prefab shows.")]
            public GemColor ColorKind;
            [Tooltip("A visual-only copy of the Gem Model (no Rigidbody or grab component).")]
            public GameObject Prefab;
        }

        [Tooltip("The scene's StaffLinkBehaviour, which owns the pose mailbox.")]
        [SerializeField] private StaffLinkBehaviour _link;
        [Tooltip("World Y of the floor in meters; the feet go here.")]
        [SerializeField] private float _floorYMeters;
        [Tooltip("Extra rotation (Euler degrees) applied to the held Gem on top of its prefab "
            + "rotation; tune in the Inspector.")]
        [SerializeField] private Vector3 _gemOffsetEulerDegrees;
        [Tooltip("Short cue when the Customer's manual Warp arrives (#600). Empty = the HUD "
            + "notice chime.")]
        [SerializeField] private AudioClip _warpClip;
        [Tooltip("Optional effect spawned at Alice's arrival point on a Warp, destroyed after "
            + "2 s. Empty = a small ring made in code.")]
        [SerializeField] private GameObject _warpEffectPrefab;
        [Tooltip("One entry per Gem the Customer can hold.")]
        [SerializeField] private HeldGem[] _heldGems = Array.Empty<HeldGem>();

        private readonly CustomerPoseSmoother _smoother = new CustomerPoseSmoother();
        private readonly CustomerGait _gait =
            new CustomerGait(MovementSettings.Defaults.WalkSpeedMetersPerSecond);
        private readonly CustomerBodyYaw _bodyYaw = new CustomerBodyYaw();
        private readonly CustomerJump _jump = new CustomerJump();
        private readonly WarpCueTracker _warpCue = new WarpCueTracker();
        private bool _hasWalkParameters, _hasRateParameter, _hasJumpParameters;
        private bool _isWalking, _wasAirborne;
        private Transform _palm;
        private Animator _animator;
        private Renderer[] _renderers;
        private Transform _hand;
        private GameObject _heldInstance;
        private byte _heldCode = GemKeyCode.None;
        private Vector3 _handPosition;
        private Quaternion _handRotation = Quaternion.identity;
        private float _ikWeight;
        private bool _isVisible = true;
        private Transform _head;

        /// <summary>Shown: a Customer is linked and their pose is arriving.</summary>
        public bool IsVisible => _isVisible;

        /// <summary>Where to look at the Customer: the head bone, else the root.</summary>
        public Transform LookPoint => _head != null ? _head : transform;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _hand = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            _head = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;
            _palm = _animator.isHuman
                ? _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal)
                : null;
            _animator.applyRootMotion = false;
            // Cached once on purpose: the controller is fixed on the prefab and never swapped
            // at runtime.
            var parameters = _animator.runtimeAnimatorController != null
                ? _animator.parameters : null;
            _hasWalkParameters =
                HasParameter(parameters, s_isMoving, AnimatorControllerParameterType.Bool)
                && HasParameter(parameters, s_walkForward, AnimatorControllerParameterType.Float)
                && HasParameter(parameters, s_walkHorizontal,
                    AnimatorControllerParameterType.Float);
            _hasRateParameter = HasParameter(parameters, s_gaitPlaybackRate,
                AnimatorControllerParameterType.Float);
            _hasJumpParameters =
                HasParameter(parameters, s_isGrounded, AnimatorControllerParameterType.Bool)
                && HasParameter(parameters, s_jumpPose, AnimatorControllerParameterType.Float);
            if (!_hasRateParameter)
                Debug.LogWarning("CustomerAvatarDriver: the Animator controller lacks "
                    + "GaitPlaybackRate; her feet will slide at speeds other than the Staff walk "
                    + "speed.", this);
            if (!_hasJumpParameters)
                Debug.LogWarning("CustomerAvatarDriver: the Animator controller lacks "
                    + "IsGrounded/JumpPose; the Customer Avatar will not jump.", this);
            if (!_hasWalkParameters)
                Debug.LogWarning("CustomerAvatarDriver: the Animator controller lacks "
                    + "IsMoving/WalkForward/WalkHorizontal; the Customer Avatar will not walk. "
                    + "Assign the Alice controller.", this);
            if (_hand == null)
                Debug.LogWarning("CustomerAvatarDriver: no Humanoid right hand; "
                    + "the arm will not reach.", this);
            if (_link == null)
                Debug.LogWarning("CustomerAvatarDriver: link not wired; "
                    + "the Customer Avatar stays hidden.", this);
            SetVisible(false);
        }

        private void Update()
        {
            var mailbox = _link != null ? _link.CustomerPose : null;
            var isAvailable = mailbox != null && mailbox.IsAvailable;
            SetVisible(isAvailable);
            var targetWeight = isAvailable && _hand != null ? 1f : 0f;
            _ikWeight = Mathf.MoveTowards(_ikWeight, targetWeight, Time.deltaTime / IkBlendSeconds);
            if (!isAvailable)
            {
                _smoother.Reset();
                _gait.Reset();
                _bodyYaw.Reset();
                _jump.Reset();
                _warpCue.Reset();
                _isWalking = _wasAirborne = false;
                return;
            }

            var pose = mailbox.Latest;
            var body = _smoother.Step(pose.HeadX, pose.HeadY, pose.HeadZ, pose.HeadYawDegrees,
                Time.deltaTime, pose.TeleportSequence);
            body.YawDegrees = _bodyYaw.Step(body.YawDegrees, _isWalking, Time.deltaTime,
                body.IsSnap);
            // A teleport mid-air must not keep the old grounded head height.
            if (body.IsSnap) _jump.Reset();
            _jump.Step(body.Y, pose.IsAirborne);
            var lift = _hasJumpParameters ? _jump.LiftMeters : 0f;
            transform.SetPositionAndRotation(
                new Vector3(body.X, _floorYMeters + lift, body.Z),
                Quaternion.Euler(0f, body.YawDegrees, 0f));
            if (_warpCue.IsNewWarp(pose.WarpSequence)) PlayWarpCue(transform.position);
            if (_hasJumpParameters) DriveJump(pose.IsAirborne);
            if (_hasWalkParameters)
            {
                var gait = _gait.Step(body, Time.deltaTime);
                _isWalking = gait.IsMoving;
                if (_hasRateParameter) _animator.SetFloat(s_gaitPlaybackRate, gait.PlaybackRate);
                _animator.SetBool(s_isMoving, gait.IsMoving);
                _animator.SetFloat(s_walkForward, gait.Forward);
                _animator.SetFloat(s_walkHorizontal, gait.Right);
                if (body.IsSnap && !pose.IsAirborne) _animator.Play(s_idle, 0, 0f);
            }
            _handPosition = new Vector3(pose.HandX, pose.HandY, pose.HandZ);
            _handRotation = new Quaternion(
                pose.HandRotX, pose.HandRotY, pose.HandRotZ, pose.HandRotW);
            ShowHeldGem(pose.GemCode);
        }

        private void PlayWarpCue(Vector3 arrival)
        {
            WarpCue.Play(_warpClip);
            if (_warpEffectPrefab == null) { WarpCue.SpawnRing(arrival); return; }
            Destroy(Instantiate(_warpEffectPrefab, arrival, Quaternion.identity), 2f);
        }

        private void DriveJump(bool isAirborne)
        {
            _animator.SetBool(s_isGrounded, !isAirborne);
            if (!isAirborne) { _wasAirborne = false; return; }
            _animator.SetFloat(s_jumpPose, _jump.Pose);
            if (!_wasAirborne) _animator.CrossFadeInFixedTime(s_jump, JumpBlendSeconds, 0);
            _wasAirborne = true;
        }

        private static bool HasParameter(AnimatorControllerParameter[] parameters, int nameHash,
            AnimatorControllerParameterType type) =>
            parameters != null && parameters.Any(p => p.nameHash == nameHash && p.type == type);

        private void OnAnimatorIK(int layerIndex)
        {
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _ikWeight);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _ikWeight);
            if (_ikWeight <= 0f) return;
            _animator.SetIKPosition(AvatarIKGoal.RightHand, _handPosition);
            _animator.SetIKRotation(AvatarIKGoal.RightHand, _handRotation);
        }

        private void SetVisible(bool isVisible)
        {
            if (isVisible == _isVisible) return;
            _isVisible = isVisible;
            foreach (var renderer in _renderers)
                if (renderer != null) renderer.enabled = isVisible;
            if (!isVisible) ShowHeldGem(GemKeyCode.None);
        }

        private void ShowHeldGem(byte code)
        {
            if (code == _heldCode) return;
            _heldCode = code;
            if (_heldInstance != null) Destroy(_heldInstance);
            _heldInstance = null;
            if (_hand == null || !GemKeyCode.TryDecode(code, out var key)) return;
            foreach (var gem in _heldGems)
            {
                if (gem.CutKind != key.Cut || gem.ColorKind != key.Color
                    || gem.Prefab == null) continue;
                _heldInstance = Instantiate(gem.Prefab, _hand);
                // The wrist origin sits inside the hand mesh; hold the Gem at the palm.
                var palm = _palm != null
                    ? Vector3.Lerp(_hand.position, _palm.position, PalmBlendFraction)
                    : _hand.position;
                // The hand bone's lossy scale multiplies the prefab's scale.
                var rotation = _hand.rotation * Quaternion.Euler(_gemOffsetEulerDegrees)
                    * gem.Prefab.transform.rotation;
                _heldInstance.transform.SetPositionAndRotation(palm, rotation);
                return;
            }
            Debug.LogWarning($"CustomerAvatarDriver: no Gem prefab wired for {key}.", this);
        }
    }
}
