using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>Builds the plain uGUI parts of the Staff Console menu at runtime (spec 041).</summary>
    internal static class StaffMenuUi
    {
        internal static readonly Color PanelColor = new Color(0.1f, 0.12f, 0.16f, 0.96f);
        internal static readonly Color ButtonColor = new Color(0.22f, 0.3f, 0.42f, 1f);
        internal static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
        internal static readonly Color WarningColor = new Color(1f, 0.75f, 0.3f, 1f);
        private const int FontSize = 22;

        private static Font s_font;

        internal static Font Font =>
            s_font != null ? s_font : s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A rectangle that stretches over its parent.</summary>
        internal static RectTransform Stretched(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>A coloured box of fixed size, pinned to <paramref name="anchor"/>.</summary>
        internal static RectTransform Box(Transform parent, string name, Color color,
            Vector2 sizePixels, Vector2 anchor, Vector2 offsetPixels)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.sizeDelta = sizePixels;
            rect.anchoredPosition = offsetPixels;
            go.GetComponent<Image>().color = color;
            return rect;
        }

        /// <summary>A vertical stack that sizes its children by their preferred height.</summary>
        internal static VerticalLayoutGroup Stack(RectTransform rect, int paddingPixels,
            int spacingPixels)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(paddingPixels, paddingPixels, paddingPixels,
                paddingPixels);
            layout.spacing = spacingPixels;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        /// <summary>A scrolling list of fixed height; the returned stack holds its rows.</summary>
        internal static RectTransform ScrollList(Transform parent, float heightPixels)
        {
            var go = new GameObject("Scroll List", typeof(RectTransform), typeof(Image),
                typeof(ScrollRect), typeof(RectMask2D));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
            go.AddComponent<LayoutElement>().preferredHeight = heightPixels;
            var content = new GameObject("Content", typeof(RectTransform))
                .GetComponent<RectTransform>();
            content.SetParent(go.transform, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = Stack(content, 6, 4);
            layout.padding.right = 16;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            var scroll = go.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return content;
        }

        /// <summary>A horizontal row that sizes its children by their preferred width.</summary>
        internal static RectTransform Line(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup))
                .GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            var layout = rect.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 38f;
            return rect;
        }

        internal static Text Label(Transform parent, string text, int fontSize = FontSize,
            TextAnchor anchor = TextAnchor.MiddleLeft, float heightPixels = 0f)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = Font;
            label.fontSize = fontSize;
            label.alignment = anchor;
            label.color = Color.white;
            label.text = text;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (heightPixels > 0f)
                go.AddComponent<LayoutElement>().preferredHeight = heightPixels;
            return label;
        }

        internal static Button Button(Transform parent, string text, Action onClick,
            float heightPixels = 48f, float widthPixels = -1f)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = ButtonColor;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            var element = go.AddComponent<LayoutElement>();
            element.preferredHeight = heightPixels;
            element.minHeight = heightPixels;
            if (widthPixels > 0f) element.preferredWidth = element.minWidth = widthPixels;
            var label = Label(go.transform, text, FontSize, TextAnchor.MiddleCenter);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return button;
        }

        /// <summary>A 0..1 slider that fills the width left in its row.</summary>
        internal static Slider Slider(Transform parent, UnityAction<float> onChanged)
        {
            var go = new GameObject("Volume Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var element = go.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.preferredHeight = 48f;

            var background = Stretched(go.transform, "Background");
            background.anchorMin = new Vector2(0f, 0.4f);
            background.anchorMax = new Vector2(1f, 0.6f);
            background.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

            var fillArea = Stretched(go.transform, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.4f);
            fillArea.anchorMax = new Vector2(1f, 0.6f);
            fillArea.offsetMin = new Vector2(8f, 0f);
            fillArea.offsetMax = new Vector2(-8f, 0f);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea, false);
            fill.GetComponent<Image>().color = new Color(0.3f, 0.7f, 0.5f, 1f);

            var handleArea = Stretched(go.transform, "Handle Slide Area");
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea, false);
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(24f, 0f);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        internal static void SetText(Button button, string text)
        {
            button.GetComponentInChildren<Text>().text = text;
        }
    }
}
