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
        /// <summary>The child that holds the drawn parts of a held object.</summary>
        public const string VisualChildName = "Visual";

        /// <summary>Sets Velocity Tracking, the velocity caps, Far Attach Mode Near and the
        /// one-hand select filter; adds the leash if the prefab has none (silently: the caller
        /// warns if it wants to). Call once, from Awake. Body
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
            // The other hand cannot take it: let go first (ADR-0044).
            grab.selectFilters.Add(new OneHandSelectFilter());
            if (!grab.TryGetComponent(out HeldObjectLeashBehaviour _))
                grab.gameObject.AddComponent<HeldObjectLeashBehaviour>();
        }

        /// <summary>Draws the held object where the Controller is each frame, not where the
        /// 50 Hz physics last put it: without this it trails the hand (#379). Uses a "Visual"
        /// child, or builds one from the renderers: loose renderer children move under it and a
        /// root mesh is copied onto it. Colliders stay put.</summary>
        public static void PredictVisuals(XRGrabInteractable grab)
        {
            var root = grab.transform;
            var visual = root.Find(VisualChildName);
            if (visual == null)
            {
                visual = new GameObject(VisualChildName).transform;
                visual.SetParent(root, false);
                var loose = root.Cast<Transform>().Where(child => child != visual
                    && child != grab.attachTransform && child.GetComponent<Renderer>() != null
                    && child.GetComponentInChildren<Collider>() == null).ToList();
                foreach (var child in loose) child.SetParent(visual, true);
                MoveRootMesh(root.gameObject, visual.gameObject);
            }
            grab.predictedVisualsTransform = visual;
        }

        private static void MoveRootMesh(GameObject root, GameObject visual)
        {
            if (!root.TryGetComponent(out MeshFilter filter)
                || !root.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) return;
            visual.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var copy = visual.AddComponent<MeshRenderer>();
            copy.sharedMaterials = renderer.sharedMaterials;
            copy.shadowCastingMode = renderer.shadowCastingMode;
            copy.receiveShadows = renderer.receiveShadows;
            renderer.enabled = false;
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
