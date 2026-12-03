using System;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// This machine's remembered music choices (PlayerPrefs, so separate per machine): music on
    /// or off (the Music Player's), the machine's own mute, and its own volume. Raises Changed so
    /// every control stays in step. On/off is settable from outside for the later Staff Link sync.
    /// </summary>
    public static class MusicStore
    {
        /// <summary>PlayerPrefs key of music on/off (tests swap it).</summary>
        public static string OnKey { get; set; } = "JewelryShop.Music.On";

        /// <summary>PlayerPrefs key of this machine's mute.</summary>
        public static string MutedKey { get; set; } = "JewelryShop.Music.Muted";

        /// <summary>PlayerPrefs key of this machine's volume.</summary>
        public static string VolumeKey { get; set; } = "JewelryShop.Music.Volume";

        /// <summary>Raised after any of the three was set.</summary>
        public static event Action Changed;

        // Enter Play Mode with Domain Reload off keeps static handlers of the last run.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents() => Changed = null;

        /// <summary>Music on until the Music Player turns it off.</summary>
        public static bool IsOn => PlayerPrefs.GetInt(OnKey, 1) != 0;

        /// <summary>This machine's own mute.</summary>
        public static bool IsMuted => PlayerPrefs.GetInt(MutedKey, 0) != 0;

        /// <summary>The saved volume, else <paramref name="defaultVolume"/> (0..1).</summary>
        public static float Volume(float defaultVolume) =>
            Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, defaultVolume));

        /// <summary>Saves music on/off and raises Changed.</summary>
        public static void SetOn(bool isOn) => Save(OnKey, isOn ? 1 : 0);

        /// <summary>Saves this machine's mute and raises Changed.</summary>
        public static void SetMuted(bool isMuted) => Save(MutedKey, isMuted ? 1 : 0);

        /// <summary>
        /// Sets this machine's volume (clamped to 0..1) and raises Changed. A slider drag calls
        /// this every frame, so the disk write waits for <see cref="Flush"/>.
        /// </summary>
        public static void SetVolume(float volume)
        {
            PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(volume));
            Changed?.Invoke();
        }

        /// <summary>Writes the volume to disk; a Quest app can be killed while paused.</summary>
        public static void Flush() => PlayerPrefs.Save();

        /// <summary>Feeds the saved choices to the mixer.</summary>
        public static void Apply(MusicMixer mixer, float defaultVolume) =>
            mixer.SetPlayback(IsOn, IsMuted, Volume(defaultVolume));

        private static void Save(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
