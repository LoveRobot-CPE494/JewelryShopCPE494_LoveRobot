namespace JewelryShop.Core
{
    /// <summary>
    /// The talk / not-talk toggle (not push-to-talk). The Staff starts muted and flips it with the
    /// Mic Toggle (ADR-0030). The Customer has no key: open for the whole call. Back to the start
    /// state whenever a call ends. Composes with the half-duplex gate: either muting means nothing
    /// is sent.
    /// </summary>
    public sealed class MicrophoneMute
    {
        private readonly bool _isMutedAtStart;

        /// <param name="isMutedAtStart">True for the Staff, false for the Customer.</param>
        public MicrophoneMute(bool isMutedAtStart)
        {
            _isMutedAtStart = isMutedAtStart;
            IsMuted = isMutedAtStart;
        }

        /// <summary>True while the microphone is muted.</summary>
        public bool IsMuted { get; private set; }

        /// <summary>Flip between talking and muted.</summary>
        public void Toggle() => IsMuted = !IsMuted;

        /// <summary>Back to the start state (call ended).</summary>
        public void Reset() => IsMuted = _isMutedAtStart;

        /// <summary>A frame is sent only when neither the user nor half-duplex muted it.</summary>
        public bool CanSend(bool isHalfDuplexMuted) => !IsMuted && !isHalfDuplexMuted;

        /// <summary>The loudness the local face and meters should read: 0 while muted.</summary>
        public float LocalLoudness(float microphoneLoudness) => IsMuted ? 0f : microphoneLoudness;

        /// <summary>The Staff Console's microphone line, e.g. "Mic OFF [T]".</summary>
        public static string StatusText(bool isMuted, string key) =>
            $"Mic {(isMuted ? "OFF" : "ON")} [{key}]";
    }
}
