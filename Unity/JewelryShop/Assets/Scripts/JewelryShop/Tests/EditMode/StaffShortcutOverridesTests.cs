using System;
using System.Linq;
using JewelryShop.ShortcutConfig;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    /// <summary>Staff runtime overrides (ADR-0028 amendment): saved apart, Staff map only.</summary>
    [TestFixture]
    public sealed class StaffShortcutOverridesTests
    {
        private string _originalKey;
        private Shortcuts _first;
        private Shortcuts _second;
        private int _changedCount;

        [SetUp]
        public void SetUp()
        {
            _originalKey = StaffShortcuts.PrefsKey;
            StaffShortcuts.PrefsKey = "JewelryShop.Test.StaffOverrides";
            PlayerPrefs.DeleteKey(StaffShortcuts.PrefsKey);
            StaffShortcuts.ResetRuntimeState();
            _first = StaffShortcuts.Create();
            _second = StaffShortcuts.Create();
            _changedCount = 0;
            StaffShortcuts.Changed += CountChange;
        }

        [TearDown]
        public void TearDown()
        {
            StaffShortcuts.Changed -= CountChange;
            PlayerPrefs.DeleteKey(StaffShortcuts.PrefsKey);
            StaffShortcuts.PrefsKey = _originalKey;
            StaffShortcuts.ResetRuntimeState();
            UnityEngine.Object.DestroyImmediate(_first.asset);
            UnityEngine.Object.DestroyImmediate(_second.asset);
        }

        private void CountChange() => _changedCount++;

        private static Guid IdOf(Shortcuts shortcuts, string action, int index = 0) =>
            shortcuts.Staff.Get().FindAction(action, true).bindings
                .Where(b => !b.isComposite).ElementAt(index).id;

        private static Guid PartId(Shortcuts shortcuts, string part) =>
            shortcuts.Staff.Move.bindings.Single(b => b.isPartOfComposite && b.name == part).id;

        [Test]
        public void Rebind_ChangesTheKeyOnEveryInstanceAndRaisesChanged()
        {
            StaffShortcuts.Rebind(IdOf(_first, "MicToggle"), "<Keyboard>/q");

            Assert.That(_first.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("Q"));
            Assert.That(_second.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("Q"));
            Assert.That(_changedCount, Is.EqualTo(1));
            Assert.That(StaffShortcuts.HasOverrides, Is.True);
        }

        [Test]
        public void Rebind_ACompositePart_ChangesOnlyThatDirection()
        {
            StaffShortcuts.Rebind(PartId(_first, "up"), "<Keyboard>/i");

            var paths = _second.Staff.Move.bindings.Where(b => b.isPartOfComposite)
                .ToDictionary(b => b.name, b => b.effectivePath);
            Assert.That(paths["up"], Is.EqualTo("<Keyboard>/i"));
            Assert.That(paths["down"], Is.EqualTo("<Keyboard>/s"));
        }

        [Test]
        public void Rebind_WhileTheActionIsEnabled_KeepsItEnabled()
        {
            _second.Staff.Enable();

            StaffShortcuts.Rebind(IdOf(_first, "Gesture2"), "<Keyboard>/n");

            Assert.That(_second.Staff.Gesture2.EnglishKeyName(), Is.EqualTo("N"));
            Assert.That(_second.Staff.Gesture2.enabled, Is.True);
        }

        [Test]
        public void Create_AfterARebind_StartsWithTheSavedKey()
        {
            StaffShortcuts.Rebind(IdOf(_first, "Jump"), "<Keyboard>/b");
            StaffShortcuts.ResetRuntimeState(); // a relaunch forgets the instances, not the prefs

            var relaunched = StaffShortcuts.Create();
            try
            {
                Assert.That(relaunched.Staff.Jump.EnglishKeyName(), Is.EqualTo("B"));
            }
            finally { UnityEngine.Object.DestroyImmediate(relaunched.asset); }
        }

        [Test]
        public void Rebind_SavesStaffOverridesOnly()
        {
            StaffShortcuts.Rebind(IdOf(_first, "MicToggle"), "<Keyboard>/q");

            var json = PlayerPrefs.GetString(StaffShortcuts.PrefsKey);
            Assert.That(json, Does.Contain("Staff/MicToggle"));
            Assert.That(json, Does.Not.Contain("Storefront/"));
            Assert.That(json, Does.Not.Contain("Teleop/"));
            var storefront = _first.Storefront.GemDetails.bindings[0].effectivePath;
            Assert.That(storefront, Is.EqualTo("<Keyboard>/f"));
        }

        [Test]
        public void Rebind_LeavesTheStorefrontAndTeleopKeysAlone()
        {
            StaffShortcuts.Rebind(IdOf(_first, "Focus"), "<Keyboard>/n");
            StaffShortcuts.ResetRuntimeState();
            var relaunched = StaffShortcuts.Create();
            try
            {
                Assert.That(relaunched.Storefront.GemDetails.bindings[0].effectivePath,
                    Is.EqualTo("<Keyboard>/f"));
                Assert.That(relaunched.Teleop.UpDown.bindings
                    .Where(b => b.isPartOfComposite).Select(b => b.effectivePath),
                    Is.EquivalentTo(new[] { "<Keyboard>/f", "<Keyboard>/r" }));
            }
            finally { UnityEngine.Object.DestroyImmediate(relaunched.asset); }
        }

        [Test]
        public void ResetAll_RestoresTheShippedKeysAndForgetsTheSavedOnes()
        {
            StaffShortcuts.Rebind(IdOf(_first, "MicToggle"), "<Keyboard>/q");
            _changedCount = 0;

            StaffShortcuts.ResetAll();

            Assert.That(_first.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("T"));
            Assert.That(_second.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("T"));
            Assert.That(StaffShortcuts.HasOverrides, Is.False);
            Assert.That(PlayerPrefs.HasKey(StaffShortcuts.PrefsKey), Is.False);
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Rebind_WithNoLiveInstance_StillSaves()
        {
            UnityEngine.Object.DestroyImmediate(_first.asset);
            UnityEngine.Object.DestroyImmediate(_second.asset);
            var probe = new Shortcuts();
            var id = probe.Staff.Get().FindAction("Jump").bindings[0].id;
            UnityEngine.Object.DestroyImmediate(probe.asset);

            StaffShortcuts.Rebind(id, "<Keyboard>/b");

            Assert.That(PlayerPrefs.GetString(StaffShortcuts.PrefsKey), Does.Contain("Staff/Jump"));
            _first = new Shortcuts(); // TearDown destroys these
            _second = new Shortcuts();
        }
    }
}
