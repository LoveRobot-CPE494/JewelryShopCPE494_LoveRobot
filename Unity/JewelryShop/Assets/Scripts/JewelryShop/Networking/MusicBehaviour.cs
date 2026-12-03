using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// One looping 2D music track on its own AudioSource (never the voice sources). Ducks while
    /// the Staff Call is active and follows the saved <see cref="MusicStore"/> choices. With no
    /// clip it stays silent and warns once; with no Staff Call wired it never ducks.
    /// </summary>
    public sealed class MusicBehaviour : MonoBehaviour
    {
        [Tooltip("The music source; its clip is the one looping track. Falls back to this object's.")]
        [SerializeField] private AudioSource _source;
        [SerializeField] private MusicConfig _config;
        [Tooltip("Optional; without it the music never ducks.")]
        [SerializeField] private StaffCallBehaviour _call;

        private MusicMixer _mixer;
        private float _defaultVolume;

        private void Awake()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                Debug.LogError("MusicBehaviour: no AudioSource wired; no music.", this);
                enabled = false;
                return;
            }
            var settings = MusicConfig.SettingsOrDefaults(_config, this);
            _defaultVolume = settings.DefaultVolume;
            _mixer = new MusicMixer(settings);
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.playOnAwake = false;
            if (_source.clip == null)
                Debug.LogWarning("MusicBehaviour: no music clip on the AudioSource; silent.", this);
            if (_call == null)
                Debug.LogWarning("MusicBehaviour: Staff Call not wired; the music never ducks.", this);
        }

        private void OnEnable()
        {
            MusicStore.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            MusicStore.Changed -= Refresh;
            MusicStore.Flush();
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused) MusicStore.Flush();
        }

        private void Update()
        {
            var session = _call != null ? _call.Session : null; // null until the call's Start
            _mixer.SetCallActive(MusicMixer.IsDucking(session?.State));
            _mixer.Tick(Time.unscaledDeltaTime);
            _source.volume = _mixer.Volume;
        }

        private void Refresh()
        {
            MusicStore.Apply(_mixer, _defaultVolume);
            _source.volume = _mixer.Volume;
            if (_source.clip == null) return;
            if (MusicStore.IsOn && !_source.isPlaying) _source.Play();
            else if (!MusicStore.IsOn && _source.isPlaying) _source.Stop();
        }
    }
}
