using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace JewelryShop.Storefront
{
    /// <summary>The Gem Details Panel's look (spec #336, Pinned grade layout, Complementary
    /// palette): headline, info line, four grade rows built at runtime, Price. Every reference
    /// is optional: a missing one warns once and is skipped, the rest still shows. The panel has
    /// no buttons (ADR-0031). The glass is a rounded ground with a light rim; with the glass
    /// material wired it blurs the shop behind it, otherwise it is a translucent navy.</summary>
    public class GemDetailsView : MonoBehaviour
    {
        private const float PanelPadMm = 8f, RowGapMm = 4f, CornerMm = 12f;
        // The header's one-line heights; a wrapped Gem name or info line grows past them.
        private const float HeadlineMinMm = 18f, InfoMinMm = 20f;

        [SerializeField] private TMP_Text _headline;
        [Tooltip("Species · Mohs · Treatment · origin.")]
        [SerializeField] private TMP_Text _info;
        [SerializeField] private TMP_Text _price;
        [Tooltip("The \"In stock: N\" line; empty = no stock line, with a warning.")]
        [SerializeField] private TMP_Text _stock;
        [Tooltip("Rows, dots and Grade Tags are built under this rect at run time. Its top-left "
            + "corner is where the first row starts; it is as wide as the panel's content.")]
        [SerializeField] private RectTransform _rows;
        [Tooltip("The panel's ground image: gets rounded corners, a light rim child and the "
            + "navy colour.")]
        [SerializeField] private Image _ground;
        [Tooltip("JewelryShop/GemPanelGlass material: blurs the shop behind the ground. Empty = "
            + "no blur, the ground is navy at 95 % opacity.")]
        [SerializeField] private Material _glassMaterial;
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
        private UniversalAdditionalCameraData _blurCamera;
        private CameraOverrideOption _blurCameraWas;

        private float Unit => 0.001f / _canvasScale;

        private void OnEnable()
        {
            RequestSceneColor();
            ApplySizes();
            // Show runs before the panel is active, when TextMeshPro cannot measure yet.
            if (_shown.HasValue) Show(_shown.Value);
        }

        private void OnDisable()
        {
            if (_blurCamera == null) return;
            _blurCamera.requiresColorOption = _blurCameraWas;
            _blurCamera = null;
        }

        // The glass blurs URP's Opaque Texture; it is turned on for the camera only while the
        // panel shows, so the copy costs nothing the rest of the time.
        private void RequestSceneColor()
        {
            if (_glassMaterial == null || _blurCamera != null) return;
            var camera = Camera.main;
            if (camera == null)
            {
                if (_warned.Add("camera"))
                    Debug.LogWarning("GemDetailsView: no main camera; the glass shows no blur.",
                        this);
                return;
            }
            _blurCamera = camera.GetUniversalAdditionalCameraData();
            _blurCameraWas = _blurCamera.requiresColorOption;
            _blurCamera.requiresColorOption = CameraOverrideOption.On;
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
            StackHeader();
            var rows = new[] { content.Cut, content.Color, content.Clarity, content.Carat };
            FitHeight(ShowRows(rows));
        }

        // The panel grows downward so the last row stays above the Price box: its top stays
        // where it was, and it never gets shorter than the configured height.
        private void FitHeight(float rowsHeightMm)
        {
            if (_panelRect == null || _rows == null || _priceBorder == null) return;
            float unit = Unit;
            float baseHeightUnits = _panelSizeM.y * 1000f * unit;
            var price = _priceBorder.rectTransform; // bottom-anchored, bottom pivot
            float priceTopUnits = price.anchoredPosition.y + price.sizeDelta.y;
            float neededUnits = -_rows.anchoredPosition.y + (rowsHeightMm + RowGapMm) * unit
                + priceTopUnits;
            float heightUnits = Mathf.Max(baseHeightUnits, neededUnits);
            _panelRect.sizeDelta = new Vector2(_panelRect.sizeDelta.x, heightUnits);
            _panelRect.pivot = new Vector2(_panelRect.pivot.x,
                1f - baseHeightUnits * 0.5f / heightUnits);
        }

        /// <summary>Draws the "In stock: N" line; cheap when the text is unchanged.</summary>
        public void ShowStock(int stockCount)
        {
            var text = OrderFeedback.InStockText(stockCount);
            if (_stock == null) Warn("stock");
            else if (_stock.text != text) _stock.text = text;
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
            if (_headline != null)
            {
                _headline.fontSize = head;
                _headline.textWrappingMode = TextWrappingModes.Normal; // a long Gem name wraps
            }
            if (_price != null) _price.fontSize = head;
            if (_stock != null) _stock.fontSize = body;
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
            if (_stock != null) _stock.color = GemDetailsPalette.Secondary;
            if (_priceBorder != null) _priceBorder.color = GemDetailsPalette.Amber;
            if (_ground == null) { Warn("ground"); return; }
            var ground = GemDetailsPalette.Ground;
            if (_glassMaterial != null) _ground.material = _glassMaterial; // tint set on it
            else ground.a = GemDetailsPalette.GroundAlpha;
            _ground.color = ground;
            if (_hasGlass) return;
            _hasGlass = true;
            float multiplier = CornerMultiplier(_ground);
            _ground.sprite = GemDetailsSprites.Rounded;
            _ground.type = Image.Type.Sliced;
            _ground.pixelsPerUnitMultiplier = multiplier;
            var rim = NewChild("Rim", _ground.rectTransform, GemDetailsSprites.Rim);
            rim.type = Image.Type.Sliced;
            rim.pixelsPerUnitMultiplier = multiplier;
            rim.color = new Color(1f, 1f, 1f, 0.35f); // a light glass edge
            rim.transform.SetAsFirstSibling(); // drawn under the text
            Stretch(rim.rectTransform);
        }

        // Sliced corners are CornerPx sprite pixels; scale them to CornerMm on the panel.
        private float CornerMultiplier(Image image)
        {
            float referencePpu = image.canvas != null ? image.canvas.referencePixelsPerUnit : 100f;
            float spritePpu = GemDetailsSprites.Rounded.pixelsPerUnit / referencePpu;
            return GemDetailsSprites.CornerPx / (CornerMm * Unit * spritePpu);
        }

        // Headline, info line, then the rows, each below the last: a Gem name that wraps to two
        // lines pushes the rest down instead of running into it.
        private void StackHeader()
        {
            if (_headline == null || _info == null || _rows == null) return;
            float unit = Unit;
            float top = PanelPadMm * unit;
            top = Place(_headline.rectTransform, HeightUnits(_headline, HeadlineMinMm * unit), top);
            top = Place(_info.rectTransform, HeightUnits(_info, InfoMinMm * unit),
                top + RowGapMm * unit);
            _rows.anchoredPosition = new Vector2(_rows.anchoredPosition.x,
                -(top + RowGapMm * unit));
        }

        private static float HeightUnits(TMP_Text text, float minUnits) => Mathf.Max(minUnits,
            text.GetPreferredValues(text.text, text.rectTransform.rect.width, 0f).y);

        // Puts a top-anchored rect at topUnits (canvas units); returns its bottom.
        private static float Place(RectTransform rect, float heightUnits, float topUnits)
        {
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, heightUnits);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -topUnits);
            return topUnits + heightUnits;
        }

        // Returns the rows' total height in millimetres.
        private float ShowRows(GemRow[] rows)
        {
            if (_rows == null) { Warn("rows container"); return 0f; }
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
            return Mathf.Max(0f, top - RowGapMm);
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
