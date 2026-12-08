using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace JewelryShop.Core
{
    /// <summary>The words the Shortcuts screen uses for each Staff action.</summary>
    public static class StaffCommandLabels
    {
        private static readonly Dictionary<string, string> s_labels =
            new Dictionary<string, string>
        {
            ["Run"] = "Run",
            ["Jump"] = "Jump",
            ["IdleLock"] = "Idle Lock",
            ["LookAt"] = "Look At",
            ["Focus"] = "Focus",
            ["ObjectLook"] = "Object Look",
            ["ResetLook"] = "Reset Look",
            ["ClickWalkToggle"] = "Click Walk",
            ["CameraCut"] = "Camera View",
            ["CameraZoom"] = "Camera Zoom",
            ["MicToggle"] = "Microphone",
            ["LookHold"] = "Look Around (hold)",
            ["Look"] = "Look Around",
            ["Click"] = "Click Walk target",
            ["OrderPanelToggle"] = "Order Panel",
            ["HeaderToggle"] = "Header",
            ["OperatorPanelToggle"] = "Operator Panel",
            ["ConsolePanelsToggle"] = "All Console Panels",
            ["ReturnCard"] = "Return Card",
            ["Certificate"] = "Show Certificate",
            ["FaceCustomer"] = "Face Customer",
            ["Menu"] = "Menu / Back",
        };

        private static readonly Dictionary<string, string> s_directions =
            new Dictionary<string, string>
        {
            ["up"] = "Move forward",
            ["down"] = "Move back",
            ["left"] = "Move left",
            ["right"] = "Move right",
        };

        /// <summary>False for an action that is plumbing, not a command (the pointer position).</summary>
        public static bool IsListed(string action) => action != "Point";

        /// <summary>
        /// The label of a binding: the composite part, or the action, with a slot number when
        /// the action has several keys.
        /// </summary>
        public static string Label(string action, string part, int slot, int slotCount)
        {
            string label;
            if (!string.IsNullOrEmpty(part) && s_directions.TryGetValue(part, out var direction))
                label = direction;
            else if (s_labels.TryGetValue(action, out var known)) label = known;
            else if (action.StartsWith("Gesture")) label = "Gesture " + action.Substring(7);
            else label = Regex.Replace(action, "(?<=[a-z])(?=[A-Z])", " ");
            return slotCount > 1 && string.IsNullOrEmpty(part) ? $"{label} ({slot + 1})" : label;
        }
    }
}
