using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>Live voice tuning (ADR-0018 rules in Core). Loudness is RMS, 0..1.</summary>
    [Serializable]
    public struct VoiceSettings
    {
        /// <summary>Quest: ask Android for its voice-call audio mode while In call.</summary>
        public bool IsCommunicationAudioModeRequested;

        /// <summary>
        /// Quest: mute the microphone while the Staff voice plays (off until echo is heard).
        /// </summary>
        public bool IsHalfDuplexEnabled;

        /// <summary>Staff voice loudness above which the microphone mutes.</summary>
        public float HalfDuplexMuteLoudness;

        /// <summary>Seconds the microphone stays muted after the Staff voice stops.</summary>
        public float HalfDuplexReleaseSeconds;

        /// <summary>Voice loudness at or below which the mouth is closed.</summary>
        public float MouthSilenceLoudness;

        /// <summary>Voice loudness at or above which the mouth is fully open.</summary>
        public float MouthFullLoudness;

        /// <summary>How fast the mouth moves, in full openings per second.</summary>
        public float MouthSpeedPerSecond;

        /// <summary>
        /// Audio queued before playback starts: bigger survives jitter, adds delay.
        /// </summary>
        public float JitterBufferSeconds;

        /// <summary>
        /// Voice is at full volume within this distance (meters) of the listener.
        /// </summary>
        public float VoiceNearMeters;

        /// <summary>
        /// Voice is silent from this distance (meters) on; above <see cref="VoiceNearMeters"/>.
        /// </summary>
        public float VoiceFarMeters;

        /// <summary>How much louder the other end's voice is played; 1 is unchanged.</summary>
        public float VoiceGain;

        /// <summary>
        /// Customer only: part of the headset microphone's name. Empty or not found uses the
        /// system default.
        /// </summary>
        public string CustomerMicrophoneName;

        /// <summary>The shipped values; half-duplex stays off by default.</summary>
        public static VoiceSettings Defaults => new VoiceSettings
        {
            IsCommunicationAudioModeRequested = true,
            IsHalfDuplexEnabled = false,
            HalfDuplexMuteLoudness = 0.02f,
            HalfDuplexReleaseSeconds = 0.4f,
            MouthSilenceLoudness = 0.002f,
            MouthFullLoudness = 0.015f,
            MouthSpeedPerSecond = 15f,
            JitterBufferSeconds = 0.08f,
            VoiceNearMeters = 1.5f,
            VoiceFarMeters = 10f,
            VoiceGain = 3f,
            CustomerMicrophoneName = "Oculus",
        };

        /// <summary>
        /// A clamped copy; each change is described in <paramref name="warnings"/>.
        /// </summary>
        public VoiceSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            var silence = ConfigRule.Clamp(nameof(MouthSilenceLoudness), MouthSilenceLoudness,
                0f, 0.5f, d.MouthSilenceLoudness, warnings);
            // Full must sit above silence or the mouth would snap open.
            var full = ConfigRule.Clamp(nameof(MouthFullLoudness), MouthFullLoudness,
                silence + 0.01f, 1f, Math.Max(d.MouthFullLoudness, silence + 0.01f), warnings);
            // A zero (an asset saved before these fields existed) is outside the range: default.
            var near = ConfigRule.DefaultIfOutside(nameof(VoiceNearMeters), VoiceNearMeters,
                0.1f, 50f, d.VoiceNearMeters, warnings);
            // Far must sit above near or the voice would cut off with no fade.
            var far = ConfigRule.DefaultIfOutside(nameof(VoiceFarMeters), VoiceFarMeters,
                near + 0.5f, 200f, Math.Max(d.VoiceFarMeters, near + 0.5f), warnings);
            return new VoiceSettings
            {
                IsCommunicationAudioModeRequested = IsCommunicationAudioModeRequested,
                IsHalfDuplexEnabled = IsHalfDuplexEnabled,
                HalfDuplexMuteLoudness = ConfigRule.Clamp(nameof(HalfDuplexMuteLoudness),
                    HalfDuplexMuteLoudness, 0.001f, 0.5f, d.HalfDuplexMuteLoudness, warnings),
                HalfDuplexReleaseSeconds = ConfigRule.Clamp(nameof(HalfDuplexReleaseSeconds),
                    HalfDuplexReleaseSeconds, 0f, 2f, d.HalfDuplexReleaseSeconds, warnings),
                MouthSilenceLoudness = silence,
                MouthFullLoudness = full,
                MouthSpeedPerSecond = ConfigRule.Clamp(nameof(MouthSpeedPerSecond),
                    MouthSpeedPerSecond, 1f, 60f, d.MouthSpeedPerSecond, warnings),
                JitterBufferSeconds = ConfigRule.Clamp(nameof(JitterBufferSeconds),
                    JitterBufferSeconds, 0.02f, 0.5f, d.JitterBufferSeconds, warnings),
                VoiceNearMeters = near,
                VoiceFarMeters = far,
                VoiceGain = ConfigRule.DefaultIfOutside(nameof(VoiceGain), VoiceGain,
                    1f, 10f, d.VoiceGain, warnings),
                CustomerMicrophoneName = CustomerMicrophoneName,
            };
        }
    }
}
