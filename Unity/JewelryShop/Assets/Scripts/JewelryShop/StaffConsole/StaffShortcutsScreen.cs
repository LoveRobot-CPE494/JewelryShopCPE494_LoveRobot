using System;
using System.Collections.Generic;
using System.Linq;
using JewelryShop.Core;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// The Shortcuts screen (spec 041): one row per Staff binding with its effective key and a
    /// Change button for each keyboard key; mouse inputs are shown for reference only.
    /// </summary>
    internal sealed class StaffShortcutsScreen
    {
        /// <summary>What the capture needs to know about the row being changed.</summary>
        internal readonly struct RowTarget
        {
            internal RowTarget(InputAction action, int bindingIndex, Guid id, string label,
                string currentPath)
            {
                Action = action;
                BindingIndex = bindingIndex;
                Id = id;
                Label = label;
                CurrentPath = currentPath;
            }

            internal InputAction Action { get; }
            internal int BindingIndex { get; }
            internal Guid Id { get; }
            internal string Label { get; }
            internal string CurrentPath { get; }
        }

        private const string KeyboardScheme = "Keyboard&Mouse";

        private sealed class Row
        {
            internal InputAction Action;
            internal Guid Id;
            internal string Label;
            internal bool IsKeyboard;
            internal Text KeyText;
        }

        private readonly Shortcuts _shortcuts;
        private readonly List<Row> _rows = new List<Row>();
        private Text _message;
        private Button _resetButton;

        internal StaffShortcutsScreen(Transform parent, Shortcuts shortcuts,
            Action<RowTarget> onChange, Action onReset, Action onBack)
        {
            _shortcuts = shortcuts;
            var content = StaffMenuUi.ScrollList(parent, 420f);
            foreach (var action in shortcuts.Staff.Get().actions)
            {
                if (!StaffCommandLabels.IsListed(action.name)) continue;
                AddRows(content, action, onChange);
            }
            _message = StaffMenuUi.Label(parent, "", 20, TextAnchor.MiddleLeft, 56f);
            _resetButton = StaffMenuUi.Button(parent, "Reset All to Defaults", onReset);
            StaffMenuUi.Button(parent, "Back", onBack);
            Refresh();
        }

        /// <summary>Reads every key again from the effective bindings.</summary>
        internal void Refresh()
        {
            foreach (var row in _rows)
                row.KeyText.text = KeyOf(row);
        }

        /// <summary>Every keyboard row's label and key, for the conflict check.</summary>
        internal List<ShortcutEntry> Entries() => _rows.Where(r => r.IsKeyboard)
            .Select(r => new ShortcutEntry(r.Label, PathOf(r))).ToList();

        /// <summary>Shows a line under the list; a warning is drawn in amber.</summary>
        internal void SetMessage(string text, bool isWarning)
        {
            _message.text = text;
            _message.color = isWarning ? StaffMenuUi.WarningColor : Color.white;
        }

        /// <summary>Greys out Reset while a key is awaited.</summary>
        internal void SetInteractable(bool isInteractable) =>
            _resetButton.interactable = isInteractable;

        private void AddRows(Transform content, InputAction action, Action<RowTarget> onChange)
        {
            var slots = action.bindings.Where(b => !b.isComposite && !b.isPartOfComposite
                && InScheme(b)).ToList();
            var slot = 0;
            for (var i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite || !InScheme(binding)) continue;
                var part = binding.isPartOfComposite ? binding.name : null;
                var label = StaffCommandLabels.Label(action.name, part,
                    part == null ? slot++ : 0, slots.Count);
                var isKeyboard = binding.path.StartsWith("<Keyboard>");
                var row = new Row { Action = action, Id = binding.id, Label = label,
                    IsKeyboard = isKeyboard };
                var line = StaffMenuUi.Line(content, label);
                StaffMenuUi.Label(line, label, 20).gameObject.AddComponent<LayoutElement>()
                    .flexibleWidth = 1f;
                row.KeyText = StaffMenuUi.Label(line, "", 20, TextAnchor.MiddleCenter);
                row.KeyText.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;
                if (isKeyboard)
                {
                    var index = i;
                    StaffMenuUi.Button(line, "Change", () => onChange(new RowTarget(action,
                        index, row.Id, label, PathOf(row))), 36f, 110f);
                }
                else
                {
                    StaffMenuUi.Label(line, "", 20).gameObject.AddComponent<LayoutElement>()
                        .preferredWidth = 110f;
                }
                _rows.Add(row);
            }
        }

        private static bool InScheme(InputBinding binding) => string.IsNullOrEmpty(binding.groups)
            || binding.groups.Split(';').Contains(KeyboardScheme);

        private static InputBinding BindingOf(Row row) =>
            row.Action.bindings.First(b => b.id == row.Id);

        private static string PathOf(Row row) => BindingOf(row).effectivePath;

        private static string KeyOf(Row row)
        {
            var path = PathOf(row);
            return row.IsKeyboard ? ShortcutKeyName.EnglishKeyName(path)
                : "Mouse " + InputControlPath.ToHumanReadableString(path,
                    InputControlPath.HumanReadableStringOptions.OmitDevice);
        }
    }
}
