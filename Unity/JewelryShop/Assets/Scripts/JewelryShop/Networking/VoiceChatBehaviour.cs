using JewelryShop.Core;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UniVRM10;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Two-way live voice for Staff Call: Microphone -> Opus -> link -> streamed AudioSource, only
    /// while the call is live (In call). Put one next to the StaffCallBehaviour on each end.
    /// Quest: the Staff's voice plays 3D from Cheryll's head, fading with distance, and her mouth
    /// follows its loudness.
    /// Staff Console: the Customer's voice plays 2D, its volume fading with the Cheryll-Customer
    /// distance, and her mouth follows the Staff's microphone. Answer starts In call, so the
    /// Customer's microphone is open for the whole call; the Staff's starts off and the Mic Toggle
    /// opens it (ADR-0030).
    /// Blink is not here: StaffExpressionDriver owns it (ADR-0019); this only writes the aa mouth.
    /// </summary>
    public sealed class VoiceChatBehaviour : MonoBehaviour
    {
        private const float FindAvatarIntervalSeconds = 0.5f;
        // A stall this long may have wrapped the one-second microphone clip, so resync.
        private const float MicrophoneStallSeconds = 0.5f;

        [SerializeField] private StaffLinkBehaviour _link;
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("Optional; defaults are used with a warning when empty.")]
        [SerializeField] private VoiceConfig _config;
        [Tooltip("Staff Console only: Cheryll's face. The Quest finds her networked copy itself.")]
        [SerializeField] private Vrm10Instance _staffAvatar;
        [Tooltip("Staff Console only: Alice's face; her mouth follows the Customer's voice.")]
        [SerializeField] private Vrm10Instance _customerAvatar;

        [Header("Staff Console only, optional")]
        [Tooltip("Shows the Mic Toggle key.")]
        [SerializeField] private Text _microphoneKeyText;
        [Tooltip("Shows whether the Staff's microphone is on.")]
        [SerializeField] private Text _microphoneStatusText;

        private VoiceSettings _settings;
        private StaffCallRole _role;
        private OpusVoiceCodec _encoder;
        private OpusVoiceCodec _decoder;
        private PcmRingBuffer _ring;
        private HalfDuplexGate _gate;
        private GameObject _speakerObject;
        private AudioSource _speaker;
        private AudioClip _speakerClip;
        private AudioClip _microphone;
        private string _microphoneDevice; // null is the system default
        private IVoiceChannel _subscribedChannel;
        private int _readPosition;
        private float _lastPumpSeconds;
        private bool _isLive;
#if UNITY_ANDROID && !UNITY_EDITOR
        private bool _isAwaitingPermission; // asked for the microphone; start when granted
