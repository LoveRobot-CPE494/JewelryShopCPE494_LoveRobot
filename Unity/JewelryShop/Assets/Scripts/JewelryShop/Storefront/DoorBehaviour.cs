using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Thin driver for one door, Front or Staff (#110): swings its leaves on their hinges when a
    /// tracked avatar (Customer head, Staff Avatar, or the Staff Avatar's Quest copy) is within
    /// range, rings the bell, and toggles the doorway blockers. Computed locally per device;
    /// nothing is synced.</summary>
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
        [Tooltip("Colliders blocking the doorway until fully open: one for walking and " +
            "teleport, one on CameraBlocking for the Staff Console camera.")]
        [SerializeField] private Collider[] _doorwayBlockers;
        [SerializeField] private AudioSource _audio;
        [Tooltip("Played once per opening (shop bell, latch); empty means silent (one warning).")]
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
            if (_doorwayBlockers != null)
                foreach (var blocker in _doorwayBlockers)
                    if (blocker != null) blocker.enabled = !_logic.IsDoorwayOpen;
            if (isBellDue && _bell != null && _audio != null) _audio.PlayOneShot(_bell);
        }

        private bool IsAnyAvatarInRange()
        {
            Vector3 centerPosition = (_center != null ? _center : transform).position;
            // The Staff Avatar's Quest copy is spawned at runtime, so it cannot be wired.
            if (IsInRange(StaffAvatarSpot.Root, centerPosition)) return true;
            if (_tracked == null) return false;
            foreach (var avatar in _tracked)
                if (IsInRange(avatar, centerPosition)) return true;
            return false;
        }

        private bool IsInRange(Transform avatar, Vector3 centerPosition)
        {
            if (avatar == null) return false;
            Vector3 offset = avatar.position - centerPosition;
            return DoorLogic.IsWithinHorizontalRange(offset.x, offset.z, _rangeM);
        }
    }
}
