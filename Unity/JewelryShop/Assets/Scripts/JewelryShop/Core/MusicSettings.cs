using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>Background music tuning (ADR-0018 rules in Core).</summary>
    [Serializable]
    public struct MusicSettings
    {
        /// <summary>Volume before the machine has saved its own, 0..1.</summary>
        public float DefaultVolume;

        /// <summary>While ducked the music plays at this share of its volume, 0..1.</summary>
        public float DuckFraction;

        /// <summary>Seconds a full duck or release takes.</summary>
        public float FadeSeconds;

        /// <summary>Full volume within this distance (meters) of the Music Player.</summary>
        public float NearMeters;

        /// <summary>Silent from this distance (meters) on; above <see cref="NearMeters"/>.</summary>
        public float FarMeters;

        /// <summary>
        /// The shipped values: soft, a quarter while ducked, one second fade, heard up to 15 m.
        /// </summary>
        public static MusicSettings Defaults => new MusicSettings
        {
            DefaultVolume = 0.2f,
            DuckFraction = 0.25f,
            FadeSeconds = 1f,
            NearMeters = 1.5f,
            FarMeters = 15f,
        };

        /// <summary>A clamped copy; each change is described in <paramref name="warnings"/>.</summary>
        public MusicSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            // A zero (an asset saved before these fields existed) is outside the range: default.
            var near = ConfigRule.DefaultIfOutside(nameof(NearMeters), NearMeters,
                0.1f, 50f, d.NearMeters, warnings);
            // Far must sit above near or the music would cut off with no fade.
            var far = ConfigRule.DefaultIfOutside(nameof(FarMeters), FarMeters,
                near + 0.5f, 200f, Math.Max(d.FarMeters, near + 0.5f), warnings);
            return new MusicSettings
            {
                DefaultVolume = ConfigRule.Clamp(nameof(DefaultVolume), DefaultVolume,
                    0f, 1f, d.DefaultVolume, warnings),
                DuckFraction = ConfigRule.Clamp(nameof(DuckFraction), DuckFraction,
                    0f, 1f, d.DuckFraction, warnings),
                // 0 would divide the fade by zero (an unset field): default.
                FadeSeconds = ConfigRule.DefaultIfOutside(nameof(FadeSeconds), FadeSeconds,
                    0.05f, 10f, d.FadeSeconds, warnings),
                NearMeters = near,
                FarMeters = far,
            };
        }
    }
}
