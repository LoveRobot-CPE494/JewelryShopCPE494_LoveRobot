using System.Collections;
using System.Reflection;
using JewelryShop.Core;
using JewelryShop.StaffConsole;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace JewelryShop.Tests
{
    // Cheryll walks on throwaway colliders built in memory; keys are injected into a fake keyboard.
    // The config is left unassigned, so every test runs on MovementSettings.Defaults.
    [TestFixture]
    public class StaffConsoleMovementTests
    {
        private const string ControllerPath =
            "Assets/Avatar/Animations/Cheryll/CheryllPreview.controller";

        private GameObject _root;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;
        private float _originalCaptureDeltaSeconds;
        private CharacterController _controller;
        private Animator _animator;
        private StaffConsoleMovement _movement;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("MovementTestRoot");
            // Keep CharacterController step sizes stable in the Editor and in batch mode.
            _originalCaptureDeltaSeconds = Time.captureDeltaTime;
            Time.captureFramerate = 60;
            // The test runner may be unfocused while it feeds the simulated keyboard.
            var settings = InputSystem.settings;
            _originalBackgroundBehavior = settings.backgroundBehavior;
            _originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            // Host keyboard input may arrive while the Editor runs the tests.
            InputSystem.onAfterUpdate += _keyboard.MakeCurrent;
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void TearDown()
        {
            Hold(); // release held keys before the device goes
            if (_navMesh.valid) NavMesh.RemoveNavMeshData(_navMesh);
            InputSystem.onAfterUpdate -= _keyboard.MakeCurrent;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _originalBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _originalEditorInputBehavior;
            Time.captureDeltaTime = _originalCaptureDeltaSeconds;
            Object.DestroyImmediate(_root);
        }

        [UnityTest]
        public IEnumerator Cheryll_AboveFloor_SettlesAndStaysGrounded()
        {
            AddFloor();
            var cheryll = AddCheryll(new Vector3(0f, 2f, 0f));

            yield return Wait(1.5f);

            var settledY = cheryll.position.y;
            Assert.That(settledY, Is.EqualTo(0f).Within(0.1f));
            for (var frame = 0; frame < 30; frame++)
            {
                yield return null;
                Assert.That(_controller.isGrounded, Is.True, $"frame {frame}");
                Assert.That(cheryll.position.y, Is.EqualTo(settledY).Within(0.01f),
                    $"frame {frame}");
            }
        }

        [UnityTest]
        public IEnumerator Cheryll_EitherShiftWithDirection_BlendsBetweenGaits()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            Hold(Key.LeftShift);
            yield return Wait(0.4f);
            Assert.That(cheryll.position.z, Is.EqualTo(0f).Within(0.01f));
            Assert.That(_animator.GetBool("IsMoving"), Is.False);

            Hold(Key.W, Key.LeftShift);
            yield return Wait(0.45f);
            var startMeters = cheryll.position.z;
            yield return Wait(0.4f);
            Assert.That(cheryll.position.z - startMeters, Is.GreaterThan(0.65f));
            Assert.That(_movement.RunBlend, Is.GreaterThan(0.95f));

            Hold(Key.W);
            yield return Wait(0.45f);
            startMeters = cheryll.position.z;
            yield return Wait(0.4f);
            Assert.That(cheryll.position.z - startMeters, Is.InRange(0.35f, 0.54f));
            Assert.That(_movement.RunBlend, Is.LessThan(0.05f));

            Hold(Key.RightShift, Key.W, Key.D);
            yield return Wait(0.45f);
            var start = cheryll.position;
            yield return Wait(0.4f);
            var displacement = cheryll.position - start;
            Assert.That(displacement.x, Is.EqualTo(displacement.z).Within(0.02f));
            Assert.That(displacement.magnitude, Is.InRange(0.78f, 1.16f));

            Hold(Key.RightShift);
            yield return Wait(0.45f);
            Assert.That(_animator.GetBool("IsMoving"), Is.False);
        }

        [UnityTest]
        public IEnumerator Cheryll_RunAgainstWall_DoesNotRunInPlace()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, 2f), new Vector3(10f, 3f, 0.5f));
            AddCheryll(Vector3.up * 0.05f);

            Hold(Key.W, Key.LeftShift);
            yield return Wait(1.6f);

            Assert.That(_movement.RunBlend, Is.LessThan(0.05f));
            Assert.That(_animator.GetBool("IsMoving"), Is.False);
        }

        [UnityTest]
        public IEnumerator Cheryll_RunningJump_ResumesRunOnLanding()
        {
            AddFloor();
            AddCheryll(Vector3.up * 0.05f);
            Hold(Key.W, Key.LeftShift);
            yield return Wait(0.55f);
            Assert.That(_movement.RunBlend, Is.GreaterThan(0.95f));

            InputSystem.QueueStateEvent(_keyboard,
                new KeyboardState(Key.W, Key.LeftShift, Key.Space));
            yield return Wait(0.2f);
            Assert.That(_movement.IsJumping, Is.True);
            Hold(Key.W, Key.LeftShift);
            yield return Wait(0.95f);
            Assert.That(_movement.IsJumping, Is.False);
            Assert.That(_movement.RunBlend, Is.GreaterThan(0.95f));
        }

        [UnityTest]
        public IEnumerator Cheryll_GestureWhileRunning_ResumesHeldGait()
        {
            AddFloor();
            AddCheryll(Vector3.up * 0.05f);
            Hold(Key.W, Key.LeftShift);
            yield return Wait(0.55f);
            Assert.That(_movement.RunBlend, Is.GreaterThan(0.95f));
            InputSystem.QueueStateEvent(_keyboard,
                new KeyboardState(Key.W, Key.LeftShift, Key.Digit4));
            yield return Wait(0.25f);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsTag("Gesture"), Is.True);
            Assert.That(_movement.RunBlend, Is.LessThan(0.05f));
            Hold(Key.W, Key.LeftShift);
            yield return Wait(3f);
            Assert.That(_movement.RunBlend, Is.GreaterThan(0.95f));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator Cheryll_ResetLook_PlaysStepsBeforeReachingCameraHeading()
        {
            AddFloor();
            var avatar = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Avatar/Cheryll_3.vrm");
            var cheryll = AddCheryll(Vector3.up * 0.05f, avatar: avatar, hasLookAt: true);
            yield return Wait(0.1f);
            cheryll.rotation = Quaternion.Euler(0f, 110f, 0f);

            yield return Tap(Key.R);
            yield return Wait(0.15f);

            Assert.That(Vector3.Angle(Vector3.forward, cheryll.forward), Is.InRange(10f, 105f));
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Turn In Place"),
                Is.True);
            yield return Wait(1.2f);
            Assert.That(Vector3.Angle(Vector3.forward, cheryll.forward), Is.LessThan(1f));
        }
