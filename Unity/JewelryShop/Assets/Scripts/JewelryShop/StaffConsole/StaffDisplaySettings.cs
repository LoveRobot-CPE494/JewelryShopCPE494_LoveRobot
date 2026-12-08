using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// The Staff PC's window mode (spec 041): applies a choice at once and remembers it. A fresh
    /// profile saves nothing, so the build's own startup mode stays until the Staff picks one.
    /// </summary>
    public static class StaffDisplaySettings
    {
        /// <summary>PlayerPrefs key of the saved mode (tests swap it).</summary>
        public static string PrefsKey { get; set; } = "JewelryShop.Staff.DisplayMode";

        /// <summary>The mode the window is in right now.</summary>
        public static StaffDisplayMode Current =>
            StaffDisplayChoice.FromIsWindowed(Screen.fullScreenMode == FullScreenMode.Windowed);

        /// <summary>Applies the saved mode, if any; call once at startup.</summary>
        public static void ApplySaved()
        {
            if (StaffDisplayChoice.TryParse(PlayerPrefs.GetString(PrefsKey, ""), out var mode))
                Apply(mode);
        }

        /// <summary>Applies <paramref name="mode"/> at once and saves it.</summary>
        public static void Set(StaffDisplayMode mode)
        {
            Apply(mode);
            PlayerPrefs.SetString(PrefsKey, StaffDisplayChoice.Save(mode));
            PlayerPrefs.Save();
        }

        private static void Apply(StaffDisplayMode mode)
        {
            var display = Screen.currentResolution;
            if (mode == StaffDisplayMode.Windowed)
            {
                var (width, height) = StaffDisplayChoice.WindowedSize(display.width,
                    display.height);
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
            else
            {
                Screen.SetResolution(display.width, display.height,
                    FullScreenMode.FullScreenWindow);
            }
        }
    }
}
