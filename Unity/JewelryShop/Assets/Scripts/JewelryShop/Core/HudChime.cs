using System;

namespace JewelryShop.Core
{
    /// <summary>
    /// Original chime-like sounds for the HUD Boot and HUD Notices, synthesized from sine
    /// partials with an envelope (ADR-0026): soft and bell-like, a lower dissonant tone for
    /// errors. Mono samples, each within -1..1; no audio files.
    /// </summary>
    public static class HudChime
    {
        public const int SampleRate = 44100;
        private const float Peak = 0.5f;   // headroom: it plays over the room

        /// <summary>Three rising notes while the HUD comes online (about 0.9 s).</summary>
        public static float[] Boot() =>
            Mix(0.9, (0.0, 659.25, 0.4), (0.18, 880.0, 0.4), (0.36, 1318.5, 0.5));

        /// <summary>One short bell for a HUD Notice (about 0.35 s).</summary>
        public static float[] Notice() => Mix(0.35, (0.0, 987.77, 0.3));

        /// <summary>A lower tone with a clashing partial (a tritone), twice (about 0.6 s).
        /// </summary>
        public static float[] Error() =>
            Mix(0.6, (0.0, 220.0, 0.25), (0.0, 311.13, 0.25), (0.25, 220.0, 0.25),
                (0.25, 311.13, 0.25));

        // Each voice: start seconds, frequency Hz, decay length seconds.
        private static float[] Mix(
            double seconds, params (double start, double hz, double decay)[] voices)
        {
            var samples = new float[(int)(seconds * SampleRate)];
            foreach (var (start, hz, decay) in voices)
            {
                for (var i = (int)(start * SampleRate); i < samples.Length; i++)
                {
                    var age = i / (double)SampleRate - start;
                    var attack = Math.Min(1.0, age / 0.01);   // no click
                    var env = attack * Math.Exp(-age / decay);
                    var wave = Math.Sin(2 * Math.PI * hz * age)
                        + 0.3 * Math.Sin(2 * Math.PI * hz * 2.76 * age)
                            * Math.Exp(-age / (decay * 0.4));
                    samples[i] += (float)(wave * env);
                }
            }
            var max = 0f;
            foreach (var sample in samples) max = Math.Max(max, Math.Abs(sample));
            var gain = max > 0f ? Peak / max : 0f;
            for (var i = 0; i < samples.Length; i++) samples[i] *= gain;
            // A short fade on the end so a clip never stops with a click.
            var tail = Math.Min(samples.Length, SampleRate / 100);
            for (var i = 0; i < tail; i++) samples[samples.Length - 1 - i] *= i / (float)tail;
            return samples;
        }
    }
}
