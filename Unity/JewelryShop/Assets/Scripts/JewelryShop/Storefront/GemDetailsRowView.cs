using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.Storefront
{
    /// <summary>One grade row, built at runtime: label, Grade Sentence, grade and, when the row
    /// has a scale, the dots, the Grade Tag with its pointer and the two end labels. Lengths
    /// are millimetres; <c>unit</c> is canvas units per millimetre. Heights come from the
    /// measured text, so a long sentence pushes the rest of the row down.</summary>
    internal sealed class GemDetailsRowView
    {
        private const float LabelWidthMm = 34f;
        private const float LabelGapMm = 2f;
        private const float LineFactor = 1.2f;       // line height over font size
        private const float LitDotMm = 5f;           // the Gem's step
        private const float DotMm = 3.5f;
        private const float PointerMm = 2.5f;
        private const float TagPadMm = 2.5f;         // each side of the tag text
        private const float TagRingMm = 0.6f;        // the 2 px amber ring
        private const float RowTailMm = 1f;          // under a row without a scale
        private const float DividerMm = 0.3f;
        private const float DividerBelowMm = 1.85f;  // centres it in the 4 mm gap under a row

        private readonly RectTransform _root, _divider;
        private readonly TMP_Text _label, _sentence, _grade, _start, _end, _tagText;
        private readonly RectTransform _tag, _tagRing, _tagFill, _pointer;
        private readonly List<Image> _dots = new List<Image>();

        public GemDetailsRowView(RectTransform parent, TMP_Text template)
        {
            _root = Rect("Row", parent);
            _divider = Fill("Divider", _root, GemDetailsPalette.Faint, null).rectTransform;
            _label = Text("Label", template, GemDetailsPalette.Amber, TextAlignmentOptions.TopLeft);
            _sentence = Text("Sentence", template, GemDetailsPalette.Text,
                TextAlignmentOptions.TopLeft, wrap: true);
            _grade = Text("Grade", template, GemDetailsPalette.Secondary,
                TextAlignmentOptions.TopLeft);
            _start = Text("Scale start", template, GemDetailsPalette.Secondary,
                TextAlignmentOptions.TopLeft);
            _end = Text("Scale end", template, GemDetailsPalette.Secondary,
                TextAlignmentOptions.TopRight);
            _tag = Rect("Grade Tag", _root);
            _tagRing = Fill("Ring", _tag, GemDetailsPalette.Amber, null).rectTransform;
            _tagFill = Fill("Fill", _tag, GemDetailsPalette.TagFill, null).rectTransform;
            _tagText = Text("Tag text", template, GemDetailsPalette.TagText,
                TextAlignmentOptions.Center, _tag);
            _pointer = Rect("Pointer", _root);
            var pointer = _pointer.gameObject.AddComponent<Image>();
            pointer.sprite = GemDetailsSprites.Pointer;
            pointer.color = GemDetailsPalette.Amber;
            pointer.raycastTarget = false;
        }

        /// <summary>Draws the row <paramref name="topMm"/> below the rows' top edge; returns its
        /// height in millimetres.</summary>
        public float Show(GemRow row, float topMm, float widthMm, float bodyMm, float unit)
        {
            float lineMm = bodyMm * LineFactor;
            float rightX = LabelWidthMm + LabelGapMm, rightW = widthMm - rightX;
            _root.gameObject.SetActive(true);

            Set(_label, row.Label.ToUpperInvariant(), 0f, 0f, LabelWidthMm, lineMm, bodyMm, unit);
            _sentence.fontSize = bodyMm * unit;
            _sentence.text = row.Sentence;
            float sentenceMm = Mathf.Max(lineMm, MeasuredHeightMm(_sentence, rightW, unit));
            Place(_sentence.rectTransform, rightX, 0f, rightW, sentenceMm, unit);
            Set(_grade, row.Grade, rightX, sentenceMm, rightW, lineMm, bodyMm, unit);

            bool hasScale = row.HasScale;
            foreach (var part in new[] { _start, _end, _tagText })
                part.gameObject.SetActive(hasScale);
            _tag.gameObject.SetActive(hasScale);
            _pointer.gameObject.SetActive(hasScale);
            int count = hasScale ? row.Scale.Steps.Length : 0;
            for (int i = 0; i < _dots.Count; i++) _dots[i].gameObject.SetActive(i < count);

            // Top to bottom: sentence, grade, tag, pointer, dots, scale ends.
            float tagY = sentenceMm + lineMm;
            float pointerY = tagY + lineMm;
            float dotsY = pointerY + PointerMm + LitDotMm / 2f;
            float endsY = dotsY + LitDotMm / 2f;
            float heightMm = hasScale ? endsY + lineMm : tagY + RowTailMm;
            Place(_root, 0f, topMm, widthMm, heightMm, unit);
            Place(_divider, 0f, heightMm + DividerBelowMm, widthMm, DividerMm, unit);
            if (!hasScale) return heightMm;

            for (int i = 0; i < count; i++)
            {
                if (i == _dots.Count) _dots.Add(Fill("Dot", _root, Color.white, null));
                bool isLit = i <= row.Step;
                float size = i == row.Step ? LitDotMm : DotMm;
                var dot = _dots[i];
                dot.sprite = isLit ? GemDetailsSprites.Dot : GemDetailsSprites.Ring;
                dot.color = isLit ? GemDetailsPalette.Amber : GemDetailsPalette.Faint;
                Place(dot.rectTransform, DotX(i, count, rightX, rightW) - size / 2f,
                    dotsY - size / 2f, size, size, unit);
            }
            float dotX = DotX(row.Step, count, rightX, rightW);
            _tagText.fontSize = bodyMm * unit;
            _tagText.text = row.Tag;
            float tagW = Mathf.Min(rightW,
                _tagText.GetPreferredValues(row.Tag).x / unit + 2f * TagPadMm);
            Place(_tag, GradeTagLayout.TagLeft(dotX, tagW, rightX, widthMm), tagY, tagW, lineMm,
                unit);
            Place(_tagRing, 0f, 0f, tagW, lineMm, unit);
            Place(_tagFill, TagRingMm, TagRingMm, tagW - 2f * TagRingMm, lineMm - 2f * TagRingMm,
                unit);
            Place(_tagText.rectTransform, 0f, 0f, tagW, lineMm, unit);
            Place(_pointer, dotX - PointerMm / 2f, pointerY, PointerMm, PointerMm, unit);
            Set(_start, row.Scale.StartLabel, rightX, endsY, rightW / 2f, lineMm, bodyMm, unit);
            Set(_end, row.Scale.EndLabel, rightX + rightW / 2f, endsY, rightW / 2f, lineMm,
                bodyMm, unit);
            return heightMm;
        }

        public void Hide() => _root.gameObject.SetActive(false);

        // Dot centres run from half a Gem-step dot inside each end of the right area.
        private static float DotX(int step, int count, float rightX, float rightW) =>
            rightX + LitDotMm / 2f
            + (count > 1 ? (rightW - LitDotMm) * step / (count - 1) : 0f);

        private static float MeasuredHeightMm(TMP_Text text, float widthMm, float unit) =>
            text.GetPreferredValues(text.text, widthMm * unit, 0f).y / unit;

        // Top-left anchored: x and y run right and down from the parent's top-left, in mm.
        private static void Place(RectTransform rect, float xMm, float yMm, float wMm, float hMm,
            float unit)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(xMm * unit, -yMm * unit);
            rect.sizeDelta = new Vector2(wMm * unit, hMm * unit);
        }

        private static void Set(TMP_Text text, string value, float x, float y, float w, float h,
            float bodyMm, float unit)
        {
            text.text = value;
            text.fontSize = bodyMm * unit;
            Place(text.rectTransform, x, y, w, h, unit);
        }

        private static RectTransform Rect(string name, RectTransform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image Fill(string name, RectTransform parent, Color color, Sprite sprite)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Text(string name, TMP_Text template, Color color,
            TextAlignmentOptions alignment, RectTransform parent = null, bool wrap = false)
        {
            var text = Rect(name, parent != null ? parent : _root).gameObject
                .AddComponent<TextMeshProUGUI>();
            if (template != null)
            {
                text.font = template.font;
                text.fontSharedMaterial = template.fontSharedMaterial;
            }
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
