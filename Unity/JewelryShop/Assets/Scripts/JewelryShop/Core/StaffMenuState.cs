namespace JewelryShop.Core
{
    /// <summary>Which screen of the Staff Console menu is showing.</summary>
    public enum StaffMenuScreen { Closed, Main, Shortcuts, Settings }

    /// <summary>The confirmation dialog on top of the menu, if any.</summary>
    public enum StaffMenuDialog { None, Exit, ResetShortcuts }

    /// <summary>
    /// Where the Staff Console menu is (spec 041): the screen, a confirmation dialog over it, a
    /// key capture in progress, and what Escape does at each level. While any of them is up, the
    /// Staff input is blocked.
    /// </summary>
    public sealed class StaffMenuState
    {
        /// <summary>The screen showing; Closed is the normal work view.</summary>
        public StaffMenuScreen Screen { get; private set; } = StaffMenuScreen.Closed;

        /// <summary>The dialog over the screen; it can show over a Closed menu (Alt+F4).</summary>
        public StaffMenuDialog Dialog { get; private set; } = StaffMenuDialog.None;

        /// <summary>True while the next key press is waiting to become a new binding.</summary>
        public bool IsCapturingKey { get; private set; }

        /// <summary>True while any screen or dialog is up.</summary>
        public bool IsInputBlocked => Screen != StaffMenuScreen.Closed
            || Dialog != StaffMenuDialog.None;

        /// <summary>Opens the Main screen; a screen already open stays.</summary>
        public void OpenMenu()
        {
            if (Screen == StaffMenuScreen.Closed) Screen = StaffMenuScreen.Main;
        }

        /// <summary>Closes every screen, dialog and key capture.</summary>
        public void CloseMenu()
        {
            Screen = StaffMenuScreen.Closed;
            Dialog = StaffMenuDialog.None;
            IsCapturingKey = false;
        }

        /// <summary>Goes to a screen; a key capture ends.</summary>
        public void Show(StaffMenuScreen screen)
        {
            Screen = screen;
            IsCapturingKey = false;
        }

        /// <summary>
        /// Escape backs out one level: capture, then dialog, then sub screen, then the menu.
        /// A closed menu opens.
        /// </summary>
        public void PressEscape()
        {
            if (IsCapturingKey) IsCapturingKey = false;
            else if (Dialog != StaffMenuDialog.None) Dialog = StaffMenuDialog.None;
            else if (Screen == StaffMenuScreen.Closed) Screen = StaffMenuScreen.Main;
            else if (Screen == StaffMenuScreen.Main) Screen = StaffMenuScreen.Closed;
            else Screen = StaffMenuScreen.Main;
        }

        /// <summary>Starts waiting for a key; only on the Shortcuts screen with no dialog.</summary>
        public void BeginKeyCapture()
        {
            if (Screen == StaffMenuScreen.Shortcuts && Dialog == StaffMenuDialog.None)
                IsCapturingKey = true;
        }

        /// <summary>Stops waiting for a key.</summary>
        public void EndKeyCapture() => IsCapturingKey = false;

        /// <summary>Shows the exit confirmation from anywhere (menu, title-bar X, Alt+F4).</summary>
        public void RequestExit()
        {
            IsCapturingKey = false;
            Dialog = StaffMenuDialog.Exit;
        }

        /// <summary>Shows the reset confirmation; only on the Shortcuts screen.</summary>
        public void RequestResetShortcuts()
        {
            if (Screen != StaffMenuScreen.Shortcuts) return;
            IsCapturingKey = false;
            Dialog = StaffMenuDialog.ResetShortcuts;
        }

        /// <summary>Hides the dialog and leaves the screen behind it as it was.</summary>
        public void DismissDialog() => Dialog = StaffMenuDialog.None;
    }
}
