using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.Storefront
{
    /// <summary>The Gem Details Panel's look (spec #336, Pinned grade layout, Complementary
    /// palette): headline, info line, four grade rows built at runtime, Price. Every reference
    /// is optional: a missing one warns once and is skipped, the rest still shows. The panel has
    /// no buttons (ADR-0031) and no real-time blur: the glass is a translucent ground.</summary>
    public class GemDetailsView : MonoBehaviour
    {
        private const float PanelPadMm = 8f, RowGapMm = 4f, EdgeMm = 0.6f;

        [SerializeField] private TMP_Text _headline;
        [Tooltip("Species · Mohs · Treatment · origin.")]
        [SerializeField] private TMP_Text _info;
        [SerializeField] private TMP_Text _price;
        [Tooltip("Rows, dots and Grade Tags are built under this rect at run time. Its top-left "
            + "corner is where the first row starts; it is as wide as the panel's content.")]
        [SerializeField] private RectTransform _rows;
        [Tooltip("The panel's ground image: gets the navy colour at 88 % opacity, a light top "
            + "edge and a faint noise child.")]
        [SerializeField] private Image _ground;
        [Tooltip("The Price box's border graphic: gets the amber colour.")]
        [SerializeField] private Graphic _priceBorder;

        [Header("Sizes")]
        [Tooltip("The panel's rectangle; empty = its size is left as it is.")]
        [SerializeField] private RectTransform _panelRect;
        [Tooltip("Metres per canvas unit as authored on the panel rect (0.001 = 1 unit is "
            + "1 mm). Read here, not live: the open animation scales the panel from zero.")]
        [SerializeField, Min(1e-6f)] private float _canvasScale = 0.001f;
        [Tooltip("Panel width and height in metres (#463: 16 x 28 cm, portrait).")]
        [SerializeField] private Vector2 _panelSizeM = new Vector2(0.16f, 0.28f);
        [Tooltip("Body text height in millimetres (at least about 8).")]
        [SerializeField] private float _bodyTextMm = 8f;
        [Tooltip("Headline and Price height in millimetres (about 15).")]
        [SerializeField] private float _headlineMm = 15f;

        /// <summary>Configured panel width in metres.</summary>
        public float WidthM => _panelSizeM.x;

        private readonly HashSet<string> _warned = new HashSet<string>();
        private readonly List<GemDetailsRowView> _rowViews = new List<GemDetailsRowView>();
        private GemDetailsContent? _shown;
        private bool _hasGlass;

        private float Unit => 0.001f / _canvasScale;

        private void OnEnable()
        {
            ApplySizes();
            // Show runs before the panel is active, when TextMeshPro cannot measure yet.
            if (_shown.HasValue) Show(_shown.Value);
        }

        /// <summary>Draws the content into the wired texts and builds its rows.</summary>
        public void Show(GemDetailsContent content)
        {
            _shown = content;
            ApplySizes();
            Set(_headline, content.Headline, "headline");
            Set(_info, content.Info, "info");
            Set(_price, content.Price, "price");
            ApplyPalette();
            ShowRows(new[] { content.Cut, content.Color, content.Clarity, content.Carat });
        }

        private void Set(TMP_Text text, string value, string name)
        {
            if (text == null) Warn(name);
            else text.text = value;
        }

        private void Warn(string piece)
        {
            if (_warned.Add(piece))
                Debug.LogWarning("GemDetailsView: " + piece + " is unwired; skipped.", this);
        }

        private void ApplySizes()
        {
            float unit = Unit;
            if (_panelRect != null) _panelRect.sizeDelta = _panelSizeM * 1000f * unit;
            float body = _bodyTextMm * unit, head = _headlineMm * unit;
            if (_headline != null) _headline.fontSize = head;
            if (_price != null) _price.fontSize = head;
            if (_info != null)
            {
                _info.fontSize = body;
                _info.textWrappingMode = TextWrappingModes.Normal; // about 200 mm, wraps to 2 lines
            }
        }

        private void ApplyPalette()
        {
            if (_headline != null) _headline.color = GemDetailsPalette.Text;
            if (_price != null) _price.color = GemDetailsPalette.Text;
            if (_info != null) _info.color = GemDetailsPalette.Secondary;
            if (_priceBorder != null) _priceBorder.color = GemDetailsPalette.Amber;
            if (_ground == null) { Warn("ground"); return; }
            var ground = GemDetailsPalette.Ground;
            ground.a = GemDetailsPalette.GroundAlpha;
            _ground.color = ground;
            if (_hasGlass) return;
            _hasGlass = true;
            float unit = Unit;
            var noise = NewChild("Noise", _ground.rectTransform, GemDetailsSprites.Noise);
            noise.type = Image.Type.Tiled;
            noise.color = new Color(1f, 1f, 1f, 0.05f); // very subtle
            Stretch(noise.rectTransform);
            var edge = NewChild("Top edge", _ground.rectTransform, null);
            edge.color = new Color(1f, 1f, 1f, 0.3f); // faint light edge along the top border
            var rect = edge.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, EdgeMm * unit);
            rect.anchoredPosition = Vector2.zero;
        }

        private void ShowRows(GemRow[] rows)
        {
            if (_rows == null) { Warn("rows container"); return; }
            float unit = Unit;
            float widthMm = _panelSizeM.x * 1000f - 2f * PanelPadMm;
            var template = _info != null ? _info : (_headline != null ? _headline : _price);
            if (template == null) Warn("info, headline and price (no font for the rows)");
            float top = 0f;
            for (int i = 0; i < rows.Length; i++)
            {
                if (i == _rowViews.Count) _rowViews.Add(new GemDetailsRowView(_rows, template));
                top += _rowViews[i].Show(rows[i], top, widthMm, _bodyTextMm, unit) + RowGapMm;
            }
            for (int i = rows.Length; i < _rowViews.Count; i++) _rowViews[i].Hide();
        }

        private static Image NewChild(string name, RectTransform parent, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