#endif
        private MicrophoneMute _mute;
        private Shortcuts _shortcuts; // Staff only: the Customer has no mic key
        private volatile float _playbackLoudness; // written on the audio thread
        private float _microphoneLoudness;
        private float _mouth;
        private float _aliceMouth;
        private float _nextFindSeconds;
        private CheryllNetworkAvatar _copy;
        private Vrm10Instance _copyAvatar;
        private readonly float[] _frame = new float[OpusVoiceCodec.FrameSamples];
        private readonly float[] _decoded = new float[OpusVoiceCodec.FrameSamples];
        private readonly byte[] _packet = new byte[OpusVoiceCodec.MaxPacketBytes];

        private void Start()
        {
            if (_link == null || _call == null)
            {
                Debug.LogError("VoiceChatBehaviour: link or call not wired; voice is off.", this);
                enabled = false;
                return;
            }
            if (_config == null)
                Debug.LogWarning("VoiceChatBehaviour: no Voice Config; using defaults.", this);
            _settings = _config != null ? _config.Settings : VoiceSettings.Defaults;

            _role = _link.IsHost ? StaffCallRole.Staff : StaffCallRole.Customer;
            _mute = new MicrophoneMute(_role == StaffCallRole.Staff);
            if (_role == StaffCallRole.Staff)
            {
                _shortcuts = new Shortcuts();
                _shortcuts.Staff.MicToggle.Enable();
                if (_microphoneKeyText == null || _microphoneStatusText == null)
                    Debug.LogWarning("VoiceChatBehaviour: microphone key or status text not wired; "
                        + "the microphone shows only on the call status line.", this);
                if (_microphoneKeyText != null)
                    _microphoneKeyText.text =
                        _shortcuts.Staff.MicToggle.EnglishKeyName();
                ShowMicrophone();
            }
            if (_role == StaffCallRole.Staff && _staffAvatar == null)
                Debug.LogWarning("VoiceChatBehaviour: Staff avatar not wired; "
                    + "her mouth will not move.", this);
            if (_role == StaffCallRole.Staff && _customerAvatar == null)
                Debug.LogWarning("VoiceChatBehaviour: Customer avatar not wired; "
                    + "Alice's mouth will not move.", this);
            _encoder = new OpusVoiceCodec();
            _decoder = new OpusVoiceCodec();
            const int sampleRate = OpusVoiceCodec.SampleRate;
            _ring = new PcmRingBuffer(sampleRate,
                Mathf.RoundToInt(sampleRate * _settings.JitterBufferSeconds));
            if (_role == StaffCallRole.Customer && _settings.IsHalfDuplexEnabled)
                _gate = new HalfDuplexGate(_settings.HalfDuplexMuteLoudness,
                    _settings.HalfDuplexReleaseSeconds);

            // The speaker lives on its own child: on the Quest it moves to Cheryll's head, and
            // moving this object would drag the call object and its siblings along.
            _speakerObject = new GameObject("StaffCallVoiceSpeaker");
            _speakerObject.transform.SetParent(transform, false);
            // Streamed clip: Unity pulls samples from the ring on the audio thread.
            _speakerClip = AudioClip.Create(
                "StaffCallVoice", sampleRate, 1, sampleRate, true, OnRead);
            _speaker = _speakerObject.AddComponent<AudioSource>();
            _speaker.clip = _speakerClip;
            _speaker.loop = true;
            // Quest hears Cheryll from her head (3D); the Staff Console hears the Customer plainly.
            var isCustomer = _role == StaffCallRole.Customer;
            _speaker.spatialBlend = isCustomer ? 1f : 0f;
            // Linear, never logarithmic: only linear reaches true silence at the far distance.
            _speaker.rolloffMode = AudioRolloffMode.Linear;
            _speaker.minDistance = _settings.VoiceNearMeters;
            _speaker.maxDistance = _settings.VoiceFarMeters;
            _speaker.mute = isCustomer; // silent until Cheryll's head is found
            _speaker.Play();
            // Her scene once shipped without a listener and the Customer was inaudible. The voice
            // is 2D there, so where the listener sits does not matter.
            if (!isCustomer && FindAnyObjectByType<AudioListener>() == null)
            {
                Debug.LogWarning("VoiceChatBehaviour: no AudioListener in the scene; "
                    + "adding one.", this);
                gameObject.AddComponent<AudioListener>();
            }
        }

        private void OnEnable() => _shortcuts?.Staff.MicToggle.Enable();

        private void OnDisable()
        {
            _shortcuts?.Staff.MicToggle.Disable();
            if (_ring == null) return; // Start never finished
            Unsubscribe();
            if (_isLive) SetLive(false);
            _mouth = 0f;
            WriteMouth(_role == StaffCallRole.Staff ? _staffAvatar : _copyAvatar, 0f);
            _aliceMouth = 0f;
            if (_role == StaffCallRole.Staff) WriteMouth(_customerAvatar, 0f);
        }

        private void OnDestroy()
        {
            _shortcuts?.Dispose();
            if (_speakerClip == null) return;
            if (_speaker != null) _speaker.Stop(); // scene unload may have destroyed it
            Destroy(_speakerClip);
        }

        /// <summary>True while the user has muted the microphone (talk / not talk).</summary>
        public bool IsMicrophoneMuted => _mute != null && _mute.IsMuted;

        private void OnRead(float[] data)
        {
            _ring.Read(data);
            _playbackLoudness = VoiceMath.RootMeanSquare(data, data.Length);
            // After the loudness: the gain must not open the mouth or trip half-duplex.
            VoiceMath.Amplify(data, _settings.VoiceGain);
        }

        private void Update()
        {
            // The link builds its channel in its own Awake and may be rebuilt: follow it.
            Subscribe(_link.Voice);
            var session = _call.Session;
            var isLive = session != null && VoiceMath.IsLive(_role, session.State);
            if (isLive != _isLive) SetLive(isLive);
            if (_shortcuts != null && _shortcuts.Staff.MicToggle.WasPressedThisFrame())
                PressMicToggle(session);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_isLive && _isAwaitingPermission && UnityEngine.Android.Permission
                    .HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                _isAwaitingPermission = false;
                StartMicrophone();
            }
