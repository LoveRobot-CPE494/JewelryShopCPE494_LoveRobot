using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace JewelryShop.Storefront
{
    /// <summary>Held the same way for the Gem Model, the Loupe and the Payment Card (#375-#379):
    /// moved by physics so walls stop it, a ray grab pulls it to the Controller.</summary>
    internal static class HeldMovement
    {
        /// <summary>Sets Velocity Tracking, the velocity caps and Far Attach Mode Near; adds the
        /// leash if the prefab has none (silently: the caller warns if it wants to). Body
        /// interpolation is the caller's: it must stay off while code writes the transform.
        /// </summary>
        public static void Configure(XRGrabInteractable grab,
            float maxLinearVelocityChange, float maxAngularVelocityChange)
        {
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.limitLinearVelocity = true;
            grab.maxLinearVelocityDelta = maxLinearVelocityChange;
            grab.limitAngularVelocity = true;
            grab.maxAngularVelocityDelta = maxAngularVelocityChange;
            grab.smoothPosition = false;
            grab.smoothRotation = false;
            // A ray grab pulls it to the Controller: held out on the ray, a shake drifts it (#376).
            grab.farAttachMode = InteractableFarAttachMode.Near;
            if (!grab.TryGetComponent(out HeldObjectLeashBehaviour _))
                grab.gameObject.AddComponent<HeldObjectLeashBehaviour>();
        }
    }

    /// <summary>A handheld object that owns <see cref="HeldNeighbors"/>.</summary>
    internal interface IHandheld
    {
        HeldNeighbors Neighbors { get; }
    }

    /// <summary>#378: while held, an object passes through the other Gem Models, the Loupe and
    /// the Payment Card instead of shoving them; walls and furniture still stop it. Collider
    /// pairs only: no layer setting changes.
    /// shortcut: only active objects at grab time; one enabled later still collides.</summary>
    internal sealed class HeldNeighbors
    {
        private readonly Transform _owner;
        private readonly Func<bool> _isHeld;
        private readonly List<(Collider Own, Collider Other)> _pairs =
            new List<(Collider Own, Collider Other)>();

        public HeldNeighbors(Transform owner, Func<bool> isHeld)
        {
            _owner = owner;
            _isHeld = isHeld;
        }

        public void Ignore()
        {
            var own = _owner.GetComponentsInChildren<Collider>();
            foreach (var other in HandheldColliders())
            {
                if (other.transform.IsChildOf(_owner)) continue;
                foreach (var mine in own)
                {
                    if (Physics.GetIgnoreCollision(mine, other)) continue; // not ours to undo
                    Physics.IgnoreCollision(mine, other);
                    _pairs.Add((mine, other));
                }
            }
        }

        public void Restore()
        {
            foreach (var (own, other) in _pairs)
            {
                if (own == null || other == null) continue;
                var holder = other.GetComponentInParent<IHandheld>();
                if (holder != null && holder.Neighbors._isHeld())
                    holder.Neighbors._pairs.Add((other, own)); // still held: its release undoes it
                else
                    Physics.IgnoreCollision(own, other, false);
            }
            _pairs.Clear();
        }

        private static IEnumerable<Collider> HandheldColliders() =>
            Object.FindObjectsByType<GemModel>(FindObjectsSortMode.None).Cast<Component>()
                .Concat(Object.FindObjectsByType<PocketItem>(FindObjectsSortMode.None))
                .Concat(Object.FindObjectsByType<PaymentCard>(FindObjectsSortMode.None))
                .SelectMany(c => c.GetComponentsInChildren<Collider>());
    }
}
