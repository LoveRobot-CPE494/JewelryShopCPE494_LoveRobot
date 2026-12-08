using System.Collections.Generic;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Data-only background music tuning (ADR-0018): the tracks, default volume, duck share
    /// and fade time. Read once when a component starts.
    /// </summary>
    [CreateAssetMenu(fileName = "MusicConfig", menuName = "JewelryShop/Music Config")]
    public sealed class MusicConfig : ScriptableObject
    {
        [SerializeField] private MusicSettings _settings = MusicSettings.Defaults;
        [Tooltip("Played in random order; empty slots are skipped.")]
        [SerializeField] private AudioClip[] _tracks = { };

        /// <summary>The wired tracks, without the empty slots.</summary>
        public AudioClip[] Tracks => System.Array.FindAll(_tracks, track => track != null);

        /// <summary>The settings, validated; invalid values log a warning.</summary>
        public MusicSettings Settings
        {
            get
            {
                var warnings = new List<string>();
                var valid = _settings.Validated(warnings);
                foreach (var warning in warnings) Debug.LogWarning($"{name}: {warning}", this);
                return valid;
            }
        }

        /// <summary>The config's settings, or the defaults with a warning when none is wired.</summary>
        public static MusicSettings SettingsOrDefaults(MusicConfig config, Object caller)
        {
            if (config != null) return config.Settings;
            Debug.LogWarning("Music Config not wired; using the default music settings.", caller);
            return MusicSettings.Defaults;
        }
    }
}
