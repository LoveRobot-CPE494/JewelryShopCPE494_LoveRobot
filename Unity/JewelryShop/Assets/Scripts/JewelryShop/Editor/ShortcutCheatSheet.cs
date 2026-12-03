using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelryShop.Editor
{
    /// <summary>
    /// Writes Docs/unity/SHORTCUTS.md from Shortcuts.inputactions (ADR-0028): one table per map
    /// with the action, its keyboard/mouse binding and its XR binding. A test fails when the page
    /// is stale.
    /// </summary>
    internal static class ShortcutCheatSheet
    {
        internal const string PagePath = "../../../Docs/unity/SHORTCUTS.md";
        private const string KeyboardMouse = "Keyboard&Mouse";
        private const string Xr = "XR";
        private const string Empty = "-";

        [MenuItem("JewelryShop/Write Shortcut Cheat Sheet")]
        internal static void Write()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                XriShortcutRepoint.ShortcutsPath);
            if (asset == null)
            {
                Debug.LogWarning($"Shortcut Cheat Sheet: {XriShortcutRepoint.ShortcutsPath} not found.");
                return;
            }
            var file = Path.GetFullPath(Path.Combine(Application.dataPath, PagePath));
            File.WriteAllText(file, Build(asset), new UTF8Encoding(false));
            Debug.Log($"Shortcut Cheat Sheet: wrote {file}");
        }

        internal static string Build(InputActionAsset asset)
        {
            var sb = new StringBuilder();
            sb.Append("# Shortcut cheat sheet\n\n");
            sb.Append("Generated, do not edit. After changing a binding, run the Unity menu ")
              .Append("`JewelryShop > Write Shortcut Cheat Sheet` and commit this page; ")
              .Append("`ShortcutCheatSheetTests` fails while it is stale. See ADR-0028.\n");
            foreach (var map in asset.actionMaps)
            {
                sb.Append("\n## ").Append(Cell(map.name)).Append("\n\n");
                sb.Append("| Action | Keyboard and mouse | XR |\n|---|---|---|\n");
                foreach (var action in map.actions)
                {
                    var keyboard = new List<string>();
                    var xr = new List<string>();
                    foreach (var (label, groups, path) in Entries(action))
                    {
                        var g = groups.Split(';');
                        // Ungrouped (the Staff and copied XRI maps): decide by the device.
                        var isKeyboard = groups.Length > 0
                            ? g.Contains(KeyboardMouse)
                            : path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>");
                        var isXr = groups.Length > 0 ? g.Contains(Xr) : !isKeyboard;
                        if (isKeyboard) keyboard.Add(label);
                        if (isXr) xr.Add(label);
                    }
                    sb.Append("| ").Append(Cell(action.name)).Append(" | ").Append(Join(keyboard))
                      .Append(" | ").Append(Join(xr)).Append(" |\n");
                }
            }
            return sb.ToString();
        }

        // One entry per plain binding, and one per composite: "WASD (W, S, A, D)".
        // shortcut: a composite's cell follows its first part; upgrade when parts mix schemes.
        private static IEnumerable<(string label, string groups, string path)> Entries(
            InputAction action)
        {
            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                if (b.isPartOfComposite) continue;
                if (!b.isComposite)
                {
                    yield return (Key(b.path, false), b.groups ?? "", b.path ?? "");
                    continue;
                }
                var parts = new List<InputBinding>();
                for (var j = i + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                    parts.Add(bindings[j]);
                var name = string.IsNullOrEmpty(b.name) ? b.path : b.name;
                var label = $"{name} ({string.Join(", ", parts.Select(p => Key(p.path, true)))})";
                var first = parts.Count > 0 ? parts[0] : b;
                yield return (label, first.groups ?? "", first.path ?? "");
            }
        }

        // The path is read, not the control's display name: that follows the keyboard layout.
        private static string Key(string path, bool omitDevice) => string.IsNullOrEmpty(path)
            ? "(unbound)"
            : InputControlPath.ToHumanReadableString(path, omitDevice
                ? InputControlPath.HumanReadableStringOptions.OmitDevice
                : InputControlPath.HumanReadableStringOptions.None);

        private static string Join(List<string> items) =>
            items.Count == 0 ? Empty : string.Join("<br>", items.Select(Cell));

        private static string Cell(string text) => text.Replace("|", "\\|");
    }
}
