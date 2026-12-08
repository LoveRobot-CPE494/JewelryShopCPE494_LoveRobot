using System;
using System.Linq;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>The Teleop HUD (ADR-0026, #239): the state built from the session and the Robot
    /// Panel, the HUD Boot gate, HUD Notices and the synthesized chimes.</summary>
    [TestFixture]
    public sealed class TeleopHudTests
    {
        private TeleopSession _session;
        private TeleopFrame _frame;
        private int _stops;

        [SetUp]
        public void SetUp()
        {
            _session = new TeleopSession();
            _stops = 0;
            _session.Sent += m => { if (m == TeleopMessages.Stop) _stops++; };
            _frame = new TeleopFrame
            {
                IsTracked = true, X = 0.1f, Y = 1.2f, Z = 0.3f, ForwardZ = 1f,
                IsUserPresent = true, HasFocus = true,
            };
        }

        private static RobotPanelView Robot(bool link = true, string mode = "enabled",
            int error = 0, bool latched = false, bool suction = false) =>
            new RobotPanelView
            {
                LinkAlive = link, Mode = mode, ErrorId = error, StopLatched = latched,
                Suction = suction,
            };

        private void Tick(
            double time, bool engage = false, bool stop = false, bool anyButton = false)
        {
            _frame.Time = time;
            _frame.IsEngageHeld = engage;
            _frame.IsStopHeld = stop;
            _frame.IsAnyButtonHeld = anyButton || engage || stop;
            _session.Tick(_frame);
        }

        // ----- HUD state follows its sources -----

        [Test]
        public void HudState_RobotPanelGiven_FollowsItsFields()
        {
            var state = _session.HudState(
                Robot(link: false, mode: "error", error: 23, latched: true), AppMode.Ar, 0);

            Assert.That(state.Mode, Is.EqualTo(AppMode.Ar));
            Assert.That(state.LinkAlive, Is.False);
            Assert.That(state.RobotMode, Is.EqualTo("error"));
            Assert.That(state.ErrorId, Is.EqualTo(23));
            Assert.That(state.StopLatched, Is.True);
        }

        [Test]
        public void HudState_SessionEngaged_FollowsEngageScaleAndPump()
        {
            _session.Scale = 0.5f;
            Tick(1, engage: true);
            _frame.IsTriggerHeld = true;
            Tick(2, engage: true);   // trigger pressed while A stays held
            var sucking = _session.HudState(Robot(), AppMode.Ar, 2);
            _frame.IsTriggerHeld = false;
            Tick(3, engage: true);
            var holding = _session.HudState(Robot(), AppMode.Ar, 3);

            Assert.That(sucking.IsEngaged, Is.True);
            Assert.That(sucking.Scale, Is.EqualTo(0.5f));
            Assert.That(sucking.Pump, Is.EqualTo(PumpMode.Suck));
            Assert.That(holding.Pump, Is.EqualTo(PumpMode.Off));
        }

        [Test]
        public void HudState_ArOrGameOrEngaged_HintShowsOnlyNotEngagedInAr()
        {
            Assert.That(_session.HudState(Robot(), AppMode.Ar, 0).Hint,
                Is.EqualTo(TeleopSession.EngageHint));
            Assert.That(_session.HudState(Robot(), AppMode.Game, 0).Hint, Is.Null);
            Tick(1, engage: true);
            Assert.That(_session.HudState(Robot(), AppMode.Ar, 1).Hint, Is.Null);
        }

        [Test]
        public void EngageHint_Always_IsThaiAndMentionsHoldingA()
        {
            Assert.That(TeleopSession.EngageHint, Does.Contain("กด A ค้าง"));
        }

        [Test]
        public void HudState_RobotStatusGiven_BootChecksFollowIt()
        {
            var good = _session.HudState(Robot(), AppMode.Ar, 0);
            var down = _session.HudState(Robot(link: false), AppMode.Ar, 0);
            var wrongMode = _session.HudState(Robot(mode: "disabled"), AppMode.Ar, 0);
            var sucking = _session.HudState(Robot(suction: true), AppMode.Ar, 0);

            Assert.That(new[] { good.IsBootLinkOk, good.IsBootModeOk, good.IsBootPumpOk },
                Is.All.True);
            Assert.That(new[] { down.IsBootLinkOk, down.IsBootModeOk, down.IsBootPumpOk },
                Is.All.False);
            Assert.That(wrongMode.IsBootLinkOk && !wrongMode.IsBootModeOk
                && wrongMode.IsBootPumpOk);
            // A held Gem Piece (suction on) is no fault: the pump tick stays OK.
            Assert.That(sucking.IsBootLinkOk && sucking.IsBootModeOk && sucking.IsBootPumpOk);
        }

        // ----- HUD Boot gate -----

        [Test]
        public void Boot_Running_RefusesEngage()
        {
            _session.StartBoot(0);
            Tick(0.5, engage: true);

            Assert.That(_session.IsEngaged, Is.False);
        }

        [Test]
        public void Boot_Ended_AllowsEngage()
        {
            _session.StartBoot(0);
            Tick(1.9);
            Tick(2.1, engage: true);

            Assert.That(_session.IsBooting, Is.False);
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Boot_AnyButtonPressed_SkipsItAndTheNextAEngages()
        {
            _session.StartBoot(0);
            Tick(0.3);
            Tick(0.4, anyButton: true);
            Assert.That(_session.IsBooting, Is.False);
            Assert.That(_session.IsEngaged, Is.False);   // the skipping press never Engages

            Tick(0.5);
            Tick(0.6, engage: true);
            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void Boot_Running_StopStillWorks()
        {
            _session.StartBoot(0);
            Tick(0.2, stop: true);

            Assert.That(_stops, Is.EqualTo(3));
        }

        [Test]
        public void Boot_Running_HudStateReportsElapsedAndEnds()
        {
            _session.StartBoot(10);
            var mid = _session.HudState(Robot(), AppMode.Ar, 11);
            var after = _session.HudState(Robot(), AppMode.Ar, 12.5);

            Assert.That(mid.IsBooting, Is.True);
            Assert.That(mid.BootElapsedSeconds, Is.EqualTo(1).Within(1e-9));
            Assert.That(after.IsBooting, Is.False);
        }

        [Test]
        public void Boot_ButtonHeldAtStart_SkipsOnlyAfterReleaseAndNewPress()
        {
            _session.StartBoot(0);
            Tick(0.1, anyButton: true);   // held since before the boot began
            Tick(0.2, anyButton: true);
            Assert.That(_session.IsBooting, Is.True);

            Tick(0.3);   // let go
            Tick(0.4, anyButton: true);   // pressed again

            Assert.That(_session.IsBooting, Is.False);
        }

        [Test]
        public void HudState_ModeGiven_FollowsIt()
        {
            Assert.That(_session.HudState(Robot(), AppMode.Game, 0).Mode, Is.EqualTo(AppMode.Game));
            Assert.That(_session.HudState(Robot(), AppMode.Ar, 0).Mode, Is.EqualTo(AppMode.Ar));
        }

        [Test]
        public void Boot_NotStarted_DoesNotGateEngage()
        {
            Tick(0.1, engage: true);

            Assert.That(_session.IsEngaged, Is.True);
        }

        [Test]
        public void BootLook_AnyTime_BlackNeverExceedsHalfASecond()
        {
            Assert.That(HudBootLook.BlackAlpha(0), Is.EqualTo(1f));
            Assert.That(HudBootLook.BlackAlpha(HudBootLook.MaxBlackSeconds), Is.EqualTo(0f));
            for (var t = HudBootLook.MaxBlackSeconds; t < 3; t += 0.01)
                Assert.That(HudBootLook.BlackAlpha(t), Is.EqualTo(0f), $"t={t}");
        }

        [Test]
        public void BootLook_FramesTimeline_FlickerThenStayOn()
        {
            var alphas = Enumerable.Range(35, 65).Select(i => HudBootLook.FrameAlpha(i / 100.0))
                .Distinct().ToList();

            Assert.That(alphas.Count, Is.GreaterThan(2));   // it flickers
            Assert.That(HudBootLook.FrameAlpha(1.0), Is.EqualTo(1f));
            Assert.That(HudBootLook.FrameAlpha(1.9), Is.EqualTo(1f));
        }

        [Test]
        public void BootLook_TicksTimeline_ComeOnlineInOrder()
        {
            Assert.That(HudBootLook.IsTickRevealed(0, 0.9), Is.False);
            Assert.That(HudBootLook.IsTickRevealed(0, 1.0), Is.True);
            Assert.That(HudBootLook.IsTickRevealed(2, 1.5), Is.False);
            Assert.That(HudBootLook.IsTickRevealed(2, 1.7), Is.True);
        }

        // ----- HUD Notices -----

        private static TeleopHudState State(bool engaged = false, int error = 0,
            bool link = true, bool latched = false,
            TeleopEndReason end = TeleopEndReason.None) =>
            new TeleopHudState
            {
                IsEngaged = engaged, ErrorId = error, LinkAlive = link, StopLatched = latched,
                LastEnd = end,
            };

        [Test]
        public void Notices_FirstState_RaisesNone()
        {
            var notices = new HudNotices();
            notices.Observe(State(error: 5, link: false), 0);

            Assert.That(notices.Active, Is.Empty);
        }

        [Test]
        public void Notices_EngageStopAndError_UseShortEnglishLabels()
        {
            var notices = new HudNotices();
            notices.Observe(State(), 0);
            notices.Observe(State(engaged: true), 1);
            notices.Observe(State(engaged: false, end: TeleopEndReason.Stopped), 2);
            notices.Observe(State(error: 23, end: TeleopEndReason.Stopped), 3);

            Assert.That(notices.Active.Select(notice => notice.Text),
                Is.EqualTo(new[] { "ENGAGED", "STOP", "ERR 23" }));
            Assert.That(notices.Active.Last().Kind, Is.EqualTo(HudNoticeKind.Error));
        }

        [Test]
        public void Notices_TwoRaised_EachFadesOnItsOwn()
        {
            var notices = new HudNotices();
            notices.Observe(State(), 0);
            notices.Observe(State(engaged: true), 1);
            notices.Observe(State(error: 7, engaged: true), 2);
            notices.Observe(State(error: 7, engaged: true), 1 + HudNotices.LifeSeconds - 0.1);

            Assert.That(notices.Active.Count, Is.EqualTo(2));
            Assert.That(notices.Active[0].Alpha, Is.LessThan(notices.Active[1].Alpha));

            notices.Observe(State(error: 7, engaged: true), 1 + HudNotices.LifeSeconds + 0.1);
            Assert.That(notices.Active.Select(notice => notice.Text),
                Is.EqualTo(new[] { "ERR 7" }));
        }

        [Test]
        public void Notices_LinkLost_IsAWarningAndRaisedEventCarriesKind()
        {
            var notices = new HudNotices();
            var kinds = new System.Collections.Generic.List<HudNoticeKind>();
            notices.Raised += kinds.Add;
            notices.Observe(State(), 0);
            notices.Observe(State(link: false), 1);

            Assert.That(notices.Active.Single().Text, Is.EqualTo("LINK LOST"));
            Assert.That(kinds, Is.EqualTo(new[] { HudNoticeKind.Warning }));
        }

        // ----- Chimes -----

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Chime_Synthesized_HasLengthAndStaysWithinRange(int which)
        {
            var samples = which == 0 ? HudChime.Boot()
                : which == 1 ? HudChime.Notice() : HudChime.Error();

            Assert.That(samples.Length, Is.GreaterThan(HudChime.SampleRate / 10));
            Assert.That(samples.Max(Math.Abs), Is.InRange(0.1f, 1f));
            Assert.That(samples.Any(float.IsNaN), Is.False);
            Assert.That(Math.Abs(samples[0]), Is.LessThan(0.05f));
        }

        [Test]
        public void Chime_ErrorVersusNotice_DiffersAndIsLower()
        {
            var notice = HudChime.Notice();
            var error = HudChime.Error();

            Assert.That(error, Is.Not.EqualTo(notice));
            Assert.That(ZeroCrossingsPerSecond(error), Is.LessThan(ZeroCrossingsPerSecond(notice)));
        }

        private static double ZeroCrossingsPerSecond(float[] samples)
        {
            var crossings = 0;
            for (var i = 1; i < samples.Length; i++)
                if ((samples[i - 1] < 0) != (samples[i] < 0)) crossings++;
            return crossings / (samples.Length / (double)HudChime.SampleRate);
        }
    }
}
