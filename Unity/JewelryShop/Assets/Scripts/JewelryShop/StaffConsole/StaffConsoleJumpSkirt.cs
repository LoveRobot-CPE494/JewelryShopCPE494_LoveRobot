using System.Linq;
using JewelryShop.Core;
using UniGLTF.SpringBoneJobs;
using UniGLTF.SpringBoneJobs.Blittables;
using UnityEngine;
using UniVRM10;

namespace JewelryShop.StaffConsole
{
    /// <summary>Keeps Cheryll's (and Alice's) skirt draped through strides, jumps and bows.
    /// Without a <see cref="StaffConsoleMovement"/> it reads the jump from the Animator's
    /// "Jump" tag.</summary>
    [DefaultExecutionOrder(10990)] // Apply the pose before Vrm10Instance solves the springs.
    public sealed class StaffConsoleJumpSkirt : MonoBehaviour
    {
        private const float BustJumpSwingDegrees = 2f;
        private const float BustJumpMinimumDrag = 0.8f;
        // The seat capsule: top 8 cm under the hips (the bench surface in Sitting_Idle), as deep
        // as the bench (40 cm) and centred 5 cm behind the hips.
        private const float SeatColliderRadiusMeters = 0.2f;
        private const float SeatColliderHalfWidthMeters = 0.6f;
        private const float SeatTopBelowHipsMeters = 0.08f;
        private const float SeatColliderBehindHipsMeters = 0.05f;
        private const float ParkedSeatColliderMeters = 10f; // standing: far below her feet
        private const float SeatedSkirtStiffness = 0.4f;
        private const float SeatedFrontSkirtStiffness = 0.2f;
        private const float SeatedSkirtDrag = 0.4f;
        private static readonly int s_runBlend = Animator.StringToHash("RunBlend");
        private static readonly int s_seated = Animator.StringToHash("Seated");

        [SerializeField] private Vrm10Instance _avatar;
        [SerializeField] private StaffConsoleMovement _movement;
        [SerializeField] private StaffSkirtConfig _skirtConfig;

        private Transform _hips;
        private Transform _leftKnee;
        private Transform _rightKnee;
        private Animator _animator;
        private (Transform Bone, Pose ParentPose, Pose HipsPose, bool IsFront)[] _anchors;
        private VRM10SpringBoneJoint[] _skirtJoints;
        private VRM10SpringBoneJoint[] _bustJoints;
        private IVrm10SpringBoneRuntime _springs;
        private SkirtSettings _skirt;
        private bool _isLimited;
        private bool _hasRunBlend;
        private bool _hasSeated;
        private float _jumpFlareDegrees;
        private float _runClearanceMeters;
        private float _seatWeight;
        private VRM10SpringBoneJoint[] _frontSkirtJoints;
        private Transform _seatCollider;
        private bool _isSeatDraped;
        private (Transform Joint, Quaternion LocalRotation)[] _seatedPose;

        private void Awake()
        {
            if (_skirtConfig == null)
                Debug.LogWarning("No Skirt Config assigned; using defaults.", this);
            _skirt = _skirtConfig != null ? _skirtConfig.Settings : SkirtSettings.Defaults;
            _hips = _avatar != null ? _avatar.Humanoid.Hips : null;
            _animator = GetComponent<Animator>();
            if (_hips == null || _animator == null)
            {
                Debug.LogWarning("StaffConsoleJumpSkirt needs a VRM avatar and Animator.", this);
                enabled = false;
                return;
            }

            // Alice (the Customer Avatar) has no RunBlend; she never runs.
            _hasRunBlend = _animator.parameters.Any(p =>
                p.nameHash == s_runBlend && p.type == AnimatorControllerParameterType.Float);
            _hasSeated = _animator.parameters.Any(p =>
                p.nameHash == s_seated && p.type == AnimatorControllerParameterType.Bool);
            _leftKnee = _avatar.Humanoid.LeftLowerLeg;
            _rightKnee = _avatar.Humanoid.RightLowerLeg;
            var chains = _avatar.SpringBone.Springs
                .Where(chain => chain.Name == "Skirt" && chain.Joints.Count > 0 &&
                    chain.Joints[0] != null && chain.Joints[0].transform.parent != null)
                .ToArray();
            _anchors = chains.GroupBy(chain => chain.Joints[0].transform.parent)
                .Select(group => (Bone: group.Key, IsFront: IsFrontChain(group.First())))
                .Select(entry => (entry.Bone, new Pose(entry.Bone.localPosition,
                    entry.Bone.localRotation),
                    new Pose(_hips.InverseTransformPoint(entry.Bone.position),
                        Quaternion.Inverse(_hips.rotation) * entry.Bone.rotation), entry.IsFront))
                .ToArray();
            _skirtJoints = chains.SelectMany(chain => chain.Joints)
                .Where(joint => joint != null)
                .Distinct()
                .ToArray();
            _bustJoints = _avatar.SpringBone.Springs
                .Where(chain => chain.Name == "Bust")
                .SelectMany(chain => chain.Joints)
                .Where(joint => joint != null)
                .Distinct()
                .ToArray();
            _frontSkirtJoints = chains.Where(IsFrontChain)
                .SelectMany(chain => chain.Joints)
                .Where(joint => joint != null)
                .ToArray();
            if (chains.Length > 0)
                AddSeatCollider(chains.Where(chain => !IsFrontChain(chain)));
            _seatedPose = SeatedPoseOf(_skirtJoints);
            if (_hasSeated)
            {
                gameObject.AddComponent<StaffConsoleSeatedSkirtLock>().Init(this);
                gameObject.AddComponent<StaffConsoleSeatedSkirtLining>().Init(_animator);
            }

            if (_anchors.Length == 0)
            {
                Debug.LogWarning("StaffConsoleJumpSkirt could not find skirt springs.", this);
                enabled = _bustJoints.Length > 0;
            }
        }

