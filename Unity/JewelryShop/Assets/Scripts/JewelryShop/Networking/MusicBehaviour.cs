using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Music from where its AudioSource stands (never the voice sources): the config's tracks in
    /// random order, a new one whenever one ends. It fades with distance like the voice (ADR-0030):
    /// 3D for the Customer; for the Staff no direction, by how far Cheryll is. Ducks while the Staff Call is active and follows the
    /// saved <see cref="MusicStore"/> choices. The Customer plays the Staff's track at its position
    /// while the Staff Link is up, and its own otherwise (#111).
    /// With no track it stays silent and warns once; with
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
        private readonly MusicFollower _follower = new MusicFollower();
        private StaffLinkBehaviour _link;
        private StaffLinkFacade _facade;
        private double _lastSendSeconds = double.NegativeInfinity;
        private string _missingTrack;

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

        // The link builds its Facade in Awake.
        private void Start()
        {
            _link = _call != null ? _call.Link : null;
            _facade = _link != null ? _link.Facade : null;
            if (_facade == null)
            {
                Debug.LogWarning("MusicBehaviour: no Staff Link; the track is not shared.", this);
                return;
            }
            _facade.ConnectionChanged += OnConnectionChanged;
            _facade.MusicTrackReceived += OnTrackReceived;
        }

        private void OnDestroy()
        {
            if (_facade == null) return;
            _facade.ConnectionChanged -= OnConnectionChanged;
            _facade.MusicTrackReceived -= OnTrackReceived;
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
            if (!MusicStore.IsOn || AudioListener.pause) return;
            if (TryFollow()) return;
            if (!_source.isPlaying) PlayNext();
            if (_facade != null && _link.IsHost && _facade.IsConnected
                && Time.realtimeSinceStartupAsDouble - _lastSendSeconds
                    >= MusicFollower.RepeatSeconds) SendTrack();
        }

        private void OnConnectionChanged(bool isConnected)
        {
            if (isConnected) _lastSendSeconds = double.NegativeInfinity; // tell the new peer now
            else _follower.Clear();
        }

        private void OnTrackReceived(MusicTrackState state)
        {
            // Only the Staff Console picks the track.
            if (!_link.IsHost) _follower.Receive(state, Time.realtimeSinceStartupAsDouble);
        }

        private void SendTrack()
        {
            if (!_source.isPlaying) return;
            _lastSendSeconds = Time.realtimeSinceStartupAsDouble;
            _facade.SendMusicTrack(new MusicTrackState(_source.clip.name, _source.time));
        }

        // True while the Staff's track decides what plays here.
        private bool TryFollow()
        {
            if (!_follower.TryGetTarget(Time.realtimeSinceStartupAsDouble, out var target))
                return false;
            var index = System.Array.FindIndex(_tracks, track => track.name == target.TrackName);
            if (index < 0)
            {
                if (_missingTrack != target.TrackName)
                    Debug.LogWarning($"MusicBehaviour: the Staff's track '{target.TrackName}' is "
                        + "not in the Music Config; playing another.", this);
                _missingTrack = target.TrackName;
                return false;
            }
            var clip = _tracks[index];
            // Ended here first: silent until the Staff's next track arrives.
            if (target.PositionSeconds >= clip.length) return true;
            var isInStep = _source.isPlaying && _source.clip == clip
                && Mathf.Abs(_source.time - target.PositionSeconds)
                    <= MusicFollower.ToleranceSeconds;
            if (isInStep) return true;
            _last = index;
            _source.clip = clip;
            _source.Play();
            _source.time = target.PositionSeconds;
            return true;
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
            _lastSendSeconds = double.NegativeInfinity; // share the new track at once
        }

        private void Refresh()
        {
            MusicStore.Apply(_mixer, _settings.DefaultVolume);
            ApplyVolume();
            if (!MusicStore.IsOn) _source.Stop(); // Update starts the next track once it is on
        }
    }
}
