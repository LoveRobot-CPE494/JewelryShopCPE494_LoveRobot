using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class DoorLogicTests
    {
        private const float StepSeconds = 0.1f;

        private static void Run(DoorLogic door, bool isAnyInRange, float seconds)
        {
            int steps = (int)(seconds / StepSeconds + 0.5f);
            for (int i = 0; i < steps; i++) door.Tick(isAnyInRange, StepSeconds);
        }

        [Test]
        public void Tick_AvatarInRange_FullyOpenAfterEightTenths()
        {
            var door = new DoorLogic();
            Run(door, true, 0.8f);
            Assert.That(door.OpenFraction, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void Tick_Opening_IsEasedInAndOut()
        {
            var door = new DoorLogic();
            Run(door, true, 0.2f);
            Assert.That(door.OpenFraction, Is.LessThan(0.25f)); // linear would be 0.25
            Run(door, true, 0.4f);
            Assert.That(door.OpenFraction, Is.GreaterThan(0.75f)); // at 0.6 s linear is 0.75
        }

        [Test]
        public void Tick_AvatarStaysInRange_StaysOpen()
        {
            var door = new DoorLogic();
            Run(door, true, 10f);
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
            Assert.That(door.IsDoorwayOpen, Is.True);
        }

        [Test]
        public void Tick_AvatarInRangeThroughDelayWindowAndMidSwing_NeverCloses()
        {
            var door = new DoorLogic();
            Run(door, true, 0.4f);
            Run(door, false, 1.0f);   // leaves, but the opening runs on
            Run(door, true, 0.5f);    // back before the 1.5 s delay ends
            Run(door, true, 3f);
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
            Assert.That(door.IsDoorwayOpen, Is.True);
        }

        [Test]
        public void Tick_LastAvatarLeaves_StartsClosingAfterDelay()
        {
            var door = new DoorLogic();
            Run(door, true, 1f);
            Run(door, false, 1.2f);
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
            Run(door, false, 0.6f);
            Assert.That(door.OpenFraction, Is.LessThan(1f));
        }

        [Test]
        public void Tick_AvatarLeavesMidSwing_FinishesOpeningThenClosesAfterDelay()
        {
            var door = new DoorLogic();
            Run(door, true, 0.4f);
            Run(door, false, 0.5f);   // 0.9 s: swing finished despite leaving at 0.4 s
            Assert.That(door.OpenFraction, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(door.IsDoorwayOpen, Is.True);
            Run(door, false, 0.7f);   // 1.2 s since leaving: still open
            Assert.That(door.OpenFraction, Is.EqualTo(1f).Within(1e-3f));
            Run(door, false, 0.6f);   // 1.8 s since leaving: closing
            Assert.That(door.OpenFraction, Is.LessThan(1f));
            Assert.That(door.IsDoorwayOpen, Is.False);
        }

        [Test]
        public void Tick_AvatarReturnsWhileClosing_Reopens()
        {
            var door = new DoorLogic();
            Run(door, true, 1f);
            Run(door, false, 1.9f);
            float midFraction = door.OpenFraction;
            Assert.That(midFraction, Is.InRange(0.01f, 0.99f));
            Run(door, true, 0.2f);
            Assert.That(door.OpenFraction, Is.GreaterThan(midFraction));
            Run(door, true, 1f);
            Assert.That(door.IsDoorwayOpen, Is.True);
        }

        [Test]
        public void Tick_SoundCue_FiresOncePerOpening()
        {
            var door = new DoorLogic();
            int cueCount = 0;
            for (int i = 0; i < 30; i++) if (door.Tick(true, StepSeconds)) cueCount++;
            Assert.That(cueCount, Is.EqualTo(1));
            // closes fully, then a second opening rings once more
            for (int i = 0; i < 60; i++) door.Tick(false, StepSeconds);
            Assert.That(door.OpenFraction, Is.EqualTo(0f));
            for (int i = 0; i < 30; i++) if (door.Tick(true, StepSeconds)) cueCount++;
            Assert.That(cueCount, Is.EqualTo(2));
        }

        [Test]
        public void Tick_SoundCue_NotRepeatedWhenReopeningMidClose()
        {
            var door = new DoorLogic();
            Run(door, true, 1f);
            Run(door, false, 1.9f);
            Assert.That(door.Tick(true, StepSeconds), Is.False);
        }

        [Test]
        public void Tick_ZeroDeltaSeconds_SoundCueFiresOnce()
        {
            var door = new DoorLogic();
            int cueCount = 0;
            for (int i = 0; i < 5; i++) if (door.Tick(true, 0f)) cueCount++;
            Assert.That(cueCount, Is.EqualTo(1));
        }

        [Test]
        public void IsDoorwayOpen_BlockedClosedOpeningAndClosing_OpenOnlyWhenFullyOpen()
        {
            var door = new DoorLogic();
            Assert.That(door.IsDoorwayOpen, Is.False);     // closed
            Run(door, true, 0.5f);
            Assert.That(door.IsDoorwayOpen, Is.False);     // opening
            Run(door, true, 0.5f);
            Assert.That(door.IsDoorwayOpen, Is.True);      // fully open
            Run(door, false, 1.8f);
            Assert.That(door.IsDoorwayOpen, Is.False);     // closing, blocked at once
        }

        [Test]
        public void IsWithinHorizontalRange_AvatarAboveCenter_HeightIgnored()
        {
            // a head 1.6 m up is only 0.5 m away horizontally: in range of 1.2 m
            Assert.That(DoorLogic.IsWithinHorizontalRange(0.3f, 0.4f, 1.2f), Is.True);
            Assert.That(DoorLogic.IsWithinHorizontalRange(1.0f, 1.0f, 1.2f), Is.False);
        }
    }
}
