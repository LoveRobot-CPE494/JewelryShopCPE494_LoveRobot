using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// Turns this transform about the world vertical axis to face the Customer, and gives the
    /// same yaw to <see cref="_followers"/> (the refusal message), so they turn as one while
    /// each keeps its own place.
    /// </summary>
    public sealed class PanelFacer : MonoBehaviour
    {
        [Tooltip("The Customer's head; empty uses the main camera.")]
        [SerializeField] private Transform _head;
        [Tooltip("Transforms that take this panel's yaw, e.g. the refusal message.")]
        [SerializeField] private Transform[] _followers;
        [Min(0f)] [SerializeField] private float _smoothing = 12f;
        [Min(0f)] [SerializeField] private float _stopDistanceMeters = 0.2f;

        private bool _snapNext = true;
        private bool _warned;

        private void OnEnable() => _snapNext = true;

        // After the head has moved, so the panel never lags a frame behind it.
        private void LateUpdate()
        {
            var head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
            if (head == null)
            {
                Warn("no head and no main camera; the panel keeps its fixed angle");
                return;
            }

            var p = transform.position;
            var h = head.position;
            var settings = new PanelFacingSettings
            {
                Smoothing = _smoothing, StopDistanceMeters = _stopDistanceMeters,
            };
            var yaw = PanelFacing.NextYaw(p.x, p.z, h.x, h.z, transform.eulerAngles.y,
                Time.deltaTime, _snapNext, settings);
            _snapNext = false;

            var rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.rotation = rotation;
            if (_followers == null) return;
            foreach (var follower in _followers)
            {
                if (follower != null) follower.rotation = rotation;
                else Warn("a follower is unwired; it keeps its fixed angle");
            }
        }

        private void Warn(string what)
        {
            if (!_warned) Debug.LogWarning($"PanelFacer: {what}.", this);
            _warned = true;
        }
    }
}