#endif

        [UnityTest]
        public IEnumerator Cheryll_WalkingIntoWall_DoesNotPassThrough()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, 2f), new Vector3(10f, 3f, 0.5f)); // face at z = 1.75
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.W);
            yield return Wait(3f);

            Assert.That(cheryll.position.z, Is.LessThan(1.75f));
            Assert.That(cheryll.position.z, Is.GreaterThan(1f));
        }

        [UnityTest]
        public IEnumerator Cheryll_WalkingAtAngleIntoWall_SlidesAlongIt()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, 2f), new Vector3(20f, 3f, 0.5f));
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.W, Key.D);
            yield return Wait(3f);

            Assert.That(cheryll.position.z, Is.LessThan(1.75f));
            Assert.That(cheryll.position.x, Is.GreaterThan(1.5f));
        }

        [UnityTest]
        public IEnumerator Cheryll_WalkingAtAngleIntoWall_FacesPressedDirectionNotSlide()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, 2f), new Vector3(20f, 3f, 0.5f));
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.W, Key.D);
            yield return Wait(3f);

            Assert.That(cheryll.position.x, Is.GreaterThan(1.5f), "precondition: she slid");
            Assert.That(Vector3.Dot(cheryll.forward, new Vector3(1f, 0f, 1f).normalized),
                Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator Cheryll_PushingStraightIntoWall_FacesPressedDirectionAndIdles()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, -1.25f), new Vector3(10f, 3f, 0.5f)); // face at z = -1
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.S);
            yield return Wait(3f);

            Assert.That(Vector3.Dot(cheryll.forward, Vector3.back), Is.GreaterThan(0.99f));
            Assert.That(_animator.GetBool("IsMoving"), Is.False);
        }

        // Geometry: a wide, deep slab whose front face is at z = 1 and whose top is a step height
        // above the floor. Cheryll rests one skinWidth above any surface, and the controller
        // measures a step from there, so the reachable height is StepHeightMeters + skinWidth.
        // The two cases differ only by 0.05 m either side of that, so the block is the step
        // limit and not a different obstacle.
        [UnityTest]
        public IEnumerator Cheryll_StepJustUnderLimit_IsClimbed()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            var stepMeters = MovementSettings.Defaults.StepHeightMeters + _controller.skinWidth -
                0.05f;
            AddStep(stepMeters);

            Hold(Key.W);
            yield return Wait(3f);

            Assert.That(cheryll.position.y,
                Is.EqualTo(stepMeters + _controller.skinWidth).Within(0.03f));
            Assert.That(cheryll.position.z, Is.GreaterThan(1.5f));
        }

        [UnityTest]
        public IEnumerator Cheryll_StepJustOverLimit_IsNotClimbed()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            AddStep(MovementSettings.Defaults.StepHeightMeters + _controller.skinWidth + 0.05f);

            Hold(Key.W);
            yield return Wait(3f);

            Assert.That(cheryll.position.y, Is.EqualTo(_controller.skinWidth).Within(0.03f));
            Assert.That(cheryll.position.z, Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator Cheryll_WalkingOffEdge_FallsThenRespawnsAtStart()
        {
            AddBox(new Vector3(0f, -0.5f, 0.25f), new Vector3(4f, 1f, 3.5f)); // far edge z = 2
            var start = new Vector3(0f, 0.05f, 0f);
            var cheryll = AddCheryll(start);

            Hold(Key.W);
            var fell = false;
            var respawned = false;
            for (var elapsed = 0f; elapsed < 8f && !respawned; elapsed += Time.deltaTime)
            {
                yield return null;
                fell |= cheryll.position.y < -1f;
                respawned = fell && Vector3.Distance(cheryll.position, start) < 0.5f;
            }

            Assert.That(fell, Is.True);
            Assert.That(respawned, Is.True);
        }

        [UnityTest]
        public IEnumerator Cheryll_RespawnWithKeyHeld_StateIsClean()
        {
            AddBox(new Vector3(0f, -0.5f, 0.25f), new Vector3(4f, 1f, 3.5f));
            var start = new Vector3(0f, 0.05f, 0f);
            var cheryll = AddCheryll(start);

            Hold(Key.W, Key.LeftShift); // stay held through the respawn
            var fell = false;
            var respawned = false;
            for (var elapsed = 0f; elapsed < 8f && !respawned; elapsed += Time.deltaTime)
            {
                yield return null;
                if (!fell && cheryll.position.y < -1f)
                {
                    fell = true;
                    SetField(_movement, "_yawDegrees", 90f); // as if the camera had been orbited
                    SetField(_movement, "_pitchDegrees", 10f);
                }

                respawned = fell && Vector3.Distance(cheryll.position, start) < 0.5f;
            }

            Assert.That(respawned, Is.True);
            Assert.That(GetField<float>(_movement, "_yawDegrees"), Is.EqualTo(0f));
            Assert.That(GetField<float>(_movement, "_pitchDegrees"), Is.EqualTo(0f));
            Assert.That(GetField<Vector3>(_movement, "_horizontalVelocityMetersPerSecond"),
                Is.EqualTo(Vector3.zero));
            Assert.That(_animator.GetBool("IsMoving"), Is.False);
            Assert.That(_animator.GetFloat("WalkForward"), Is.EqualTo(0f));
            Assert.That(_animator.GetFloat("WalkHorizontal"), Is.EqualTo(0f));
            Assert.That(_movement.RunBlend, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Cheryll_WalkingForwardOnFlatGround_BlendsForwardWalk()
        {
            AddFloor();
            AddCheryll(Vector3.up * 0.05f);

            Hold(Key.W);
            yield return Wait(1f);

            Assert.That(_animator.GetBool("IsMoving"), Is.True);
            Assert.That(_animator.GetFloat("WalkForward"), Is.GreaterThan(0.9f));
            Assert.That(_animator.GetFloat("WalkHorizontal"), Is.EqualTo(0f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator Cheryll_HoldingS_TurnsToFaceCameraAndWalksTowardIt()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.S);
            yield return Wait(1f);

            Assert.That(cheryll.position.z, Is.LessThan(-0.5f)); // the camera is toward -z
            Assert.That(Vector3.Dot(cheryll.forward, Vector3.back), Is.GreaterThan(0.99f));
            Assert.That(_animator.GetFloat("WalkForward"), Is.GreaterThan(0.9f));
            Assert.That(_animator.GetFloat("WalkHorizontal"), Is.EqualTo(0f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator Cheryll_HoldingSAndD_WalksDiagonallyTowardCameraFacingThatWay()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.S, Key.D);
            yield return Wait(1f);

            var heading = new Vector3(1f, 0f, -1f).normalized;
            Assert.That(cheryll.position.x, Is.GreaterThan(0.3f));
            Assert.That(cheryll.position.z, Is.LessThan(-0.3f));
            Assert.That(Vector3.Dot(cheryll.forward, heading), Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator Cheryll_HoldingD_TurnsToFaceRight()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.D);
            yield return Wait(1f);

            Assert.That(Vector3.Dot(cheryll.forward, Vector3.right), Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator Cheryll_WalkingIntoDynamicCube_DoesNotPushIt()
        {
            AddFloor();
            var cube = AddBox(new Vector3(0f, 0.25f, 1.5f), Vector3.one * 0.5f);
            cube.AddComponent<Rigidbody>();
            var cheryll = AddCheryll(Vector3.up * 0.05f);

            Hold(Key.W);
            yield return Wait(3f);

            Assert.That(cube.transform.position.z, Is.EqualTo(1.5f).Within(0.02f));
            Assert.That(cheryll.position.z, Is.LessThan(1.5f)); // she was stopped by it
        }

        [UnityTest]
        public IEnumerator Cheryll_Space_LiftsToJumpHeightAndLandsGrounded()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.5f);
            var floorY = cheryll.position.y;

            yield return Tap(Key.Space);
            var peakY = floorY;
            for (var elapsed = 0f; elapsed < 2f; elapsed += Time.deltaTime)
            {
                yield return null;
                peakY = Mathf.Max(peakY, cheryll.position.y);
            }

            Assert.That(peakY - floorY,
                Is.EqualTo(MovementSettings.Defaults.JumpHeightMeters).Within(0.1f));
            Assert.That(_controller.isGrounded, Is.True);
            // She may settle up to skinWidth off the start height.
            Assert.That(cheryll.position.y, Is.EqualTo(floorY).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator Cheryll_JumpOntoLedge_LeavesJumpByGroundedNotClipEnd()
        {
            AddFloor();
            // Ledge face at z = 1.3, top at 0.4.
            AddBox(new Vector3(0f, 0.2f, 3.3f), new Vector3(10f, 0.4f, 4f));
            var cheryll = AddCheryll(Vector3.up * 0.05f, GroundedController());
            Hold(Key.W);
            yield return Wait(0.4f);

            yield return Tap(Key.Space, Key.W);
            Hold(Key.W);
            // The Animator leaves Jump when the controller lands on the ledge.
            yield return Wait(1.5f);

            Assert.That(_controller.isGrounded, Is.True);
            Assert.That(_animator.GetBool("IsGrounded"), Is.True);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsTag("Jump"), Is.False);
        }

        private const float MostlyFacingSideDot = 0.9f;
        private const float OldAirControl = 0.3f; // the former default; must be clearly beaten
        private const float SteeringGainOverOld = 1.3f;
        private const float PoseUnchangedDot = 0.99f;

        private float _airHoldSeconds;

        // Jumps, waits until she has left the ground, then holds D until about the apex.
        // The hold length comes from the defaults, so it stays inside the arc.
        private IEnumerator JumpAndHoldSideways()
        {
            AddFloor();
            AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.5f);
            yield return Tap(Key.Space);
            for (var frame = 0; frame < 120 && _controller.isGrounded; frame++)
                yield return null;
            Assert.That(_controller.isGrounded, Is.False, "precondition: airborne");
            var apexSeconds = Mathf.Sqrt(2f * MovementSettings.Defaults.JumpHeightMeters /
                MovementSettings.Defaults.GravityMetersPerSecondSquared);
            Hold(Key.D);
            for (_airHoldSeconds = 0f; _airHoldSeconds < apexSeconds;
                _airHoldSeconds += Time.deltaTime)
                yield return null;
            Assert.That(_controller.isGrounded, Is.False, "still airborne at the end of the hold");
        }

        [UnityTest]
        public IEnumerator Cheryll_HoldingSideKeyInAir_TurnsToFaceIt()
        {
            yield return JumpAndHoldSideways();

            Assert.That(_movement.transform.forward.x, Is.GreaterThan(MostlyFacingSideDot));
        }

        [UnityTest]
        public IEnumerator Cheryll_HoldingSideKeyInAir_SteersFartherThanOldAirControl()
        {
            yield return JumpAndHoldSideways();

            // Distance the old Air Control could cover from rest in the same time (it never
            // reaches walk speed in an apex-long hold), with a margin for the new default.
            var oldAcceleration = MovementSettings.Defaults.AccelerationMetersPerSecondSquared *
                OldAirControl;
            var oldMeters = 0.5f * oldAcceleration * _airHoldSeconds * _airHoldSeconds;
            Assert.That(_movement.transform.position.x,
                Is.GreaterThan(SteeringGainOverOld * oldMeters));
        }

        [UnityTest]
        public IEnumerator Cheryll_HoldingSideKeyDuringTakeoff_KeepsPoseUntilLiftOff()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.5f);
            var facing = cheryll.forward;

            yield return Tap(Key.Space);
            Hold(Key.D);
            // Well inside the take-off delay, by time rather than frame count.
            var takeoffDelay = MovementSettings.Defaults.JumpTakeoffDelaySeconds;
            for (var elapsed = 0f; elapsed < takeoffDelay / 4f; elapsed += Time.deltaTime)
                yield return null;

            Assert.That(_controller.isGrounded, Is.True, "precondition: still taking off");
            Assert.That(Vector3.Dot(cheryll.forward, facing), Is.GreaterThan(PoseUnchangedDot));
        }

        [UnityTest]
        public IEnumerator Cheryll_GestureAndIdleLockKeys_DoNothingWhileAirborne()
        {
            AddFloor();
            AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.5f);
            yield return Tap(Key.Space);
            yield return Wait(0.45f); // past take-off, near the top of the arc
            Assert.That(_controller.isGrounded, Is.False, "precondition: airborne");

            yield return Tap(Key.Digit1);
            yield return Tap(Key.Digit7);

            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsTag("Gesture"), Is.False);
            Assert.That(_animator.GetNextAnimatorStateInfo(0).IsTag("Gesture"), Is.False);
            Assert.That(_animator.GetBool("IdleLock"), Is.False);
        }

        [UnityTest]
        public IEnumerator Cheryll_IdleLockKey_OnFirstFrameWhileStillFalling_IsNotBlocked()
        {
            AddFloor();
            AddCheryll(new Vector3(0f, 2f, 0f)); // not grounded yet, but only just
            Assert.That(_animator.GetBool("IdleLock"), Is.False);

            yield return Tap(Key.Digit7);

            Assert.That(_animator.GetBool("IdleLock"), Is.True);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator Cheryll_Jump_LimitsBustSpringSwing()
        {
            AddFloor();
            var avatar = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Avatar/Cheryll_3.vrm");
            Assert.That(avatar, Is.Not.Null);
            var cheryll = AddCheryll(Vector3.up * 0.05f, avatar: avatar,
                hasJumpSpringLimits: true);
            var joints = System.Array.FindAll(cheryll.GetComponentsInChildren<Transform>(),
                bone => bone.name.EndsWith("_Bust1", System.StringComparison.Ordinal) ||
                    bone.name.EndsWith("_Bust2", System.StringComparison.Ordinal));
            Assert.That(joints, Has.Length.EqualTo(4));
            var rest = System.Array.ConvertAll(joints, joint => joint.localRotation);

            yield return Wait(0.5f);
            var standingHeightMeters = cheryll.position.y;
            yield return Tap(Key.Space);
            var hasAirborneSample = false;
            var maxSwingDegrees = 0f;
            for (var elapsedSeconds = 0f; elapsedSeconds < 1.2f;
                elapsedSeconds += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                if (!_movement.IsJumping || cheryll.position.y - standingHeightMeters < 0.15f)
                    continue;
                hasAirborneSample = true;
                for (var i = 0; i < joints.Length; i++)
                    maxSwingDegrees = Mathf.Max(maxSwingDegrees,
                        Quaternion.Angle(rest[i], joints[i].localRotation));
            }

            Assert.That(hasAirborneSample, Is.True);
            Assert.That(maxSwingDegrees, Is.LessThan(2.2f));
        }

        [UnityTest]
        public IEnumerator Cheryll_ReturningToIdle_BlendsIntoTheAuthoredArmPose()
        {
            AddFloor();
            var avatar = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Avatar/Cheryll_3.vrm");
            Assert.That(avatar, Is.Not.Null);
            AddCheryll(Vector3.up * 0.05f, avatar: avatar);
            yield return Wait(0.5f);
            _animator.GetComponent<StaffConsoleIdleBreathing>().enabled = false;
            _animator.Play("Base Layer.Idle", 0, 0f);
            yield return null;
            AssertUpperArmsAlongsideBody();

            var knee = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var foot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var kneeAtRest = knee.position;
            var plantedFoot = foot.position;
            yield return Wait(1.2f);
            Assert.That(Vector3.Distance(kneeAtRest, knee.position), Is.GreaterThan(0.0003f));
            Assert.That(Vector3.Distance(plantedFoot, foot.position), Is.LessThan(0.003f));

            var arm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var elbow = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            float ArmDepthDegrees()
            {
                var direction = elbow.position - arm.position;
                return Vector3.Angle(direction,
                    Vector3.ProjectOnPlane(direction, _animator.transform.forward));
            }

            _animator.Play("Base Layer.Standby01", 0, 0f);
            yield return Wait(0.45f);
            var standbyDepthDegrees = ArmDepthDegrees();
            Assert.That(standbyDepthDegrees, Is.GreaterThan(1f));

            _animator.CrossFadeInFixedTime("Base Layer.Idle", 0.8f, 0);
            yield return Wait(0.35f);
            Assert.That(_animator.IsInTransition(0), Is.True);
            Assert.That(_animator.GetNextAnimatorStateInfo(0).IsName("Base Layer.Idle"), Is.True);
            var blendedDepthDegrees = ArmDepthDegrees();
            Assert.That(blendedDepthDegrees, Is.InRange(0.2f, standbyDepthDegrees - 0.2f));

            yield return Wait(0.6f);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"),
                Is.True);
            AssertUpperArmsAlongsideBody();
        }

        [UnityTest]
        public IEnumerator Cheryll_IdleLock_StopsStandbyAndKeepsBreathing()
        {
            AddFloor();
            var avatar = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Avatar/Cheryll_3.vrm");
            Assert.That(avatar, Is.Not.Null);
            AddCheryll(Vector3.up * 0.05f, avatar: avatar);
            yield return Wait(0.5f);
            Assert.That(_animator.GetComponent<StaffConsoleIdleBreathing>(), Is.Not.Null);
            var chest = _animator.GetBoneTransform(HumanBodyBones.Chest);

            _animator.Play("Base Layer.Standby01", 0, 0f);
            yield return null;
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Standby01"),
                Is.True);
            yield return Tap(Key.Digit7);
            yield return Wait(0.9f);
            Assert.That(_animator.GetBool("IdleLock"), Is.True);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"),
                Is.True);
            // Sample the last LateUpdate before the next regular Update clears its offset.
            yield return new WaitForFixedUpdate();
            var chestRotation = chest.localRotation;
            var arm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var elbow = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            var armRotation = arm.localRotation;
            var elbowRotation = elbow.localRotation;
            var handRotation = hand.localRotation;
            var thigh = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var knee = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var foot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var thighRotation = thigh.localRotation;
            var kneePosition = knee.position;
            var footPosition = foot.position;
            AssertUpperArmsAlongsideBody();

            yield return Wait(2f);
            yield return new WaitForFixedUpdate();
            Assert.That(Quaternion.Angle(chestRotation, chest.localRotation), Is.GreaterThan(0.3f));

            yield return Wait(1f);
            yield return new WaitForFixedUpdate();
            Assert.That(Quaternion.Angle(armRotation, arm.localRotation), Is.GreaterThan(0.5f));
            Assert.That(Quaternion.Angle(elbowRotation, elbow.localRotation),
                Is.InRange(0.4f, 2.1f));
            Assert.That(Quaternion.Angle(handRotation, hand.localRotation), Is.InRange(0.4f, 5.1f));
            Assert.That(Quaternion.Angle(thighRotation, thigh.localRotation),
                Is.InRange(0.5f, 10.1f), "subtle knee sway");
            Assert.That(Vector3.Distance(kneePosition, knee.position),
                Is.GreaterThan(0.0003f), "the knee moves during idle");
            Assert.That(Vector3.Distance(footPosition, foot.position),
                Is.LessThan(0.003f), "the foot stays planted");
            AssertUpperArmsAlongsideBody();

            for (var elapsed = 0f; elapsed < 9f; elapsed += Time.deltaTime)
            {
                Assert.That(_animator.IsInTransition(0), Is.False, "while Idle Lock is on");
                yield return null;
            }
            yield return Tap(Key.Digit7);
            Assert.That(_animator.GetBool("IdleLock"), Is.False);
            for (var elapsed = 0f; elapsed < 4.8f; elapsed += Time.deltaTime)
            {
                Assert.That(_animator.IsInTransition(0), Is.False, "before the new interval");
                yield return null;
            }
            for (var elapsed = 0f; elapsed < 4.4f && !_animator.IsInTransition(0);
                elapsed += Time.deltaTime)
                yield return null;
            Assert.That(_animator.IsInTransition(0), Is.True, "after the new interval");
        }

        private void AssertUpperArmsAlongsideBody()
        {
            var forward = _animator.transform.forward;
            var leftDirection = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position -
                _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            var rightDirection = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position -
                _animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
            Assert.That(Vector3.Dot(leftDirection.normalized, forward),
                Is.EqualTo(0f).Within(0.02f));
            Assert.That(Vector3.Dot(rightDirection.normalized, forward),
                Is.EqualTo(0f).Within(0.02f));
            Assert.That(Vector3.Dot(leftDirection.normalized, -_animator.transform.up),
                Is.GreaterThan(0.8f));
            Assert.That(Vector3.Dot(rightDirection.normalized, -_animator.transform.up),
                Is.GreaterThan(0.8f));
        }
