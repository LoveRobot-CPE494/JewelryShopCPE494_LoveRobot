using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>AR and Game Mode switching (ADR-0026): the link stops cleanly before AR loads.</summary>
    [TestFixture]
    public sealed class ModeSwitcherTests
    {
        private sealed class FakeHost : IModeSwitchHost
        {
            public readonly List<string> Calls = new List<string>();
            public bool LinkShutDown;
            public bool LoadThrows;
            public void BeginLinkShutdown() => Calls.Add("shutdown");
            public bool IsLinkShutDown => LinkShutDown;
            public void LoadScene(AppMode mode)
            {
                if (LoadThrows) throw new System.InvalidOperationException("no such scene");
                Calls.Add("load " + mode);
            }
        }

        private FakeHost _host;

        [SetUp] public void SetUp() => _host = new FakeHost();

        [Test]
        public void Request_TheCurrentMode_DoesNothing()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host);
            switcher.Request(AppMode.Game);
            switcher.Tick(1f);
            Assert.That(_host.Calls, Is.Empty);
            Assert.That(switcher.IsSwitching, Is.False);
        }

        [Test]
        public void Request_Ar_ShutsTheLinkDownThenLoadsOnceItStopped()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host);
            var timedOut = 0;
            switcher.ShutdownTimedOut += () => timedOut++;
            switcher.Request(AppMode.Ar);
            switcher.Tick(0.016f);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown" }));

            _host.LinkShutDown = true;
            switcher.Tick(0.016f);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown", "load Ar" }));
            Assert.That(timedOut, Is.EqualTo(0));
        }

        [Test]
        public void Tick_LoadsOnlyOnce()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host);
            _host.LinkShutDown = true;
            switcher.Request(AppMode.Ar);
            switcher.Tick(0.016f);
            switcher.Tick(0.016f);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown", "load Ar" }));
        }

        [Test]
        public void Tick_AStuckShutdown_LoadsAnywayAfterTheLimit()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host, 2f);
            var timedOut = 0;
            switcher.ShutdownTimedOut += () => timedOut++;
            switcher.Request(AppMode.Ar);
            switcher.Tick(1.9f);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown" }));
            switcher.Tick(0.2f);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown", "load Ar" }));
            Assert.That(timedOut, Is.EqualTo(1));
        }

        [Test]
        public void Load_ThatFails_RaisesLoadFailedAndAllowsANewRequest()
        {
            var switcher = new ModeSwitcher(AppMode.Ar, _host);
            System.Exception failure = null;
            switcher.LoadFailed += e => failure = e;
            _host.LoadThrows = true;

            switcher.Request(AppMode.Game);

            Assert.That(failure, Is.Not.Null);
            Assert.That(switcher.IsSwitching, Is.False);
            _host.LoadThrows = false;
            switcher.Request(AppMode.Game);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "load Game" }));
            Assert.That(switcher.IsSwitching, Is.True);
        }

        [Test]
        public void Tick_AfterAFailedArLoad_DoesNotRetryUntilRequestedAgain()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host);
            switcher.Request(AppMode.Ar);
            _host.LinkShutDown = true;
            _host.LoadThrows = true;
            switcher.Tick(0.016f);
            switcher.Tick(0.016f);
            Assert.That(switcher.IsSwitching, Is.False);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown" }));
        }

        [Test]
        public void Request_Game_FromAr_LoadsTheStorefrontWithoutTouchingTheLink()
        {
            var switcher = new ModeSwitcher(AppMode.Ar, _host);
            switcher.Request(AppMode.Game);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "load Game" }));
        }

        [Test]
        public void Request_WhileSwitching_IsIgnored()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host);
            switcher.Request(AppMode.Ar);
            switcher.Request(AppMode.Game);
            switcher.Request(AppMode.Ar);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown" }));
        }

        [TestCase(AppMode.Ar, true, false, true)]
        [TestCase(AppMode.Game, false, true, false)]
        public void RightMenu_MarksTheCurrentModeAndEnablesHomeInArOnly(
            AppMode current, bool arIsCurrent, bool gameIsCurrent, bool homeIsEnabled)
        {
            var slots = RightHandMenu.Build(current, _ => { }, () => { });
            Assert.That(slots.Count, Is.EqualTo(3));
            Assert.That(slots[0].Label, Is.EqualTo("AR"));
            Assert.That(slots[0].IsCurrent, Is.EqualTo(arIsCurrent));
            Assert.That(slots[1].Label, Is.EqualTo("Game"));
            Assert.That(slots[1].IsCurrent, Is.EqualTo(gameIsCurrent));
            Assert.That(slots[2].Label, Is.EqualTo("Home"));
            Assert.That(slots[2].IsCurrent, Is.False);
            Assert.That(slots[2].IsEnabled, Is.EqualTo(homeIsEnabled));
            Assert.That(slots[2].Reason, Is.EqualTo(homeIsEnabled ? null : "AR Mode only"));
        }

        [TestCase(AppMode.Ar, 1)]
        [TestCase(AppMode.Game, 0)]
        public void RightMenu_SelectingHome_AsksForHomeInArOnly(AppMode current, int expected)
        {
            var homes = 0;
            var menu = new HandMenu(RightHandMenu.Build(current, _ => { }, () => homes++),
                HandMenuTuning.Default);
            menu.Open();
            // Home is at the right.
            menu.Tick(1f, 0f, 0.2f); menu.Tick(0f, 0f, 0.016f);
            Assert.That(homes, Is.EqualTo(expected));
        }

        [Test]
        public void RightMenu_SelectingAModeAsksTheSwitcher_AndTheCurrentOneIsInert()
        {
            var switcher = new ModeSwitcher(AppMode.Game, _host);
            var menu = new HandMenu(RightHandMenu.Build(AppMode.Game, switcher.Request, () => { }),
                HandMenuTuning.Default);
            menu.Open();
            // Game is at the top and current: nothing happens, the menu stays open.
            menu.Tick(0f, 1f, 0.2f); menu.Tick(0f, 0f, 0.016f);
            Assert.That(_host.Calls, Is.Empty);
            Assert.That(menu.IsOpen, Is.True);
            // AR is at the left.
            menu.Tick(-1f, 0f, 0.2f); menu.Tick(0f, 0f, 0.016f);
            Assert.That(_host.Calls, Is.EqualTo(new[] { "shutdown" }));
        }
    }
}
