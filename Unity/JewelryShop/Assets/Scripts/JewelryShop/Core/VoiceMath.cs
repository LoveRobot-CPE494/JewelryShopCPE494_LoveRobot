using System;

namespace JewelryShop.Core
{
    /// <summary>Loudness and gating rules for live voice.</summary>
    public static class VoiceMath
    {
        /// <summary>
        /// Root-mean-square loudness of the first <paramref name="count"/> samples.
        /// </summary>
        public static float RootMeanSquare(float[] samples, int count)
        {
            if (count <= 0) return 0f;
            double sum = 0;
            for (var i = 0; i < count; i++) sum += samples[i] * samples[i];
            return (float)Math.Sqrt(sum / count);
        }

        /// <summary>
        /// Mouth opening 0..1: 0 at or below silence, 1 at or above full, linear between.
        /// </summary>
        public static float MouthOpen(float loudness, float silenceLoudness, float fullLoudness)
        {
            if (fullLoudness <= silenceLoudness) return loudness > silenceLoudness ? 1f : 0f;
            return Math.Min(1f, Math.Max(0f,
                (loudness - silenceLoudness) / (fullLoudness - silenceLoudness)));
        }

        /// <summary>
        /// Amplify in place. Loud peaks bend toward 1 instead of clipping; a gain of 1 or less
        /// changes nothing.
        /// </summary>
        public static void Amplify(float[] samples, float gain)
        {
            if (gain <= 1f) return;
            for (var i = 0; i < samples.Length; i++)
                samples[i] = (float)Math.Tanh(samples[i] * gain);
        }

        /// <summary>
        /// The first device whose name contains <paramref name="preferred"/> (any case), or null
        /// for the system default.
        /// </summary>
        public static string PickMicrophone(string[] devices, string preferred)
        {
            if (string.IsNullOrEmpty(preferred)) return null;
            return Array.Find(devices,
                d => d.IndexOf(preferred, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// When a device name contains <paramref name="excluded"/>, the first one that does not;
        /// otherwise null for the system default.
        /// </summary>
        public static string PickMicrophoneExcept(string[] devices, string excluded)
        {
            if (PickMicrophone(devices, excluded) == null) return null;
            return Array.Find(devices,
                d => d.IndexOf(excluded, StringComparison.OrdinalIgnoreCase) < 0);
        }

        /// <summary>
        /// Voice flows only while In call. The Staff has no In call state, so Serving counts for
        /// her: Answer moves the Customer to In call, and the Staff's own microphone stays muted
        /// until the Mic Toggle opens it (ADR-0030).
        /// </summary>
        public static bool IsLive(StaffCallRole role, StaffCallState state) =>
            role == StaffCallRole.Customer ? state == StaffCallState.InCall
                : state == StaffCallState.Serving;

        /// <summary>
        /// Voice volume 0..1 for a speaker <paramref name="meters"/> away: full within
        /// <paramref name="nearMeters"/>, silent at <paramref name="farMeters"/> and beyond,
        /// linear between (the same curve as Unity's linear rolloff on the Quest).
        /// </summary>
        public static float DistanceVolume(float meters, float nearMeters, float farMeters)
        {
            if (farMeters <= nearMeters) return meters <= nearMeters ? 1f : 0f;
            return Math.Min(1f, Math.Max(0f, (farMeters - meters) / (farMeters - nearMeters)));
        }
    }
}