#endif
            if (_isLive) PumpMicrophone();
            UpdateMouth();
        }

        private void LateUpdate()
        {
            if (_role == StaffCallRole.Staff)
            {
                _speaker.volume = CustomerVoiceVolume();
                return;
            }
            // Cheryll's copy walks around, so her voice follows her head; no head, no sound.
            // (Unity's linear rolloff does the distance fade.)
            var head = _copy != null ? _copy.HeadBone : null;
            _speaker.mute = head == null;
            if (head != null) _speakerObject.transform.position = head.position;
        }

        private void Subscribe(IVoiceChannel channel)
        {
            if (channel == _subscribedChannel) return;
            Unsubscribe();
            _subscribedChannel = channel;
            _subscribedChannel.PacketReceived += OnPacket;
        }

        private void Unsubscribe()
        {
            if (_subscribedChannel == null) return;
            _subscribedChannel.PacketReceived -= OnPacket;
            _subscribedChannel = null;
        }

        // The Customer's voice follows the Cheryll-Customer distance on the floor plane (the pose
        // and Cheryll share the world frame: the Customer Avatar is placed at the pose's X and Z).
        // No pose or no avatar plays at full volume, so a lost pose never silences a call.
        private float CustomerVoiceVolume()
        {
            var mailbox = _link.CustomerPose;
            if (_staffAvatar == null || !mailbox.IsAvailable) return 1f;
            var staff = _staffAvatar.transform.position;
            var pose = mailbox.Latest;
            var meters = Vector2.Distance(
                new Vector2(staff.x, staff.z), new Vector2(pose.HeadX, pose.HeadZ));
            return VoiceMath.DistanceVolume(
                meters, _settings.VoiceNearMeters, _settings.VoiceFarMeters);
        }

        private void PressMicToggle(StaffCallSession session)
        {
            if (session == null) return;
            if (session.State != StaffCallState.Serving) return;
            _mute.Toggle();
            ShowMicrophone();
            Debug.Log(_mute.IsMuted ? "Staff Call voice: microphone off"
                : "Staff Call voice: microphone on", this);
        }

        // Staff Console: the mic state shows in the panel and on the Serving status line.
        private void ShowMicrophone()
        {
            if (_role != StaffCallRole.Staff) return;
            var isOn = _isLive && !_mute.IsMuted;
            if (_microphoneStatusText != null)
                _microphoneStatusText.text = isOn ? "Microphone: ON" : "Microphone: OFF";
            _call.ShowMicrophone(_isLive
                ? MicrophoneMute.StatusText(
                    _mute.IsMuted, _shortcuts.Staff.MicToggle.EnglishKeyName())
                : "");
        }

        private void SetLive(bool isLive)
        {
            _isLive = isLive;
            _mute.Reset();
            ShowMicrophone();
#if UNITY_ANDROID && !UNITY_EDITOR
            _isAwaitingPermission = false;
#endif
            _ring.Clear();
            // Answer starts In call; the Customer ignores a repeat.
            if (isLive && _role == StaffCallRole.Staff) _call.Session.Arrive();
            if (isLive) StartMicrophone();
            else StopMicrophone();
        }

        private void StartMicrophone()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                    UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(
                    UnityEngine.Android.Permission.Microphone);
                _isAwaitingPermission = true;
                Debug.LogWarning("VoiceChatBehaviour: microphone permission requested; "
                    + "the microphone starts once it is granted.", this);
                return;
            }
#endif
            if (Microphone.devices.Length == 0)
            {
                Debug.LogWarning("VoiceChatBehaviour: no microphone found; "
                    + "you will not be heard.", this);
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            // After the last early return, and before recording starts.
            if (_settings.IsCommunicationAudioModeRequested)
                SetAndroidAudioMode(3); // MODE_IN_COMMUNICATION
#endif
            _microphoneDevice = null;
            if (_role == StaffCallRole.Customer)
            {
                _microphoneDevice = VoiceMath.PickMicrophone(
                    Microphone.devices, _settings.CustomerMicrophoneName);
                if (_microphoneDevice == null)
                    Debug.LogWarning("VoiceChatBehaviour: no microphone named "
                        + $"'{_settings.CustomerMicrophoneName}'; using the default.", this);
            }
            else
            {
                // With the headset on this same PC its microphone can be the Windows default, and
                // the Customer would hear her own words back as the Staff's.
                _microphoneDevice = VoiceMath.PickMicrophoneExcept(
                    Microphone.devices, _settings.CustomerMicrophoneName);
                if (_microphoneDevice == null && VoiceMath.PickMicrophone(
                        Microphone.devices, _settings.CustomerMicrophoneName) != null)
                    Debug.LogWarning("VoiceChatBehaviour: the headset microphone is the only one; "
                        + "the Customer may hear her own voice.", this);
            }
            Debug.Log("Staff Call voice: recording from "
                + (_microphoneDevice ?? "the default microphone"), this);
            _microphone = Microphone.Start(_microphoneDevice, true, 1, OpusVoiceCodec.SampleRate);
            // shortcut: no resampler, so a device that will not do 16 kHz is refused;
            // add one if a real device needs it.
            if (_microphone != null && _microphone.frequency != OpusVoiceCodec.SampleRate)
            {
                Debug.LogError($"VoiceChatBehaviour: microphone runs at {_microphone.frequency} "
                    + "Hz, not 16000; you will not be heard.", this);
                StopMicrophone();
                return;
            }
            _readPosition = 0;
            _lastPumpSeconds = Time.unscaledTime;
        }

        private void StopMicrophone()
        {
            _microphoneLoudness = 0f;
            if (_microphone != null)
            {
                Microphone.End(_microphoneDevice);
                Destroy(_microphone);
                _microphone = null;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_settings.IsCommunicationAudioModeRequested)
                SetAndroidAudioMode(0); // MODE_NORMAL
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void SetAndroidAudioMode(int mode)
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var audio = activity.Call<AndroidJavaObject>("getSystemService", "audio");
                audio.Call("setMode", mode);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning(
                    $"VoiceChatBehaviour: cannot set the Android audio mode: {e.Message}", this);
            }
        }
