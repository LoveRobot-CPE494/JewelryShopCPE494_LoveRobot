using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Mute, volume and an optional on/off button for the music, the same component on the
    /// Customer's Network Settings and the Staff Console's Operator Panel. Wire the TMP or the
    /// legacy label (each is optional). Every instance follows <see cref="MusicStore"/>, so
    /// several stay in step. Volume applies at once.
    /// </summary>
    public sealed class MusicControls : MonoBehaviour
    {
        [Tooltip("Gives the default volume before this machine saved its own.")]
        [SerializeField] private MusicConfig _config;
        [SerializeField] private Slider _volumeSlider;
        [SerializeField] private Button _muteButton;
        [SerializeField] private TMP_Text _muteLabel;
        [SerializeField] private Text _muteLegacyLabel;
        [Tooltip("Optional: the Staff has no hands in the shop.")]
        [SerializeField] private Button _onOffButton;
        [SerializeField] private TMP_Text _onOffLabel;
        [SerializeField] private Text _onOffLegacyLabel;

        private float _defaultVolume;

        private void Awake()
        {
            _defaultVolume = MusicConfig.SettingsOrDefaults(_config, this).DefaultVolume;
            if (_volumeSlider == null)
                Debug.LogWarning("MusicControls: volume slider not wired.", this);
            else { _volumeSlider.minValue = 0f; _volumeSlider.maxValue = 1f; }
            if (_muteButton == null) Debug.LogWarning("MusicControls: mute button not wired.", this);
        }

        private void OnEnable()
        {
            if (_volumeSlider != null) _volumeSlider.onValueChanged.AddListener(MusicStore.SetVolume);
            if (_muteButton != null) _muteButton.onClick.AddListener(ToggleMute);
            if (_onOffButton != null) _onOffButton.onClick.AddListener(ToggleOn);
            MusicStore.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (_volumeSlider != null) _volumeSlider.onValueChanged.RemoveListener(MusicStore.SetVolume);
            if (_muteButton != null) _muteButton.onClick.RemoveListener(ToggleMute);
            if (_onOffButton != null) _onOffButton.onClick.RemoveListener(ToggleOn);
            MusicStore.Changed -= Refresh;
        }

        private static void ToggleMute() => MusicStore.SetMuted(!MusicStore.IsMuted);

        private static void ToggleOn() => MusicStore.SetOn(!MusicStore.IsOn);

        private void Refresh()
        {
            if (_volumeSlider != null)
                _volumeSlider.SetValueWithoutNotify(MusicStore.Volume(_defaultVolume));
            SetText(_muteLabel, _muteLegacyLabel, MusicStore.IsMuted ? "Unmute" : "Mute");
            SetText(_onOffLabel, _onOffLegacyLabel, MusicStore.IsOn ? "Music ON" : "Music OFF");
        }

        private static void SetText(TMP_Text tmp, Text legacy, string text)
        {
            if (tmp != null) tmp.text = text;
            if (legacy != null) legacy.text = text;
        }
    }
}