        private static bool IsFrontChain(Vrm10InstanceSpringBone.Spring chain) =>
            chain.Joints[0].name.Contains("Front"); // VRoid names: J_Sec_L_SkirtFront1_01

        // A bench-shaped capsule under her seat. Back and side panels rest on it and fold over
        // its edges; the front panels skip it to fall over the knees.
        private void AddSeatCollider(System.Collections.Generic.IEnumerable<Vrm10InstanceSpringBone.Spring> chains)
        {
            _seatCollider = new GameObject("Skirt Seat Collider").transform;
            _seatCollider.SetParent(transform, false);
            ParkSeatCollider();
            var collider = _seatCollider.gameObject.AddComponent<VRM10SpringBoneCollider>();
            collider.ColliderType = VRM10SpringBoneColliderTypes.Capsule;
            collider.Radius = SeatColliderRadiusMeters;
            collider.Offset = Vector3.left * SeatColliderHalfWidthMeters;
            collider.Tail = Vector3.right * SeatColliderHalfWidthMeters;
            var group = _seatCollider.gameObject.AddComponent<VRM10SpringBoneColliderGroup>();
            group.Name = "Seat";
            group.Colliders.Add(collider);
            _avatar.SpringBone.ColliderGroups.Add(group);
            foreach (var chain in chains)
                chain.ColliderGroups.Add(group);
        }

        private void Start()
        {
            // The runtime may already be built from the avatar's springs: rebuild it with the seat.
            if (_seatCollider != null)
                _avatar.Runtime.SpringBone.ReconstructSpringBone();
        }

        private void ParkSeatCollider() =>
            _seatCollider.localPosition = Vector3.down * ParkedSeatColliderMeters;

        // The Seated Skirt Lock: the joints the config's captured pose names. Empty (no lock,
        // the springs drape alone) without a config or a capture.
        private (Transform, Quaternion)[] SeatedPoseOf(VRM10SpringBoneJoint[] joints)
        {
            if (_skirtConfig == null)
                return System.Array.Empty<(Transform, Quaternion)>();
            var byName = joints.GroupBy(joint => joint.name)
                .ToDictionary(group => group.Key, group => group.First().transform);
            var pose = _skirtConfig.SeatedPose
                .Where(entry => byName.ContainsKey(entry.Joint))
                .Select(entry => (byName[entry.Joint], entry.LocalRotation))
                .ToArray();
            if (pose.Length < _skirtConfig.SeatedPose.Count)
                Debug.LogWarning("Some Seated Skirt Lock joints are not on this avatar.", this);
            return pose;
        }

        /// <summary>How much of the seated skirt pose covers the lap.</summary>
        internal float SeatWeight => _seatWeight;

