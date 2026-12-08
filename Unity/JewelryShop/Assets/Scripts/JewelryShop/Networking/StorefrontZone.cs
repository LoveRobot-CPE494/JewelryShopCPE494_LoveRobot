using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// The Storefront floor as a trigger box. Cheryll counts as "in the Storefront" while her
    /// position is inside it; Answer then leaves her where she stands.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class StorefrontZone : MonoBehaviour
    {
        private BoxCollider _box;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        /// <summary>True when the world point lies inside the zone's box.</summary>
        public bool Contains(Vector3 worldPosition)
        {
            if (_box == null) _box = GetComponent<BoxCollider>();
            // Local space, so a rotated or scaled zone is exact (bounds would be its AABB).
            var half = _box.size * 0.5f;
            var local = transform.InverseTransformPoint(worldPosition) - _box.center;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y &&
                Mathf.Abs(local.z) <= half.z;
        }
    }
}
