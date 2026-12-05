using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Where the Staff Avatar's Quest copy stands, for code that must not depend on Netcode (the
    /// Storefront's Certificate). Set while the copy is spawned; null otherwise.
    /// </summary>
    public static class StaffAvatarSpot
    {
        /// <summary>The copy's root transform, or null when no copy is spawned.</summary>
        public static Transform Root { get; internal set; }

        /// <summary>Her right hand bone, or null without a copy or a humanoid rig.</summary>
        public static Transform Hand { get; internal set; }
    }
}
