using System;
using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The Gem Details Panel's look (spec #336): headline, summary, Price and four 4C
    /// tiles with grade bars, drawn from a <see cref="GemDetailsContent"/>. Every reference is
    /// optional: a missing one warns once and is skipped, the rest still shows.</summary>
    public class GemDetailsView : MonoBehaviour
    {
        /// <summary>The Inspector references of one 4C tile.</summary>
        [Serializable]
        public class TileView
        {
            [SerializeField] private TMP_Text _label;
            [SerializeField] private TMP_Text _text;
            [SerializeField] private TMP_Text _subLine;
            [Tooltip("The bar's track; hidden when the tile has no bar.")]
            [SerializeField] private RectTransform _barTrack;
            [Tooltip("A child of the track: slid along it by the bar position.")]
            [SerializeField] private RectTransform _marker;
            [SerializeField] private TMP_Text _barStartLabel;
            [SerializeField] private TMP_Text _barEndLabel;

            /// <summary>Draws one tile; <paramref name="warn"/> reports a missing piece.</summary>
            public void Show(GemTile tile, string name, Action<string> warn)
            {
                Set(_label, tile.Label, name + " label", warn);
                Set(_text, tile.Text, name + " text", warn);
                Set(_subLine, tile.SubLine, name + " sub-line", warn);
                bool hasBar = tile.HasBar;
                Set(_barStartLabel, hasBar ? tile.Bar.Value.StartLabel : "",
                    name + " bar start label", warn);
                Set(_barEndLabel, hasBar ? tile.Bar.Value.EndLabel : "",
                    name + " bar end label", warn);
                if (_barStartLabel != null) _barStartLabel.gameObject.SetActive(hasBar);
                if (_barEndLabel != null) _barEndLabel.gameObject.SetActive(hasBar);
                if (_barTrack == null) warn(name + " bar track");
                else _barTrack.gameObject.SetActive(hasBar);
                if (_marker == null) warn(name + " bar marker");
                else
                {
                    _marker.gameObject.SetActive(hasBar);
                    if (!hasBar) return;
                    float position = tile.Bar.Value.Position;
                    _marker.anchorMin = new Vector2(position, _marker.anchorMin.y);
                    _marker.anchorMax = new Vector2(position, _marker.anchorMax.y);
                    _marker.anchoredPosition = new Vector2(0f, _marker.anchoredPosition.y);
                }
            }

            /// <summary>Sets every text of the tile to the body size, in font units.</summary>
            public void SetBodySize(float size)
            {
                foreach (var text in new[]
                    { _label, _text, _subLine, _barStartLabel, _barEndLabel })
                    if (text != null) text.fontSize = size;
            }
        }

        [SerializeField] private TMP_Text _headline;
        [SerializeField] private TMP_Text _summary;
        [SerializeField] private TMP_Text _price;
        [SerializeField] private TileView _cut = new TileView();
        [SerializeField] private TileView _color = new TileView();
        [SerializeField] private TileView _clarity = new TileView();
        [SerializeField] private TileView _carat = new TileView();

        [Header("Sizes")]
        [Tooltip("The panel's rectangle; empty = its size is left as it is.")]
        [SerializeField] private RectTransform _panelRect;
        [Tooltip("Panel width and height in metres (spec #336: about 25 x 15 cm).")]
        [SerializeField] private Vector2 _panelSizeM = new Vector2(0.25f, 0.15f);
        [Tooltip("Body text height in millimetres (at least about 8).")]
        [SerializeField] private float _bodyTextMm = 8f;
        [Tooltip("Headline and Price height in millimetres (about 15).")]
        [SerializeField] private float _headlineMm = 15f;

        /// <summary>Configured panel width in metres.</summary>
        public float WidthM => _panelSizeM.x;

        private readonly HashSet<string> _warned = new HashSet<string>();

        private void OnEnable() => ApplySizes();

        /// <summary>Draws the content into the wired texts and tiles.</summary>
        public void Show(GemDetailsContent content)
        {
            Set(_headline, content.Headline, "headline", Warn);
            Set(_summary, content.Summary, "summary", Warn);
            Set(_price, content.Price, "price", Warn);
            _cut.Show(content.Cut, "cut", Warn);
            _color.Show(content.Color, "color", Warn);
            _clarity.Show(content.Clarity, "clarity", Warn);
            _carat.Show(content.Carat, "carat", Warn);
        }

        private static void Set(TMP_Text text, string value, string name, Action<string> warn)
        {
            if (text == null) warn(name);
            else text.text = value;
        }

        private void Warn(string piece)
        {
            if (_warned.Add(piece))
                Debug.LogWarning("GemDetailsView: " + piece + " is unwired; skipped.", this);
        }

        // The parent animates from zero on open. Use the canvas's authored scale.
        private void ApplySizes()
        {
            float scale = _panelRect != null ? _panelRect.localScale.x : 0f;
            if (scale <= 0f) return;
            _panelRect.sizeDelta = _panelSizeM / scale;
            float body = _bodyTextMm / 1000f / scale;
            float head = _headlineMm / 1000f / scale;
            if (_headline != null) _headline.fontSize = head;
            if (_price != null) _price.fontSize = head;
            if (_summary != null) _summary.fontSize = body;
            _cut.SetBodySize(body); _color.SetBodySize(body);
            _clarity.SetBodySize(body); _carat.SetBodySize(body);
        }
    }
}
