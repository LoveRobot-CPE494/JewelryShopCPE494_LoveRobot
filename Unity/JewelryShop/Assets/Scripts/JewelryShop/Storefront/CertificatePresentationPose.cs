using System.Collections.Generic;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Reaches for and lifts Cheryll's Certificate with her right hand.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CertificatePresentationPose : MonoBehaviour
    {
        public static readonly int HoldingCertificate = Animator.StringToHash("HoldingCertificate");

        private const float GripSeconds = 0.52f;
        private const float LiftStartSeconds = 0.34f;
        private const float PresentationSeconds = 1.02f;
        private const float ArmDampingSeconds = 0.045f;

        private readonly List<FingerJoint> _fingers = new List<FingerJoint>(12);
        private readonly Quaternion[] _animatedFingerRotations = new Quaternion[12];
        private Animator _animator;
        private Transform _shoulder;
        private Transform _elbow;
        private Transform _wrist;
        private Transform _thumb;
        private Transform _thumbMiddle;
        private Transform _thumbEnd;
        private Vector3 _palmContact;
        private Vector3 _thumbTipAxis;
        private Quaternion _wristFromGrip;
        private Quaternion _smoothedShoulder;
        private Quaternion _smoothedElbow;
        private float _reach;
        private float _poseTime;
        private bool _isPresenting;

        public bool CanGrip => _reach > 0f;
        public bool HasGripped => _poseTime >= GripSeconds;
        public Vector3 BottomContact => _wrist.TransformPoint(_palmContact);

        public bool IsPresenting
        {
            get => _isPresenting;
            set
            {
                _isPresenting = value;
                _animator.SetBool(HoldingCertificate, value);
            }
        }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (!_animator.isHuman) return;

            _shoulder = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _elbow = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _wrist = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            var index = _animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var middle = _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var little = _animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            _thumb = _animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
            _thumbMiddle = _animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate);
            _thumbEnd = _animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
            if (_shoulder == null || _elbow == null || _wrist == null ||
                index == null || middle == null || little == null ||
                _thumb == null || _thumbMiddle == null || _thumbEnd == null) return;

            _reach = Vector3.Distance(_shoulder.position, _elbow.position) +
                Vector3.Distance(_elbow.position, _wrist.position);
            _smoothedShoulder = _shoulder.localRotation;
            _smoothedElbow = _elbow.localRotation;
            var alongPalm = middle.position - _wrist.position;
            var acrossPalm = index.position - little.position;
            var palmNormal = Vector3.Cross(alongPalm, acrossPalm).normalized;
            var gripFrame = Quaternion.LookRotation(alongPalm, -palmNormal);
            _wristFromGrip = Quaternion.Inverse(gripFrame) * _wrist.rotation;
            // Support the edge on the thumb side of the upper palm, above the relaxed fingers.
            var palm = _wrist.position + alongPalm * 0.58f + acrossPalm * 0.32f;
            _palmContact = _wrist.InverseTransformPoint(palm + palmNormal * (alongPalm.magnitude * 0.18f));
            _thumbTipAxis = _thumbEnd.localPosition.normalized;

            // Humanoid stores the four long fingers as consecutive triples after the thumb.
            for (int finger = 0; finger < 4; finger++)
                AddFinger(HumanBodyBones.RightIndexProximal + finger * 3, (finger - 1.5f) * 0.014f);
        }

        private Vector3 Forward => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        private float ReachProgress => Mathf.Clamp01(_poseTime / GripSeconds);
        private float LiftProgress => Ease(Mathf.InverseLerp(LiftStartSeconds, PresentationSeconds, _poseTime));

        private float EaseReach(float start, float end) =>
            Ease(Mathf.InverseLerp(start, end, ReachProgress));

        // Zero velocity and acceleration where a joint picks up or releases its pose.
        private static float Ease(float t) => t * t * t * (t * (6f * t - 15f) + 10f);

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || !CanGrip) return;

            _poseTime = Mathf.MoveTowards(_poseTime, IsPresenting ? PresentationSeconds : 0f,
                Time.deltaTime);

            var reach = Ease(ReachProgress);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, reach);
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, EaseReach(0f, 0.88f));
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, EaseReach(0.11f, 1f));
            if (reach <= 0f) return;

            var forward = Forward;
            var outward = Vector3.Cross(Vector3.up, forward);
            var lift = LiftProgress;
            var pickup = forward * 0.58f - Vector3.up * 0.68f + outward * 0.12f;
            var held = forward * 0.43f - Vector3.up * 0.48f - outward * 0.24f;
            // Ease out around the skirt while the hand is already starting to rise.
            var swing = Mathf.Sin(Mathf.PI * ReachProgress);
            var skirtClearance = outward * (0.36f * swing * swing);
            var wristTarget = _shoulder.position + (Vector3.Lerp(pickup, held, lift) + skirtClearance) * _reach;
            var reachElbow = outward * 0.55f - Vector3.up * 0.67f + forward * 0.28f;
            var heldElbow = outward * 0.61f - Vector3.up * 0.87f + forward * 0.62f;
            var elbowHint = _shoulder.position + Vector3.Lerp(reachElbow, heldElbow, lift) * _reach;
            _animator.SetIKPosition(AvatarIKGoal.RightHand, wristTarget);
            _animator.SetIKHintPosition(AvatarIKHint.RightElbow, elbowHint);
            _animator.SetIKRotation(AvatarIKGoal.RightHand, GripRotation(forward, lift));
        }

        private static Quaternion GripRotation(Vector3 forward, float lift)
        {
            var inward = -Vector3.Cross(Vector3.up, forward);
            var fingers = inward + forward * Mathf.Lerp(0.46f, -0.12f, lift) -
                Vector3.up * Mathf.Lerp(0.18f, 0.04f, lift);
            return Quaternion.LookRotation(fingers, Vector3.down);
        }

        private void LateUpdate()
        {
            if (!CanGrip) return;
            SmoothArm();
            var weight = EaseReach(0.28f, 1f);
            if (weight <= 0f) return;

            var forward = Forward;
            var grip = GripRotation(forward, LiftProgress);
            var animatedWrist = _wrist.rotation;
            var posedWrist = grip * _wristFromGrip;
            var animatedThumb = _thumb.localRotation;
            var animatedThumbMiddle = _thumbMiddle.localRotation;
            var animatedThumbEnd = _thumbEnd.localRotation;
            for (int i = 0; i < _fingers.Count; i++)
                _animatedFingerRotations[i] = _fingers[i].LocalRotation;

            // Solve the whole grip first so each joint can interpolate relative to its parent.
            _wrist.rotation = posedWrist;
            var alongPalm = grip * Vector3.forward;
            var acrossPalm = grip * Vector3.right;
            foreach (var finger in _fingers) finger.Aim(alongPalm, acrossPalm);

            var inward = -Vector3.Cross(Vector3.up, forward);
            AimBone(_thumb, _thumbMiddle.position - _thumb.position,
                alongPalm + forward * 0.40f + Vector3.up * 0.15f);
            var pad = BottomContact + (inward * 0.06f + forward * 0.023f + Vector3.up * 0.025f) * _reach;
            AimBone(_thumbMiddle, _thumbEnd.position - _thumbMiddle.position, pad - _thumbMiddle.position);
            AimBone(_thumbEnd, _thumbEnd.TransformDirection(_thumbTipAxis),
                inward + Vector3.up * 0.38f - forward * 0.1f);

            _wrist.rotation = Quaternion.Slerp(animatedWrist, posedWrist, EaseReach(0.6f, 1f));
            for (int i = 0; i < _fingers.Count; i++)
                _fingers[i].BlendFrom(_animatedFingerRotations[i], weight);
            _thumb.localRotation = Quaternion.Slerp(animatedThumb, _thumb.localRotation, weight);
            _thumbMiddle.localRotation = Quaternion.Slerp(animatedThumbMiddle, _thumbMiddle.localRotation, weight);
            _thumbEnd.localRotation = Quaternion.Slerp(animatedThumbEnd, _thumbEnd.localRotation, weight);
        }

        private void SmoothArm()
        {
            var shoulder = _shoulder.localRotation;
            var elbow = _elbow.localRotation;
            if (_poseTime <= 0f)
            {
                _smoothedShoulder = shoulder;
                _smoothedElbow = elbow;
                return;
            }

            // Soften small jumps in the Humanoid elbow solve without filtering the idle animation.
            var response = 1f - Mathf.Exp(-Time.deltaTime / ArmDampingSeconds);
            _smoothedShoulder = Quaternion.Slerp(_smoothedShoulder, shoulder, response);
            _smoothedElbow = Quaternion.Slerp(_smoothedElbow, elbow, response);
            var weight = EaseReach(0f, 0.24f);
            _shoulder.localRotation = Quaternion.Slerp(shoulder, _smoothedShoulder, weight);
            _elbow.localRotation = Quaternion.Slerp(elbow, _smoothedElbow, weight);
        }

        private static void AimBone(Transform bone, Vector3 direction, Vector3 desiredDirection)
        {
            bone.rotation = Quaternion.FromToRotation(direction, desiredDirection) * bone.rotation;
        }

        private void AddFinger(HumanBodyBones proximal, float spread)
        {
            var first = _animator.GetBoneTransform(proximal);
            var second = _animator.GetBoneTransform(proximal + 1);
            var last = _animator.GetBoneTransform(proximal + 2);
            if (first == null || second == null || last == null) return;

            _fingers.Add(new FingerJoint(first, second.localPosition, 0f, spread));
            _fingers.Add(new FingerJoint(second, last.localPosition, 0.07f, spread));
            _fingers.Add(new FingerJoint(last, last.localPosition, 0.14f, spread));
        }

        private readonly struct FingerJoint
        {
            private readonly Transform _bone;
            private readonly Vector3 _axis;
            private readonly float _curl;
            private readonly float _spread;

            public Quaternion LocalRotation => _bone.localRotation;

            public FingerJoint(Transform bone, Vector3 axis, float curl, float spread)
            {
                _bone = bone;
                _axis = axis.normalized;
                _curl = curl;
                _spread = spread;
            }

            public void Aim(Vector3 alongPalm, Vector3 acrossPalm) =>
                AimBone(_bone, _bone.TransformDirection(_axis),
                    alongPalm + Vector3.up * _curl + acrossPalm * _spread);

            public void BlendFrom(Quaternion animated, float weight) =>
                _bone.localRotation = Quaternion.Slerp(animated, LocalRotation, weight);
        }
    }
}
