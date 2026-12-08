using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>
    /// Teleop input v2 (ADR-0026, #237): A toggles Engage, the pump buttons, every automatic end,
    /// haptics and Home, through the session model's public interface.
    /// </summary>
    [TestFixture]
    public sealed class TeleopSessionTests
    {
        private const float HandX = 0.1f;
        private const float HandY = 1.2f;
        private const float HandZ = 0.3f;
        private const double FrameSeconds = 0.1;   // longer than a 20 Hz pose period

        private static readonly string s_engage =
            TeleopMessages.Engage(HandX, HandY, HandZ, 0f, 1f);
        private static readonly string s_pose = TeleopMessages.Pose(HandX, HandY, HandZ);
        private static readonly string s_suck = TeleopMessages.Pump(PumpMode.Suck);
        private static readonly string s_blow = TeleopMessages.Pump(PumpMode.Blow);
        private static readonly string s_pumpOff = TeleopMessages.Pump(PumpMode.Off);

        private TeleopSession _session;
        private List<string> _sent;
        private List<TeleopHaptic> _haptics;
        private TeleopFrame _frame;

        [SetUp]
        public void SetUp()
        {
            _session = new TeleopSession();
            _sent = new List<string>();
            _haptics = new List<TeleopHaptic>();
            _session.Sent += _sent.Add;
            _session.HapticRequested += _haptics.Add;
            _frame = new TeleopFrame
            {
                IsTracked = true,
                X = HandX, Y = HandY, Z = HandZ,
                ForwardX = 0f, ForwardZ = 1f,
                IsUserPresent = true,
                HasFocus = true,
            };
        }

        // ----- A toggles Engage -----

        [Test]
        public void Tick_APressed_SendsEngageWithHandYawAndScaleThenPoses()
        {
            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.True);
            Assert.That(_sent, Is.EqualTo(new[] { s_engage, s_pose }));
            Assert.That(_session.Scale, Is.EqualTo(1f));
        }

        [Test]
        public void Tick_ChosenScale_IsSentWithTheNextEngage()
        {
            _session.Scale = 0.25f;
            Press(Button.Engage);

            Assert.That(_sent[0],
                Is.EqualTo(TeleopMessages.Engage(HandX, HandY, HandZ, 0f, 0.25f)));
        }

        [TestCase(1.5f)]
        [TestCase(0f)]
        [TestCase(0.3f)]
        public void Scale_NotOnOffer_IsIgnored(float scale)
        {
            _session.Scale = 0.5f;
            _session.Scale = scale;

            Assert.That(_session.Scale, Is.EqualTo(0.5f));
        }

        [Test]
        public void Tick_AHeldOverManyFrames_EngagesOnce()
        {
            _frame.IsEngageHeld = true;
            Tick();
            Tick();
            Tick();

            Assert.That(_sent, Has.Exactly(1).EqualTo(s_engage));
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Tick_APressedAgain_SendsReleaseAndEnds()
        {
            Press(Button.Engage);
            _sent.Clear();

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Release }));
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.Toggled));
            Tick();
            Assert.That(_sent, Is.All.EqualTo(TeleopMessages.Release), "no pose after the end");
        }

        [Test]
        public void Tick_EngageStartAndEnd_EachAskForAShortPulse()
        {
            Press(Button.Engage);
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageStart }));

            Press(Button.Engage);
            Assert.That(_haptics,
                Is.EqualTo(new[] { TeleopHaptic.EngageStart, TeleopHaptic.EngageEnd }));
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, 90f)]
        [TestCase(0f, -1f, 180f)]
        [TestCase(-1f, 0f, -90f)]
        [TestCase(1f, 1f, 45f)]
        public void Tick_APressed_YawIsTheControllerForwardClockwiseFromAbove(
            float forwardX, float forwardZ, float expectedYawDeg)
        {
            _frame.ForwardX = forwardX;
            _frame.ForwardZ = forwardZ;

            Press(Button.Engage);

            Assert.That(_sent[0], Is.EqualTo(
                TeleopMessages.Engage(HandX, HandY, HandZ, expectedYawDeg, 1f)));
        }

        [Test]
        public void Tick_ControllerTurnedWhileEngaged_KeepsTheYawTakenAtEngage()
        {
            Press(Button.Engage);
            _frame.ForwardX = 1f;
            _frame.ForwardZ = 0f;
            Tick();

            Assert.That(_sent, Has.Exactly(1).StartsWith("{\"type\":\"engage\""));
        }

        [Test]
        public void Tick_AfterAnEnd_RepeatsReleaseTwiceThenStaysQuiet()
        {
            Press(Button.Engage);
            Press(Button.Engage);
            _sent.Clear();

            _frame.Time += 0.05;
            _session.Tick(_frame);
            Assert.That(_sent, Is.Empty, "not before 0.1 s");
            Tick();
            Assert.That(_sent, Has.Count.EqualTo(1), "spaced, not a burst");
            for (var i = 0; i < 10; i++) Tick();

            Assert.That(_sent,
                Is.EqualTo(new[] { TeleopMessages.Release, TeleopMessages.Release }));
        }

        [Test]
        public void Tick_EngagedAgainBeforeTheRepeats_SendsNoLateRelease()
        {
            Press(Button.Engage);
            Press(Button.Engage);
            _sent.Clear();

            Press(Button.Engage);
            for (var i = 0; i < 10; i++) Tick();

            // At least one goes out before engage, so a lost end cannot leave the pump on.
            var engageAt = _sent.IndexOf(s_engage);
            Assert.That(engageAt, Is.GreaterThanOrEqualTo(1));
            Assert.That(_sent.LastIndexOf(TeleopMessages.Release), Is.LessThan(engageAt));
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Interrupt_WithRepeatsOwed_SendsThemAtOnce()
        {
            Press(Button.Engage);
            Press(Button.Engage);
            _sent.Clear();

            _session.Interrupt();
            _session.Interrupt();

            Assert.That(_sent,
                Is.EqualTo(new[] { TeleopMessages.Release, TeleopMessages.Release }));
        }

        [Test]
        public void Tick_BPressedWhileEngaged_RepeatsReleaseAfterTheStops()
        {
            Press(Button.Engage);
            Press(Button.Stop);
            _sent.Clear();

            for (var i = 0; i < 10; i++) Tick();

            Assert.That(_sent,
                Is.EqualTo(new[] { TeleopMessages.Release, TeleopMessages.Release }));
        }

        // ----- Z nudge -----

        [Test]
        public void Tick_StickUpWhileEngaged_RaisesThePose()
        {
            Press(Button.Engage);
            _frame.StickY = 1f;
            Tick();

            Assert.That(Last(), Is.EqualTo(TeleopMessages.Pose(
                HandX, HandY + _session.NudgeSpeed * (float)FrameSeconds, HandZ)));
        }

        [Test]
        public void Tick_EngageAgain_ResetsTheNudgeToZero()
        {
            Press(Button.Engage);
            _frame.StickY = 1f;
            Tick();
            _frame.StickY = 0f;
            Press(Button.Engage);
            for (var i = 0; i < 10; i++) Tick();   // past the Release repeats
            _sent.Clear();

            Press(Button.Engage);

            Assert.That(_sent, Is.EqualTo(new[] { s_engage, s_pose }));
        }

        [Test]
        public void Tick_StickHeldWhileUntrackedWithinGrace_DoesNotNudge()
        {
            Press(Button.Engage);
            _frame.StickY = 1f;
            _frame.IsTracked = false;
            Tick();
            Tick();
            _frame.StickY = 0f;
            _frame.IsTracked = true;
            _sent.Clear();

            Tick();

            Assert.That(_sent, Is.EqualTo(new[] { s_pose }));
        }

        [Test]
        public void Tick_StickWhileNotEngaged_SendsNothing()
        {
            _frame.StickY = 1f;
            Tick();
            Tick();

            Assert.That(_sent, Is.Empty);
        }

        // ----- pump -----

        [Test]
        public void Tick_TriggerPressedAndReleasedWhileEngaged_SucksThenHolds()
        {
            Press(Button.Engage);
            _sent.Clear();

            Hold(Button.Trigger);
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Suck));
            Let(Button.Trigger);

            Assert.That(Pumps(), Is.EqualTo(new[] { s_suck, s_pumpOff }));
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Off));
        }

        [Test]
        public void Tick_GripPressedAndReleasedWhileEngaged_BlowsThenHolds()
        {
            Press(Button.Engage);
            _sent.Clear();

            Hold(Button.Grip);
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Blow));
            Let(Button.Grip);

            Assert.That(Pumps(), Is.EqualTo(new[] { s_blow, s_pumpOff }));
        }

        [Test]
        public void Tick_TriggerAndGripWhileNotEngaged_SendNothing()
        {
            Press(Button.Trigger);
            Press(Button.Grip);

            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Tick_TriggerAndGripPressedInTheSameFrame_SucksNeverBlows()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.IsTriggerHeld = true;
            _frame.IsGripHeld = true;

            Tick();

            Assert.That(Pumps(), Is.EqualTo(new[] { s_suck }));
        }

        [Test]
        public void Tick_PumpPressedWhileUntrackedInTheGrace_SendsNothingEvenOnceTracked()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.IsTracked = false;
            _frame.IsGripHeld = true;
            _frame.IsTriggerHeld = true;
            Tick();
            _frame.IsTracked = true;
            Tick();

            Assert.That(_session.IsEngaged, Is.True);
            Assert.That(Pumps(), Is.Empty, "a press made blind waits for a fresh press");
        }

        [Test]
        public void Tick_TriggerReleasedWhileUntrackedInTheGrace_StillHolds()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();
            _frame.IsTracked = false;
            _frame.IsTriggerHeld = false;
            Tick();

            Assert.That(Pumps(), Is.EqualTo(new[] { s_pumpOff }));
        }

        [Test]
        public void Tick_GripReleasedAfterTriggerTookOver_KeepsSucking()
        {
            Press(Button.Engage);
            Hold(Button.Grip);
            Hold(Button.Trigger);
            _sent.Clear();

            Let(Button.Grip);

            Assert.That(Pumps(), Is.Empty);
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Suck));
        }

        [Test]
        public void Tick_GripPressedWhileTriggerHeld_KeepsSucking()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();

            Hold(Button.Grip);

            Assert.That(Pumps(), Is.Empty, "with both held, suck wins");
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Suck));
        }

        [Test]
        public void Tick_TriggerReleasedWhileGripStillHeld_HoldsUntilFreshGripPress()
        {
            Press(Button.Engage);
            Hold(Button.Grip);
            Hold(Button.Trigger);
            _sent.Clear();

            Let(Button.Trigger);

            Assert.That(Pumps(), Is.EqualTo(new[] { s_pumpOff }), "lifting the Trigger never drops the Gem Piece");
            Let(Button.Grip);
            Hold(Button.Grip);
            Assert.That(Pumps(), Is.EqualTo(new[] { s_pumpOff, s_blow }), "a fresh Grip press blows");
        }

        [Test]
        public void Tick_TriggerReleasedAndGripPressedInOneFrame_HoldsInsteadOfBlowing()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();

            _frame.IsTriggerHeld = false;
            _frame.IsGripHeld = true;
            Tick();

            Assert.That(Pumps(), Is.EqualTo(new[] { s_pumpOff }), "blowing needs a Grip press after the Trigger is let go");
        }

        [Test]
        public void Tick_GripPressedDuringSuck_DoesNotBlowAfterTriggerRelease()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            Hold(Button.Grip);
            _sent.Clear();

            Let(Button.Trigger);

            Assert.That(Pumps(), Is.EqualTo(new[] { s_pumpOff }));
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Off));
        }

        [Test]
        public void Tick_EndWhileTriggerHeld_HoldsThePumpBeforeReleasingNeverBlows()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();

            Press(Button.Engage);

            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_session.Pump, Is.EqualTo(PumpMode.Off));
        }

        [Test]
        public void Tick_EndWithThePumpAlreadyHolding_SendsOnlyRelease()
        {
            Press(Button.Engage);
            Press(Button.Trigger);
            _sent.Clear();

            Press(Button.Engage);

            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Release }));
        }

        [Test]
        public void Tick_TriggerStillHeldAfterTheEnd_SendsNoPumpEvenWhenReleased()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            Press(Button.Engage);
            _sent.Clear();

            Tick();
            Let(Button.Trigger);

            Assert.That(_sent, Is.All.EqualTo(TeleopMessages.Release));
        }

        [Test]
        public void Tick_TriggerHeldAcrossEngageStart_SucksOnlyOnANewPress()
        {
            Hold(Button.Trigger);
            Press(Button.Engage);
            Tick();
            Assert.That(Pumps(), Is.Empty);

            Let(Button.Trigger);
            Assert.That(Pumps(), Is.Empty);
            Hold(Button.Trigger);

            Assert.That(Pumps(), Is.EqualTo(new[] { s_suck }));
        }

        // ----- B: Stop -----

        [Test]
        public void Tick_BPressedWhileEngagedAndSucking_HoldsThePumpThenStopsThreeTimes()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();
            _haptics.Clear();

            Press(Button.Stop);

            Assert.That(_sent, Is.EqualTo(new[]
                { s_pumpOff, TeleopMessages.Stop, TeleopMessages.Stop, TeleopMessages.Stop }));
            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.Stopped));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.Stop }));
        }

        [Test]
        public void Tick_BPressedWhileNotEngaged_StillStopsThreeTimes()
        {
            Press(Button.Stop);

            Assert.That(_sent, Is.EqualTo(new[]
                { TeleopMessages.Stop, TeleopMessages.Stop, TeleopMessages.Stop }));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.Stop }));
        }

        [Test]
        public void Tick_APressedRightAfterB_EngagesNormally()
        {
            Press(Button.Engage);
            Press(Button.Stop);
            _sent.Clear();

            Press(Button.Engage);

            _sent.RemoveAll(m => m == TeleopMessages.Release);   // owed from B, before engage
            Assert.That(_sent, Is.EqualTo(new[] { s_engage, s_pose }));
        }

        [Test]
        public void Tick_AAndBPressedInTheSameFrame_StopWinsAndDoesNotEngage()
        {
            _frame.IsEngageHeld = true;
            _frame.IsStopHeld = true;
            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Has.None.StartsWith("{\"type\":\"engage\""));
        }

        // ----- automatic ends -----

        [Test]
        public void Tick_UntrackedForTheGraceFrames_KeepsEngagedButSendsNoPose()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.IsTracked = false;

            Tick();
            Tick();

            Assert.That(_session.IsEngaged, Is.True);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Tick_UntrackedOneFramePastTheDefaultGrace_EndsWithPumpHold()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();
            _haptics.Clear();
            _frame.IsTracked = false;

            Tick();
            Tick();
            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.TrackingLost));
            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageEnd }));
        }

        [Test]
        public void Tick_GraceZero_EndsOnTheFirstUntrackedFrame()
        {
            _session.TrackingGraceFrames = 0;
            Press(Button.Engage);
            _frame.IsTracked = false;

            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.TrackingLost));
        }

        [Test]
        public void Tick_TrackingBackWithinGrace_KeepsEngagedAndResumesPoses()
        {
            Press(Button.Engage);
            _frame.IsTracked = false;
            Tick();
            Tick();
            _frame.IsTracked = true;
            _sent.Clear();

            Tick();
            _frame.IsTracked = false;
            Tick();
            Tick();

            Assert.That(_session.IsEngaged, Is.True, "the count starts again after tracking");
            Assert.That(_sent, Is.EqualTo(new[] { s_pose }));
        }

        [TestCase(-3, 0)]
        [TestCase(99, 10)]
        public void TrackingGraceFrames_OutOfRange_IsClamped(int set, int expected)
        {
            _session.TrackingGraceFrames = set;
            Assert.That(_session.TrackingGraceFrames, Is.EqualTo(expected));
        }

        [Test]
        public void Tick_APressedWhileUntracked_DoesNotEngage()
        {
            _frame.IsTracked = false;
            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Tick_HeadsetTakenOff_EndsAndRefusesEngageUntilWornAgain()
        {
            Press(Button.Engage);
            Hold(Button.Grip);
            _sent.Clear();
            _haptics.Clear();
            _frame.IsUserPresent = false;

            Tick();
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.HeadsetOff));
            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageEnd }));
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.False);

            _frame.IsUserPresent = true;
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Tick_FocusLost_EndsAndRefusesEngageUntilFocusReturns()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.HasFocus = false;

            Tick();
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.FocusLost));
            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Release }));
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.False);

            _frame.HasFocus = true;
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.True);
        }

        // ----- tracking-space jumps (#326) -----

        [Test]
        public void Tick_RecenteredWhileEngagedAndSucking_EndsWithPumpHoldAndAPulse()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();
            _haptics.Clear();
            _frame.IsRecentered = true;

            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.Recentered));
            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageEnd }));
        }

        [Test]
        public void Tick_BoundaryChangedWhileEngaged_EndsWithRelease()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.IsBoundaryChanged = true;

            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.BoundaryChanged));
            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Release }));
        }

        [Test]
        public void Tick_RepeatedRecenterEvents_EndOnceAndNeverReEngage()
        {
            Press(Button.Engage);
            _haptics.Clear();
            _frame.IsRecentered = true;

            Tick();
            Tick();
            Tick();
            _frame.IsRecentered = false;
            for (var i = 0; i < 10; i++) Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageEnd }));
            Assert.That(_sent, Has.Exactly(1).StartsWith("{\"type\":\"engage\""));
        }

        [Test]
        public void Tick_APressedWithinTheSettleAfterARecenter_IsIgnoredSilently()
        {
            _frame.IsRecentered = true;
            Tick();
            _frame.IsRecentered = false;

            Press(Button.Engage);   // 0.1 and 0.2 s after: inside the 0.5 s settle

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Is.Empty);
            Assert.That(_haptics, Is.Empty);
        }

        [Test]
        public void Tick_APressedAfterTheSettle_Engages()
        {
            _frame.IsRecentered = true;
            Tick();
            _frame.IsRecentered = false;
            for (var i = 0; i < 5; i++) Tick();   // 0.5 s

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Tick_AHeldThroughTheSettle_IsNotRememberedAndNeedsAFreshPress()
        {
            _frame.IsRecentered = true;
            Tick();
            _frame.IsRecentered = false;

            Hold(Button.Engage);
            for (var i = 0; i < 10; i++) Tick();
            Assert.That(_session.IsEngaged, Is.False);

            Let(Button.Engage);
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Tick_EachRecenterEvent_RestartsTheSettle()
        {
            _frame.IsRecentered = true;
            Tick();
            _frame.IsRecentered = false;
            for (var i = 0; i < 4; i++) Tick();
            _frame.IsRecentered = true;
            Tick();   // a later event of the same recenter, 0.5 s after the first
            _frame.IsRecentered = false;

            Press(Button.Engage);   // past the first settle, within the second

            Assert.That(_session.IsEngaged, Is.False);
        }

        [Test]
        public void Tick_BoundaryChangedWhileNotEngaged_StartsTheSettle()
        {
            _frame.IsBoundaryChanged = true;
            Tick();
            _frame.IsBoundaryChanged = false;

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Tick_PoseDegradedWhileEngaged_SendsNoPoseAndCountsTowardTheGrace()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.IsPoseDegraded = true;

            Tick();
            Tick();
            Assert.That(_session.IsEngaged, Is.True, "within the grace");
            Assert.That(_sent, Is.Empty, "a degraded pose is never sent");

            Tick();
            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.TrackingLost));
        }

        [Test]
        public void Tick_APressedWhilePoseDegraded_DoesNotEngage()
        {
            _frame.IsPoseDegraded = true;

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Tick_ControllerMovesExactlyTheLimitInOneFrame_KeepsFollowing()
        {
            _frame.X = 0f;   // from 0 the step is exactly the limit, with no rounding
            Press(Button.Engage);
            _sent.Clear();

            _frame.X = _session.MaxPoseJump;
            Tick();

            Assert.That(_session.MaxPoseJump, Is.EqualTo(0.05f), "default 5 cm");
            Assert.That(_session.IsEngaged, Is.True);
            Assert.That(_sent, Is.EqualTo(new[] {
                TeleopMessages.Pose(_session.MaxPoseJump, HandY, HandZ) }));
        }

        [Test]
        public void Tick_ControllerMovesPastTheLimitInOneFrame_EndsBeforeThePoseIsSent()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();
            _haptics.Clear();

            _frame.X = HandX + 0.06f;
            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.PoseJump));
            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageEnd }));
        }

        [Test]
        public void Tick_JumpAfterUntrackedFrames_IsMeasuredFromTheLastTrackedPose()
        {
            Press(Button.Engage);
            _frame.IsTracked = false;
            Tick();
            Tick();
            _frame.IsTracked = true;
            _frame.Z = HandZ + 0.06f;   // no allowance for the frames in between

            Tick();

            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.PoseJump));
        }

        [Test]
        public void Tick_SlowMoveOverManyFrames_KeepsFollowing()
        {
            Press(Button.Engage);

            for (var i = 0; i < 10; i++)
            {
                _frame.Y += 0.04f;
                Tick();
            }

            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Tick_PoseFarFromBeforeEngage_TheOriginIsNotChecked()
        {
            Tick();
            _frame.X = HandX + 1f;

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Tick_AToggledInTheFrameOfAJump_EndsAndDoesNotReEngage()
        {
            Press(Button.Engage);
            _frame.X = HandX + 0.5f;

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.PoseJump));
            Assert.That(_sent, Has.Exactly(1).StartsWith("{\"type\":\"engage\""));
        }

        [Test]
        public void MenuOpened_WhileEngagedAndSucking_EndsWithPumpHoldAndAPulse()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();
            _haptics.Clear();

            _session.MenuOpened();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.MenuOpened));
            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_haptics, Is.EqualTo(new[] { TeleopHaptic.EngageEnd }));
        }

        [Test]
        public void MenuClosed_AfterTheMenuEndedEngage_NeverReEngages()
        {
            Press(Button.Engage);
            _session.MenuOpened();
            _sent.Clear();

            _session.MenuClosed();
            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Tick_APressedWhileTheMenuIsOpen_DoesNotEngageUntilItCloses()
        {
            _session.MenuOpened();
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.False);

            _session.MenuClosed();
            Press(Button.Engage);
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void MenuOpened_WhileNotEngaged_SendsNothing()
        {
            _session.MenuOpened();

            Assert.That(_sent, Is.Empty);
            Assert.That(_haptics, Is.Empty);
        }

        [Test]
        public void LeaveArMode_WhileEngagedAndBlowing_EndsWithPumpHoldBeforeReturning()
        {
            Press(Button.Engage);
            Hold(Button.Grip);
            _sent.Clear();

            _session.LeaveArMode();

            Assert.That(_sent, Is.EqualTo(new[] { s_pumpOff, TeleopMessages.Release }));
            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.LeftArMode));
        }

        [Test]
        public void LeaveArMode_SceneSwitchThatNeverHappened_LeavesAPressAbleToEngage()
        {
            _session.LeaveArMode();

            Press(Button.Engage);

            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Interrupt_WhileEngaged_EndsWithPumpHold()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();

            _session.Interrupt();

            Assert.That(_sent, Is.EqualTo(new[]
            {
                s_pumpOff, TeleopMessages.Release, TeleopMessages.Release, TeleopMessages.Release,
            }));
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.Interrupted));
        }

        [Test]
        public void Interrupt_WhileNotEngaged_SendsNothing()
        {
            _session.Interrupt();

            Assert.That(_sent, Is.Empty);
            Assert.That(_haptics, Is.Empty);
        }

        // ----- Home -----

        [Test]
        public void Home_InArMode_SendsHome()
        {
            _session.Home();

            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Home }));
        }

        [Test]
        public void Home_WhileEngagedAndSucking_EndsEngageFirst()
        {
            Press(Button.Engage);
            Hold(Button.Trigger);
            _sent.Clear();

            _session.Home();

            Assert.That(_sent, Is.EqualTo(new[]
                { s_pumpOff, TeleopMessages.Release, TeleopMessages.Home }));
            Assert.That(_session.LastEnd, Is.EqualTo(TeleopEndReason.Home));
        }

        [Test]
        public void Tick_HomeAndGripPressedInTheSameFrame_EndsBeforeAnyBlow()
        {
            Press(Button.Engage);
            _sent.Clear();
            _frame.IsHomeHeld = true;
            _frame.IsGripHeld = true;

            Tick();

            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Release, TeleopMessages.Home }));
            Assert.That(Pumps(), Is.Empty, "Home ends Engage before the pump is followed");
        }

        [Test]
        public void Tick_HomeKeyHeld_SendsHomeOnce()
        {
            Hold(Button.Home);
            Tick();

            Assert.That(_sent, Is.EqualTo(new[] { TeleopMessages.Home }));
        }

        // ----- helpers -----

        private string Last() => _sent[_sent.Count - 1];

        private List<string> Pumps() =>
            _sent.FindAll(m => m.StartsWith("{\"type\":\"pump\""));

        private enum Button { Engage, Stop, Trigger, Grip, Home }

        private void Tick()
        {
            _frame.Time += FrameSeconds;
            _session.Tick(_frame);
        }

        private void Press(Button button)
        {
            Set(button, true);
            Tick();
            Set(button, false);
            Tick();
        }

        private void Hold(Button button)
        {
            Set(button, true);
            Tick();
        }

        private void Let(Button button)
        {
            Set(button, false);
            Tick();
        }

        private void Set(Button button, bool isHeld)
        {
            switch (button)
            {
                case Button.Engage: _frame.IsEngageHeld = isHeld; break;
                case Button.Stop: _frame.IsStopHeld = isHeld; break;
                case Button.Trigger: _frame.IsTriggerHeld = isHeld; break;
                case Button.Grip: _frame.IsGripHeld = isHeld; break;
                case Button.Home: _frame.IsHomeHeld = isHeld; break;
            }
        }
    }
}
