using JewelryShop.ShortcutConfig;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    /// <summary>Staff input blocking (ADR-0028 amendment): the menu suspends the Staff map.</summary>
    [TestFixture]
    public sealed class StaffShortcutsTests
    {
        private Shortcuts _first;
        private Shortcuts _second;

        [SetUp]
        public void SetUp()
        {
            StaffShortcuts.ResetRuntimeState();
            _first = StaffShortcuts.Create();
            _second = StaffShortcuts.Create();
        }

        [TearDown]
        public void TearDown()
        {
            StaffShortcuts.ResetRuntimeState();
            // Dispose() calls Destroy, which edit mode forbids.
            Object.DestroyImmediate(_first.asset);
            Object.DestroyImmediate(_second.asset);
        }

        [Test]
        public void SetBlocked_True_DisablesTheEnabledStaffActionsOfEveryInstance()
        {
            _first.Staff.Enable();
            _second.Staff.MicToggle.Enable();

            StaffShortcuts.SetBlocked(true);

            Assert.That(StaffShortcuts.IsBlocked, Is.True);
            Assert.That(_first.Staff.Move.enabled, Is.False);
            Assert.That(_first.Staff.Gesture1.enabled, Is.False);
            Assert.That(_second.Staff.MicToggle.enabled, Is.False);
        }

        [Test]
        public void SetBlocked_False_EnablesOnlyWhatWasEnabledBefore()
        {
            _first.Staff.Move.Enable();
            StaffShortcuts.SetBlocked(true);

            StaffShortcuts.SetBlocked(false);

            Assert.That(StaffShortcuts.IsBlocked, Is.False);
            Assert.That(_first.Staff.Move.enabled, Is.True);
            Assert.That(_first.Staff.Jump.enabled, Is.False);
        }

        [Test]
        public void SetBlocked_SameValueTwice_DoesNotForgetWhatWasEnabled()
        {
            _first.Staff.Move.Enable();
            StaffShortcuts.SetBlocked(true);
            StaffShortcuts.SetBlocked(true);

            StaffShortcuts.SetBlocked(false);

            Assert.That(_first.Staff.Move.enabled, Is.True);
        }

        [Test]
        public void SetBlocked_AfterAnInstanceWasDestroyed_SkipsIt()
        {
            _first.Staff.Move.Enable();
            _second.Staff.Move.Enable();
            Object.DestroyImmediate(_first.asset);

            Assert.DoesNotThrow(() => StaffShortcuts.SetBlocked(true));
            Assert.That(_second.Staff.Move.enabled, Is.False);
            Assert.DoesNotThrow(() => StaffShortcuts.SetBlocked(false));
            Assert.That(_second.Staff.Move.enabled, Is.True);

            _first = new Shortcuts(); // TearDown destroys it
        }
    }
}
