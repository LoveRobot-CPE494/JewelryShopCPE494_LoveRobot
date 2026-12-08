using System;
using System.Linq;
using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>Retargets the three tracked poses to the Staff Console's Humanoid Alice rig.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CustomerAvatarDriver : MonoBehaviour
    {
        private const float IkBlendSeconds = 0.25f;
        private const float JumpBlendSeconds = 0.1f;
        private const float PoseFollowRatePerSecond = 15f;
        private const float MaximumHeadTurnDegrees = 85f;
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

        [Serializable]
        private struct ArmSettings
        {
            [Tooltip("Wrist offset in grip space, in meters.")]
            public Vector3 WristOffsetMeters;
            [Tooltip("Wrist rotation offset in grip space, in degrees.")]
            public Vector3 WristOffsetDegrees;
            [Tooltip("Elbow hint offset from the shoulder in body space, in meters.")]
            public Vector3 ElbowHintMeters;
        }

        private sealed class Arm
        {
            public readonly Transform Shoulder;
            public readonly Transform Wrist;
            public readonly Transform Palm;
            public readonly float UpperLength;
            public readonly float LowerLength;
            public Pose Target;
            public float Weight;

            public Arm(Animator animator, HumanBodyBones shoulder, HumanBodyBones elbow,
                HumanBodyBones wrist, HumanBodyBones palm)
            {
                if (!animator.isHuman) return;
                Shoulder = animator.GetBoneTransform(shoulder);
                var elbowBone = animator.GetBoneTransform(elbow);
                Wrist = animator.GetBoneTransform(wrist);
                Palm = animator.GetBoneTransform(palm);
                if (Wrist == null || elbowBone == null || Shoulder == null) return;
                UpperLength = Vector3.Distance(Shoulder.position, elbowBone.position);
                LowerLength = Vector3.Distance(elbowBone.position, Wrist.position);
            }

            public bool CanReach => UpperLength > 0f && LowerLength > 0f;
        }

        [Tooltip("The scene's StaffLinkBehaviour, which owns the pose mailbox.")]
        [SerializeField] private StaffLinkBehaviour _link;
        [Tooltip("World Y of the floor in meters; the feet go here.")]
        [SerializeField] private float _floorYMeters;
        [Tooltip("Extra rotation (Euler degrees) applied to the held Gem on top of its prefab "
            + "rotation; tune in the Inspector.")]
        [SerializeField] private Vector3 _gemOffsetEulerDegrees;
        [Tooltip("One entry per Gem the Customer can hold.")]
        [SerializeField] private HeldGem[] _heldGems = Array.Empty<HeldGem>();
        [SerializeField] private ArmSettings _leftArmSettings = new()
        {
            WristOffsetMeters = new Vector3(0f, 0f, -0.035f),
            ElbowHintMeters = new Vector3(-0.25f, -0.30f, 0.08f),
        };
        [SerializeField] private ArmSettings _rightArmSettings = new()
        {
            WristOffsetMeters = new Vector3(0f, 0f, -0.035f),
            ElbowHintMeters = new Vector3(0.25f, -0.30f, 0.08f),
        };

        private readonly CustomerPoseSmoother _smoother = new CustomerPoseSmoother();
        private readonly CustomerGait _gait =
            new CustomerGait(MovementSettings.Defaults.WalkSpeedMetersPerSecond);
        private readonly CustomerBodyYaw _bodyYaw = new CustomerBodyYaw();
        private readonly CustomerJump _jump = new CustomerJump();
        private bool _hasWalkParameters, _hasRateParameter, _hasJumpParameters;
        private bool _isWalking, _wasAirborne;
        private Animator _animator;
        private Renderer[] _renderers;
        private Arm _leftArm, _rightArm;
        private GameObject _heldInstance;
        private byte _heldCode = GemKeyCode.None;
        private CustomerHand _heldHand;
        private uint _streamVersion;
        private bool _isVisible = true;
        private Transform _head;
        private Quaternion _headRestRotation, _headRotation;
        private float _headWeight;

        /// <summary>Shown: a Customer is linked and their pose is arriving.</summary>
        public bool IsVisible => _isVisible;

        /// <summary>Where to look at the Customer: the head bone, else the root.</summary>
        public Transform LookPoint => _head != null ? _head : transform;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _leftArm = new Arm(_animator, HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                HumanBodyBones.LeftMiddleProximal);
            _rightArm = new Arm(_animator, HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                HumanBodyBones.RightMiddleProximal);
            _head = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (_head != null)
                _headRestRotation = Quaternion.Inverse(transform.rotation) * _head.rotation;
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
            if (!_leftArm.CanReach || !_rightArm.CanReach || _head == null)
                Debug.LogWarning("CustomerAvatarDriver: Alice needs Humanoid arm and head bones.",
                    this);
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
            if (!isAvailable) return;

            var pose = mailbox.Latest;
            if (_streamVersion != mailbox.StreamVersion)
            {
                _streamVersion = mailbox.StreamVersion;
                _smoother.Reset();
            }

            var body = _smoother.Step(pose.BodyX, pose.Head.Y, pose.BodyZ, pose.HeadYawDegrees,
                Time.deltaTime, pose.ResetSequence);
            body.YawDegrees = _bodyYaw.Step(body.YawDegrees, _isWalking, Time.deltaTime,
                body.IsSnap);
            // A teleport mid-air must not keep the old grounded head height.
            if (body.IsSnap)
            {
                _jump.Reset();
                _wasAirborne = false;
            }
            _jump.Step(body.Y, pose.IsAirborne);
            var lift = _hasJumpParameters ? _jump.LiftMeters : 0f;
            transform.SetPositionAndRotation(
                new Vector3(body.X, _floorYMeters + lift, body.Z),
                Quaternion.Euler(0f, body.YawDegrees, 0f));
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
            var blend = Time.deltaTime / IkBlendSeconds;
            var follow = 1f - Mathf.Exp(-PoseFollowRatePerSecond * Time.deltaTime);
            if (pose.Head.IsTracked)
                _headRotation = body.IsSnap || _headWeight <= 0f ? RotationOf(pose.Head)
                    : Quaternion.Slerp(_headRotation, RotationOf(pose.Head), follow);
            _headWeight = BlendWeight(_headWeight, pose.Head.IsTracked, body.IsSnap, blend);
            UpdateArm(_leftArm, pose.LeftGrip, body.IsSnap, blend, follow);
            UpdateArm(_rightArm, pose.RightGrip, body.IsSnap, blend, follow);
            ShowHeldGem(pose.GemCode, pose.GemHand);
        }

        private static float BlendWeight(float weight, bool isTracked, bool isSnap, float blend)
        {
            var targetWeight = isTracked ? 1f : 0f;
            return isSnap ? targetWeight : Mathf.MoveTowards(weight, targetWeight, blend);
        }

        private static Quaternion RotationOf(in CustomerTrackedPose pose) =>
            new Quaternion(pose.RotationX, pose.RotationY, pose.RotationZ, pose.RotationW);

        private static void UpdateArm(Arm arm, in CustomerTrackedPose pose, bool isSnap,
            float blend, float follow)
        {
            var isTracked = arm.CanReach && pose.IsTracked;
            if (isTracked)
            {
                var position = new Vector3(pose.X, pose.Y, pose.Z);
                var rotation = RotationOf(pose);
                arm.Target = isSnap || arm.Weight <= 0f ? new Pose(position, rotation)
                    : new Pose(Vector3.Lerp(arm.Target.position, position, follow),
                        Quaternion.Slerp(arm.Target.rotation, rotation, follow));
            }
            arm.Weight = BlendWeight(arm.Weight, isTracked, isSnap, blend);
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
            if (layerIndex != 0 || !_animator.isHuman) return;
            if (_head != null && _headWeight > 0f && _isVisible)
            {
                var facing = Quaternion.RotateTowards(transform.rotation, _headRotation,
                    MaximumHeadTurnDegrees);
                var localRotation = Quaternion.Inverse(_head.parent.rotation)
                    * facing * _headRestRotation;
                _animator.SetBoneLocalRotation(HumanBodyBones.Head,
                    Quaternion.Slerp(_head.localRotation, localRotation, _headWeight));
            }
            ApplyArm(_leftArm, _leftArmSettings, AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow);
            ApplyArm(_rightArm, _rightArmSettings, AvatarIKGoal.RightHand, AvatarIKHint.RightElbow);
        }

        private void ApplyArm(Arm arm, in ArmSettings settings, AvatarIKGoal hand,
            AvatarIKHint elbow)
        {
            var weight = _isVisible ? arm.Weight : 0f;
            _animator.SetIKPositionWeight(hand, weight);
            _animator.SetIKRotationWeight(hand, weight);
            _animator.SetIKHintPositionWeight(elbow, weight * 0.75f);
            if (weight <= 0f) return;

            var grip = arm.Target;
            var wrist = grip.position + grip.rotation * settings.WristOffsetMeters;
            var reach = wrist - arm.Shoulder.position;
            var length = reach.magnitude;
            var direction = length > 0.001f ? reach / length : transform.forward;

            // Stay off both singularities of the two-bone chain (fully straight or folded).
            var maxReach = (arm.UpperLength + arm.LowerLength) * 0.97f;
            var minReach = Mathf.Min(maxReach, Mathf.Abs(arm.UpperLength - arm.LowerLength) + 0.03f);
            _animator.SetIKPosition(hand,
                arm.Shoulder.position + direction * Mathf.Clamp(length, minReach, maxReach));
            _animator.SetIKRotation(hand,
                grip.rotation * Quaternion.Euler(settings.WristOffsetDegrees));
            _animator.SetIKHintPosition(elbow,
                arm.Shoulder.position + transform.rotation * settings.ElbowHintMeters);
        }

        private void SetVisible(bool isVisible)
        {
            if (isVisible == _isVisible) return;
            _isVisible = isVisible;
            foreach (var renderer in _renderers)
                if (renderer != null) renderer.enabled = isVisible;
            if (!isVisible) ShowHeldGem(GemKeyCode.None, CustomerHand.None);
        }

        private void ShowHeldGem(byte code, CustomerHand hand)
        {
            if (code == _heldCode && hand == _heldHand) return;
            _heldCode = code;
            _heldHand = hand;
            if (_heldInstance != null)
            {
                _heldInstance.SetActive(false);
                Destroy(_heldInstance);
                _heldInstance = null;
            }
            var arm = hand switch
            {
                CustomerHand.Left => _leftArm,
                CustomerHand.Right => _rightArm,
                _ => null,
            };
            if (arm?.Wrist == null || !GemKeyCode.TryDecode(code, out var key)) return;
            foreach (var gem in _heldGems)
            {
                if (gem.CutKind != key.Cut || gem.ColorKind != key.Color
                    || gem.Prefab == null) continue;
                _heldInstance = Instantiate(gem.Prefab, arm.Wrist, false);
                var palm = arm.Palm != null
                    ? arm.Wrist.InverseTransformPoint(arm.Palm.position) * PalmBlendFraction
                    : Vector3.zero;
                var rotation = Quaternion.Euler(_gemOffsetEulerDegrees)
                    * gem.Prefab.transform.rotation;
                _heldInstance.transform.SetLocalPositionAndRotation(palm, rotation);
                return;
            }
            Debug.LogWarning($"CustomerAvatarDriver: no Gem prefab wired for {key}.", this);
        }
    }
}
