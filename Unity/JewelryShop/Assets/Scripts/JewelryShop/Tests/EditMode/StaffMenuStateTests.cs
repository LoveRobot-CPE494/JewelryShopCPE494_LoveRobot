using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class StaffMenuStateTests
    {
        private StaffMenuState _menu;

        [SetUp] public void SetUp() => _menu = new StaffMenuState();

        [Test]
        public void New_StartsClosedAndUnblocked()
        {
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Closed));
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.None));
            Assert.That(_menu.IsInputBlocked, Is.False);
        }

        [Test]
        public void PressEscape_WhenClosed_OpensTheMainScreen()
        {
            _menu.PressEscape();
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Main));
            Assert.That(_menu.IsInputBlocked, Is.True);
        }

        [Test]
        public void PressEscape_OnTheMainScreen_Closes()
        {
            _menu.OpenMenu();
            _menu.PressEscape();
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Closed));
            Assert.That(_menu.IsInputBlocked, Is.False);
        }

        [TestCase(StaffMenuScreen.Shortcuts)]
        [TestCase(StaffMenuScreen.Settings)]
        public void PressEscape_OnASubScreen_BacksOutToMain(StaffMenuScreen screen)
        {
            _menu.OpenMenu();
            _menu.Show(screen);
            _menu.PressEscape();
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Main));
        }

        [Test]
        public void OpenMenu_WhenAlreadyOnASubScreen_KeepsTheScreen()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Settings);
            _menu.OpenMenu();
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Settings));
        }

        [Test]
        public void CloseMenu_FromASubScreen_ClosesEverything()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Shortcuts);
            _menu.BeginKeyCapture();
            _menu.CloseMenu();
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Closed));
            Assert.That(_menu.IsCapturingKey, Is.False);
            Assert.That(_menu.IsInputBlocked, Is.False);
        }

        [Test]
        public void PressEscape_WhileCapturingAKey_OnlyCancelsTheCapture()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Shortcuts);
            _menu.BeginKeyCapture();
            Assert.That(_menu.IsInputBlocked, Is.True);

            _menu.PressEscape();

            Assert.That(_menu.IsCapturingKey, Is.False);
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Shortcuts));
        }

        [Test]
        public void BeginKeyCapture_OutsideTheShortcutsScreen_IsIgnored()
        {
            _menu.OpenMenu();
            _menu.BeginKeyCapture();
            Assert.That(_menu.IsCapturingKey, Is.False);
        }

        [Test]
        public void RequestExit_WhenClosed_BlocksInputUntilEscapeDismissesIt()
        {
            _menu.RequestExit();
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.Exit));
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Closed));
            Assert.That(_menu.IsInputBlocked, Is.True);

            _menu.PressEscape();

            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.None));
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Closed));
            Assert.That(_menu.IsInputBlocked, Is.False);
        }

        [Test]
        public void PressEscape_OnTheExitDialog_KeepsTheScreenBehindIt()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Settings);
            _menu.RequestExit();
            _menu.PressEscape();
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.None));
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Settings));
        }

        [Test]
        public void RequestExit_WhileCapturingAKey_CancelsTheCapture()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Shortcuts);
            _menu.BeginKeyCapture();
            _menu.RequestExit();
            Assert.That(_menu.IsCapturingKey, Is.False);
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.Exit));
        }

        [Test]
        public void RequestResetShortcuts_OnTheShortcutsScreen_ShowsTheConfirmation()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Shortcuts);
            _menu.RequestResetShortcuts();
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.ResetShortcuts));
            _menu.PressEscape();
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.None));
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Shortcuts));
        }

        [Test]
        public void RequestResetShortcuts_OutsideTheShortcutsScreen_IsIgnored()
        {
            _menu.OpenMenu();
            _menu.RequestResetShortcuts();
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.None));
        }

        [Test]
        public void BeginKeyCapture_WhileADialogIsOpen_IsIgnored()
        {
            _menu.OpenMenu();
            _menu.Show(StaffMenuScreen.Shortcuts);
            _menu.RequestResetShortcuts();
            _menu.BeginKeyCapture();
            Assert.That(_menu.IsCapturingKey, Is.False);
        }

        [Test]
        public void DismissDialog_ClearsTheDialogOnly()
        {
            _menu.OpenMenu();
            _menu.RequestExit();
            _menu.DismissDialog();
            Assert.That(_menu.Dialog, Is.EqualTo(StaffMenuDialog.None));
            Assert.That(_menu.Screen, Is.EqualTo(StaffMenuScreen.Main));
        }
    }
}