        /// <summary>The Seated Skirt Lock shape that <see cref="StaffConsoleSeatedSkirtLock"/>
        /// holds while seated.</summary>
        internal (Transform Joint, Quaternion LocalRotation)[] SeatedPose => _seatedPose;

#if UNITY_EDITOR
        // Seated in Play Mode with the skirt looking right: store its shape as the lock.
        [ContextMenu("Capture Seated Skirt Pose")]
        private void CaptureSeatedPose()
        {
            if (!Application.isPlaying || _skirtConfig == null || _skirtJoints == null)
            {
                Debug.LogWarning("Capture the seated skirt in Play Mode, with a Skirt Config.",
                    this);
                return;
            }
            _skirtConfig.SetSeatedPose(_skirtJoints.Select(joint => new SeatedSkirtJoint
            {
                Joint = joint.name,
                LocalRotation = joint.transform.localRotation,
            }).ToArray());
            UnityEditor.EditorUtility.SetDirty(_skirtConfig);
            UnityEditor.AssetDatabase.SaveAssets();
            _seatedPose = SeatedPoseOf(_skirtJoints);
            Debug.Log($"Captured {_seatedPose.Length} seated skirt joints.", this);
        }
#endif

        private void LateUpdate()
        {
            var isSeated = _hasSeated && _animator.GetBool(s_seated);
            UpdateSeatPoseWeights(isSeated);
            UpdateSeatDrape(isSeated);

            // The Storefront replica gets its jump state and run blend through NetworkAnimator.
            var isJumping = _movement != null ? _movement.IsJumping :
                _animator.GetCurrentAnimatorStateInfo(0).IsTag("Jump") ||
                _animator.GetNextAnimatorStateInfo(0).IsTag("Jump");
            var flareStepDegrees = _skirt.FlareSpeedDegreesPerSecond * Time.deltaTime;
            _jumpFlareDegrees = Mathf.MoveTowards(_jumpFlareDegrees,
                isJumping ? _skirt.FlareDegrees : 0f, flareStepDegrees);
            var runWeight = _movement != null ? _movement.RunBlend :
                _hasRunBlend ? _animator.GetFloat(s_runBlend) : 0f;
            var kneeLeadMeters = _leftKnee != null && _rightKnee != null ? Mathf.Max(
                Vector3.Dot(_leftKnee.position - _hips.position, transform.forward),
                Vector3.Dot(_rightKnee.position - _hips.position, transform.forward)) : 0f;
            _runClearanceMeters = SkirtSettings.ReleaseRunClearance(_runClearanceMeters,
                _skirt.RunKneeClearance(kneeLeadMeters) * runWeight, runWeight, Time.deltaTime);
            if (!isJumping)
            {
                RestoreJumpLimits();
            }
            else
            {
                if (!_isLimited)
                {
                    _springs = _avatar.Runtime.SpringBone;
                    foreach (var joint in _skirtJoints)
                        LimitJumpSwing(joint, _skirt.SwingDegrees, minimumDrag: 0f);
                    _isLimited = true;
                }

                // The spring buffer may be initialized after the first jump frame.
                foreach (var joint in _bustJoints)
                    LimitJumpSwing(joint, BustJumpSwingDegrees, BustJumpMinimumDrag);
            }

            // The skirt roots sit under the thighs; keep leg motion from folding the fabric.
            var hipsRotation = _hips.rotation;
            var bowing = _animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Bow") ||
                _animator.GetNextAnimatorStateInfo(0).IsName("Base Layer.Bow");
            if (bowing)
            {
                var upright = Quaternion.Euler(0f, _hips.eulerAngles.y, 0f);
                hipsRotation = Quaternion.Slerp(hipsRotation, upright, _skirt.BowUprightWeight);
            }

            var correction = hipsRotation * Quaternion.Inverse(_hips.rotation);
            foreach (var (bone, _, pose, isFront) in _anchors)
            {
                var position = _hips.TransformPoint(pose.position);
                var rotation = _hips.rotation * pose.rotation;
                position = _hips.position + correction * (position - _hips.position);
                rotation = correction * rotation;

                if (_jumpFlareDegrees > 0f || runWeight > 0f || _runClearanceMeters > 0f)
                {
                    var radial = new Vector3(pose.position.x, 0f, pose.position.z);
                    if (radial.sqrMagnitude > 0.0001f)
                    {
                        var outward = hipsRotation * radial.normalized;
                        // The knee needs clearance mainly in front of the running avatar.
                        var frontWeight = Mathf.Clamp01(Vector3.Dot(transform.forward, outward));
                        var clearanceWeight = Mathf.Clamp01(frontWeight * 1.25f);
                        position += transform.forward * (_runClearanceMeters * clearanceWeight);
                        var flareDegrees = Mathf.Max(_jumpFlareDegrees,
                            _skirt.RunAnchorFlare(frontWeight) * runWeight);
                        var direction = Vector3.down + outward *
                            Mathf.Tan(flareDegrees * Mathf.Deg2Rad);
                        rotation = Quaternion.FromToRotation(Vector3.down, direction) * rotation;
                    }
                }

                if (_seatWeight > 0f)
                {
                    var radial = new Vector3(pose.position.x, 0f, pose.position.z);
                    if (radial.sqrMagnitude > 0.0001f)
                    {
                        var outward = hipsRotation * radial.normalized;
                        var forward = Vector3.Dot(transform.forward, outward);
                        // Only the front folds over the lap; the back and sides hang onto the seat.
                        if (isFront)
                        {
                            var frontWeight = Mathf.Clamp01(forward) * _seatWeight;
                            position += Vector3.up * (_skirt.SeatDrapeLiftMeters * frontWeight);
                            rotation = Quaternion.AngleAxis(-_skirt.SeatDrapeDegrees * frontWeight,
                                transform.right) * rotation;
                        }
                    }
                }

                bone.SetPositionAndRotation(position, rotation);
            }
        }

