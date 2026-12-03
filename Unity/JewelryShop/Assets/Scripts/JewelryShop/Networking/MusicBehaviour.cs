using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Music from where its AudioSource stands (never the voice sources): the config's tracks in
    /// random order, a new one whenever one ends. It fades with distance like the voice (ADR-0030):
    /// 3D for the Customer; for the Staff no direction, by how far Cheryll is. Ducks while the Staff Call is active and follows the
    /// saved <see cref="MusicStore"/> choices. With no track it stays silent and warns once; with
    /// no Staff Call wired it never ducks.
    /// </summary>
    public sealed class MusicBehaviour : MonoBehaviour
    {
        [Tooltip("The music source. Falls back to this object's.")]
        [SerializeField] private AudioSource _source;
        [SerializeField] private MusicConfig _config;
        [Tooltip("Optional; without it the music never ducks.")]
        [SerializeField] private StaffCallBehaviour _call;

        [Tooltip("Staff Console only: Cheryll. The music is then plain and fades by her distance.")]
        [SerializeField] private Transform _distanceFrom;

        private MusicMixer _mixer;
        private MusicSettings _settings;
        private AudioClip[] _tracks = { };
        private int _last = -1;

        private void Awake()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                Debug.LogError("MusicBehaviour: no AudioSource wired; no music.", this);
                enabled = false;
                return;
            }
            _settings = MusicConfig.SettingsOrDefaults(_config, this);
            _mixer = new MusicMixer(_settings);
            _source.loop = false;
            _source.spatialBlend = _distanceFrom == null ? 1f : 0f;
            // Linear, never logarithmic: only linear reaches true silence at the far distance.
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = _settings.NearMeters;
            _source.maxDistance = _settings.FarMeters;
            _source.dopplerLevel = 0f; // no pitch bend when the Customer warps
            _source.playOnAwake = false;
            if (_config != null) _tracks = _config.Tracks;
            if (_tracks.Length == 0)
                Debug.LogWarning("MusicBehaviour: no tracks in the Music Config; silent.", this);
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
            ApplyVolume();
            if (MusicStore.IsOn && !_source.isPlaying && !AudioListener.pause) PlayNext();
        }

        private void ApplyVolume() => _source.volume = _mixer.Volume * StaffDistanceVolume();

        // The Customer's source fades by itself in 3D.
        private float StaffDistanceVolume()
        {
            if (_distanceFrom == null) return 1f;
            var offset = _distanceFrom.position - _source.transform.position;
            return VoiceMath.DistanceVolume(new Vector2(offset.x, offset.z).magnitude,
                _settings.NearMeters, _settings.FarMeters);
        }

        private void PlayNext()
        {
            if (_tracks.Length == 0) return;
            _last = MusicShuffle.Next(_tracks.Length, _last, Random.Range(0, int.MaxValue));
            _source.clip = _tracks[_last];
            _source.Play();
        }

        private void Refresh()
        {
            MusicStore.Apply(_mixer, _settings.DefaultVolume);
            ApplyVolume();
            if (!MusicStore.IsOn) _source.Stop(); // Update starts the next track once it is on
        }
    }
}
