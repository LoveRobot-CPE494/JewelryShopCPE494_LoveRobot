using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.Storefront
{
    /// <summary>The Jewelry Ideas Panel's look (spec #503): title, a gem chip with its Color
    /// mark, and the summary line. Every reference is optional: a missing one warns once and is
    /// skipped, the rest still shows.</summary>
    public class JewelryIdeasView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _gemChip;
        [Tooltip("Small mark on the chip, tinted with the Gem's Color.")]
        [SerializeField] private Graphic _tintMark;
        [Tooltip("Tile behind the gem chip.")]
        [SerializeField] private Graphic _chipTile;
        [SerializeField] private TMP_Text _summary;
        [Tooltip("Tile behind the summary.")]
        [SerializeField] private Graphic _summaryTile;
        [SerializeField] private Graphic _ground;
        [Tooltip("Empty = its size is left as it is.")]
        [SerializeField] private RectTransform _panelRect;
        [Tooltip("Metres per canvas unit as authored on the panel rect (0.001 = 1 mm).")]
        [SerializeField, Min(1e-6f)] private float _canvasScale = 0.001f;
        [Tooltip("Panel width and height in metres (about 36 x 22 cm).")]
        [SerializeField] private Vector2 _panelSizeM = new Vector2(0.36f, 0.22f);

        /// <summary>Configured panel width in metres.</summary>
        public float WidthM => _panelSizeM.x;

        private readonly HashSet<string> _warned = new HashSet<string>();
        private JewelryIdeaContent? _shown;

        private float Unit => 0.001f / _canvasScale;

        private void OnEnable()
        {
            if (_shown.HasValue) Show(_shown.Value);
        }

        /// <summary>Draws the idea into the wired pieces.</summary>
        public void Show(JewelryIdeaContent content)
        {
            _shown = content;
            if (_panelRect != null) _panelRect.sizeDelta = _panelSizeM * 1000f * Unit;
            Set(_title, content.Title, "title", PanelTokens.TitlePx, PanelTokens.TextPrimary);
            Set(_gemChip, content.GemChip, "gem chip", PanelTokens.BodyPx,
                PanelTokens.TextPrimary);
            Set(_summary, content.Summary, "summary", PanelTokens.BodyPx,
                PanelTokens.TextSecondary);
            Paint(_ground, "ground", PanelTokens.BgPanel);
            Paint(_chipTile, "chip tile", PanelTokens.BgTile);
            Paint(_summaryTile, "summary tile", PanelTokens.BgTile);
            if (_tintMark == null) Warn("tint mark");
            else if (ColorUtility.TryParseHtmlString(content.TintHex, out var tint))
                _tintMark.color = tint;
        }

        private void Set(TMP_Text text, string value, string name, float px, Color color)
        {
            if (text == null) { Warn(name); return; }
            text.text = value;
            text.fontSize = px / PanelTokens.PxPerMm * Unit;
            text.color = color;
        }

        private void Paint(Graphic graphic, string name, Color color)
        {
            if (graphic == null) Warn(name);
            else graphic.color = color;
        }

        private void Warn(string piece)
        {
            if (_warned.Add(piece))
                Debug.LogWarning("JewelryIdeasView: " + piece + " is unwired; skipped.", this);
        }
    }
}
