using System;
using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// The Settings screen (spec 041): the window mode, and this PC's music volume and mute,
    /// which are the Operator Panel's through <see cref="MusicStore"/>.
    /// </summary>
    internal sealed class StaffSettingsScreen
    {
        private static readonly Color SelectedColor = new Color(0.2f, 0.55f, 0.35f, 1f);

        private readonly float _defaultVolume;
        private readonly Button _windowedButton;
        private readonly Button _borderlessButton;
        private readonly Slider _volumeSlider;
        private readonly Button _muteButton;

        internal StaffSettingsScreen(Transform parent, float defaultVolume, Action onBack)
        {
            _defaultVolume = defaultVolume;
            StaffMenuUi.Label(parent, "Display", 24, TextAnchor.MiddleLeft, 34f);
            var display = StaffMenuUi.Line(parent, "Display Choices");
            _windowedButton = StaffMenuUi.Button(display,
                StaffDisplayChoice.Label(StaffDisplayMode.Windowed),
                () => Choose(StaffDisplayMode.Windowed), 48f);
            _borderlessButton = StaffMenuUi.Button(display,
                StaffDisplayChoice.Label(StaffDisplayMode.BorderlessFullscreen),
                () => Choose(StaffDisplayMode.BorderlessFullscreen), 48f);
            StaffMenuUi.Label(parent, "Music (this PC, same as the Operator Panel)", 24,
                TextAnchor.MiddleLeft, 34f);
            var music = StaffMenuUi.Line(parent, "Music Controls");
            _volumeSlider = StaffMenuUi.Slider(music, MusicStore.SetVolume);
            _muteButton = StaffMenuUi.Button(music, "Mute", ToggleMute, 48f, 150f);
            StaffMenuUi.Button(parent, "Back", onBack);
            Refresh();
        }

        /// <summary>Reads the window mode and the shared music choices again.</summary>
        internal void Refresh()
        {
            var mode = StaffDisplaySettings.Current;
            Mark(_windowedButton, mode == StaffDisplayMode.Windowed);
            Mark(_borderlessButton, mode == StaffDisplayMode.BorderlessFullscreen);
            _volumeSlider.SetValueWithoutNotify(MusicStore.Volume(_defaultVolume));
            StaffMenuUi.SetText(_muteButton, MusicStore.IsMuted ? "Unmute" : "Mute");
            _muteButton.name = MusicStore.IsMuted ? "Unmute" : "Mute";
        }

        private void Choose(StaffDisplayMode mode)
        {
            StaffDisplaySettings.Set(mode);
            Refresh();
        }

        private static void ToggleMute() => MusicStore.SetMuted(!MusicStore.IsMuted);

        private static void Mark(Button button, bool isSelected) =>
            ((Image)button.targetGraphic).color = isSelected ? SelectedColor
                : StaffMenuUi.ButtonColor;
    }
}
