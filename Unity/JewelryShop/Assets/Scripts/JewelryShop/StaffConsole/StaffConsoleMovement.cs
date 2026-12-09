using System.Linq;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using JewelryShop.Storefront;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>Drives the Staff Avatar and third-person camera in the offline preview.</summary>
    [RequireComponent(typeof(Animator), typeof(CharacterController))]
    public sealed class StaffConsoleMovement : MonoBehaviour, ICheryllRunner
    {
        // Keeps the controller pressed on the ground so isGrounded stays true on flats and ramps.
        private const float GroundStickMetersPerSecond = 2f;
        private const float MinimumMovementMeters = 0.0001f;
        private const string GestureTag = "Gesture";
        private const string JumpTag = "Jump";
        // Foot contact frames in Jumping0 (normalized clip time).
        private const float JumpTakeoffPose = 0.36f;
        private const float JumpLandingPose = 0.75f;
        private const float WallLiftBlendSeconds = 0.2f;
        private const float WallLiftApproachMeters = 0.45f;
        private const float WallLiftBackMeters = 0.15f;
        private const float MaxHeadroomProbeMeters = 10f;
        private const string IdleLockStatusName = "Idle Lock Status";
        private const string MovementModeStatusName = "Movement Mode Status";
        private const float ClickWalkArrivalMeters = 0.25f;
        private const float ClickWalkMaxRayMeters = 100f;
        private const float NavMeshSnapMeters = 1f;
        private const float SeatAlignmentSeconds = 0.18f;
        private const float SeatBlendSeconds = 0.25f;
        private static readonly int s_isMoving = Animator.StringToHash("IsMoving");
        private static readonly int s_idleLock = Animator.StringToHash("IdleLock");
        private static readonly int s_seated = Animator.StringToHash("Seated");
        private static readonly int s_sittingIdle = Animator.StringToHash("Base Layer.Seated");
        private static readonly int s_walkHorizontal = Animator.StringToHash("WalkHorizontal");
        private static readonly int s_walkForward = Animator.StringToHash("WalkForward");
        private static readonly int s_runBlend = Animator.StringToHash("RunBlend");
        private static readonly int s_gaitPlaybackRate = Animator.StringToHash("GaitPlaybackRate");
        private static readonly int s_jump = Animator.StringToHash("Base Layer.Jump");
        private static readonly int s_isGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int s_jumpPose = Animator.StringToHash("JumpPose");

        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _staffCamera;
        [SerializeField] private StaffMovementConfig _movementConfig;
        [SerializeField] private StaffCameraConfig _cameraConfig;
        [SerializeField] private StaffGestureMapConfig _gestureMapConfig;
        [SerializeField] private StaffTargetMarkerConfig _targetMarkerConfig;
        [Tooltip("Where Cheryll sits and which way she faces; Sit does nothing without it.")]
        [SerializeField] private Transform _restSeatPoint;

        private CharacterController _controller;
        private Vector3 _startPositionMeters;
        private Quaternion _startRotation;
        private float _verticalMetersPerSecond;
        private float _jumpTakeoffMetersPerSecond;
        private bool _isTakingOff; // Space pressed, still waiting out the take-off delay
        private float _takeoffRemainingSeconds;
        private bool _isInJumpArc;
        private bool _hasMoved; // isGrounded is meaningless before the first controller Move
        private bool _hasGroundedParameter;
        private bool _hasJumpPoseParameter;
        private bool _hasRunParameters;
        // 16 is far more than a camera ray crosses; on overflow Unity keeps an arbitrary subset,
        // so the nearest wall could be missed for that frame.
        private static readonly RaycastHit[] s_cameraHits = new RaycastHit[16];
        private Vector3 _initialCameraDirection; // unit, from the eye pivot; zero if on it
        // The wheel's requested distances: kept apart from the collision-eased one below, and
        // kept through V and respawn. Both shoulders share one.
        private float _thirdPersonMeters;
        private float _shoulderBackMeters;
        private float _cameraDistanceMeters;
        private Quaternion _initialCameraRotation;
        private float _initialCameraYawDegrees;
        private float _yawDegrees;
        private float _pitchDegrees;
        private Vector3 _horizontalVelocityMetersPerSecond;
        // PlayMode tests turn it off so an unfocused Editor still walks.
        private bool _isFocusRequired = true;
        private Text _idleLockStatus;
        private Text _movementModeStatus;
        private Camera _clickCamera;
        private readonly ClickWalk _clickWalk = new ClickWalk(ClickWalkArrivalMeters);
        private NavMeshPath _navPath; // NavMeshPath cannot be built in a field initializer
        private bool _isClickToWalk;
        private bool _isRunWalk; // the current walk is a run (Answer), not a click
        private bool _hasWarnedNoNavMesh;
        private bool _isSeated;
        private bool _isRunningToSeat; // the current run ends by sitting down
        private bool _hasWarnedNoRestSeat;
        private SeatTransition _seatTransition;
        private Vector3 _seatSlideFrom;
        private Vector3 _seatSlideTo;
        private Quaternion _seatAlignmentFrom;
        private float _seatElapsedSeconds;
        private bool _isStandRequested;
        private Vector2 _waitingMovement;
        private bool _isWaitingRun;
        private bool _isWaitingJump;
        private StaffConsoleTargetMarker _targetMarker; // made on the first walk; follows IsWalking
        private MovementSettings _movement;
        private CameraSettings _camera;
        private float _blendSeconds;
        private Shortcuts _shortcuts;
        private (InputAction Action, int State, string Name)[] _gestures;
        private (int State, string Name)? _pressedGesture;
        private (int State, string Name)? _waitingGesture;
        private StaffLookAtDriver _lookAt;
        private string _presentStateName;
        private bool _hasWarnedNoPresent;
        private CameraView _view; // the Staff's V choice; the forced fallback never changes it
        private bool _isAutoFirstPerson; // a squeeze with no room above: first person for now
        private bool _isFovBoosted; // only then does SetFov write, so other writers are left alone
        private float _baseFovDegrees = 60f; // Unity's default, until the camera is read
        private float _wallLiftBlend;

        /// <summary>A gesture key started the Animator state with this name.</summary>
        public event System.Action<string> GestureStarted;

        internal void PrepareCertificatePose()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            CancelWaitingGesture();
            if (_seatTransition == SeatTransition.None && IsPlayingTag(GestureTag))
                _animator.CrossFadeInFixedTime(_isSeated ? s_sittingIdle :
                    StaffConsoleIdleVariations.IdleState, _blendSeconds, 0);
            else
                _animator.GetBehaviour<StaffConsoleIdleVariations>()?.EndStandby(_animator);
        }

        /// <summary>
        /// Play the "present" gesture of the Certificate key. A missing clip (the Animator has no
        /// such state yet) warns once and does nothing.
        /// </summary>
        public void PlayPresent()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null ||
                _animator.GetBool(CertificatePresentationPose.HoldingCertificate)) return;
            var state = Animator.StringToHash(_presentStateName);
            if (!_animator.HasState(0, state))
            {
                if (!_hasWarnedNoPresent)
                    Debug.LogWarning($"No Animator state '{_presentStateName}'; the present " +
                        "gesture is skipped.", this);
                _hasWarnedNoPresent = true;
                return;
            }
            _animator.CrossFadeInFixedTime(state, _blendSeconds, 0);
            GestureStarted?.Invoke(_presentStateName);
        }

        /// <summary>Whether the avatar is in or blending with the jump animation.</summary>
        public bool IsJumping => _animator != null && IsPlayingTag(JumpTag);

        /// <summary>Whether the camera is first person: chosen with V, or forced by a squeeze.</summary>
        public bool IsFirstPerson => _view == CameraView.FirstPerson || _isAutoFirstPerson;

        /// <summary>How much the current ground gait is blended toward running.</summary>
        public float RunBlend { get; private set; }

        // Space, gestures and Idle Lock need real ground, with no grace after leaving an edge.
        private bool CanUseGroundKeys => !_isInJumpArc && !_isTakingOff &&
            (!_hasMoved || IsAtRestSeat || _controller.isGrounded);

        internal bool HasFocus => !_isFocusRequired || Application.isFocused;
        internal bool HasMovementInput { get; private set; }
        internal bool IsAtRestSeat => _isSeated || _seatTransition != SeatTransition.None;

        private enum CameraView { ThirdPerson, FirstPerson, LeftShoulder, RightShoulder }
        private enum SeatTransition { None, Aligning, SittingDown, StandingUp }

        private bool IsShoulderView => _view >= CameraView.LeftShoulder;

        // Shoulder offset from the pivot in the camera heading's frame; Left negates the side.
        private Vector3 ShoulderRestOffset => new Vector3(
            _view == CameraView.LeftShoulder ? -_camera.ShoulderSideMeters :
                _camera.ShoulderSideMeters,
            _camera.ShoulderHeightMeters, -_shoulderBackMeters);

        // Start distance of the eased camera in the current view: no state leaks between views.
        private float RestMeters => IsShoulderView ? ShoulderRestOffset.magnitude :
            _initialCameraDirection.magnitude * _thirdPersonMeters;

        private Vector3 CameraPivot => transform.position + Vector3.up * _camera.EyeHeightMeters;

        private void Reset()
        {
            _animator = GetComponent<Animator>();
            _lookAt = GetComponent<StaffLookAtDriver>();
        }

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            if (_movementConfig == null)
                Debug.LogWarning("No Movement Config assigned; using defaults.", this);
            _movement = _movementConfig != null ? _movementConfig.Settings :
                MovementSettings.Defaults;
            if (_cameraConfig == null)
                Debug.LogWarning("No Camera Config assigned; using defaults.", this);
            _camera = _cameraConfig != null ? _cameraConfig.Settings : CameraSettings.Defaults;
            if (_gestureMapConfig == null)
                Debug.LogWarning("No Gesture Map Config assigned; using defaults.", this);
            var gestureMap = _gestureMapConfig != null ? _gestureMapConfig.Settings :
                GestureMapSettings.Defaults;
            _blendSeconds = gestureMap.BlendSeconds;
            _presentStateName = gestureMap.PresentStateName;
            var slots = new[]
            {
                _shortcuts.Staff.Gesture1, _shortcuts.Staff.Gesture2, _shortcuts.Staff.Gesture3,
                _shortcuts.Staff.Gesture4, _shortcuts.Staff.Gesture5, _shortcuts.Staff.Gesture6,
            };
            _gestures = gestureMap.Entries
                .Where(e => IsGestureSlot(e, slots.Length))
                .Select(e => (slots[e.Digit - 1], Animator.StringToHash(e.StateName),
                    e.StateName))
                .ToArray();
            foreach (var (action, _, _) in _gestures)
                action.performed += OnGestureKeyPressed;

            // RequireComponent does not retrofit scene objects saved before it existed.
            if (!TryGetComponent(out _controller))
            {
                Debug.LogWarning("No CharacterController on Cheryll; adding one at runtime. " +
                    "Add it in the Editor and save the scene.", this);
                _controller = gameObject.AddComponent<CharacterController>();
            }

            if (_staffCamera == null || _animator == null ||
                _animator.runtimeAnimatorController == null)
            {
                Debug.LogWarning("StaffConsoleMovement needs Staff Camera and Animator.", this);
                enabled = false;
                return;
            }

            _animator.applyRootMotion = false;
            var parameters = _animator.parameters;
            _hasRunParameters = parameters.Any(p => p.nameHash == s_runBlend &&
                p.type == AnimatorControllerParameterType.Float) &&
                parameters.Any(p => p.nameHash == s_gaitPlaybackRate &&
                    p.type == AnimatorControllerParameterType.Float);
            var statusObject = GameObject.Find(IdleLockStatusName);
            _idleLockStatus = statusObject != null ? statusObject.GetComponent<Text>() : null;
            if (_idleLockStatus == null)
                Debug.LogWarning(
                    $"No Text named '{IdleLockStatusName}'; Idle Lock still works.", this);
            SetIdleLock(false);
            var modeObject = GameObject.Find(MovementModeStatusName);
            _movementModeStatus = modeObject != null ? modeObject.GetComponent<Text>() : null;
            if (_movementModeStatus == null)
                Debug.LogWarning(
                    $"No Text named '{MovementModeStatusName}'; the click-to-walk toggle " +
                    "still works.", this);
            _clickCamera = _staffCamera.GetComponent<Camera>();
            if (_clickCamera == null)
                Debug.LogWarning("Staff Camera has no Camera component; click-to-walk and the " +
                    "lifted field-of-view boost are off.", this);
            else
                _baseFovDegrees = _clickCamera.fieldOfView;
            SetClickToWalk(false);
            SetUpJump();
            _controller.radius = _movement.CapsuleRadiusMeters;
            _controller.height = _movement.CapsuleHeightMeters;
            _controller.center = Vector3.up * (_movement.CapsuleHeightMeters / 2f);
            _controller.stepOffset = _movement.StepHeightMeters;
            _controller.slopeLimit = _movement.SlopeLimitDegrees;
            _startPositionMeters = transform.position;
            _startRotation = transform.rotation;
            _initialCameraDirection = (_staffCamera.position - CameraPivot).normalized;
            _thirdPersonMeters = _camera.ThirdPersonStartMeters;
            _shoulderBackMeters = _camera.ShoulderBackMaxMeters;
            _cameraDistanceMeters = RestMeters;
            _initialCameraRotation = _staffCamera.rotation;
            _initialCameraYawDegrees = _initialCameraRotation.eulerAngles.y;
        }

        private bool IsGestureSlot(GestureEntry entry, int slotCount)
        {
            if (entry.Digit >= 1 && entry.Digit <= slotCount)
                return true;
            Debug.LogWarning($"Gesture slot {entry.Digit} has no GestureN action; entry " +
                $"'{entry.StateName}' skipped.", this);
            return false;
        }

        private void SetUpJump()
        {
            _jumpTakeoffMetersPerSecond =
                JumpMath.TakeoffSpeed(_movement.JumpHeightMeters,
                    _movement.GravityMetersPerSecondSquared);

            _hasGroundedParameter = _animator.parameters.Any(p =>
                p.nameHash == s_isGrounded && p.type == AnimatorControllerParameterType.Bool);
            _hasJumpPoseParameter = _animator.parameters.Any(p =>
                p.nameHash == s_jumpPose && p.type == AnimatorControllerParameterType.Float);
            if (!_hasGroundedParameter)
                Debug.LogWarning("Animator has no bool 'IsGrounded'; the Jump state can only " +
                    "end when its clip ends.", this);
        }

        private void Update()
        {
            // The VRM avatar can initialize its Animator after the startup seat placement.
            if (_isSeated && _seatTransition == SeatTransition.None && _animator.isInitialized &&
                !_animator.GetBool(s_seated))
                ApplySittingIdle();

            HasMovementInput = false;
            if (!HasFocus)
            {
                _pressedGesture = null;
                _horizontalVelocityMetersPerSecond = Vector3.zero;
                ClearRunBlend();
                Move(Vector2.zero, Time.deltaTime);
                return;
            }

            ApplyControls();
            _pressedGesture = null;
        }

        private void ApplyControls()
        {
            var staff = _shortcuts.Staff;
            var movement = Vector2.zero;
            var isRunRequested = false;
            var isJumping = IsJumping;
            var direction = staff.Move.ReadValue<Vector2>();
            var isRunHeld = staff.Run.IsPressed();
            HasMovementInput = direction != Vector2.zero;
            var canMove = true;
            if (staff.LookHold.IsPressed())
            {
                var lookDegrees = staff.Look.ReadValue<Vector2>() * _camera.LookDegreesPerPixel;
                _yawDegrees = Mathf.Repeat(_yawDegrees + lookDegrees.x, 360f);
                _pitchDegrees = Mathf.Clamp(_pitchDegrees - lookDegrees.y,
                    _camera.MinPitchDegrees, _camera.MaxPitchDegrees);
            }

            ApplyZoom(staff.CameraZoom.ReadValue<Vector2>().y);

            var onGround = CanUseGroundKeys;
            if (onGround && staff.IdleLock.WasPressedThisFrame())
                SetIdleLock(!_animator.GetBool(s_idleLock));
            if (onGround && staff.Sit.WasPressedThisFrame())
                HandleSitKey();

            if (staff.ClickWalkToggle.WasPressedThisFrame())
                SetClickToWalk(!_isClickToWalk);

            var isJumpPressed = !isJumping && onGround && _jumpTakeoffMetersPerSecond > 0f &&
                staff.Jump.WasPressedThisFrame();
            var isClickRequested = _isClickToWalk && !isJumping && onGround &&
                staff.Click.WasPressedThisFrame() && !staff.LookHold.IsPressed() &&
                !IsPointerOverUi();
            if (isClickRequested && (_seatTransition != SeatTransition.None ||
                _waitingGesture.HasValue) && TryStartClickWalk(staff.Point.ReadValue<Vector2>()))
            {
                CancelWaitingGesture();
                StandUp();
                isClickRequested = false;
            }

            if (HasMovementInput && IsAtRestSeat)
            {
                _waitingMovement = direction;
                _isWaitingRun = isRunHeld;
                CancelWaitingGesture();
                CancelWalk();
                StandUp();
            }
            if (isJumpPressed && IsAtRestSeat)
            {
                _isWaitingJump = true;
                CancelWaitingGesture();
                CancelWalk();
                StandUp();
            }

            if (_seatTransition != SeatTransition.None)
            {
                if (!HasMovementInput && !isJumpPressed)
                    ReadGestureKey();
                Move(Vector2.zero, Time.deltaTime);
                return;
            }

            if (_isStandRequested)
            {
                StandUp();
                if (_seatTransition != SeatTransition.None)
                    return;
            }

            if (isJumpPressed || _isWaitingJump)
            {
                _isWaitingJump = false;
                CancelWaitingGesture();
                if (_hasJumpPoseParameter)
                    _animator.SetFloat(s_jumpPose, 0f);
                _animator.CrossFadeInFixedTime(s_jump, _blendSeconds, 0);
                _isTakingOff = true;
                _takeoffRemainingSeconds = _movement.JumpTakeoffDelaySeconds;
                isJumping = true;
                CancelWalk();
            }
            else if (!isJumping && ((onGround &&
                !(HasMovementInput && _waitingGesture.HasValue) && TryPlayGesture()) ||
                IsPlayingTag(GestureTag)))
            {
                _horizontalVelocityMetersPerSecond = Vector3.zero;
                canMove = false;
                CancelWalk();
            }

            if (HasMovementInput)
            {
                CancelWaitingGesture();
                CancelWalk();
            }
            if (canMove)
            {
                movement = HasMovementInput ? direction : _waitingMovement;
                isRunRequested = HasMovementInput ? isRunHeld : _isWaitingRun;
                _waitingMovement = Vector2.zero;
                _isWaitingRun = false;
            }

            if (isClickRequested && canMove && !isJumping && !IsAtRestSeat)
                TryStartClickWalk(staff.Point.ReadValue<Vector2>());
            _isRunWalk &= _clickWalk.IsWalking;
            if (canMove && movement == Vector2.zero && _clickWalk.IsWalking)
            {
                movement = ClickWalkInput();
                isRunRequested = _isRunWalk;
            }

            Move(movement, Time.deltaTime, isRunRequested);
            if (_isRunningToSeat && !_clickWalk.IsWalking)
                AlignWithRestSeat();
        }

        // Wheel up is closer. First Person has no distance; scrolling over UI is the UI's.
        private void ApplyZoom(float scrollY)
        {
            var notches = CameraZoom.Notches(scrollY);
            if (notches == 0 || IsFirstPerson || IsPointerOverUi()) return;
            if (IsShoulderView)
                _shoulderBackMeters = CameraZoom.Apply(_shoulderBackMeters, notches,
                    _camera.ZoomStepMeters, _camera.ShoulderBackMinMeters,
                    _camera.ShoulderBackMaxMeters);
            else
                _thirdPersonMeters = CameraZoom.Apply(_thirdPersonMeters, notches,
                    _camera.ZoomStepMeters, _camera.ThirdPersonMinMeters,
                    _camera.ThirdPersonMaxMeters);
        }

        /// <summary>
        /// Run to a world point along the NavMesh with the run gait the whole way; any movement
        /// input stops it. False, and no run, when no route exists.
        /// </summary>
        public bool TryRunTo(Vector3 point)
        {
            if (!TryStartWalk(point, out _)) return false;
            CancelWaitingGesture();
            StandUp();
            _isRunningToSeat = false;
            _isRunWalk = true;
            return true;
        }

        /// <summary>
        /// Stop a run in progress. Also stands her up: Answer and Hang Up call this first.
        /// </summary>
        public void CancelRun()
        {
            _isRunWalk = false;
            CancelWaitingGesture();
            CancelWalk();
            StandUp();
        }

        // Every walk cancel goes through here, so a cancelled run to the Rest Seat never sits her.
        private void CancelWalk()
        {
            _isRunningToSeat = false;
            _clickWalk.Cancel();
        }

        private void HandleSitKey()
        {
            if (_restSeatPoint == null)
            {
                if (!_hasWarnedNoRestSeat)
                    Debug.LogWarning("No Rest Seat Point assigned on StaffConsoleMovement; the " +
                        "Sit key does nothing.", this);
                _hasWarnedNoRestSeat = true;
                return;
            }

            var distance = Vector3.Distance(transform.position, _restSeatPoint.position);
            var isSitting = _isSeated || _seatTransition == SeatTransition.Aligning;
            if (_seatTransition == SeatTransition.StandingUp) return;
            switch (RestSeat.OnSitKey(isSitting, distance, _movement.RestSeatRangeMeters))
            {
                case RestSeatPress.StandUp:
                    StandUp();
                    break;
                case RestSeatPress.RunToRestSeat:
                    if (!TryRunToRestSeat())
                        Debug.LogWarning("No NavMesh route to the Rest Seat Point.", this);
                    break;
            }
        }

        /// <summary>
        /// Run to the Rest Seat and sit on arrival (Hang Up). False, and no run, without a Rest
        /// Seat Point or a route to it.
        /// </summary>
        public bool TryRunToRestSeat()
        {
            if (_restSeatPoint == null || !TryStartWalk(RestSeatStandPosition, out _)) return false;
            CancelWaitingGesture();
            StandUp();
            _isRunWalk = true;
            _isRunningToSeat = true;
            return true;
        }

        /// <summary>
        /// Sit on the Rest Seat at once, wherever she is (start, respawn, Hang Up with no route).
        /// False without a Rest Seat Point.
        /// </summary>
        public bool SitAtRestSeat()
        {
            if (_restSeatPoint == null) return false;
            CancelWalk();
            CancelWaitingGesture();
            _waitingMovement = Vector2.zero;
            _isWaitingJump = false;
            _isStandRequested = false;
            StopForRestSeat();
            _seatTransition = SeatTransition.None;
            transform.SetPositionAndRotation(_restSeatPoint.position, _restSeatPoint.rotation);
            _isSeated = true;
            if (_animator.isInitialized)
                ApplySittingIdle();
            return true;
        }

        private void ApplySittingIdle()
        {
            _animator.SetBool(s_seated, true);
            _animator.Play(s_sittingIdle, 0, 0f);
        }

        private void Start() => SitAtRestSeat(); // she starts the session on the bench

        private void StopForRestSeat()
        {
            _isRunningToSeat = false;
            _isRunWalk = false;
            _horizontalVelocityMetersPerSecond = Vector3.zero;
            _verticalMetersPerSecond = 0f;
            // Off while seated: the capsule overlaps the bench and would climb onto it.
            _controller.enabled = false;
            ClearRunBlend();
            _animator.SetFloat(s_walkHorizontal, 0f);
            _animator.SetFloat(s_walkForward, 0f);
            _animator.SetBool(s_isMoving, false);
        }

        private void AlignWithRestSeat()
        {
            _lookAt?.CancelPendingGesture();
            StopForRestSeat();
            // The NavMesh arrival radius can stop her off-center and in a running stride.
            _seatAlignmentFrom = transform.rotation;
            StartSeatSlide(SeatTransition.Aligning, RestSeatStandPosition);
            _animator.CrossFadeInFixedTime(StaffConsoleIdleVariations.IdleState,
                SeatAlignmentSeconds, 0);
        }

        // The Rest Seat Point sits inside the bench; the capsule stands clear in front of it.
        private Vector3 RestSeatStandPosition => _restSeatPoint.position +
            _restSeatPoint.forward * _movement.RestSeatStandOffMeters;

        private void StandUp()
        {
            if (_seatTransition == SeatTransition.Aligning ||
                _seatTransition == SeatTransition.SittingDown)
            {
                _isStandRequested = true;
                return;
            }

            _isStandRequested = false;
            if (!_isSeated) return;
            _isSeated = false;
            _animator.SetBool(s_seated, false);
            StartSeatSlide(SeatTransition.StandingUp, RestSeatStandPosition);
            _animator.CrossFadeInFixedTime(StaffConsoleIdleVariations.IdleState,
                SeatBlendSeconds, 0);
        }

        private void StartSeatSlide(SeatTransition transition, Vector3 to)
        {
            _seatTransition = transition;
            _seatSlideFrom = transform.position;
            _seatSlideTo = to;
            _seatElapsedSeconds = 0f;
        }

        private void AdvanceSeatTransition(float elapsedSeconds)
        {
            var isAligning = _seatTransition == SeatTransition.Aligning;
            var duration = isAligning ? SeatAlignmentSeconds : SeatBlendSeconds;
            _seatElapsedSeconds += elapsedSeconds;
            var progress = Mathf.Clamp01(_seatElapsedSeconds / duration);
            // Let the knees start bending before sliding the hips back toward the bench.
            var slide = _seatTransition == SeatTransition.SittingDown ? progress * progress :
                progress;
            transform.position = Vector3.Lerp(_seatSlideFrom, _seatSlideTo, slide);
            if (isAligning)
                transform.rotation = Quaternion.Slerp(_seatAlignmentFrom,
                    _restSeatPoint.rotation, progress);

            var destination = _seatTransition == SeatTransition.SittingDown ? s_sittingIdle :
                StaffConsoleIdleVariations.IdleState;
            if (progress < 1f || _animator.IsInTransition(0) ||
                _animator.GetCurrentAnimatorStateInfo(0).fullPathHash != destination)
                return;

            if (isAligning)
            {
                _isSeated = true;
                _animator.SetBool(s_seated, true);
                StartSeatSlide(SeatTransition.SittingDown, _restSeatPoint.position);
                _animator.CrossFadeInFixedTime(s_sittingIdle, SeatBlendSeconds, 0);
                return;
            }

            _seatTransition = SeatTransition.None;
            if (!_isSeated)
                _controller.enabled = true;
        }

        private void SetClickToWalk(bool isOn)
        {
            _isClickToWalk = isOn && _clickCamera != null;
            CancelWalk();
            if (_movementModeStatus != null)
                _movementModeStatus.text = ClickWalk.StatusText(_isClickToWalk);
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private bool TryStartClickWalk(Vector2 screenPoint)
        {
            _navPath ??= new NavMeshPath();
            var ray = _clickCamera.ScreenPointToRay(screenPoint);
            var count = Physics.RaycastNonAlloc(ray, s_cameraHits, ClickWalkMaxRayMeters,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var nearest = float.MaxValue;
            var point = Vector3.zero;
            for (var i = 0; i < count; i++)
            {
                // Her own capsule sits between the camera and the floor.
                // Walls and counter sides are not destinations; only up-facing surfaces are.
                if (s_cameraHits[i].transform.IsChildOf(transform) ||
                    s_cameraHits[i].normal.y < 0.7f || s_cameraHits[i].distance >= nearest)
                    continue;
                nearest = s_cameraHits[i].distance;
                point = s_cameraHits[i].point;
            }

            if (nearest != float.MaxValue && TryStartWalk(point, out _))
            {
                _isRunningToSeat = false;
                _isRunWalk = false;
                return true;
            }

            if (!_hasWarnedNoNavMesh)
                Debug.LogWarning("Click-to-walk found no NavMesh route there (not floor, " +
                    "unreachable, or the Storefront NavMesh is not baked).", this);
            _hasWarnedNoNavMesh = true;
            return false;
        }

        // The shared NavMesh route and steering of click-to-walk; false when no complete route.
        private bool TryStartWalk(Vector3 point, out NavMeshHit target)
        {
            _navPath ??= new NavMeshPath();
            target = default;
            if (!NavMesh.SamplePosition(point, out target, NavMeshSnapMeters, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(transform.position, out var start, NavMeshSnapMeters,
                    NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(start.position, target.position, NavMesh.AllAreas,
                    _navPath) || _navPath.status != NavMeshPathStatus.PathComplete)
                return false;

            _clickWalk.Start(_navPath.corners.Select(c => (c.x, c.z)).ToArray());
            if (_clickWalk.TryGetDestination(out var destination))
            {
                _targetMarker ??= CreateTargetMarker();
                _targetMarker.Show(new Vector3(destination.X, target.position.y, destination.Z));
            }
            return true;
        }

        private StaffConsoleTargetMarker CreateTargetMarker()
        {
            if (_targetMarkerConfig == null)
                Debug.LogWarning("No Target Marker Config assigned; using defaults.", this);
            return _targetMarkerConfig != null
                ? StaffConsoleTargetMarker.Create(_targetMarkerConfig.Settings,
                    _targetMarkerConfig.Color)
                : StaffConsoleTargetMarker.Create(TargetMarkerSettings.Defaults,
                    StaffTargetMarkerConfig.DefaultColor);
        }

        // Move() wants input relative to the camera heading, so undo that heading here.
        private Vector2 ClickWalkInput()
        {
            var (x, z) = _clickWalk.Steer(transform.position.x, transform.position.z);
            var heading = Quaternion.Euler(0f, _initialCameraYawDegrees + _yawDegrees, 0f);
            var local = Quaternion.Inverse(heading) * new Vector3(x, 0f, z);
            return new Vector2(local.x, local.z);
        }

        private void SetIdleLock(bool isIdleLockOn)
        {
            _animator.SetBool(s_idleLock, isIdleLockOn);
            if (isIdleLockOn)
                _animator.GetBehaviour<StaffConsoleIdleVariations>()?.EndStandby(_animator);
            if (_idleLockStatus != null)
                _idleLockStatus.text = IdleLock.StatusText(isIdleLockOn);
        }

        private void OnGestureKeyPressed(InputAction.CallbackContext context)
        {
            foreach (var (action, state, stateName) in _gestures)
            {
                if (context.action != action) continue;
                _pressedGesture = (state, stateName);
                return;
            }
        }

        private void ReadGestureKey()
        {
            if (_animator.GetBool(CertificatePresentationPose.HoldingCertificate))
            {
                CancelWaitingGesture();
                return;
            }
            if (_pressedGesture.HasValue)
                _waitingGesture = _pressedGesture;
        }

        private bool TryPlayGesture()
        {
            ReadGestureKey();
            if (!_waitingGesture.HasValue) return false;
            var (state, stateName) = _waitingGesture.Value;
            if (_isSeated && RestSeat.RequiresStanding(stateName))
            {
                StandUp();
                return true;
            }
            _waitingGesture = null;
            if (_isSeated)
            {
                var seatedState = Animator.StringToHash(RestSeat.SeatedGestureState(stateName));
                if (_animator.HasState(0, seatedState))
                    PlayGesture(seatedState, stateName);
                else
                    Debug.LogWarning($"No seated Animator state for '{stateName}'.", this);
            }
            else if (_lookAt != null)
                _lookAt.PlayGestureWhenAimed(() => PlayGesture(state, stateName));
            else
                PlayGesture(state, stateName);
            return true;
        }

        private void CancelWaitingGesture()
        {
            _pressedGesture = null;
            _waitingGesture = null;
            _lookAt?.CancelPendingGesture();
        }

        private void PlayGesture(int state, string stateName)
        {
            _animator.CrossFadeInFixedTime(state, _blendSeconds, 0);
            GestureStarted?.Invoke(stateName);
        }

        private bool IsPlayingTag(string tag)
        {
            return _animator.GetCurrentAnimatorStateInfo(0).IsTag(tag) ||
                _animator.GetNextAnimatorStateInfo(0).IsTag(tag);
        }

        private void Move(Vector2 movement, float elapsedSeconds, bool isRunRequested = false)
        {
            if (_seatTransition != SeatTransition.None)
            {
                AdvanceSeatTransition(elapsedSeconds);
                return;
            }
            if (_isSeated) return; // seated on the bench: no locomotion, no gravity
            var input = Vector2.ClampMagnitude(movement, 1f);
            var heading = Quaternion.Euler(0f, _initialCameraYawDegrees + _yawDegrees, 0f);
            var direction = heading * new Vector3(input.x, 0f, input.y);
            var isGrounded = _controller.isGrounded && !_isInJumpArc;
            var walkSpeedMetersPerSecond = _movement.WalkSpeedMetersPerSecond;
            var canRun = isGrounded || _horizontalVelocityMetersPerSecond.sqrMagnitude >
                walkSpeedMetersPerSecond * walkSpeedMetersPerSecond;
            var targetSpeedMetersPerSecond = isRunRequested && canRun
                ? _movement.RunSpeedMetersPerSecond : walkSpeedMetersPerSecond;
            var targetVelocityMetersPerSecond = direction * targetSpeedMetersPerSecond;
            _horizontalVelocityMetersPerSecond = Vector3.MoveTowards(
                _horizontalVelocityMetersPerSecond, targetVelocityMetersPerSecond,
                _movement.AccelerationMetersPerSecondSquared *
                JumpMath.ControlScale(isGrounded, _movement.AirControl) * elapsedSeconds);
            if (isGrounded)
            {
                _verticalMetersPerSecond = -GroundStickMetersPerSecond;
            }

            var gravitySeconds = isGrounded ? 0f : elapsedSeconds;
            if (_isTakingOff)
            {
                _takeoffRemainingSeconds -= elapsedSeconds;
                if (!isGrounded)
                    _isTakingOff = false; // walked off an edge before take-off
                else if (_takeoffRemainingSeconds <= 0f)
                {
                    _verticalMetersPerSecond = _jumpTakeoffMetersPerSecond;
                    gravitySeconds = Mathf.Min(elapsedSeconds, -_takeoffRemainingSeconds);
                    _isInJumpArc = true;
                    _isTakingOff = false;
                }
            }

            var previousMeters = transform.position;
            var gravityDelta = _movement.GravityMetersPerSecondSquared * gravitySeconds;
            var verticalDistance = _isInJumpArc || !isGrounded
                ? (_verticalMetersPerSecond - 0.5f * gravityDelta) * gravitySeconds
                : _verticalMetersPerSecond * elapsedSeconds;
            _verticalMetersPerSecond -= gravityDelta;
            var contacts = _controller.Move(
                _horizontalVelocityMetersPerSecond * elapsedSeconds + Vector3.up * verticalDistance);
            if ((contacts & CollisionFlags.Above) != 0)
                _verticalMetersPerSecond = Mathf.Min(0f, _verticalMetersPerSecond);
            // Landing is detected here, in the Move that lands, so the Animator bool does not lag.
            _hasMoved = true;
            var landed = _controller.isGrounded && (!_isInJumpArc || verticalDistance < 0f);
            if (_hasJumpPoseParameter && _isTakingOff)
            {
                _animator.SetFloat(s_jumpPose, JumpTakeoffPose *
                    (1f - _takeoffRemainingSeconds / _movement.JumpTakeoffDelaySeconds));
            }
            else if (_hasJumpPoseParameter && _isInJumpArc)
            {
                var progress = landed ? 1f : Mathf.Clamp01(
                    (_jumpTakeoffMetersPerSecond - _verticalMetersPerSecond) /
                    (2f * _jumpTakeoffMetersPerSecond));
                _animator.SetFloat(s_jumpPose, Mathf.Lerp(JumpTakeoffPose, JumpLandingPose,
                    progress));
            }
            if (landed)
                _isInJumpArc = false;

            if (transform.position.y < _movement.KillPlaneYMeters)
            {
                Respawn();
                return;
            }

            // Walls and steps shape the animation: only what actually moved counts, sideways.
            var displacementMeters = transform.position - previousMeters;
            displacementMeters.y = 0f;
            var isMoving =
                displacementMeters.sqrMagnitude > MinimumMovementMeters * MinimumMovementMeters;
            // She faces the pressed direction, never the slide along a wall; speed and gait
            // do not matter. Take-off holds the pose; in the air she turns like on the ground.
            if (input != Vector2.zero && !_isTakingOff)
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(direction),
                    _movement.TurnDegreesPerSecond * elapsedSeconds);

            var walkBlend = Vector2.zero;
            if (isMoving)
            {
                var fullSpeedDistanceMeters = Mathf.Max(MinimumMovementMeters,
                    _movement.WalkSpeedMetersPerSecond * elapsedSeconds);
                var localDisplacementMeters =
                    Quaternion.Inverse(transform.rotation) * displacementMeters;
                var localDirection = new Vector2(localDisplacementMeters.x,
                    localDisplacementMeters.z) / fullSpeedDistanceMeters;
                walkBlend = Vector2.ClampMagnitude(localDirection, 1f);
            }

            _animator.SetFloat(s_walkHorizontal, walkBlend.x);
            _animator.SetFloat(s_walkForward, walkBlend.y);
            _animator.SetBool(s_isMoving, isMoving);
            UpdateRunBlend(isMoving && landed && !_isTakingOff && elapsedSeconds > 0f ?
                displacementMeters.magnitude / elapsedSeconds : 0f, elapsedSeconds);
            // The Animator can leave Jump for the ground gait on the frame she lands.
            if (_hasGroundedParameter)
                _animator.SetBool(s_isGrounded,
                    _controller.isGrounded && !_isInJumpArc && !_isTakingOff);
        }

        private void UpdateRunBlend(float groundSpeedMetersPerSecond, float elapsedSeconds)
        {
            if (!_hasRunParameters) return;

            var (targetBlend, runRate) = _movement.RunGait(groundSpeedMetersPerSecond);
            RunBlend = Mathf.MoveTowards(RunBlend, targetBlend,
                elapsedSeconds / _movement.RunBlendSeconds);
            _animator.SetFloat(s_runBlend, RunBlend);
            _animator.SetFloat(s_gaitPlaybackRate, Mathf.Lerp(1f, runRate, RunBlend));
        }

        private void ClearRunBlend()
        {
            RunBlend = 0f;
            if (!_hasRunParameters) return;
            _animator.SetFloat(s_runBlend, 0f);
            _animator.SetFloat(s_gaitPlaybackRate, 1f);
        }

        private void Respawn()
        {
            Debug.LogWarning("Cheryll fell below the kill plane " +
                $"({_movement.KillPlaneYMeters} m); respawning on the Rest Seat or at her start position. " +
                "Is there a floor collider under her?", this);
            _controller.enabled = false; // a CharacterController overrides direct teleports
            transform.SetPositionAndRotation(_startPositionMeters, _startRotation);
            _controller.enabled = true;
            CancelWalk();
            _horizontalVelocityMetersPerSecond = Vector3.zero;
            _verticalMetersPerSecond = 0f;
            _isInJumpArc = false;
            _isTakingOff = false;
            _cameraDistanceMeters = RestMeters;
            _wallLiftBlend = 0f;
            // Back to the start camera heading, and no stale walk blend while a key is still held.
            _yawDegrees = 0f;
            _pitchDegrees = 0f;
            _animator.SetFloat(s_walkHorizontal, 0f);
            _animator.SetFloat(s_walkForward, 0f);
            _animator.SetBool(s_isMoving, false);
            ClearRunBlend();
            SitAtRestSeat();
        }

        private void LateUpdate()
        {
            // Arrival and every cancel (keys, jump, gesture, M, respawn) end the walk.
            if (_targetMarker != null && !_clickWalk.IsWalking)
                _targetMarker.Hide();

            if (HasFocus && _shortcuts.Staff.CameraCut.WasPressedThisFrame())
            {
                _view = (CameraView)(((int)_view + 1) % 4);
                _cameraDistanceMeters = RestMeters;
                _wallLiftBlend = 0f;
                _isAutoFirstPerson = false; // the new view decides again below
            }

            var yaw = Quaternion.AngleAxis(_yawDegrees, Vector3.up);
            var headingRotation = Quaternion.Euler(0f, _initialCameraYawDegrees, 0f);
            var cameraRight = headingRotation * Vector3.right;
            var pivot = CameraPivot;
            if (_view == CameraView.FirstPerson)
            {
                _isAutoFirstPerson = false;
                SetFov(_baseFovDegrees);
                PlaceFirstPerson(pivot, yaw, headingRotation, cameraRight);
                return;
            }

            if (IsShoulderView)
            {
                PlaceShoulder(pivot, yaw, headingRotation, cameraRight);
                return;
            }

            var orbit = yaw * Quaternion.AngleAxis(_pitchDegrees, cameraRight);
            var rotation = orbit * _initialCameraRotation;
            var offset = orbit * (_initialCameraDirection * _thirdPersonMeters);
            var restMeters = offset.magnitude;
            if (restMeters < Mathf.Epsilon)
            {
                _staffCamera.SetPositionAndRotation(pivot, rotation);
                return;
            }

            var direction = offset / restMeters;
            var clearMeters = ClearDistanceMeters(pivot, direction, restMeters);
            // Pull in at once so no frame clips the wall; ease back out when the way is clear.
            _cameraDistanceMeters = clearMeters < _cameraDistanceMeters ? clearMeters :
                Mathf.MoveTowards(_cameraDistanceMeters, clearMeters,
                    _camera.CollisionRelaxMetersPerSecond * Time.deltaTime);

            // Keep the legacy threshold below rest distance so open space never lifts the camera.
            var liftThresholdMeters = Mathf.Min(_camera.FirstPersonThresholdMeters,
                restMeters * 0.9f);
            var liftStartMeters = Mathf.Min(restMeters,
                liftThresholdMeters + WallLiftApproachMeters);
            var desiredLift = Mathf.InverseLerp(liftStartMeters, liftThresholdMeters,
                _cameraDistanceMeters);
            // A sudden squeeze needs the lift before the camera's near plane reaches her face.
            _wallLiftBlend = clearMeters <= liftThresholdMeters ? 1f :
                Mathf.MoveTowards(_wallLiftBlend, desiredLift,
                    Time.deltaTime / WallLiftBlendSeconds);

            offset = direction * _cameraDistanceMeters;
            _isAutoFirstPerson = false;
            var fov = _baseFovDegrees;
            if (_wallLiftBlend > 0f)
            {
                var back = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
                if (back == Vector3.zero)
                    back = yaw * headingRotation * Vector3.back;

                // A wall can leave room overhead even when the camera cannot move back.
                var backMeters = ClearDistanceMeters(pivot, back, WallLiftBackMeters);
                var pose = StaffCameraLift.Compute(_camera, backMeters, _pitchDegrees,
                    _baseFovDegrees, HeadroomMeters(pivot), _wallLiftBlend);
                if (pose.UseFirstPerson)
                {
                    // Leaves on its own once the squeeze ends; a V choice is never touched.
                    _isAutoFirstPerson = true;
                    SetFov(_baseFovDegrees);
                    PlaceFirstPerson(pivot, yaw, headingRotation, cameraRight);
                    return;
                }

                fov = pose.FovDegrees;
                var raisedOffset = Vector3.up * pose.HeightMeters + back * backMeters;
                offset = Vector3.Lerp(offset, raisedOffset, _wallLiftBlend);
                var raisedRotation = Quaternion.Euler(pose.PitchDownDegrees,
                    _initialCameraYawDegrees + _yawDegrees, 0f);
                rotation = Quaternion.Slerp(rotation, raisedRotation, _wallLiftBlend);
                // The tilted ray can hit a different wall or the ceiling. Shortening keeps the
                // direction, so the pivot keeps its angle from the view axis and stays in frame.
                if (offset.sqrMagnitude > Mathf.Epsilon)
                {
                    var liftedDirection = offset.normalized;
                    offset = liftedDirection * ClearDistanceMeters(pivot, liftedDirection,
                        offset.magnitude);
                }

                // Shortened to inside her head: same first-person fallback as the pose check.
                if (offset.magnitude < _camera.HeadClearMeters)
                {
                    _isAutoFirstPerson = true;
                    SetFov(_baseFovDegrees);
                    PlaceFirstPerson(pivot, yaw, headingRotation, cameraRight);
                    return;
                }
            }

            SetFov(fov);
            _staffCamera.SetPositionAndRotation(pivot + offset, rotation);
        }

        // Level at zero pitch, orbiting the eye pivot; walls pull it in, with no lift or FOV boost.
        private void PlaceShoulder(Vector3 pivot, Quaternion yaw, Quaternion headingRotation,
            Vector3 cameraRight)
        {
            var orbit = yaw * Quaternion.AngleAxis(_pitchDegrees, cameraRight);
            var rotation = orbit * headingRotation;
            var restOffset = ShoulderRestOffset;
            var restMeters = restOffset.magnitude;
            var direction = orbit * (headingRotation * restOffset / restMeters);
            var clearMeters = ClearDistanceMeters(pivot, direction, restMeters);
            _cameraDistanceMeters = clearMeters < _cameraDistanceMeters ? clearMeters :
                Mathf.MoveTowards(_cameraDistanceMeters, clearMeters,
                    _camera.CollisionRelaxMetersPerSecond * Time.deltaTime);
            SetFov(_baseFovDegrees);
            var offset = direction * _cameraDistanceMeters;
            _isAutoFirstPerson = offset.magnitude < _camera.HeadClearMeters;
            if (_isAutoFirstPerson)
                PlaceFirstPerson(pivot, yaw, headingRotation, cameraRight);
            else
                _staffCamera.SetPositionAndRotation(pivot + offset, rotation);
        }

        private void PlaceFirstPerson(Vector3 pivot, Quaternion yaw, Quaternion headingRotation,
            Vector3 cameraRight)
        {
            var heading = yaw * headingRotation * Vector3.forward;
            var pitch = Mathf.Min(_pitchDegrees, _camera.FirstPersonMaxLookDownDegrees);
            _staffCamera.SetPositionAndRotation(
                pivot + heading * _camera.FirstPersonForwardMeters,
                yaw * Quaternion.AngleAxis(pitch, cameraRight) * _initialCameraRotation);
        }

        // Writes only while the boost is on or easing back to base, so open space and a zero
        // boost never touch the camera's field of view.
        private void SetFov(float degrees)
        {
            if (_clickCamera == null) return;
            var isBase = Mathf.Approximately(degrees, _baseFovDegrees);
            if (isBase && !_isFovBoosted) return;
            _clickCamera.fieldOfView = degrees;
            _isFovBoosted = !isBase;
        }

        // Gap from the pivot to the ceiling, infinity if open. The sphere cast stops one collision
        // radius short of the ceiling, so the radius is added back.
        private float HeadroomMeters(Vector3 pivot)
        {
            var clear = ClearDistanceMeters(pivot, Vector3.up, MaxHeadroomProbeMeters);
            return clear >= MaxHeadroomProbeMeters ? float.PositiveInfinity :
                clear + _camera.CollisionRadiusMeters;
        }

        // Cheryll's own collider sits around the pivot, so her hits must not count.
        private float ClearDistanceMeters(Vector3 pivot, Vector3 direction, float maxMeters)
        {
            var count = Physics.SphereCastNonAlloc(pivot, _camera.CollisionRadiusMeters, direction,
                s_cameraHits, maxMeters, _camera.CollisionLayerMask,
                QueryTriggerInteraction.Ignore);
            var nearest = maxMeters;
            for (var i = 0; i < count; i++)
                if (!s_cameraHits[i].transform.IsChildOf(transform))
                    nearest = Mathf.Min(nearest, s_cameraHits[i].distance);
            return nearest;
        }

        private void OnEnable() => _shortcuts.Staff.Enable();

        private void OnDestroy()
        {
            _shortcuts.Dispose();
            if (_targetMarker != null)
                Destroy(_targetMarker.gameObject);
        }

        private void OnDisable()
        {
            _shortcuts.Staff.Disable();
            HasMovementInput = false;
            CancelWaitingGesture();
            _waitingMovement = Vector2.zero;
            _isWaitingJump = false;
            CancelWalk();
            if (_targetMarker != null)
                _targetMarker.Hide();
            _horizontalVelocityMetersPerSecond = Vector3.zero;
            _view = CameraView.ThirdPerson;
            _isAutoFirstPerson = false;
            _wallLiftBlend = 0f;
            SetFov(_baseFovDegrees);
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetBool(s_isMoving, false);
                ClearRunBlend();
            }
        }
    }
}