#endif

        [UnityTest]
        public IEnumerator Cheryll_KeysRightAfterLeavingEdge_DoNothing()
        {
            AddBox(new Vector3(0f, -0.5f, 0.25f), new Vector3(4f, 1f, 3.5f)); // far edge z = 2
            AddCheryll(new Vector3(0f, 0.05f, 1.9f));
            yield return null;
            yield return null; // past the first Move, where isGrounded is not yet meaningful
            Assert.That(_controller.isGrounded, Is.True, "precondition: on the platform");
            Hold(Key.W);
            for (var frame = 0; frame < 300 && _controller.isGrounded; frame++)
                yield return null;
            Assert.That(_controller.isGrounded, Is.False, "precondition: just left the edge");

            yield return Tap(Key.Space);
            Assert.That(JumpPlaying(), Is.False, "Space");
            yield return Tap(Key.Digit1);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsTag("Gesture"), Is.False);
            Assert.That(_animator.GetNextAnimatorStateInfo(0).IsTag("Gesture"), Is.False);
            yield return Tap(Key.Digit7);
            Assert.That(_animator.GetBool("IdleLock"), Is.False);
        }

        private bool JumpPlaying() =>
            _animator.GetCurrentAnimatorStateInfo(0).IsTag("Jump") ||
            _animator.GetNextAnimatorStateInfo(0).IsTag("Jump");

        [UnityTest]
        public IEnumerator Cheryll_Space_WhileAirborne_DoesNotJumpAgain()
        {
            AddBox(new Vector3(0f, -0.5f, 0.25f), new Vector3(4f, 1f, 3.5f)); // far edge z = 2
            AddCheryll(new Vector3(0f, 0.05f, 1.9f));
            Hold(Key.W);
            yield return Wait(0.8f); // walked off the edge and is falling
            Assert.That(_controller.isGrounded, Is.False, "precondition: airborne");
            Hold();

            yield return Tap(Key.Space);

            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsTag("Jump"), Is.False);
            Assert.That(_animator.GetNextAnimatorStateInfo(0).IsTag("Jump"), Is.False);
        }

        // The camera starts at CameraStart, behind Cheryll toward -z. Wall faces: z = -2 and -2.5.
        private static readonly Vector3 CameraStart = new Vector3(0f, 2f, -3f);
        // A fresh scene zooms to the Third-Person start radius along that same direction.
        private static Vector3 ThirdPersonStart => StartPivot +
            (CameraStart - StartPivot).normalized * CameraSettings.Defaults.ThirdPersonStartMeters;
        private const float CameraSpawnHeightMeters = 0.05f;
        private const float WallNearFaceZMeters = -2f;

        private Transform AddCameraWall() =>
            AddBlockingBox(new Vector3(0f, 1.5f, -2.25f), new Vector3(10f, 3f, 0.5f)).transform;

        // Walls and ceilings sit on the camera-blocking layer; ordinary objects do not.
        private GameObject AddBlockingBox(Vector3 center, Vector3 size)
        {
            var box = AddBox(center, size);
            box.layer = CameraSettings.CameraBlockingLayer;
            return box;
        }

        private static Vector3 StartPivot =>
            Vector3.up * (CameraSpawnHeightMeters + CameraSettings.Defaults.EyeHeightMeters);

        private Vector3 CurrentPivot => _movement.transform.position +
            Vector3.up * CameraSettings.Defaults.EyeHeightMeters;

        private Transform CameraOf() => GetField<Transform>(_movement, "_staffCamera");

        private static StaffCameraConfig CameraConfig(float radiusMeters, int layerMask)
        {
            var settings = CameraSettings.Defaults;
            settings.CollisionRadiusMeters = radiusMeters;
            settings.CollisionLayerMask = layerMask;
            var config = ScriptableObject.CreateInstance<StaffCameraConfig>();
            SetField(config, "_settings", settings);
            return config;
        }

        [UnityTest]
        public IEnumerator Camera_WallBehindCheryll_StopsOneRadiusInFrontOfWall()
        {
            AddFloor();
            AddCameraWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);

            yield return Wait(0.3f);

            var radiusMeters = CameraSettings.Defaults.CollisionRadiusMeters;
            Assert.That(CameraOf().position.z,
                Is.EqualTo(WallNearFaceZMeters + radiusMeters).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator Camera_WallRemoved_RelaxesBackToNormalDistance()
        {
            AddFloor();
            var wall = AddCameraWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            var camera = CameraOf();
            yield return Wait(0.3f);
            Assert.That(camera.position.z, Is.GreaterThan(WallNearFaceZMeters),
                "precondition: pulled in");

            Object.Destroy(wall.gameObject);
            yield return null; // Destroy takes effect at the end of the frame
            yield return Wait(2f);

            var restMeters = Vector3.Distance(ThirdPersonStart, StartPivot);
            var pivot = CurrentPivot;
            Assert.That(Vector3.Distance(camera.position, pivot),
                Is.EqualTo(restMeters).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator Camera_OrbitedInOpenSpace_SitsAtFullOrbitOffset()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return null;
            SetField(_movement, "_yawDegrees", 40f);
            SetField(_movement, "_pitchDegrees", 10f);

            var pivot = CurrentPivot; // the pivot LateUpdate will use before the test resumes
            yield return null;

            var restOffset = ThirdPersonStart - StartPivot;
            var orbit = Quaternion.AngleAxis(40f, Vector3.up) *
                Quaternion.AngleAxis(10f, Vector3.right); // start camera faces +z, so right is +x
            Assert.That(Vector3.Distance(CameraOf().position, pivot + orbit * restOffset),
                Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator Camera_WallOnExcludedLayer_DoesNotPullCameraIn()
        {
            const int ignoredLayer = 31;
            AddFloor();
            AddCameraWall().gameObject.layer = ignoredLayer;
            AddCheryll(Vector3.up * CameraSpawnHeightMeters,
                cameraConfig: CameraConfig(0.2f, ~(1 << ignoredLayer)));

            yield return Wait(0.3f);

            Assert.That(CameraOf().position.z, Is.EqualTo(ThirdPersonStart.z).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Camera_LargerCollisionRadius_StopsFurtherFromWall()
        {
            const float radiusMeters = 0.5f; // under the pivot height, clear of the floor
            AddFloor();
            AddCameraWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters,
                cameraConfig: CameraConfig(radiusMeters, -1));

            yield return Wait(0.3f);

            Assert.That(CameraOf().position.z,
                Is.EqualTo(WallNearFaceZMeters + radiusMeters).Within(0.05f));
        }

        // Wall face at z = -0.5, so the camera ray is pulled inside the wall-lift threshold.
        private GameObject AddSqueezingWall() =>
            AddBlockingBox(new Vector3(0f, 1.5f, -0.75f), new Vector3(10f, 3f, 0.5f));

        private static Vector3 FirstPersonCameraPosition => Vector3.up *
            (CameraSpawnHeightMeters + CameraSettings.Defaults.EyeHeightMeters) +
            Vector3.forward * CameraSettings.Defaults.FirstPersonForwardMeters;

        private const float BlendWaitSeconds = 0.6f;
        private static float HeadClearMeters => CameraSettings.Defaults.HeadClearMeters;

        [UnityTest]
        public IEnumerator Camera_NonBlockingObjectBehind_DoesNotMoveCamera()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, -2.25f), new Vector3(10f, 3f, 0.5f)); // Default layer
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);

            yield return Wait(0.3f);

            Assert.That(CameraOf().position.z, Is.EqualTo(ThirdPersonStart.z).Within(0.01f));
            Assert.That(_movement.IsFirstPerson, Is.False);
        }

        [UnityTest]
        public IEnumerator Camera_Squeezed_LiftsAboveCheryllInThirdPerson()
        {
            AddFloor();
            // The wall is close enough that a fixed rear offset would block an upward lift.
            AddBlockingBox(new Vector3(0f, 1.5f, -0.48f), new Vector3(10f, 3f, 0.5f));
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);

            yield return Wait(BlendWaitSeconds);

            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(CameraOf().position.y, Is.GreaterThan(CurrentPivot.y + 0.5f));
            Assert.That(CameraOf().position.z, Is.GreaterThanOrEqualTo(-0.035f));
            Assert.That(Vector3.Dot(CameraOf().forward, Vector3.down), Is.GreaterThan(0.65f));
        }

        [UnityTest]
        public IEnumerator Camera_SteppingAwayFromWall_ReturnsToNormalOrbitHeight()
        {
            AddFloor();
            AddSqueezingWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Wait(BlendWaitSeconds);
            Assert.That(CameraOf().position.y, Is.GreaterThan(CurrentPivot.y + 0.5f));

            _controller.Move(Vector3.forward * 3f);
            yield return Wait(BlendWaitSeconds);

            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(CameraOf().position.y - CurrentPivot.y,
                Is.EqualTo(ThirdPersonStart.y - StartPivot.y).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator Camera_VKey_CutsToFirstPersonWithTheHeadAndHairVisible()
        {
            AddFloor();
            var cheryll = AddVrmCheryll();
            yield return Wait(0.2f);
            var head = _animator.GetBoneTransform(HumanBodyBones.Head);
            var headScale = head.localScale;
            var face = cheryll.Find("Face").GetComponent<Renderer>();
            var hair = cheryll.Find("Hair").GetComponent<Renderer>();
            var faceMaterial = face.sharedMaterials[0];
            var hairMaterial = hair.sharedMaterials[0];
            var start = CameraOf().position;

            yield return Tap(Key.V);

            Assert.That(_movement.IsFirstPerson, Is.True);
            Assert.That(Vector3.Distance(CameraOf().position, FirstPersonCameraPosition),
                Is.LessThan(0.05f));
            Assert.That(head.localScale, Is.EqualTo(headScale));
            Assert.That(face.enabled && hair.enabled, Is.True);
            Assert.That(face.sharedMaterials[0], Is.SameAs(faceMaterial));
            Assert.That(hair.sharedMaterials[0], Is.SameAs(hairMaterial));

            yield return CutViews(3); // Left, Right, then back to Third-Person

            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(Vector3.Distance(CameraOf().position, start), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator Camera_WallLift_StopsBelowTheCeiling()
        {
            AddFloor();
            AddSqueezingWall();
            const float ceilingBottomMeters = 2.45f;
            AddBlockingBox(new Vector3(0f, ceilingBottomMeters + 0.1f, 0f),
                new Vector3(10f, 0.2f, 10f));
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);

            yield return Wait(BlendWaitSeconds);

            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(CameraOf().position.y, Is.GreaterThan(CurrentPivot.y + 0.3f));
            Assert.That(CameraOf().position.y, Is.LessThanOrEqualTo(
                ceilingBottomMeters - CameraSettings.Defaults.CollisionRadiusMeters + 0.01f));
        }

        [UnityTest]
        public IEnumerator Camera_VKey_CanEnterAndLeaveFirstPersonBesideAWall()
        {
            AddFloor();
            AddSqueezingWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Wait(BlendWaitSeconds);
            Assert.That(_movement.IsFirstPerson, Is.False);

            yield return Tap(Key.V);
            Assert.That(_movement.IsFirstPerson, Is.True);
            Assert.That(Vector3.Distance(CameraOf().position, FirstPersonCameraPosition),
                Is.LessThan(0.05f));

            yield return CutViews(3); // Left, Right, then back to Third-Person
            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(CameraOf().position.y, Is.GreaterThan(CurrentPivot.y + 0.5f));
        }

        [UnityTest]
        public IEnumerator Camera_WallRemoved_LowersWithoutSnapping()
        {
            AddFloor();
            var wall = AddSqueezingWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Wait(BlendWaitSeconds);
            var camera = CameraOf();
            var previous = camera.position;
            Assert.That(previous.y, Is.GreaterThan(CurrentPivot.y + 0.5f));
            Object.Destroy(wall);

            var worstStepMeters = 0f;
            for (var elapsed = 0f; elapsed < 1.5f; elapsed += Time.deltaTime)
            {
                yield return null;
                worstStepMeters = Mathf.Max(worstStepMeters,
                    Vector3.Distance(previous, camera.position));
                previous = camera.position;
            }

            Assert.That(worstStepMeters, Is.LessThan(0.5f), "largest one-frame jump, m");
            Assert.That(Vector3.Distance(camera.position, ThirdPersonStart), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator Camera_ManualFirstPerson_IsNotPushedByWalls()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Tap(Key.V);
            yield return Wait(BlendWaitSeconds);

            AddSqueezingWall();
            yield return Wait(BlendWaitSeconds);
            Assert.That(Vector3.Distance(CameraOf().position, FirstPersonCameraPosition),
                Is.LessThan(0.05f));

            Hold(Key.W);
            yield return Wait(1.5f);
            Hold();
            Assert.That(_movement.IsFirstPerson, Is.True, "still the viewer's choice");
        }

        private static StaffCameraConfig CameraConfigWith(CameraSettings settings)
        {
            var config = ScriptableObject.CreateInstance<StaffCameraConfig>();
            SetField(config, "_settings", settings);
            return config;
        }

        private float CameraFov() => CameraOf().GetComponent<Camera>().fieldOfView;

        [UnityTest]
        public IEnumerator Camera_TightCorner_IsHighOverTheShoulderWithHerLowInFrame()
        {
            AddFloor();
            AddSqueezingWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);

            yield return Wait(BlendWaitSeconds);

            var camera = CameraOf();
            var settings = CameraSettings.Defaults;
            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(camera.position.y, Is.GreaterThan(CurrentPivot.y + 0.5f), "above her");
            Assert.That(camera.position.z, Is.LessThanOrEqualTo(CurrentPivot.z + 0.01f),
                "behind her");
            Assert.That(camera.eulerAngles.x, Is.InRange(settings.LiftedMinPitchDegrees - 0.5f,
                settings.LiftedMaxPitchDegrees + 0.5f), "pitched down within the lifted range");
            Assert.That(camera.forward.z, Is.GreaterThan(0.3f), "looks into the room ahead");
            var toPivot = CurrentPivot - camera.position;
            Assert.That(Vector3.Angle(camera.forward, toPivot),
                Is.LessThan(CameraFov() / 2f), "she is in frame");
            Assert.That(Vector3.Angle(camera.forward, toPivot), Is.GreaterThan(10f),
                "she sits low in the frame, not at its centre");
        }

        [UnityTest]
        public IEnumerator Camera_Lifted_MouseYawAndPitchStillTurnTheView()
        {
            AddFloor();
            AddBlockingBox(new Vector3(0f, 1.5f, -0.48f), new Vector3(10f, 3f, 0.5f));
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            yield return Wait(BlendWaitSeconds);
            var camera = CameraOf();
            var pitch = camera.eulerAngles.x;

            SetField(_movement, "_yawDegrees", 30f);
            SetField(_movement, "_pitchDegrees", -20f);
            yield return null;
            yield return null;

            Assert.That(Mathf.DeltaAngle(camera.eulerAngles.y, 30f), Is.EqualTo(0f).Within(1f));
            Assert.That(camera.eulerAngles.x, Is.LessThan(pitch - 1f));
            Assert.That(camera.eulerAngles.x,
                Is.GreaterThanOrEqualTo(CameraSettings.Defaults.LiftedMinPitchDegrees - 0.5f));
            Assert.That(pitch, Is.LessThanOrEqualTo(
                CameraSettings.Defaults.LiftedMaxPitchDegrees + 0.5f));

            SetField(_movement, "_pitchDegrees", 25f);
            yield return null;
            yield return null;

            Assert.That(camera.eulerAngles.x, Is.LessThanOrEqualTo(
                CameraSettings.Defaults.LiftedMaxPitchDegrees + 0.5f));
        }

        [UnityTest]
        public IEnumerator Camera_LiftedUnderCeiling_StaysBelowCeilingMinusMargin()
        {
            AddFloor();
            AddSqueezingWall();
            const float ceilingBottomMeters = 2.6f; // 0.95 m over the pivot: lifts, no fallback
            AddBlockingBox(new Vector3(0f, ceilingBottomMeters + 0.1f, 0f),
                new Vector3(10f, 0.2f, 10f));
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);

            yield return Wait(BlendWaitSeconds);

            Assert.That(_movement.IsFirstPerson, Is.False);
            Assert.That(CameraOf().position.y, Is.GreaterThan(CurrentPivot.y + 0.3f));
            Assert.That(CameraOf().position.y, Is.LessThanOrEqualTo(
                ceilingBottomMeters - CameraSettings.Defaults.CeilingMarginMeters + 0.01f));
        }

        [UnityTest]
        public IEnumerator Camera_Lifted_WidensFovAndReturnsToBaseAfterwards()
        {
            AddFloor();
            var wall = AddSqueezingWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            var baseFov = CameraFov();
            yield return Wait(BlendWaitSeconds);
            Assert.That(CameraFov(),
                Is.EqualTo(baseFov + CameraSettings.Defaults.FovBoostDegrees).Within(0.1f));

            Object.Destroy(wall);
            yield return Wait(2f);

            Assert.That(CameraFov(), Is.EqualTo(baseFov).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Camera_Lifted_ZeroFovBoostKeepsFovFixed()
        {
            var settings = CameraSettings.Defaults;
            settings.FovBoostDegrees = 0f;
            AddFloor();
            AddSqueezingWall();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true,
                cameraConfig: CameraConfigWith(settings));
            var baseFov = CameraFov();

            yield return Wait(BlendWaitSeconds);

            Assert.That(CameraOf().position.y, Is.GreaterThan(CurrentPivot.y + 0.5f), "lifted");
            Assert.That(CameraFov(), Is.EqualTo(baseFov).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator Camera_OpenSpace_NeverLiftsOrChangesFov()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            var baseFov = CameraFov();

            yield return Wait(BlendWaitSeconds);

            Assert.That(CameraFov(), Is.EqualTo(baseFov).Within(0.001f));
            Assert.That(Vector3.Distance(CameraOf().position, ThirdPersonStart), Is.LessThan(0.05f));
            Assert.That(_movement.IsFirstPerson, Is.False);
        }

        // Ceiling underside 0.2 m over the pivot, under the 0.3 m minimum.
        private GameObject AddLowCeiling() =>
            AddBlockingBox(new Vector3(0f, 1.85f + 0.1f, 0f), new Vector3(10f, 0.2f, 10f));

        [UnityTest]
        public IEnumerator Camera_SqueezeUnderLowCeiling_GoesFirstPersonThenBack()
        {
            AddFloor();
            var wall = AddSqueezingWall();
            var ceiling = AddLowCeiling();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);

            yield return Wait(BlendWaitSeconds);

            Assert.That(_movement.IsFirstPerson, Is.True);
            Assert.That(Vector3.Distance(CameraOf().position, FirstPersonCameraPosition),
                Is.LessThan(0.05f));

            Object.Destroy(wall);
            Object.Destroy(ceiling);
            yield return Wait(1f);

            Assert.That(_movement.IsFirstPerson, Is.False);
        }

        [UnityTest]
        public IEnumerator Camera_ManualFirstPerson_SurvivesALowCeilingSqueezeEnding()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            yield return Tap(Key.V);
            var wall = AddSqueezingWall();
            var ceiling = AddLowCeiling();
            yield return Wait(BlendWaitSeconds);

            Object.Destroy(wall);
            Object.Destroy(ceiling);
            yield return Wait(BlendWaitSeconds);

            Assert.That(_movement.IsFirstPerson, Is.True, "the V choice is never overwritten");
        }

        // The TaxiShop front door: 1.2 m wide in a thin wall, lintel underside 2.2 m above the floor.
        private void AddDoorway()
        {
            AddBlockingBox(new Vector3(-2.1f, 1.5f, -0.64f), new Vector3(3f, 3f, 0.1f));
            AddBlockingBox(new Vector3(2.1f, 1.5f, -0.64f), new Vector3(3f, 3f, 0.1f));
            AddBlockingBox(new Vector3(0f, 2.6f, -0.64f), new Vector3(1.2f, 0.8f, 0.1f));
        }

        [UnityTest]
        public IEnumerator Camera_BesideDoorwayUnderLintel_NeverSitsInsideHerHead()
        {
            AddFloor();
            AddDoorway();
            AddCheryll(new Vector3(0f, CameraSpawnHeightMeters, -0.64f), hasCamera: true);
            yield return null;
            SetField(_movement, "_yawDegrees", 90f); // orbit sideways into the doorway jamb

            for (var i = 0; i < 40; i++)
            {
                yield return null;
                var distance = Vector3.Distance(CameraOf().position, CurrentPivot);
                Assert.That(_movement.IsFirstPerson || distance >= HeadClearMeters,
                    $"frame {i}: camera {distance:F2} m from the eye pivot in third person");
            }
        }

        [UnityTest]
        public IEnumerator Camera_FirstPerson_LimitsDownwardLook()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Tap(Key.V);
            SetField(_movement, "_pitchDegrees", CameraSettings.Defaults.MaxPitchDegrees);

            yield return Wait(BlendWaitSeconds);

            Assert.That(CameraOf().eulerAngles.x,
                Is.EqualTo(CameraSettings.Defaults.FirstPersonMaxLookDownDegrees).Within(0.5f));
        }

        private IEnumerator CutViews(int count)
        {
            for (var i = 0; i < count; i++)
                yield return Tap(Key.V);
        }

        private static CameraSettings Cam => CameraSettings.Defaults;

        // Where a Shoulder View sits at zero yaw and pitch: side is -1 for left, +1 for right.
        private static Vector3 ShoulderPosition(float side) => StartPivot +
            new Vector3(side * Cam.ShoulderSideMeters, Cam.ShoulderHeightMeters,
                -Cam.ShoulderBackMaxMeters);

        // Height is looser: her CharacterController still settles a few cm after the spawn.
        private void AssertCameraAt(Vector3 expected, string message = "")
        {
            var offset = CameraOf().position - expected;
            Assert.That(Mathf.Abs(offset.y), Is.LessThan(0.1f), message);
            offset.y = 0f;
            Assert.That(offset.magnitude, Is.LessThan(0.02f), message);
        }

        [UnityTest]
        public IEnumerator Camera_VKey_CyclesThirdFirstLeftRightThenBack()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            yield return Wait(0.1f);
            Assert.That(Vector3.Distance(CameraOf().position, ThirdPersonStart), Is.LessThan(0.05f));

            yield return CutViews(1);
            Assert.That(_movement.IsFirstPerson, Is.True);
            Assert.That(Vector3.Distance(CameraOf().position, FirstPersonCameraPosition),
                Is.LessThan(0.05f));

            yield return CutViews(1);
            Assert.That(_movement.IsFirstPerson, Is.False);
            AssertCameraAt(ShoulderPosition(-1f), "left shoulder");

            yield return CutViews(1);
            AssertCameraAt(ShoulderPosition(1f), "right shoulder");

            yield return CutViews(1);
            Assert.That(Vector3.Distance(CameraOf().position, ThirdPersonStart), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderViews_LookLevelAlongHeadingWithBaseFov()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            var baseFov = CameraFov();

            foreach (var taps in new[] { 2, 1 }) // Left, then Right
            {
                yield return CutViews(taps);
                var camera = CameraOf();
                Assert.That(Vector3.Angle(camera.forward, Vector3.forward), Is.LessThan(0.5f));
                Assert.That(CameraFov(), Is.EqualTo(baseFov).Within(0.001f));
            }
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_KeepsTheLookDirectionOnACut()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            SetField(_movement, "_yawDegrees", 40f);
            SetField(_movement, "_pitchDegrees", 10f);

            yield return CutViews(2); // Left Shoulder

            var camera = CameraOf();
            Assert.That(Mathf.DeltaAngle(camera.eulerAngles.y, 40f), Is.EqualTo(0f).Within(0.5f));
            Assert.That(camera.eulerAngles.x, Is.EqualTo(10f).Within(0.5f));
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_OrbitsAboutThePivotStayingOnItsSide()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            yield return CutViews(2); // Left Shoulder
            SetField(_movement, "_yawDegrees", 90f);
            SetField(_movement, "_pitchDegrees", 20f);

            yield return Wait(0.1f);

            var camera = CameraOf();
            var fromPivot = camera.position - CurrentPivot;
            var restMeters = new Vector2(Cam.ShoulderSideMeters, Cam.ShoulderBackMaxMeters).magnitude;
            Assert.That(fromPivot.magnitude, Is.EqualTo(restMeters).Within(0.1f));
            Assert.That(camera.eulerAngles.x, Is.EqualTo(20f).Within(0.5f));
            Assert.That(Vector3.Dot(fromPivot, camera.right), Is.LessThan(-0.3f),
                "still to the left of the view");
            Assert.That(Vector3.Dot(fromPivot, camera.forward), Is.LessThan(-0.8f), "behind");
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_FollowsHeadingNotCheryllsBody()
        {
            AddFloor();
            var cheryll = AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(3); // Right Shoulder
            cheryll.rotation = Quaternion.Euler(0f, 130f, 0f);

            yield return Wait(0.1f);

            var camera = CameraOf();
            AssertCameraAt(ShoulderPosition(1f));
            Assert.That(Vector3.Angle(camera.forward, Vector3.forward), Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_StopsInFrontOfAWallAtOnce()
        {
            AddFloor();
            AddBlockingBox(new Vector3(0f, 1.5f, -1.25f), new Vector3(10f, 3f, 0.5f)); // face z=-1
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(3); // Right Shoulder
            yield return null;

            var position = CameraOf().position;
            Assert.That(position.z, Is.EqualTo(-1f + Cam.CollisionRadiusMeters).Within(0.03f));
            Assert.That(position.x, Is.GreaterThan(0.1f), "still on its side");
            Assert.That(_movement.IsFirstPerson, Is.False);
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_EasesBackOutAfterTheWallGoes()
        {
            AddFloor();
            var wall = AddBlockingBox(new Vector3(0f, 1.5f, -0.95f), new Vector3(10f, 3f, 0.5f));
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(2); // Left Shoulder, face z=-0.7
            yield return null;
            var pulledMeters = (CameraOf().position - CurrentPivot).magnitude;
            var restMeters = new Vector2(Cam.ShoulderSideMeters, Cam.ShoulderBackMaxMeters).magnitude;
            Assert.That(pulledMeters, Is.LessThan(restMeters - 0.3f));
            Assert.That(_movement.IsFirstPerson, Is.False);
            Object.Destroy(wall);

            yield return null; // the wall is gone
            yield return null; // one LateUpdate step has run
            var steppedMeters = (CameraOf().position - CurrentPivot).magnitude;
            Assert.That(steppedMeters, Is.GreaterThan(pulledMeters));
            Assert.That(steppedMeters, Is.LessThan(restMeters - 0.01f), "eased, not snapped");

            yield return Wait(1f);
            AssertCameraAt(ShoulderPosition(-1f));
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_IsNotPushedByAnOrdinaryObject()
        {
            AddFloor();
            AddBox(new Vector3(0f, 1.5f, -0.95f), new Vector3(10f, 3f, 0.5f)); // Default layer
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(3);

            yield return Wait(0.2f);

            AssertCameraAt(ShoulderPosition(1f));
        }

        [UnityTest]
        public IEnumerator Camera_ShoulderView_WallInsideHerHead_GoesFirstPersonThenReturns()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(2); // Left Shoulder
            var wall = AddBlockingBox(new Vector3(0f, 1.5f, -0.65f), new Vector3(10f, 3f, 0.5f));

            yield return Wait(0.2f);

            Assert.That(_movement.IsFirstPerson, Is.True);
            Assert.That(Vector3.Distance(CameraOf().position, FirstPersonCameraPosition),
                Is.LessThan(0.05f));

            Object.Destroy(wall);
            yield return Wait(1f);

            Assert.That(_movement.IsFirstPerson, Is.False);
            AssertCameraAt(ShoulderPosition(-1f), "the chosen Left Shoulder returned on its own");
        }

        [UnityTest]
        public IEnumerator Camera_VKeyDuringHeadFallback_AdvancesFromTheChosenView()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(2); // Left Shoulder
            var wall = AddBlockingBox(new Vector3(0f, 1.5f, -0.65f), new Vector3(10f, 3f, 0.5f));
            yield return Wait(0.2f);
            Assert.That(_movement.IsFirstPerson, Is.True);

            yield return CutViews(1); // chosen Left -> Right, still forced first person
            Assert.That(_movement.IsFirstPerson, Is.True);
            Object.Destroy(wall);
            yield return Wait(1f);

            AssertCameraAt(ShoulderPosition(1f), "Right Shoulder, not Left again");
        }

        [UnityTest]
        public IEnumerator Camera_Respawn_KeepsTheChosenShoulderView()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(2); // Left Shoulder
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "fell below the kill plane"));
            typeof(StaffConsoleMovement).GetMethod("Respawn",
                BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_movement, null);

            yield return Wait(0.1f);

            AssertCameraAt(ShoulderPosition(-1f));
        }

        // Wheel zoom (#529). Zooming out eases at the relax speed, so each check waits it out.
        private float CameraMeters() => (CameraOf().position - CurrentPivot).magnitude;

        private void AssertCameraMeters(float expected, string message = "") =>
            Assert.That(CameraMeters(), Is.EqualTo(expected).Within(0.02f), message);

        private static Vector3 ShoulderPositionAt(float side, float backMeters) => StartPivot +
            new Vector3(side * Cam.ShoulderSideMeters, Cam.ShoulderHeightMeters, -backMeters);

        [UnityTest]
        public IEnumerator Zoom_ThirdPerson_StartsWideWheelUpCloserDownFartherClampedAtBothEnds()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Wait(0.2f);
            AssertCameraMeters(Cam.ThirdPersonStartMeters, "a fresh scene starts at the start distance");

            yield return Scroll(1f);
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters - Cam.ZoomStepMeters, "wheel up");

            yield return Scroll(-1f, 3);
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters, "wheel down, clamped at the wide end");

            yield return Scroll(1f, 40);
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMinMeters, "clamped at the closest");

            yield return Scroll(-1f, 40);
            yield return Wait(0.5f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters, "clamped at the widest");
        }

        [UnityTest]
        public IEnumerator Zoom_RawWindowsNotch_IsOneStepLikeAUnitNotch()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Scroll(120f);
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters - Cam.ZoomStepMeters);
        }

        [UnityTest]
        public IEnumerator Zoom_OpenSpace_MovesPositionOnTheOrbitAndKeepsTheLens()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            var baseFov = CameraFov();
            yield return Wait(0.2f);
            var rotation = CameraOf().rotation;
            var from = CameraOf().position;

            yield return Scroll(1f, 5);
            yield return Wait(0.3f);

            var moved = CameraOf().position - from;
            Assert.That(moved.magnitude, Is.EqualTo(5 * Cam.ZoomStepMeters).Within(0.02f));
            Assert.That(Vector3.Dot(moved.normalized, (CurrentPivot - from).normalized),
                Is.GreaterThan(0.999f), "toward the pivot, on the same orbit ray");
            Assert.That(CameraFov(), Is.EqualTo(baseFov).Within(0.001f));
            Assert.That(Quaternion.Angle(CameraOf().rotation, rotation), Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator Zoom_Shoulders_ShareOneBackOffsetWithTheirOwnSide()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(2); // Left Shoulder
            yield return Wait(0.2f);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters), "starts wide");

            yield return Scroll(1f, 3);
            yield return Wait(0.3f);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters - 3 * Cam.ZoomStepMeters),
                "wheel up");

            yield return CutViews(1); // Right Shoulder
            AssertCameraAt(ShoulderPositionAt(1f, Cam.ShoulderBackMaxMeters - 3 * Cam.ZoomStepMeters),
                "the same distance on the other side");

            yield return Scroll(1f, 40);
            yield return Wait(0.3f);
            AssertCameraAt(ShoulderPositionAt(1f, Cam.ShoulderBackMinMeters), "closest");

            yield return Scroll(-1f, 40);
            yield return Wait(0.5f);
            AssertCameraAt(ShoulderPositionAt(1f, Cam.ShoulderBackMaxMeters), "widest");
        }

        [UnityTest]
        public IEnumerator Zoom_ThirdPersonAndShoulder_KeepSeparateDistancesThroughV()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Scroll(1f, 5); // Third Person 2.0
            yield return CutViews(2); // First, then Left Shoulder
            yield return Scroll(1f, 4); // shoulder 1.1
            yield return Wait(0.3f);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters - 4 * Cam.ZoomStepMeters));

            yield return CutViews(2); // Right Shoulder, then Third Person
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters - 5 * Cam.ZoomStepMeters,
                "Third Person kept its own distance");

            yield return CutViews(2); // First, then Left Shoulder
            yield return Wait(0.3f);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters - 4 * Cam.ZoomStepMeters),
                "the shoulders kept theirs");
        }

        [UnityTest]
        public IEnumerator Zoom_Respawn_KeepsBothDistances()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Scroll(1f, 5);
            yield return CutViews(2); // Left Shoulder
            yield return Scroll(1f, 4);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "fell below the kill plane"));
            typeof(StaffConsoleMovement).GetMethod("Respawn",
                BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_movement, null);
            yield return Wait(0.3f);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters - 4 * Cam.ZoomStepMeters));

            yield return CutViews(2); // Right Shoulder, then Third Person
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters - 5 * Cam.ZoomStepMeters);
        }

        [UnityTest]
        public IEnumerator Zoom_ManualFirstPerson_IsIgnoredAndLeavesTheSavedDistances()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(1); // First Person
            var position = CameraOf().position;

            yield return Scroll(1f, 8);
            yield return Scroll(-1f, 8);

            Assert.That(Vector3.Distance(CameraOf().position, position), Is.LessThan(0.001f));
            yield return CutViews(3); // Left, Right, Third Person
            yield return Wait(0.3f);
            AssertCameraMeters(Cam.ThirdPersonMaxMeters, "Third Person untouched");
            yield return CutViews(2); // First, Left Shoulder
            yield return Wait(0.3f);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters), "shoulder untouched");
        }

        [UnityTest]
        public IEnumerator Zoom_AutomaticFirstPerson_IsIgnored()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return CutViews(2); // Left Shoulder
            var wall = AddBlockingBox(new Vector3(0f, 1.5f, -0.65f), new Vector3(10f, 3f, 0.5f));
            yield return Wait(0.2f);
            Assert.That(_movement.IsFirstPerson, Is.True, "precondition: forced first person");

            yield return Scroll(1f, 8);
            Object.Destroy(wall);
            yield return Wait(1f);

            Assert.That(_movement.IsFirstPerson, Is.False);
            AssertCameraAt(ShoulderPositionAt(-1f, Cam.ShoulderBackMaxMeters));
        }

        [UnityTest]
        public IEnumerator Zoom_WallPullsIn_ThenRequestedDistanceReturnsWhenClear()
        {
            AddFloor();
            var wall = AddCameraWall(); // face z = -2
            AddCheryll(Vector3.up * CameraSpawnHeightMeters);
            yield return Scroll(1f, 5); // requested 2.0, but the wall allows less
            yield return Wait(0.3f);
            var pulled = CameraMeters();
            Assert.That(pulled, Is.LessThan(Cam.ThirdPersonMaxMeters - 5 * Cam.ZoomStepMeters - 0.1f));
            Assert.That(CameraOf().position.z, Is.LessThan(WallNearFaceZMeters + Cam.CollisionRadiusMeters + 0.05f));

            Object.Destroy(wall.gameObject);
            yield return null;
            yield return Wait(2f);

            AssertCameraMeters(Cam.ThirdPersonMaxMeters - 5 * Cam.ZoomStepMeters,
                "back to the requested, not the widest");
        }

        [UnityTest]
        public IEnumerator Zoom_ClosestThirdPerson_SqueezeStillGoesFirstPersonAndRecovers()
        {
            AddFloor();
            AddCheryll(Vector3.up * CameraSpawnHeightMeters, hasCamera: true);
            yield return Scroll(1f, 40);
            var wall = AddSqueezingWall();
            var ceiling = AddLowCeiling();
            yield return Wait(BlendWaitSeconds);
            Assert.That(_movement.IsFirstPerson, Is.True);

            Object.Destroy(wall);
            Object.Destroy(ceiling);
            yield return null;
            yield return Wait(1.5f);

            Assert.That(_movement.IsFirstPerson, Is.False);
            AssertCameraMeters(Cam.ThirdPersonMinMeters, "recovers to the requested closest");
        }

        private Transform AddVrmCheryll()
        {
#if UNITY_EDITOR
            var avatar = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Avatar/Cheryll_3.vrm");
            Assert.That(avatar, Is.Not.Null);
            return AddCheryll(Vector3.up * CameraSpawnHeightMeters, avatar: avatar);
#else
            return AddCheryll(Vector3.up * CameraSpawnHeightMeters);
#endif
        }

        [UnityTest]
        public IEnumerator Seated_AnimatorRebind_RestoresSittingIdle()
        {
            AddCheryllAtRestSeat();
            yield return Wait(0.4f);
            Assert.That(CurrentState("Seated"), Is.True);

            _animator.Rebind();
            yield return Wait(0.4f);

            Assert.That(CurrentState("Seated"), Is.True);
            Assert.That(_controller.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Seated_StandingGesture_WaitsForStandingIdle()
        {
            AddCheryllAtRestSeat();
            var stoodBeforeGesture = false;
            _movement.GestureStarted += _ =>
                stoodBeforeGesture = CurrentState("Idle") && !_animator.IsInTransition(0);
            yield return Wait(0.4f);
            foreach (var (key, state) in new[] { (Key.Digit1, "Wave"), (Key.Digit3, "Point") })
            {
                stoodBeforeGesture = false;
                Assert.That(CurrentState("Seated"), Is.True);
                yield return Tap(key);
                Assert.That(GesturePlaying(), Is.False);
                yield return Wait(0.18f);
                Assert.That(GesturePlaying(), Is.False);
                yield return Wait(0.4f);
                Assert.That(CurrentState(state), Is.True);
                Assert.That(stoodBeforeGesture, Is.True);
                Assert.That(_controller.enabled, Is.True);
                yield return Wait(3.2f);
                Assert.That(CurrentState("Idle"), Is.True);
                Assert.That(_movement.SitAtRestSeat(), Is.True);
                yield return Wait(0.4f);
            }
        }

        [UnityTest]
        public IEnumerator Seated_UpperBodyGestures_ReturnToSittingIdle()
        {
            AddCheryllAtRestSeat();
            yield return Wait(0.4f);
            foreach (var (key, state) in new[]
            {
                (Key.Digit2, "Bow"), (Key.Digit4, "Nod"), (Key.Digit5, "Shake"),
                (Key.Digit6, "Embarrassed"),
            })
            {
                var seatPosition = _movement.transform.position;
                yield return Tap(key);
                yield return Wait(0.25f);
                Assert.That(CurrentState("Seated " + state), Is.True);
                Assert.That(_controller.enabled, Is.False);
                Assert.That(_movement.transform.position, Is.EqualTo(seatPosition));
                yield return Wait(_animator.GetCurrentAnimatorStateInfo(0).length + 0.3f);
                Assert.That(CurrentState("Seated"), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator SeatTransition_GestureKeys_KeepOnlyTheLatestRequest()
        {
            AddCheryllAtRestSeat();
            AddNavMesh();
            yield return Wait(0.4f);
            yield return Tap(Key.B);
            yield return Wait(0.5f);
            Assert.That(CurrentState("Idle"), Is.True);
            Assert.That(_movement.TryRunToRestSeat(), Is.True);
            yield return null;
            yield return Tap(Key.Digit6);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Digit1));
            yield return Tap(Key.Digit4);
            Assert.That(GesturePlaying(), Is.False);
            yield return Wait(0.6f);
            Assert.That(CurrentState("Seated Nod"), Is.True);

            yield return Tap(Key.Digit1);
            yield return Tap(Key.Digit5);
            yield return Wait(0.6f);
            Assert.That(CurrentState("Shake"), Is.True);
        }

        [UnityTest]
        public IEnumerator StandingUp_MovementTap_CancelsWaitingGestureAndWalks()
        {
            AddCheryllAtRestSeat();
            yield return Wait(0.4f);
            yield return Tap(Key.Digit1);
            yield return Tap(Key.Digit3);
            Assert.That(GesturePlaying(), Is.False);
            yield return Tap(Key.W);
            var playedGesture = false;
            var walked = false;
            for (var frame = 0; frame < 45; frame++)
            {
                playedGesture |= GesturePlaying();
                walked |= _animator.GetBool("IsMoving");
                yield return null;
            }
            Assert.That(playedGesture, Is.False);
            Assert.That(walked, Is.True);
            Assert.That(_controller.enabled, Is.True);
        }

        private void AddCheryllAtRestSeat()
        {
            AddFloor();
            AddCheryll(Vector3.zero);
            var seat = new GameObject("Rest Seat Point").transform;
            seat.SetParent(_root.transform);
            SetField(_movement, "_restSeatPoint", seat);
        }

        private bool CurrentState(string name) =>
            _animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + name);

        private bool GesturePlaying() =>
            _animator.GetCurrentAnimatorStateInfo(0).IsTag("Gesture") ||
            _animator.GetNextAnimatorStateInfo(0).IsTag("Gesture");

        // Run-to-point (#512): a NavMesh in memory over the test floor.
        private NavMeshDataInstance _navMesh;

        private void AddNavMesh()
        {
            var sources = new System.Collections.Generic.List<NavMeshBuildSource>
            {
                new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    size = new Vector3(20f, 1f, 20f),
                    transform = Matrix4x4.TRS(new Vector3(0f, -0.5f, 0f), Quaternion.identity,
                        Vector3.one),
                    area = 0,
                },
            };
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
                new Bounds(Vector3.zero, new Vector3(40f, 10f, 40f)), Vector3.zero,
                Quaternion.identity);
            _navMesh = NavMesh.AddNavMeshData(data);
        }

        [UnityTest]
        public IEnumerator RunTo_ReachablePoint_RunsThereWithTheRunGait()
        {
            AddFloor();
            AddNavMesh();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.2f);

            Assert.That(_movement.TryRunTo(new Vector3(0f, 0f, 5f)), Is.True);
            yield return Wait(0.8f);
            Assert.That(_movement.RunBlend, Is.GreaterThan(0.95f));
            yield return Wait(3f);

            Assert.That(cheryll.position.z, Is.InRange(4.5f, 5.3f));
        }

        [UnityTest]
        public IEnumerator RunTo_UnreachablePoint_ReportsNoRoute()
        {
            AddFloor();
            AddNavMesh();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.2f);

            Assert.That(_movement.TryRunTo(new Vector3(0f, 0f, 60f)), Is.False);
            yield return Wait(0.5f);

            Assert.That(cheryll.position.z, Is.LessThan(0.1f), "she did not start");
        }

        [UnityTest]
        public IEnumerator RunTo_MovementInput_CancelsTheRun()
        {
            AddFloor();
            AddNavMesh();
            var cheryll = AddCheryll(Vector3.up * 0.05f);
            yield return Wait(0.2f);
            Assert.That(_movement.TryRunTo(new Vector3(0f, 0f, 9f)), Is.True);
            yield return Wait(0.5f);

            Hold(Key.A);
            yield return Wait(0.2f);
            Hold();
            yield return Wait(0.5f); // momentum runs out
            var cancelledAtZ = cheryll.position.z;
            yield return Wait(1f);

            Assert.That(cheryll.position.z, Is.EqualTo(cancelledAtZ).Within(0.05f));
            Assert.That(cheryll.position.x, Is.LessThan(-0.05f), "A moved her sideways");
        }

        private Transform AddCheryll(Vector3 position,
            RuntimeAnimatorController controller = null, StaffCameraConfig cameraConfig = null,
            GameObject avatar = null, bool hasJumpSpringLimits = false, bool hasLookAt = false,
            bool hasCamera = false)
        {
            var go = avatar != null ? Object.Instantiate(avatar) : new GameObject("Cheryll");
            go.SetActive(false); // Awake must see the injected references
            go.transform.SetParent(_root.transform);
            go.transform.position = position;
            _animator = avatar != null ? go.GetComponent<Animator>() : go.AddComponent<Animator>();
            _animator.runtimeAnimatorController = controller != null ? controller :
                LoadController();
            var camera = new GameObject("Camera").transform;
            camera.SetParent(_root.transform);
            camera.position = CameraStart;
            if (hasCamera)
            {
                // Awake reads its field of view. Never rendered: a connected headset would
                // override the field of view.
                camera.gameObject.AddComponent<Camera>().enabled = false;
            }
            _movement = go.AddComponent<StaffConsoleMovement>();
            SetField(_movement, "_animator", _animator);
            SetField(_movement, "_staffCamera", camera);
            SetField(_movement, "_isFocusRequired", false); // the Editor may not be focused
            if (cameraConfig != null)
                SetField(_movement, "_cameraConfig", cameraConfig);
            if (hasJumpSpringLimits)
            {
                var springLimits = go.AddComponent<StaffConsoleJumpSkirt>();
                SetField(springLimits, "_avatar", go.GetComponent("Vrm10Instance"));
                SetField(springLimits, "_movement", _movement);
            }
            if (hasLookAt)
                SetField(go.AddComponent<StaffLookAtDriver>(), "_staffCamera", camera);
            go.SetActive(true);
            _controller = go.GetComponent<CharacterController>();
            return go.transform;
        }

        private static RuntimeAnimatorController LoadController() =>
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
#else
            null;
