using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>The Engage Arrow in the Teleop HUD state (ADR-0026, #587): frames in, HUD state
    /// out.</summary>
    [TestFixture]
    public sealed class EngageArrowTests
    {
        private const double FrameSeconds = 0.1;

        private TeleopSession _session;
        private TeleopFrame _frame;
        private List<string> _sent;

        [SetUp]
        public void SetUp()
        {
            _session = new TeleopSession();
            _sent = new List<string>();
            _session.Sent += _sent.Add;
            _frame = new TeleopFrame
            {
                IsTracked = true, X = 0.1f, Y = 1.2f, Z = 0.3f, ForwardX = 1f, ForwardZ = 0f,
                IsUserPresent = true, HasFocus = true,
            };
        }

        private EngageArrow Arrow() =>
            _session.HudState(new RobotPanelView(), AppMode.Ar, _frame.Time).EngageArrow;

        private void Tick(bool engage = false, bool stop = false)
        {
            _frame.Time += FrameSeconds;
            _frame.IsEngageHeld = engage;
            _frame.IsStopHeld = stop;
            _session.Tick(_frame);
        }

        private void Press(bool stop = false)
        {
            Tick(engage: !stop, stop: stop);
            Tick();
        }

        private string LastEngage() => _sent.FindLast(m => m.Contains("engage"));

        [Test]
        public void HudState_TrackedFrameWhileNotEngaged_HasNoArrow()
        {
            Press();
            Press();   // Released
            Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(Arrow(), Is.Null);
        }

        [Test]
        public void HudState_Engaged_CarriesControllerPositionAndYaw()
        {
            Press();

            var arrow = Arrow();
            Assert.That(arrow, Is.Not.Null);
            Assert.That(arrow.X, Is.EqualTo(0.1f));
            Assert.That(arrow.Y, Is.EqualTo(1.2f));
            Assert.That(arrow.Z, Is.EqualTo(0.3f));
            Assert.That(arrow.YawDegrees, Is.EqualTo(90f).Within(1e-3f));
        }

        [Test]
        public void HudState_Yaw_EqualsTheYawSentInEngage()
        {
            Press();

            Assert.That(LastEngage(),
                Is.EqualTo(TeleopMessages.Engage(0.1f, 1.2f, 0.3f, Arrow().YawDegrees, 1f)));
        }

        [Test]
        public void HudState_AimNotTracked_YawIsZeroLikeTheEngageMessage()
        {
            _frame.ForwardX = 0f;
            _frame.ForwardZ = 0f;   // no usable aim: the session falls back to yaw 0
            Press();

            Assert.That(Arrow().YawDegrees, Is.EqualTo(0f));
            Assert.That(LastEngage(),
                Is.EqualTo(TeleopMessages.Engage(0.1f, 1.2f, 0.3f, 0f, 1f)));
        }

        [Test]
        public void HudState_HandMoves_ArrowStaysWhereItWasPlaced()
        {
            Press();
            _frame.X = 0.13f;   // within the session's per-frame jump limit
            _frame.Z = 0.32f;
            _frame.ForwardX = 0f;
            _frame.ForwardZ = 1f;
            Tick();

            var arrow = Arrow();
            Assert.That(arrow.X, Is.EqualTo(0.1f));
            Assert.That(arrow.Z, Is.EqualTo(0.3f));
            Assert.That(arrow.YawDegrees, Is.EqualTo(90f).Within(1e-3f));
        }

        [Test]
        public void HudState_AfterReleaseByA_ArrowIsGone()
        {
            Press();
            Press();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(Arrow(), Is.Null);
        }

        [Test]
        public void HudState_AfterStop_ArrowIsGone()
        {
            Press();
            Press(stop: true);

            Assert.That(Arrow(), Is.Null);
        }

        [Test]
        public void HudState_AfterTrackingLost_ArrowIsGone()
        {
            Press();
            _frame.IsTracked = false;
            for (var i = 0; i < 20; i++) Tick();

            Assert.That(_session.IsEngaged, Is.False);
            Assert.That(Arrow(), Is.Null);
        }

        [Test]
        public void HudState_AfterInterrupt_ArrowIsGone()
        {
            Press();
            _session.Interrupt();

            Assert.That(Arrow(), Is.Null);
        }

        [Test]
        public void HudState_SecondEngage_ReplacesTheArrow()
        {
            Press();
            Press();   // Released
            _frame.X = -0.4f;
            _frame.ForwardX = 0f;
            _frame.ForwardZ = -1f;
            Press();

            var arrow = Arrow();
            Assert.That(arrow.X, Is.EqualTo(-0.4f));
            Assert.That(arrow.YawDegrees, Is.EqualTo(180f).Within(1e-3f));
        }
    }
}