#endif

        private void PumpMicrophone()
        {
            if (_microphone == null) return;
            var position = Microphone.GetPosition(_microphoneDevice);
            var length = _microphone.samples;
            var now = Time.unscaledTime;
            if (now - _lastPumpSeconds >= MicrophoneStallSeconds)
                _readPosition = position; // a long stall may have wrapped the clip: skip ahead
            _lastPumpSeconds = now;
            var available = (position - _readPosition + length) % length;
            while (available >= OpusVoiceCodec.FrameSamples)
            {
                _microphone.GetData(_frame, _readPosition);
                _readPosition = (_readPosition + OpusVoiceCodec.FrameSamples) % length;
                available -= OpusVoiceCodec.FrameSamples;
                SendFrame();
            }
        }

        private void SendFrame()
        {
            _microphoneLoudness = _mute.LocalLoudness(
                VoiceMath.RootMeanSquare(_frame, _frame.Length));
            // Half-duplex: do not send Cheryll's own voice back to her. The gate keeps
            // listening even while the user is muted.
            var isHalfDuplexMuted = _gate != null && _gate.UpdateIsMuted(
                _playbackLoudness, Time.realtimeSinceStartupAsDouble);
            if (!_mute.CanSend(isHalfDuplexMuted)) return;
            var length = _encoder.Encode(_frame, _packet);
            _link.Voice.Send(_packet, length);
        }

        private void OnPacket(byte[] packet, int length)
        {
            if (!_isLive) return; // voice is live only while In call
            try
            {
                var count = _decoder.Decode(packet, length, _decoded);
                _ring.Write(_decoded, count);
            }
            catch (System.Exception e)
            {
                // A corrupt packet is dropped; the next one recovers.
                Debug.LogWarning(
                    $"VoiceChatBehaviour: dropped a bad voice packet: {e.Message}", this);
            }
        }

        private void UpdateMouth()
        {
            // The Staff's mouth follows her microphone; the Customer sees it follow what she hears.
            var loudness = !_isLive ? 0f
                : _role == StaffCallRole.Staff ? _microphoneLoudness : _playbackLoudness;
            var target = VoiceMath.MouthOpen(
                loudness, _settings.MouthSilenceLoudness, _settings.MouthFullLoudness);
            _mouth = Mathf.MoveTowards(
                _mouth, target, _settings.MouthSpeedPerSecond * Time.deltaTime);

            if (_role == StaffCallRole.Staff)
            {
                // Alice's mouth follows the Customer's voice, smoothed apart from Cheryll's.
                var aliceTarget = VoiceMath.MouthOpen(_isLive ? _playbackLoudness : 0f,
                    _settings.MouthSilenceLoudness, _settings.MouthFullLoudness);
                _aliceMouth = Mathf.MoveTowards(
                    _aliceMouth, aliceTarget, _settings.MouthSpeedPerSecond * Time.deltaTime);
                WriteMouth(_customerAvatar, _aliceMouth);
            }

            var avatar = _staffAvatar;
            if (_role == StaffCallRole.Customer)
            {
                if (_copy == null)
                {
                    _copyAvatar = null; // she is gone (or not here yet): close her mouth
                    _mouth = 0f;
                    if (Time.unscaledTime < _nextFindSeconds) return;
                    _nextFindSeconds = Time.unscaledTime + FindAvatarIntervalSeconds;
                    _copy = FindAnyObjectByType<CheryllNetworkAvatar>();
                    if (_copy != null) _copyAvatar = _copy.GetComponent<Vrm10Instance>();
                }
                avatar = _copyAvatar;
            }
            WriteMouth(avatar, _mouth);
        }

        // Only aa: StaffExpressionDriver owns happy, relaxed, angry, sad and blink.
        private static void WriteMouth(Vrm10Instance avatar, float weight)
        {
            if (avatar != null && avatar.Runtime != null)
                avatar.Runtime.Expression.SetWeight(ExpressionKey.Aa, weight);
        }
    }
}
