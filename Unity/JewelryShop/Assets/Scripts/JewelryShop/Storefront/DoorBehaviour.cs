using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Thin driver for one Front Door (#110): swings its leaves on their hinges when a
    /// tracked avatar (Customer head, Staff Avatar) is within range, rings the bell, and
    /// toggles the doorway blocker. Computed locally per device; nothing is synced.</summary>
    public class DoorBehaviour : MonoBehaviour
    {
        /// <summary>One door leaf and the hinge it swings on.</summary>
        [System.Serializable]
        public class Leaf
        {
            /// <summary>Hinge pivot Transform; rotated about its local Y.</summary>
            [Tooltip("Hinge pivot Transform; rotated about its local Y.")]
            public Transform Hinge;
            /// <summary>Open angle in degrees, signed (opens into the shop).</summary>
            [Tooltip("Open angle in degrees, signed (opens into the shop).")]
            public float OpenAngleDeg = 90f;

            private Quaternion _closedRotation;

            /// <summary>Remembers the hinge's current rotation as the closed pose.</summary>
            public void CaptureClosedPose()
            {
                if (Hinge != null) _closedRotation = Hinge.localRotation;
            }

            /// <summary>Swings the hinge from closed (0) to fully open (1).</summary>
            public void Apply(float openFraction)
            {
                if (Hinge == null) return;
                Hinge.localRotation =
                    _closedRotation * Quaternion.Euler(0f, OpenAngleDeg * openFraction, 0f);
            }
        }

        [SerializeField] private Leaf[] _leaves;
        [Tooltip("Customer head and Staff Avatar transforms to watch.")]
        [SerializeField] private Transform[] _tracked;
        [SerializeField] private float _rangeM = 1.2f;
        [SerializeField] private float _openSeconds = 0.8f;
        [SerializeField] private float _closeDelaySeconds = 1.5f;
        [Tooltip("Measured from this point (door centre); falls back to this Transform.")]
        [SerializeField] private Transform _center;
        [Tooltip("Collider blocking the doorway (and teleport) until fully open.")]
        [SerializeField] private Collider _doorwayBlocker;
        [SerializeField] private AudioSource _audio;
        [Tooltip("Shop bell; empty means silent (one warning).")]
        [SerializeField] private AudioClip _bell;

        private DoorLogic _logic;

        private void Awake()
        {
            _logic = new DoorLogic(_openSeconds, _closeDelaySeconds);
            if (_leaves != null)
                foreach (var leaf in _leaves) leaf.CaptureClosedPose();
            if (_bell == null)
                Debug.LogWarning("DoorBehaviour: no bell clip; the door is silent.", this);
            else if (_audio == null)
                Debug.LogWarning("DoorBehaviour: no AudioSource; the door is silent.", this);
            if (_leaves == null || _leaves.Length == 0 || _tracked == null || _tracked.Length == 0)
                Debug.LogWarning(
                    "DoorBehaviour: leaves or tracked avatars unwired; the door stays shut.", this);
        }

        private void Update()
        {
            bool isBellDue = _logic.Tick(IsAnyAvatarInRange(), Time.deltaTime);
            if (_leaves != null)
                foreach (var leaf in _leaves) leaf.Apply(_logic.OpenFraction);
            if (_doorwayBlocker != null) _doorwayBlocker.enabled = !_logic.IsDoorwayOpen;
            if (isBellDue && _bell != null && _audio != null) _audio.PlayOneShot(_bell);
        }

        private bool IsAnyAvatarInRange()
        {
            if (_tracked == null) return false;
            Vector3 centerPosition = (_center != null ? _center : transform).position;
            foreach (var avatar in _tracked)
            {
                if (avatar == null) continue;
                Vector3 offset = avatar.position - centerPosition;
                if (DoorLogic.IsWithinHorizontalRange(offset.x, offset.z, _rangeM)) return true;
            }
            return false;
        }
    }
}
