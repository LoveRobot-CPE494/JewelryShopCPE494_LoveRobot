using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelryShop.ShortcutConfig
{
    /// <summary>
    /// The Staff Console's view of the Shortcut Config (ADR-0028, amended for Staff runtime
    /// overrides): hands out Shortcuts copies, keeps the Staff's own key overrides (saved apart,
    /// Staff map only) on all of them, and suspends the Staff map while the in-game menu is up.
    /// Static like MusicStore: every Staff consumer owns its own copy.
    /// </summary>
    public static class StaffShortcuts
    {
        private static readonly List<Shortcuts> s_instances = new List<Shortcuts>();
        private static readonly HashSet<Shortcuts> s_unblockable = new HashSet<Shortcuts>();
        private static readonly Dictionary<Shortcuts, List<InputAction>> s_suspended =
            new Dictionary<Shortcuts, List<InputAction>>();

        /// <summary>PlayerPrefs key of the Staff's overrides as Input System JSON (tests swap it).</summary>
        public static string PrefsKey { get; set; } = "JewelryShop.Staff.BindingOverrides";

        /// <summary>True while the Staff map is suspended.</summary>
        public static bool IsBlocked { get; private set; }

        /// <summary>True while the Staff has saved at least one override.</summary>
        public static bool HasOverrides => PlayerPrefs.HasKey(PrefsKey);

        /// <summary>Raised after a rebind or a reset; hints read their keys again.</summary>
        public static event Action Changed;

        /// <summary>
        /// A new Shortcuts copy with the saved overrides on it. A blockable copy is suspended by
        /// <see cref="SetBlocked"/>; the menu's own copy must not be, or Escape would stop working.
        /// </summary>
        public static Shortcuts Create(bool isBlockable = true)
        {
            var shortcuts = new Shortcuts();
            var json = PlayerPrefs.GetString(PrefsKey, "");
            if (json.Length > 0) shortcuts.Staff.Get().LoadBindingOverridesFromJson(json);
            s_instances.Add(shortcuts);
            if (!isBlockable) s_unblockable.Add(shortcuts);
            return shortcuts;
        }

        /// <summary>
        /// Moves one Staff binding to <paramref name="newPath"/> on every copy, saves it and
        /// raises <see cref="Changed"/>.
        /// </summary>
        public static void Rebind(Guid bindingId, string newPath)
        {
            Prune();
            // A copy of its own carries the saved overrides when no consumer copy is alive.
            var probe = s_instances.Count > 0 ? null : Create();
            if (probe != null) s_instances.Remove(probe);
            var copies = probe != null ? new List<Shortcuts> { probe } : s_instances;
            foreach (var shortcuts in copies) Override(shortcuts, bindingId, newPath);
            PlayerPrefs.SetString(PrefsKey, copies[0].Staff.Get().SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
            if (probe != null) UnityEngine.Object.DestroyImmediate(probe.asset);
            Changed?.Invoke();
        }

        /// <summary>Drops every override: shipped keys on every copy, nothing saved.</summary>
        public static void ResetAll()
        {
            Prune();
            foreach (var shortcuts in s_instances)
                shortcuts.Staff.Get().RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Suspends (true) or restores (false) the Staff actions that were enabled, on every
        /// blockable copy.
        /// </summary>
        public static void SetBlocked(bool isBlocked)
        {
            if (isBlocked == IsBlocked) return;
            IsBlocked = isBlocked;
            Prune();
            foreach (var shortcuts in s_instances)
            {
                if (s_unblockable.Contains(shortcuts)) continue;
                if (isBlocked)
                {
                    var enabled = new List<InputAction>();
                    foreach (var action in shortcuts.Staff.Get().actions)
                        if (action.enabled) { enabled.Add(action); action.Disable(); }
                    s_suspended[shortcuts] = enabled;
                }
                else if (s_suspended.TryGetValue(shortcuts, out var enabled))
                {
                    foreach (var action in enabled) action.Enable();
                }
            }
            if (!isBlocked) s_suspended.Clear();
        }

        /// <summary>Forgets every copy; also runs at startup, as Domain Reload may be off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetRuntimeState()
        {
            s_instances.Clear();
            s_unblockable.Clear();
            s_suspended.Clear();
            IsBlocked = false;
            Changed = null;
        }

        private static void Prune()
        {
            s_instances.RemoveAll(s => s.asset == null);
            s_unblockable.RemoveWhere(s => s.asset == null);
        }

        private static void Override(Shortcuts shortcuts, Guid bindingId, string newPath)
        {
            foreach (var action in shortcuts.Staff.Get().actions)
            {
                var bindings = action.bindings;
                for (var i = 0; i < bindings.Count; i++)
                    if (bindings[i].id == bindingId)
                    {
                        action.ApplyBindingOverride(i, newPath);
                        return;
                    }
            }
            Debug.LogWarning($"StaffShortcuts: no Staff binding {bindingId}; nothing rebound.");
        }
    }
}
