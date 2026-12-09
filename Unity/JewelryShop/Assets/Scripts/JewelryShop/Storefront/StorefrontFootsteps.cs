using JewelryShop.Core;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// Quiet local sneaker steps while the Customer walks with the left Controller stick (#502).
    /// Plays on this headset only (a 2D AudioSource, nothing networked). Steps follow the
    /// distance the stick actually moved her, so walls, physical steps, turning, teleports and
    /// recentering stay silent. Unwired or without clips it is silent.
    /// </summary>
    public sealed class StorefrontFootsteps : MonoBehaviour
    {
        [Tooltip("The rig's ContinuousMoveProvider (left stick walking).")]
        [SerializeField] private ContinuousMoveProvider _moveProvider;
        [Tooltip("The rig's GravityProvider. Falls back to the one found in the scene.")]
        [SerializeField] private GravityProvider _gravityProvider;
        [Tooltip("The rig's TeleportationProvider (a teleport resets the step count). Falls "
            + "back to the one found in the scene.")]
        [SerializeField] private TeleportationProvider _teleportationProvider;
        [Tooltip("The rig's XROrigin. Falls back to the one found in the scene.")]
        [SerializeField] private XROrigin _xrOrigin;
        [Tooltip("A 2D (spatial blend 0) AudioSource, Play On Awake off, low volume.")]
        [SerializeField] private AudioSource _source;
        [Tooltip("Single-step clips (Audio/Sfx/Footstep1..4). Empty means silent.")]
        [SerializeField] private AudioClip[] _clips;
        [Tooltip("Metres walked between two steps.")]
        [SerializeField, Min(0.2f)] private float _strideMeters = 0.7f;
        [Tooltip("Volume of each step; keep it far below Staff Call speech.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 0.12f;

        private FootstepCadence _cadence;
        private Vector3 _prevWorld;
        private Vector3 _prevLocal;
        private bool _hasPrev;
        private bool _rebaseline;
        private int _lastClip = -1;

        private void OnEnable()
        {
            if (_teleportationProvider == null)
                _teleportationProvider = FindAnyObjectByType<TeleportationProvider>();
            if (_teleportationProvider != null)
                _teleportationProvider.locomotionEnded += OnTeleported;
        }

        private void Start()
        {
            if (_gravityProvider == null) _gravityProvider = FindAnyObjectByType<GravityProvider>();
            if (_xrOrigin == null) _xrOrigin = FindAnyObjectByType<XROrigin>();
            if (_moveProvider == null || _xrOrigin == null || _source == null)
                Debug.LogWarning("StorefrontFootsteps: move provider, XR origin or AudioSource "
                    + "is unwired; the Customer's steps are silent.", this);
            else if (_clips == null || _clips.Length == 0)
                Debug.LogWarning("StorefrontFootsteps: no clips assigned; the Customer's steps "
                    + "are silent.", this);
        }

        private void OnDisable()
        {
            if (_teleportationProvider != null)
                _teleportationProvider.locomotionEnded -= OnTeleported;
        }

        private void Update() => Tick(Time.deltaTime);

        // The teleport lands around this frame; drop this frame's jump and start again.
        private void OnTeleported(LocomotionProvider provider) => _rebaseline = true;

        /// <summary>Horizontal metres the rig carried the head since last frame, ignoring
        /// the head's own movement inside the rig (physical steps) and turning about the head.</summary>
        public static float StickDisplacement(Transform origin, Vector3 prevHeadWorld,
            Vector3 prevHeadLocal)
        {
            var moved = origin.TransformPoint(prevHeadLocal) - prevHeadWorld;
            moved.y = 0f;
            return moved.magnitude;
        }

        /// <summary>One frame of footstep timing; Update calls it.</summary>
        public void Tick(float dt)
        {
            if (_moveProvider == null || _xrOrigin == null || _xrOrigin.Camera == null
                || _xrOrigin.Origin == null) return;
            var cadence = _cadence ??= new FootstepCadence(_strideMeters);
            var origin = _xrOrigin.Origin.transform;
            var head = _xrOrigin.Camera.transform;

            var distance = _hasPrev ? StickDisplacement(origin, _prevWorld, _prevLocal) : 0f;
            _prevWorld = head.position;
            _prevLocal = origin.InverseTransformPoint(_prevWorld);
            _hasPrev = true;
            if (_rebaseline)
            {
                _rebaseline = false;
                cadence.Reset();
                return;
            }

            var stick = _moveProvider.locomotionState == LocomotionState.Moving;
            var grounded = _gravityProvider == null || _gravityProvider.isGrounded;
            if (cadence.Advance(dt, stick, grounded, distance)) PlayStep();
        }

        private void PlayStep()
        {
            if (_source == null || _clips == null || _clips.Length == 0) return;
            var index = Random.Range(0, _clips.Length);
            if (_clips.Length > 1 && index == _lastClip) index = (index + 1) % _clips.Length;
            _lastClip = index;
            if (_clips[index] == null) return;
            _source.pitch = Random.Range(0.95f, 1.05f);
            _source.PlayOneShot(_clips[index], _volume * Random.Range(0.85f, 1f));
        }
    }
}
