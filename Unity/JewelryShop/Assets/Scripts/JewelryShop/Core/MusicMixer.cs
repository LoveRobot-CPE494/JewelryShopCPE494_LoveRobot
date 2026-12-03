using System;

namespace JewelryShop.Core
{
    /// <summary>
    /// The background music's volume rule. The duck fades (a factor moving between 1 and
    /// <see cref="MusicSettings.DuckFraction"/>); the user's on/off, mute and volume apply at once
    /// (simplest: a slider should follow the hand, a pop on a button press is fine).
    /// </summary>
    public sealed class MusicMixer
    {
        private readonly float _duckFraction;
        private readonly float _fadeSeconds;
        private float _factor = 1f;
        private float _baseVolume;
        private bool _isDucked;

        /// <param name="settings">Already validated.</param>
        public MusicMixer(MusicSettings settings)
        {
            _duckFraction = settings.DuckFraction;
            _fadeSeconds = settings.FadeSeconds;
        }

        /// <summary>What the AudioSource should play at now.</summary>
        public float Volume => _baseVolume * _factor;

        /// <summary>The user's choices: music on, own mute, own volume (0..1).</summary>
        public void SetPlayback(bool isOn, bool isMuted, float volume) =>
            _baseVolume = isOn && !isMuted ? Math.Max(0f, Math.Min(1f, volume)) : 0f;

        /// <summary>True while a Staff Call is active; the volume fades towards the result.</summary>
        public void SetCallActive(bool isActive) => _isDucked = isActive;

        /// <summary>Move the fade on by <paramref name="deltaSeconds"/>.</summary>
        public void Tick(float deltaSeconds) => _factor = Step(
            _factor, TargetFactor(_isDucked, _duckFraction), deltaSeconds, _duckFraction,
            _fadeSeconds);

        /// <summary>
        /// Duck from the Staff answering until the call ends: Customer StaffComing / InCall, Staff
        /// Serving. Not while it rings. No state (nothing connected) never ducks.
        /// </summary>
        public static bool IsDucking(StaffCallState? state) =>
            state == StaffCallState.StaffComing || state == StaffCallState.InCall
            || state == StaffCallState.Serving;

        /// <summary>The volume share to fade towards: 1, or the duck fraction during a call.</summary>
        public static float TargetFactor(bool isCallActive, float duckFraction) =>
            isCallActive ? duckFraction : 1f;

        /// <summary>One fade step; a full duck (1 to the fraction) takes fadeSeconds.</summary>
        public static float Step(float current, float target, float deltaSeconds,
            float duckFraction, float fadeSeconds)
        {
            var maxStep = (1f - duckFraction) / fadeSeconds * deltaSeconds;
            if (Math.Abs(target - current) <= maxStep) return target;
            return current + (target > current ? maxStep : -maxStep);
        }
    }
}
