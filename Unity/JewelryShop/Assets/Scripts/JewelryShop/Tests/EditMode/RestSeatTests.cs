using System.Linq;
using JewelryShop.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class RestSeatTests
    {
        [TestCase(false, 0f, 4f, RestSeatPress.RunToRestSeat)]
        [TestCase(false, 3.9f, 4f, RestSeatPress.RunToRestSeat)]
        [TestCase(false, 4f, 4f, RestSeatPress.RunToRestSeat)]
        [TestCase(false, 4.1f, 4f, RestSeatPress.Nothing)]
        [TestCase(false, float.NaN, 4f, RestSeatPress.Nothing)]
        [TestCase(true, 0f, 4f, RestSeatPress.StandUp)]
        [TestCase(true, 50f, 4f, RestSeatPress.StandUp)]
        public void OnSitKey_SeatedAndDistance_PicksTheAction(
            bool isSeated, float distance, float range, RestSeatPress expected)
        {
            Assert.That(RestSeat.OnSitKey(isSeated, distance, range), Is.EqualTo(expected));
        }

        [TestCase(StaffAction.Move, true)]
        [TestCase(StaffAction.Jump, true)]
        [TestCase(StaffAction.Bow, true)]
        [TestCase(StaffAction.Answer, true)]
        [TestCase(StaffAction.StaffCallRings, false)]
        [TestCase(StaffAction.LookAt, false)]
        [TestCase(StaffAction.Expression, false)]
        [TestCase(StaffAction.Gesture, false)]
        public void StandsUp_Action_OnlyTheListedOnes(StaffAction action, bool expected)
        {
            Assert.That(RestSeat.StandsUp(action), Is.EqualTo(expected));
        }

        [TestCase("Base Layer.Bow", StaffAction.Bow)]
        [TestCase("Base Layer.Wave", StaffAction.Gesture)]
        [TestCase("Base Layer.Point", StaffAction.Gesture)]
        public void ActionOfGesture_StateName_IsBowOrOtherGesture(
            string stateName, StaffAction expected)
        {
            Assert.That(RestSeat.ActionOfGesture(stateName), Is.EqualTo(expected));
        }

        [TestCase(false, false, false, true)]
        [TestCase(false, false, true, false)]
        [TestCase(false, true, true, false)]
        [TestCase(true, false, true, false)]
        public void AllowsStandby_Seated_NeverStartsAVariation(
            bool isMoving, bool isIdleLockOn, bool isSeated, bool expected)
        {
            Assert.That(IdleLock.AllowsStandby(isMoving, isIdleLockOn, isSeated),
                Is.EqualTo(expected));
        }

        [Test]
        public void RestSeatRange_DefaultsToFourMetersAndClamps()
        {
            var warnings = new System.Collections.Generic.List<string>();
            Assert.That(MovementSettings.Defaults.RestSeatRangeMeters, Is.EqualTo(4f));
            var s = MovementSettings.Defaults;
            s.RestSeatRangeMeters = 500f;
            Assert.That(s.Validated(warnings).RestSeatRangeMeters, Is.EqualTo(50f));
            Assert.That(warnings, Has.Count.EqualTo(1));
            s.RestSeatRangeMeters = float.NaN;
            Assert.That(s.Validated(warnings).RestSeatRangeMeters, Is.EqualTo(4f));
        }

        [Test]
        public void RestSeatRange_UnsetInOlderAsset_DefaultsSilently()
        {
            var warnings = new System.Collections.Generic.List<string>();
            var s = MovementSettings.Defaults;
            s.RestSeatRangeMeters = 0f;
            Assert.That(s.Validated(warnings).RestSeatRangeMeters, Is.EqualTo(4f));
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void PreviewController_Seated_IsBoolDefaultingOff()
        {
            var controller = LoadController();
            var parameter = controller.parameters.Single(item => item.name == "Seated");

            Assert.That(parameter.type, Is.EqualTo(AnimatorControllerParameterType.Bool));
            Assert.That(parameter.defaultBool, Is.False);
        }

        [Test]
        public void PreviewController_HasASeatedStatePlayingALoopingSittingIdle()
        {
            var states = LoadController().layers[0].stateMachine.states.Select(s => s.state);
            var sit = states.Single(state => state.name == "Seated");
            var clip = (AnimationClip)sit.motion;

            Assert.That(clip.name, Is.EqualTo("Sitting_Idle"));
            Assert.That(clip.humanMotion, Is.True);
            Assert.That(clip.isLooping, Is.True);
        }

        [Test]
        public void StandOff_DefaultsAndClamps()
        {
            var warnings = new System.Collections.Generic.List<string>();
            var s = MovementSettings.Defaults;
            Assert.That(s.RestSeatStandOffMeters, Is.EqualTo(0.5f));
            s.RestSeatStandOffMeters = 0f; // an asset saved before the stand-off
            Assert.That(s.Validated(warnings).RestSeatStandOffMeters, Is.EqualTo(0.5f));
            Assert.That(warnings, Is.Empty);
            s.RestSeatStandOffMeters = 9f;
            Assert.That(s.Validated(warnings).RestSeatStandOffMeters, Is.EqualTo(2f));
            Assert.That(warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void SeatGravity_OutOfRange_IsClampedWithWarning()
        {
            var warnings = new System.Collections.Generic.List<string>();
            var s = SkirtSettings.Defaults;
            s.SeatGravityPower = 9f;
            s.SeatFrontGravityPower = -1f;
            var valid = s.Validated(warnings);
            Assert.That(valid.SeatGravityPower, Is.EqualTo(5f));
            Assert.That(valid.SeatFrontGravityPower, Is.EqualTo(0f));
            Assert.That(warnings, Has.Count.EqualTo(2));
        }

        [Test]
        public void SkirtConfig_HasASeatedSkirtLockCoveringTheFrontPanels()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/Settings/StaffSkirt/StaffSkirtConfig.asset");
            Assert.That(config, Is.Not.Null);
            var pose = new SerializedObject(config).FindProperty("_seatedPose");
            Assert.That(pose.arraySize, Is.GreaterThan(0), "capture the Seated Skirt Lock");
            var joints = Enumerable.Range(0, pose.arraySize)
                .Select(i => pose.GetArrayElementAtIndex(i).FindPropertyRelative("Joint").stringValue)
                .ToArray();
            Assert.That(joints, Has.Some.Contains("SkirtFront"));
            Assert.That(joints, Is.Unique);
        }

        [Test]
        public void PreviewController_SeatedIsReachedFromIdleAndWalkAndLeftWhenNotSeated()
        {
            var machine = LoadController().layers[0].stateMachine;
            var states = machine.states.Select(s => s.state).ToArray();
            var sit = states.Single(state => state.name == "Seated");
            foreach (var name in new[] { "Idle", "Walk", "Wave" })
            {
                var into = states.Single(state => state.name == name).transitions
                    .First(t => t.destinationState == sit);
                Assert.That(into.conditions.Single().parameter, Is.EqualTo("Seated"), name);
                Assert.That(into.conditions.Single().mode, Is.EqualTo(AnimatorConditionMode.If));
            }

            var outOf = sit.transitions.Single();
            Assert.That(outOf.destinationState, Is.EqualTo(machine.defaultState));
            Assert.That(outOf.conditions.Single().mode, Is.EqualTo(AnimatorConditionMode.IfNot));
        }

        private static AnimatorController LoadController() =>
            AssetDatabase.LoadAssetAtPath<AnimatorController>(
                "Assets/Avatar/Animations/Cheryll/CheryllPreview.controller");
    }
}