#endif

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        private static T GetField<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(target);

        private GameObject AddBox(Vector3 center, Vector3 size)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(_root.transform);
            box.transform.SetPositionAndRotation(center, Quaternion.identity);
            box.transform.localScale = size;
            Physics.SyncTransforms(); // else CharacterController.Move meets it at the origin
            return box;
        }

        private void AddFloor() =>
            AddBox(new Vector3(0f, -0.5f, 0f), new Vector3(20f, 1f, 20f)); // top at y = 0

        private void AddStep(float heightMeters) =>
            AddBox(new Vector3(0f, heightMeters / 2f, 3f), new Vector3(10f, heightMeters, 4f));

        private void Hold(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        // Queued without InputSystem.Update so the next frame's own update sees a fresh press.
        // One wheel event; the scroll delta clears itself on the next input update.
        private IEnumerator Scroll(float y, int times = 1)
        {
            for (var i = 0; i < times; i++)
            {
                InputSystem.QueueDeltaStateEvent(_mouse.scroll, new Vector2(0f, y));
                yield return null;
            }
            yield return null;
        }

        private IEnumerator Tap(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

#if UNITY_EDITOR
        // The real controller's Jump -> Idle wiring, in memory: leaves Jump when IsGrounded is
        // true, with no exit time, so nothing but landing ends Jump.
        private static RuntimeAnimatorController GroundedController()
        {
            var controller = new UnityEditor.Animations.AnimatorController();
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IdleLock", AnimatorControllerParameterType.Bool);
            controller.AddParameter("WalkHorizontal", AnimatorControllerParameterType.Float);
            controller.AddParameter("WalkForward", AnimatorControllerParameterType.Float);
            controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            var jump = machine.AddState("Jump");
            jump.tag = "Jump";
            var clip = new AnimationClip { name = "Jumping0" };
            clip.SetCurve("NoSuchBone", typeof(Transform), "localPosition.x",
                AnimationCurve.Linear(0f, 0f, 1.2f, 0f));
            jump.motion = clip;
            var landed = jump.AddTransition(idle);
            landed.hasExitTime = false;
            landed.duration = 0f;
            landed.AddCondition(
                UnityEditor.Animations.AnimatorConditionMode.If, 0f, "IsGrounded");
            return controller;
        }
#else
        private static RuntimeAnimatorController GroundedController() => null;
#endif

        private static IEnumerator Wait(float seconds)
        {
            for (var elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
                yield return null;
        }
    }
}
