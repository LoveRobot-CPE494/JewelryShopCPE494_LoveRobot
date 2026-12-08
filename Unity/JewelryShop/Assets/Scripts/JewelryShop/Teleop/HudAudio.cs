using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Teleop
{
    /// <summary>
    /// Plays the synthesized HUD sounds (<see cref="HudChime"/>, ADR-0026): the clips are made
    /// from code samples at start, so there are no audio files. Needs no wiring: it adds its own
    /// AudioSource when the object has none. Sound is the first thing cut when time is short.
    /// </summary>
    public sealed class HudAudio : MonoBehaviour
    {
        [Tooltip("Plays the clips. Empty = the one on this object, else one is added.")]
        [SerializeField] private AudioSource _source;

        [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

        private AudioClip _boot, _notice, _error;

        private void Awake()
        {
            if (_source == null && !TryGetComponent(out _source))
                _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;   // heard in the head, wherever the HUD floats
            _boot = Make("HudBoot", HudChime.Boot());
            _notice = Make("HudNotice", HudChime.Notice());
            _error = Make("HudError", HudChime.Error());
        }

        /// <summary>Plays the rising chime of the HUD Boot.</summary>
        public void PlayBoot() => Play(_boot);

        /// <summary>Plays the Notice bell, or the lower error tone for an error.</summary>
        public void PlayNotice(HudNoticeKind kind) =>
            Play(kind == HudNoticeKind.Error ? _error : _notice);

        private void Play(AudioClip clip)
        {
            if (clip != null && _source != null) _source.PlayOneShot(clip, _volume);
        }

        private static AudioClip Make(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, HudChime.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
