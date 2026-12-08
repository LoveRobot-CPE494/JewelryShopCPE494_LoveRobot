using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Opens the Jewelry Ideas Panel with the Gem Details Panel, on the other side of
    /// the held Gem, with the same side flip and fade (spec #503). Reads
    /// <see cref="GemDetailsBehaviour"/>; adds no flow or Viewing Zone logic.</summary>
    public class JewelryIdeasBehaviour : MonoBehaviour
    {
        private const float DefaultWidthM = 0.36f;

        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("World-space panel root, not this GameObject; toggled active.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("The panel's look; unwired = the panel opens with no text.")]
        [SerializeField] private JewelryIdeasView _view;
        [Tooltip("Customer head; empty = Camera.main.")]
        [SerializeField] private Transform _head;

        private bool _isShown;
        private CanvasGroup _fade;
        private PanelHeightHold _height;
        private bool _warnedUnwired;

        private bool IsWired => _details != null && _panel != null;

        /// <summary>Distance from the anchor to the panel: at least Gem Details' own, and
        /// enough that the panel's near edge clears the Gem.</summary>
        public static float OffsetM(float detailsOffsetM, float widthM) =>
            Mathf.Max(detailsOffsetM, widthM * 0.5f + GemDetailsBehaviour.GemClearanceM);

        private void OnEnable()
        {
            bool warn = !_warnedUnwired;
            _warnedUnwired = true;
            if (!IsWired)
            {
                if (warn) Debug.LogWarning("JewelryIdeasBehaviour: details or panel is unwired; "
                    + "panel stays closed.", this);
                return;
            }
            if (_view == null)
            {
                if (warn) Debug.LogWarning("JewelryIdeasBehaviour: view is unwired; no text.",
                    this);
            }
            else if (!_view.TryGetComponent(out _fade))
                _fade = _view.gameObject.AddComponent<CanvasGroup>();
            _panel.SetActive(false);
            _isShown = false;
        }

        private void OnDisable()
        {
            if (!IsWired) return;
            _panel.SetActive(false);
            _isShown = false;
        }

        private void LateUpdate()
        {
            if (!IsWired) return;
            bool open = _details.IsShown;
            var head = _head != null ? _head
                : (Camera.main != null ? Camera.main.transform : null);
            if (open)
            {
                float side = _details.IsOnRight ? -1f : 1f; // the other side of the Gem
                var position = _details.Anchor + side * _details.Right * OffsetM(
                    _details.SideOffsetM, _view != null ? _view.WidthM : DefaultWidthM);
                if (!_isShown)
                {
                    if (_view != null) _view.Show(JewelryIdeaContent.Build(_details.Flow.Shown));
                    _height.Reset(position.y);
                    _panel.SetActive(true);
                }
                position.y = _height.Next(position.y, Time.unscaledDeltaTime);
                _panel.transform.position = position;
                if (head != null && position != head.position)
                    _panel.transform.rotation = Quaternion.LookRotation(position - head.position);
                if (_fade != null) _fade.alpha = _details.SideFadeAlpha;
            }
            else if (_isShown) _panel.SetActive(false);
            _isShown = open;
        }
    }
}
