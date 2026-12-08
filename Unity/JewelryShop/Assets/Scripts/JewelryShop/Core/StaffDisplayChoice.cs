using System;

namespace JewelryShop.Core
{
    /// <summary>The Staff PC window modes the Settings screen offers.</summary>
    public enum StaffDisplayMode { Windowed, BorderlessFullscreen }

    /// <summary>The rules of the Display setting (spec 041): names, saving and window size.</summary>
    public static class StaffDisplayChoice
    {
        private const int MinimumWidthPixels = 800;
        private const int MinimumHeightPixels = 600;

        /// <summary>The words on the button and in the saved value.</summary>
        public static string Label(StaffDisplayMode mode) => mode switch
        {
            StaffDisplayMode.Windowed => "Windowed",
            _ => "Borderless Fullscreen",
        };

        /// <summary>The text to remember the mode by.</summary>
        public static string Save(StaffDisplayMode mode) => mode.ToString();

        /// <summary>False when nothing was saved or the value is unknown (a fresh profile).</summary>
        public static bool TryParse(string saved, out StaffDisplayMode mode)
        {
            mode = StaffDisplayMode.Windowed;
            return !string.IsNullOrEmpty(saved) && Enum.TryParse(saved, out mode)
                && Enum.IsDefined(typeof(StaffDisplayMode), mode);
        }

        /// <summary>The mode a screen in its current state counts as.</summary>
        public static StaffDisplayMode FromIsWindowed(bool isWindowed) =>
            isWindowed ? StaffDisplayMode.Windowed : StaffDisplayMode.BorderlessFullscreen;

        /// <summary>
        /// The window for a display: four fifths of it, even numbers, never below a usable size,
        /// so Windowed fits the desktop after Borderless Fullscreen.
        /// </summary>
        public static (int WidthPixels, int HeightPixels) WindowedSize(int displayWidthPixels,
            int displayHeightPixels) =>
            (Math.Max(MinimumWidthPixels, displayWidthPixels * 4 / 5 / 2 * 2),
                Math.Max(MinimumHeightPixels, displayHeightPixels * 4 / 5 / 2 * 2));
    }
}
