using System.Collections.Generic;
using System.Linq;

namespace JewelryShop.Core
{
    /// <summary>One row of the Staff Console key help: the keys and what they do.</summary>
    public readonly struct KeyHelpRow
    {
        public readonly string Keys;
        public readonly string Label;

        public KeyHelpRow(string keys, string label)
        {
            Keys = keys;
            Label = label;
        }
    }

    /// <summary>
    /// The Staff Console key help: one row per Staff action of the Shortcut Config (ADR-0028), in
    /// the map's order, with a readable label. An action missing from the label table shows its
    /// action name, so a new action still appears.
    /// </summary>
    public static class KeyHelp
    {
        // Gesture slots name the Staff Gesture Map's default; the map can assign another.
        private static readonly Dictionary<string, string> s_labels = new Dictionary<string, string>
        {
            ["Move"] = "Walk",
            ["Run"] = "Run (hold)",
            ["Jump"] = "Jump",
            ["Gesture1"] = "Gesture 1 (Wave by default)",
            ["Gesture2"] = "Gesture 2 (Bow by default)",
            ["Gesture3"] = "Gesture 3 (Point by default)",
            ["Gesture4"] = "Gesture 4 (Nod by default)",
            ["Gesture5"] = "Gesture 5 (Shake head by default)",
            ["Gesture6"] = "Gesture 6 (Embarrassed by default)",
            ["IdleLock"] = "Idle Lock on/off",
            ["LookAt"] = "Look-At on/off",
            ["Focus"] = "Focus on/off",
            ["ResetLook"] = "Turn back to the camera",
            ["ClickWalkToggle"] = "Click-to-walk on/off",
            ["CameraCut"] = "Next camera view",
            ["MicToggle"] = "Microphone on/off",
            ["LookHold"] = "Hold to look around",
            ["Look"] = "Look around (while holding)",
            ["Click"] = "Click (walk to a spot, buttons)",
            ["Point"] = "Pointer",
            ["OrderPanelToggle"] = "Show or hide the Order Panel",
            ["HeaderToggle"] = "Show or hide the Header",
            ["OperatorPanelToggle"] = "Show or hide the Operator Panel",
            ["ConsolePanelsToggle"] = "Show or hide all panels",
            ["KeyHelpToggle"] = "Show or hide this key list",
            ["ReturnCard"] = "Return the Customer's card",
        };

        /// <summary>One row per action, in the given order; several keys join with " / ".</summary>
        public static IReadOnlyList<KeyHelpRow> Rows(
            IEnumerable<(string action, string[] keys)> actions) =>
            actions.Select(a => new KeyHelpRow(
                a.keys.Length == 0 ? "-" : string.Join(" / ", a.keys),
                s_labels.TryGetValue(a.action, out var label) ? label : a.action)).ToList();

        /// <summary>The panel text: one row per line, the keys in bold (uGUI rich text).</summary>
        public static string Text(IEnumerable<KeyHelpRow> rows) =>
            string.Join("\n", rows.Select(r => $"<b>{r.Keys}</b>   {r.Label}"));

        /// <summary>The always-visible corner hint.</summary>
        public static string HintText(string toggleKey) => $"{toggleKey}: Keys";
    }
}
