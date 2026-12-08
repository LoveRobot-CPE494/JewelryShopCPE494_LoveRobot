using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>One Staff command and the key path it uses now.</summary>
    public readonly struct ShortcutEntry
    {
        /// <summary>Names the command and its slot, such as "Run (2)".</summary>
        public ShortcutEntry(string command, string path)
        {
            Command = command;
            Path = path;
        }

        /// <summary>The command's label.</summary>
        public string Command { get; }

        /// <summary>The Input System control path, such as "&lt;Keyboard&gt;/w".</summary>
        public string Path { get; }
    }

    /// <summary>What a pressed key means to a rebind in progress.</summary>
    public enum RebindOutcome { Accepted, Unchanged, Reserved, Conflict }

    /// <summary>The outcome and, when the key is refused, the sentence that explains why.</summary>
    public readonly struct RebindVerdict
    {
        /// <summary>Pairs an outcome with its message.</summary>
        public RebindVerdict(RebindOutcome outcome, string message, string conflictingCommand)
        {
            Outcome = outcome;
            Message = message;
            ConflictingCommand = conflictingCommand;
        }

        /// <summary>What to do with the key.</summary>
        public RebindOutcome Outcome { get; }

        /// <summary>Why a key was refused; empty otherwise.</summary>
        public string Message { get; }

        /// <summary>The command that already uses the key; null unless Conflict.</summary>
        public string ConflictingCommand { get; }
    }

    /// <summary>Which keys a Staff command may take (spec 041, ADR-0028 amendment).</summary>
    public static class ShortcutRebindRules
    {
        /// <summary>The key path the menu keeps for itself.</summary>
        public const string ReservedPath = "<Keyboard>/escape";

        /// <summary>
        /// Judges <paramref name="candidatePath"/> for the binding now on
        /// <paramref name="currentPath"/> against every other Staff entry; the entry for the
        /// binding being changed may be in the list, and is skipped by its path.
        /// </summary>
        public static RebindVerdict Evaluate(string candidatePath, string currentPath,
            IEnumerable<ShortcutEntry> staffEntries, Func<string, string> keyName)
        {
            if (Same(candidatePath, ReservedPath))
                return new RebindVerdict(RebindOutcome.Reserved,
                    "Escape is reserved for the menu. Press another key.", null);
            if (Same(candidatePath, currentPath))
                return new RebindVerdict(RebindOutcome.Unchanged, "", null);
            foreach (var entry in staffEntries)
                if (Same(candidatePath, entry.Path))
                    return new RebindVerdict(RebindOutcome.Conflict,
                        $"{keyName(candidatePath)} is already used by {entry.Command}. " +
                        "Press another key, or Escape to cancel.", entry.Command);
            return new RebindVerdict(RebindOutcome.Accepted, "", null);
        }

        private static bool Same(string a, string b) =>
            string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
