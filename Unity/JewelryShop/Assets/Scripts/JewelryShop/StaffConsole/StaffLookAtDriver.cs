using JewelryShop.Core;
using JewelryShop.ShortcutConfig;
using JewelryShop.Storefront;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UniVRM10;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Handles camera Look-At, Focus, Object Look and the Face Customer body turn.
    /// </summary>
    // Run after StaffConsoleMovement.LateUpdate moves the camera, so we read this frame's
    // camera direction, not last frame's (a one-frame lag shakes the head while walking).
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Animator))]
    public sealed class StaffLookAtDriver : MonoBehaviour
    {
        private const string GestureTag = "Gesture";
        private const string JumpTag = "Jump";
        private const float TurnBlendSeconds = 0.08f;
        private const float MinimumTurnDegreesPerSecond = 6f;
        private const float FullTurnDegreesPerSecond = 60f;
        private const float MaxTurnStepWeight = 0.65f;
        private const float FocusRayMeters = 20f;
        private const float AimTurnDegreesPerSecond = 135f;
        private const float GestureAimToleranceDegrees = 1f;
        private static readonly RaycastHit[] s_focusHits = new RaycastHit[16];
        private static readonly int s_isMoving = Animator.StringToHash("IsMoving");
        private static readonly int s_isGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int s_turnAmount = Animator.StringToHash("LookAtTurnAmount");
        private static readonly int s_turnInPlace =
            Animator.StringToHash("Base Layer.Turn In Place");
        private const string StatusName = "Look-At Status";
        private const string FocusStatusName = "Focus Status";
        private const string ObjectLookStatusName = "Object Look Status";
        private const string FaceCustomerStatusName = "Face Customer Status";
        private const string PrefsKey = "LookAt.On";

        [SerializeField] private StaffLookAtConfig _config;
        [SerializeField] private Transform _staffCamera;
        [Tooltip("Optional. While it is shown and in range, Focus (F) looks at it first.")]
        [SerializeField] private CustomerAvatarDriver _customerAvatar;
        [Tooltip("Optional. Focus (F) looks at this when no Customer is in range.")]
        [SerializeField] private Transform _interestTarget;

        private sealed class PlayerPrefsStore : ILookAtStore
        {
            public bool? Get() => PlayerPrefs.HasKey(PrefsKey) ? PlayerPrefs.GetInt(PrefsKey) == 1 : null;
            public void Set(bool on)
            {
                PlayerPrefs.SetInt(PrefsKey, on ? 1 : 0);
                PlayerPrefs.Save(); // survive an Editor crash or a killed build
            }
        }

        [Tooltip("Cheryll's VRM; its look-at turns the eyes. Empty: found on this object.")]
        [SerializeField] private Vrm10Instance _avatar;

        private readonly ILookAtStore _store = new PlayerPrefsStore();
        private readonly LookAtHead _head = new LookAtHead();
        private readonly CameraAim _cameraAim = new CameraAim();
        private readonly LookAtFocus _focus = new LookAtFocus();
        private readonly GestureLook _gesture = new GestureLook();
        private Shortcuts _shortcuts;
        private Animator _animator;
        private StaffConsoleMovement _movement;
        private LookAtSettings _settings;
        private Transform _headBone;
        private Text _status;
        private Text _focusStatus;
        private Text _objectLookStatus;
        private Text _faceCustomerStatus;
        private bool _isOn;
        private bool _faceCustomer;
        private float _gestureHeading;
        private System.Action _pendingGesture;
        private bool _hasTurnAnimation;
        private Transform _selectedTarget;
        private Vector3 _selectedPoint;

        private Transform InterestTarget => _interestTarget != null ? _interestTarget :
            _selectedTarget;
        private bool HasFocus => _movement != null ? _movement.HasFocus : Application.isFocused;
        private bool HasCustomer => _customerAvatar != null && _customerAvatar.IsVisible;

        private void Reset()
        {
            _avatar = GetComponent<Vrm10Instance>();
        }

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            if (_config == null)
                Debug.LogWarning("No Look-At Config assigned; using defaults.", this);
            _settings = _config != null ? _config.Settings : LookAtSettings.Defaults;

            if (_staffCamera == null && Camera.main != null)
                _staffCamera = Camera.main.transform;
            _animator = GetComponent<Animator>();
            _movement = GetComponent<StaffConsoleMovement>();
            _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (_staffCamera == null || _headBone == null)
            {
                Debug.LogWarning("StaffLookAtDriver needs a Staff Camera and a humanoid head bone; " +
                    "doing nothing.", this);
                enabled = false;
                return;
            }

            if (_avatar == null) _avatar = GetComponent<Vrm10Instance>();
            if (_avatar == null)
                Debug.LogWarning("No Vrm10Instance; the head follows but the eyes stay put.", this);
            else // we feed the eyes yaw and pitch ourselves
                _avatar.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.YawPitchValue;

            _status = FindText(StatusName);
            _focusStatus = FindText(FocusStatusName);
            _objectLookStatus = FindText(ObjectLookStatusName);
            _faceCustomerStatus = FindText(FaceCustomerStatusName);
            _hasTurnAnimation = _animator.HasState(0, s_turnInPlace);
            _isOn = LookAt.IsOn(_store, _settings);
            ShowStatus();
        }

        private void OnEnable() => _shortcuts.Staff.Enable();

        private void OnDestroy() => _shortcuts.Dispose();

        private void OnDisable()
        {
            _shortcuts.Staff.Disable();
            _pendingGesture = null;
            if (_hasTurnAnimation && _animator != null)
                _animator.SetFloat(s_turnAmount, 0f);
        }

        private void Update()
        {
            if (!HasFocus) return;
            var staff = _shortcuts.Staff;
            var isLookTogglePressed = staff.LookAt.WasPressedThisFrame();
            var isFocusTogglePressed = staff.Focus.WasPressedThisFrame();
            var isObjectLookPressed = staff.ObjectLook.WasPressedThisFrame();
            var isFaceCustomerPressed = staff.FaceCustomer.WasPressedThisFrame();
            if (isFaceCustomerPressed) _faceCustomer = !_faceCustomer;
            if (isLookTogglePressed)
                _isOn = LookAt.Toggle(_store, _settings);

            var hasCustomer = HasCustomer;
            var distance = 0f;
            if (hasCustomer)
            {
                var offset = _customerAvatar.transform.position - transform.position;
                distance = new Vector2(offset.x, offset.z).magnitude;
            }
            var previousTarget = CurrentTarget();
            _focus.Tick(isFocusTogglePressed, hasCustomer, distance, _settings);
            if (isObjectLookPressed) _focus.ToggleObjectLook();
            if (isFocusTogglePressed || isObjectLookPressed)
            {
                _selectedTarget = null;
                if (_focus.AimsAtObjects && _interestTarget == null)
                    SelectInterestPoint();
            }
            if (isFaceCustomerPressed || isLookTogglePressed || isFocusTogglePressed ||
                isObjectLookPressed)
                _pendingGesture = null;
            if (isFaceCustomerPressed || isLookTogglePressed || isFocusTogglePressed ||
                previousTarget != CurrentTarget() ||
                staff.LookHold.IsPressed())
                _gesture.ResumeBodyFollow();
            if (staff.ResetLook.WasPressedThisFrame())
            {
                _pendingGesture = null;
                _gesture.RequestReset();
            }
            ShowStatus();
        }

        internal void PlayGestureWhenAimed(System.Action play)
        {
            var target = CurrentTarget();
            if (!isActiveAndEnabled || (!_isOn && target == LookAtTarget.Camera &&
                !(_faceCustomer && HasCustomer)))
            {
                _pendingGesture = null;
                play();
                return;
            }

            var yaw = _faceCustomer && HasCustomer ? CustomerYaw() :
                target == LookAtTarget.Camera ? CameraHeadingYaw() : Raw(target).Yaw;
            _gestureHeading = transform.eulerAngles.y + yaw;
            _gesture.CancelReset();
            _gesture.ResumeBodyFollow();
            _pendingGesture = play;
        }

        internal void CancelPendingGesture() => _pendingGesture = null;

        // After the Animator has posed the head: turn the body past the limit, then the head.
        private void LateUpdate()
        {
            var elapsedSeconds = Time.deltaTime;
            var isMoving = _animator.GetBool(s_isMoving) ||
                (_movement != null && _movement.HasMovementInput);
            var canTurn = (HasFocus || _faceCustomer) && !isMoving && _animator.GetBool(s_isGrounded) &&
                !IsPlayingTag(JumpTag) && (_movement == null || !_movement.IsAtRestSeat);
            _gesture.Tick(IsPlayingTag(GestureTag));
            if (!canTurn && _gesture.Resetting)
            {
                _gesture.CancelReset();
                _gesture.ResumeBodyFollow();
            }
            if (isMoving) _gesture.ResumeBodyFollow();
            if ((_movement != null && _movement.HasMovementInput) || !HasFocus ||
                _animator.GetBool(CertificatePresentationPose.HoldingCertificate))
                _pendingGesture = null;

            var target = CurrentTarget();
            var isAiming = _isOn || target != LookAtTarget.Camera;
            var (rawYaw, rawPitch) = Raw(target);
            var stepDegrees = 0f;
            System.Action readyGesture = null;
            if (canTurn && _gesture.Resetting)
            {
                stepDegrees = _gesture.Step(CameraHeadingYaw(), elapsedSeconds, _settings);
            }
            else if (canTurn && _pendingGesture != null)
            {
                var remaining = Mathf.DeltaAngle(transform.eulerAngles.y, _gestureHeading);
                stepDegrees = Mathf.MoveTowards(0f, remaining,
                    AimTurnDegreesPerSecond * elapsedSeconds);
                if (Mathf.Abs(remaining - stepDegrees) <= GestureAimToleranceDegrees)
                {
                    stepDegrees = remaining;
                    readyGesture = _pendingGesture;
                    _pendingGesture = null;
                }
            }
            else if (canTurn && !_gesture.InGesture)
            {
                if (_faceCustomer && HasCustomer)
                    stepDegrees = Mathf.MoveTowards(0f, CustomerYaw(),
                        AimTurnDegreesPerSecond * elapsedSeconds);
                else if (_isOn && target == LookAtTarget.Camera)
                    stepDegrees = Mathf.MoveTowards(0f, CameraHeadingYaw(),
                        AimTurnDegreesPerSecond * elapsedSeconds);
                else if (isAiming && !_gesture.IsBodyFollowPaused)
                    stepDegrees = LookAt.BodyStep(LookAt.ExcessYaw(rawYaw, _settings),
                        elapsedSeconds, _settings);
            }
            if (stepDegrees != 0f)
            {
                transform.Rotate(0f, stepDegrees, 0f, Space.World);
                (rawYaw, rawPitch) = Raw(target);
            }
            AnimateTurn(readyGesture == null && elapsedSeconds > 0f ? stepDegrees / elapsedSeconds : 0f);
            readyGesture?.Invoke();

            var (yaw, pitch) = LookAt.Clamp(rawYaw, rawPitch, _settings);
            var pose = _head.Tick(elapsedSeconds, isAiming, yaw, pitch, _settings,
                _gesture.InGesture || readyGesture != null);
            if (_avatar != null)
            {
                var (eyeYaw, eyePitch) = LookAt.EyeAngles(rawYaw, rawPitch, pose);
                _avatar.Runtime.LookAt.SetYawPitchManually(eyeYaw, eyePitch);
            }
            if (pose.Weight <= 0f) return;

            var offset = Quaternion.Slerp(Quaternion.identity,
                Quaternion.Euler(-pose.Pitch, pose.Yaw, 0f), pose.Weight);
            var body = transform.rotation;
            _headBone.rotation = body * offset * Quaternion.Inverse(body) * _headBone.rotation;
        }

        private float CameraHeadingYaw() => BodyYawTo(_staffCamera.forward);

        private float CustomerYaw() => BodyYawTo(_customerAvatar.transform.position - transform.position);

        private float BodyYawTo(Vector3 direction)
        {
            var local = transform.InverseTransformDirection(direction);
            return LookAt.RawAngles(local.x, 0f, local.z).Yaw;
        }

        // Unclamped body-local yaw and pitch to a target; one destroyed since Update falls back
        // to the camera for this frame.
        private (float Yaw, float Pitch) Raw(LookAtTarget target)
        {
            var aimed = target != LookAtTarget.Customer ? InterestTarget :
                _customerAvatar != null ? _customerAvatar.LookPoint : null;
            if (target == LookAtTarget.Camera || aimed == null)
            {
                var to = transform.InverseTransformDirection(
                    _staffCamera.position - _headBone.position);
                var face = transform.InverseTransformDirection(_staffCamera.forward);
                return _cameraAim.Aim(to.x, to.y, to.z, face.x, face.y, face.z, _settings);
            }

            var point = target == LookAtTarget.Interest && aimed == _selectedTarget
                ? aimed.TransformPoint(_selectedPoint) : aimed.position;
            var toAimed = transform.InverseTransformDirection(point - _headBone.position);
            return LookAt.RawAngles(toAimed.x, toAimed.y, toAimed.z);
        }

        private void SelectInterestPoint()
        {
            var count = Physics.RaycastNonAlloc(_staffCamera.position, _staffCamera.forward,
                s_focusHits, FocusRayMeters, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            var nearestMeters = FocusRayMeters;
            for (var i = 0; i < count; i++)
            {
                var hit = s_focusHits[i];
                if (hit.distance >= nearestMeters || hit.transform.IsChildOf(transform))
                    continue;

                nearestMeters = hit.distance;
                _selectedTarget = hit.transform;
                _selectedPoint = _selectedTarget.InverseTransformPoint(hit.point);
            }
        }

        private void AnimateTurn(float degreesPerSecond)
        {
            if (!_hasTurnAnimation) return;

            var amount = Mathf.Abs(degreesPerSecond) < MinimumTurnDegreesPerSecond ? 0f :
                Mathf.Clamp(degreesPerSecond / FullTurnDegreesPerSecond, -1f, 1f) *
                MaxTurnStepWeight;
            _animator.SetFloat(s_turnAmount, amount);
            var state = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) :
                _animator.GetCurrentAnimatorStateInfo(0);
            if (amount != 0f && state.fullPathHash != s_turnInPlace)
                _animator.CrossFadeInFixedTime(s_turnInPlace, TurnBlendSeconds, 0);
        }

        private bool IsPlayingTag(string tag) =>
            _animator.GetCurrentAnimatorStateInfo(0).IsTag(tag) ||
            _animator.GetNextAnimatorStateInfo(0).IsTag(tag);

        // A Customer in range wins over the picked object; out of range it is back (ADR-0020).
        private LookAtTarget CurrentTarget() =>
            LookAt.PickTarget(_focus.InRange, _focus.AimsAtObjects && InterestTarget != null);

        private Text FindText(string objectName)
        {
            var found = GameObject.Find(objectName);
            var text = found != null ? found.GetComponent<Text>() : null;
            if (text == null)
                Debug.LogWarning($"No Text named '{objectName}'; Look-At still works.", this);
            return text;
        }

        private void ShowStatus()
        {
            if (_status != null) _status.text = LookAt.LookAtStatusText(_isOn);
            if (_focusStatus != null)
                _focusStatus.text = LookAt.FocusStatusText(_focus, HasCustomer, CurrentTarget(),
                    InterestTarget != null ? InterestTarget.name : "");
            if (_objectLookStatus != null)
                _objectLookStatus.text = LookAt.ObjectLookStatusText(_focus.IsObjectLookOn);
            if (_faceCustomerStatus != null)
                _faceCustomerStatus.text = "Face Customer: " +
                    (_faceCustomer ? (HasCustomer ? "ON" : "ON · No customer") : "OFF");
        }
    }
}
