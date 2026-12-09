using JewelryShop.Core;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>A left stick click warps the Customer back to the start point, position and
    /// facing (#241, ADR-0026; shortcut in ADR-0028). Storefront only: the Teleop scene never
    /// gets this component. The warp is an XRI teleport request, so it is an instant cut with
    /// no vignette fade (the Storefront vignette listens to the move provider only).</summary>
    public class WarpToStartBehaviour : MonoBehaviour
    {
        [Tooltip("Where the Customer spawns: the Storefront's CustomerSpawnPoint.")]
        [SerializeField] private Transform _startPoint;
        [Tooltip("The rig's TeleportationProvider; its delayTime stays untouched.")]
        [SerializeField] private TeleportationProvider _teleportationProvider;

        [Tooltip("Short cue heard in the headset when a manual Warp arrives. Empty = the HUD "
            + "notice chime (HudChime.Notice).")]
        [SerializeField] private AudioClip _cueClip;

        private Shortcuts _shortcuts;
        private bool _isSubscribed;
        private bool _isManualPending;

        /// <summary>Counts completed manual Warps; CustomerPoseSource sends it to the Staff
        /// Console.</summary>
        public ushort WarpSequence { get; private set; }

        /// <summary>The Warp action this listens to (tests read whether it is on).</summary>
        public InputAction WarpAction => _shortcuts?.Storefront.Warp;

        private bool IsWired => _startPoint != null && _teleportationProvider != null;

        private void Awake() => _shortcuts = new Shortcuts();

        private void OnDestroy() => _shortcuts?.Dispose();

        private void OnEnable()
        {
            if (!IsWired)
            {
                Debug.LogWarning(
                    "WarpToStartBehaviour: start point or TeleportationProvider is unwired; "
                    + "the left stick click does nothing.", this);
                return;
            }
            _shortcuts.Storefront.Warp.performed += OnWarp;
            _shortcuts.Storefront.Warp.Enable();
            _teleportationProvider.locomotionEnded += OnTeleportApplied;
            _isSubscribed = true;
        }

        private void OnDisable()
        {
            if (!_isSubscribed) return;
            _shortcuts.Storefront.Warp.performed -= OnWarp;
            _shortcuts.Storefront.Warp.Disable();
            _teleportationProvider.locomotionEnded -= OnTeleportApplied;
            _isManualPending = false;
            _isSubscribed = false;
        }

        // Only the click marks a warp as manual: NewTurnHandoff calls Warp() directly, no cue.
        private void OnWarp(InputAction.CallbackContext context) => _isManualPending = Warp();

        /// <summary>The teleport finished: a pending manual Warp plays its cue once and bumps
        /// <see cref="WarpSequence"/>. Any other teleport (right stick, New Turn) passes
        /// silently.</summary>
        public void OnTeleportApplied(LocomotionProvider provider)
        {
            if (!_isManualPending) return;
            _isManualPending = false;
            WarpSequence++;
            WarpCue.Play(_cueClip);
        }

        /// <summary>Queues the warp; returns false when unwired or XRI refused it.</summary>
        public bool Warp()
        {
            if (!IsWired) return false;
            return _teleportationProvider.QueueTeleportRequest(
                BuildRequest(_startPoint.position, _startPoint.forward));
        }

        /// <summary>The teleport request for a start point: its position and yaw only, so a
        /// tilted start Transform cannot tilt the rig or the Customer's view.</summary>
        public static TeleportRequest BuildRequest(Vector3 position, Vector3 forward)
        {
            var flat = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            return new TeleportRequest
            {
                destinationPosition = position,
                destinationRotation = Quaternion.LookRotation(flat.normalized, Vector3.up),
                matchOrientation = MatchOrientation.TargetUpAndForward,
            };
        }
    }

    /// <summary>The Warp cue shared by the headset and the Staff Console (#600): a short 2D
    /// sound and a brief ring at the arrival point.</summary>
    public static class WarpCue
    {
        private const float RingSeconds = 0.5f;
        private static AudioClip s_default;

        /// <summary>Plays <paramref name="clip"/> (else the HUD notice chime) once, in the
        /// listener's head; a null clip and no chime plays nothing.</summary>
        public static void Play(AudioClip clip)
        {
            clip = clip != null ? clip : DefaultClip();
            if (clip == null) return;
            var go = new GameObject("WarpCueSound");
            var source = go.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.PlayOneShot(clip, 0.6f);
            Object.Destroy(go, clip.length + 0.1f);
        }

        /// <summary>A small flat ring that grows and flattens away at <paramref name="position"/>,
        /// then destroys itself. Local only, no collider, no screen overlay.</summary>
        public static void SpawnRing(Vector3 position)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "WarpCueRing";
            Object.Destroy(ring.GetComponent<Collider>());
            ring.transform.position = position + Vector3.up * 0.02f;
            ring.AddComponent<WarpRingEffect>().Begin(RingSeconds);
        }

        private static AudioClip DefaultClip()
        {
            if (s_default != null) return s_default;
            var samples = HudChime.Notice();
            s_default = AudioClip.Create("WarpCue", samples.Length, 1, HudChime.SampleRate, false);
            s_default.SetData(samples, 0);
            return s_default;
        }
    }

    /// <summary>Grows a flat disc to about 1.2 m wide over its life, squashing it to nothing,
    /// then destroys it.</summary>
    internal sealed class WarpRingEffect : MonoBehaviour
    {
        private float _age, _seconds;

        public void Begin(float seconds)
        {
            _seconds = seconds;
            Apply(0f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _seconds) { Destroy(gameObject); return; }
            Apply(_age / _seconds);
        }

        private void Apply(float t) =>
            transform.localScale = new Vector3(0.2f + t, 0.01f * (1f - t), 0.2f + t);
    }
}