        private void UpdateSeatPoseWeights(bool isSeated)
        {
            if (!_animator.IsInTransition(0))
            {
                _seatWeight = isSeated ? 1f : 0f;
                return;
            }

            var progress = Mathf.Clamp01(_animator.GetAnimatorTransitionInfo(0).normalizedTime);
            var seatProgress = isSeated ? progress : 1f - progress;
            var standingWeight = 1f - seatProgress;
            // The fabric needs room before the knees reach it, in either direction.
            var drape = 1f - standingWeight * standingWeight * standingWeight;
            // A cross-fade between seated gestures should keep the lap covered.
            _seatWeight = isSeated ? Mathf.Max(_seatWeight, drape) : Mathf.Min(_seatWeight, drape);
        }

        // Seated, gravity drapes the skirt: the back and sides over the seat capsule, the front
        // over the thighs and down past the knees.
        private void UpdateSeatDrape(bool isSeated)
        {
            if (_seatCollider != null)
            {
                if (isSeated)
                    _seatCollider.SetPositionAndRotation(_hips.position -
                        Vector3.up * (SeatTopBelowHipsMeters + SeatColliderRadiusMeters) -
                        transform.forward * SeatColliderBehindHipsMeters, transform.rotation);
                else
                    ParkSeatCollider();
            }

            if (isSeated == _isSeatDraped)
                return;
            _isSeatDraped = isSeated;
            _springs = _avatar.Runtime.SpringBone;
            foreach (var joint in _skirtJoints)
            {
                if (!isSeated)
                {
                    _springs.SetJointLevel(joint.transform, joint.Blittable);
                    continue;
                }

                var isFront = _frontSkirtJoints.Contains(joint);
                var normal = joint.Blittable;
                _springs.SetJointLevel(joint.transform, new BlittableJointMutable(
                    isFront ? SeatedFrontSkirtStiffness : SeatedSkirtStiffness,
                    isFront ? _skirt.SeatFrontGravityPower : _skirt.SeatGravityPower,
                    normal.gravityDir, SeatedSkirtDrag, normal.radius,
                    (float)normal.anglelimitType, normal.anglelimit1, normal.anglelimit2,
                    normal.anglelimitOffset));
            }
        }

        private void LimitJumpSwing(VRM10SpringBoneJoint joint, float swingDegrees, float minimumDrag)
        {
            var normal = joint.Blittable;
            var limited = new BlittableJointMutable(
                normal.stiffnessForce, normal.gravityPower, normal.gravityDir,
                Mathf.Max(normal.dragForce, minimumDrag), normal.radius,
                (float)AnglelimitTypes.Cone, swingDegrees * Mathf.Deg2Rad, 0f,
                normal.anglelimitOffset);
            _springs.SetJointLevel(joint.transform, limited);
        }

        private void OnDisable()
        {
            _runClearanceMeters = 0f;
            _seatWeight = 0f;
            if (_isSeatDraped)
                UpdateSeatDrape(false);
            RestoreJumpLimits();
            if (_anchors == null)
                return;

            foreach (var (bone, pose, _, _) in _anchors)
                bone.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }

        private void RestoreJumpLimits()
        {
            if (!_isLimited)
                return;

            _isLimited = false;
            foreach (var joint in _skirtJoints)
                _springs.SetJointLevel(joint.transform, joint.Blittable);
            foreach (var joint in _bustJoints)
                _springs.SetJointLevel(joint.transform, joint.Blittable);
        }
    }
}
