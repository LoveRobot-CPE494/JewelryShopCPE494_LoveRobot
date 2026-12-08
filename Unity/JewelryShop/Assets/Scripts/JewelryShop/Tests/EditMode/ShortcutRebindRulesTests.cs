using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class ShortcutRebindRulesTests
    {
        private static readonly List<ShortcutEntry> s_entries = new List<ShortcutEntry>
        {
            new ShortcutEntry("Move forward", "<Keyboard>/w"),
            new ShortcutEntry("Run (1)", "<Keyboard>/leftShift"),
            new ShortcutEntry("Run (2)", "<Keyboard>/rightShift"),
            new ShortcutEntry("Microphone", "<Keyboard>/t"),
        };

        private static string KeyName(string path) => path.Substring(path.LastIndexOf('/') + 1)
            .ToUpperInvariant();

        private static RebindVerdict Check(string candidate, string current = "<Keyboard>/t") =>
            ShortcutRebindRules.Evaluate(candidate, current, s_entries, KeyName);

        [Test]
        public void Evaluate_UnusedKey_IsAccepted()
        {
            var verdict = Check("<Keyboard>/q");
            Assert.That(verdict.Outcome, Is.EqualTo(RebindOutcome.Accepted));
        }

        [Test]
        public void Evaluate_Escape_IsReservedForTheMenu()
        {
            var verdict = Check("<Keyboard>/escape");
            Assert.That(verdict.Outcome, Is.EqualTo(RebindOutcome.Reserved));
            Assert.That(verdict.Message, Does.Contain("Escape").And.Contain("menu"));
        }

        [Test]
        public void Evaluate_KeyOfAnotherCommand_NamesTheConflictAndKeepsListening()
        {
            var verdict = Check("<Keyboard>/w");
            Assert.That(verdict.Outcome, Is.EqualTo(RebindOutcome.Conflict));
            Assert.That(verdict.ConflictingCommand, Is.EqualTo("Move forward"));
            Assert.That(verdict.Message, Does.Contain("W").And.Contain("Move forward"));
        }

        [Test]
        public void Evaluate_ConflictIgnoresCase()
        {
            Assert.That(Check("<Keyboard>/W").Outcome, Is.EqualTo(RebindOutcome.Conflict));
        }

        [Test]
        public void Evaluate_OtherSlotOfTheSameCommand_IsAConflict()
        {
            var verdict = Check("<Keyboard>/rightShift", "<Keyboard>/leftShift");
            Assert.That(verdict.Outcome, Is.EqualTo(RebindOutcome.Conflict));
            Assert.That(verdict.ConflictingCommand, Is.EqualTo("Run (2)"));
        }

        [Test]
        public void Evaluate_SameKeyAsTheCurrentBinding_IsUnchanged()
        {
            Assert.That(Check("<Keyboard>/t").Outcome, Is.EqualTo(RebindOutcome.Unchanged));
        }
    }
}
