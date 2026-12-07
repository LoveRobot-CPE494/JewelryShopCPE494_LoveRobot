using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// The look-only Certificate card, supported from below and oriented with its presenter.
    /// </summary>
    [DefaultExecutionOrder(11000)]
    public sealed class CertificateHologram : MonoBehaviour
    {
        private const float WidthMeters = 0.4f;
        private const float HeightMeters = 0.3f;
        private const float EdgeDepthMeters = 0.003f;
        private static readonly int s_cullMode = Shader.PropertyToID("_CullMode");
        private static Sprite s_sheet;
        private static Material s_frontInk;

        private Func<Vector3> _anchor;
        private CertificatePresentationPose _pose;
        private Animator _presenter;
        private Renderer[] _renderers;
        private TMP_Text _heading;
        private TMP_Text _body;
        private TMP_Text _footer;

        public event Action Hidden;

        public static Vector3 HandAnchor(Transform hand, float scale = 1f) =>
            hand.position + Vector3.up * (HeightMeters * 0.45f * scale);

        private static readonly Color32 s_ink = new Color32(36, 48, 53, 255);
        private static readonly Color32 s_paper = new Color32(249, 240, 220, 255);
        private static readonly Color32 s_edge = new Color32(147, 104, 43, 255);

        /// <summary>Whether the Certificate is showing.</summary>
        public bool IsShown => gameObject.activeSelf;

        /// <summary>Makes a hidden hologram; <paramref name="scale"/> sizes it (1 = default).
        /// </summary>
        public static CertificateHologram Create(float scale)
        {
            // Keep the sheet and ink in order without sorting them ahead of nearby objects.
            var go = new GameObject("Certificate of Sparkle", typeof(SortingGroup));
            go.SetActive(false);
            go.transform.localScale = Vector3.one * scale;
            var card = go.AddComponent<CertificateHologram>();
            card._body = AddText(go, 0.17f, 0.152f, TextAlignmentOptions.Left);
            card._body.rectTransform.sizeDelta = new Vector2(0.30f, 0.152f);
            card._heading = AddText(AddSection(go.transform, "Header", 0.109f),
                0.16f, 0.063f, TextAlignmentOptions.Center);
            card._footer = AddText(AddSection(go.transform, "Footer", -0.109f),
                0.112f, 0.054f, TextAlignmentOptions.Center);
            AddSheetLayer(go.transform, "Gold edge", WidthMeters, HeightMeters, EdgeDepthMeters,
                s_edge, 0);
            AddSheetLayer(go.transform, "Ivory paper", 0.393f, 0.293f, 0.002f,
                s_paper, 1);
            AddSheetLayer(go.transform, "Header rule", 0.35f, 0.0015f, 0.001f,
                s_edge, 2, 0.079f);
            AddSheetLayer(go.transform, "Footer rule", 0.35f, 0.0015f, 0.001f,
                s_edge, 2, -0.079f);
            card._renderers = go.GetComponentsInChildren<Renderer>(true);
            return card;
        }

        private static GameObject AddSection(Transform parent, string name, float height)
        {
            var section = new GameObject(name);
            section.transform.SetParent(parent, false);
            section.transform.localPosition = new Vector3(0f, height, 0f);
            return section;
        }

        private static TMP_Text AddText(GameObject section, float size, float height,
            TextAlignmentOptions alignment)
        {
            var text = section.AddComponent<TextMeshPro>();
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = size * 0.72f;
            text.enableAutoSizing = true;
            text.alignment = alignment;
            text.color = s_ink;
            text.rectTransform.sizeDelta = new Vector2(0.35f, height);
            text.GetComponent<MeshRenderer>().sortingOrder = 3;
            return text;
        }

        private static void AddSheetLayer(Transform card, string name, float width, float height,
            float depth, Color color, int order, float verticalOffset = 0f)
        {
            if (s_sheet == null)
            {
                var texture = Texture2D.whiteTexture;
                s_sheet = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), texture.width);
            }
            var layer = new GameObject(name).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(card, false);
            layer.transform.localPosition = new Vector3(0f, verticalOffset, depth);
            layer.transform.localScale = new Vector3(width, height, 1f);
            layer.sprite = s_sheet;
            layer.color = color;
            layer.sortingOrder = order;
        }

        /// <summary>Show the Certificate at the anchor until explicitly hidden.</summary>
        public void Show(string text, Func<Vector3> anchor,
            Animator presenter = null)
        {
            SetText(text);
            if (_pose != null && _presenter != presenter)
            {
                _pose.IsPresenting = false;
                _pose = null;
            }
            _presenter = presenter;
            if (presenter != null && presenter.isHuman)
            {
                if (!presenter.TryGetComponent(out CertificatePresentationPose pose))
                    pose = presenter.gameObject.AddComponent<CertificatePresentationPose>();
                _pose = pose;
                _pose.IsPresenting = true;
            }
            _anchor = anchor;
            transform.position = anchor();
            if (presenter == null && Camera.main != null)
                SetHeading(Camera.main.transform.forward);
            LateUpdate();
            gameObject.SetActive(true);
            if (s_frontInk == null && _body.fontSharedMaterial != null)
            {
                s_frontInk = new Material(_body.fontSharedMaterial);
                s_frontInk.SetFloat(s_cullMode, (float)UnityEngine.Rendering.CullMode.Back);
            }
            if (s_frontInk != null)
            {
                _heading.fontSharedMaterial = s_frontInk;
                _body.fontSharedMaterial = s_frontInk;
                _footer.fontSharedMaterial = s_frontInk;
            }
        }

        private void SetText(string text)
        {
            var sections = text.Replace('<', '‹').Replace('>', '›')
                .Split(new[] { "\n\n" }, 3, StringSplitOptions.None);
            var heading = sections[0].Split('\n', 2);
            _heading.text = heading.Length == 2
                ? "<size=72%><color=#765222>" + heading[0] + "</color></size>\n<b>" + heading[1] + "</b>"
                : heading[0];
            _body.text = sections.Length > 1 ? FormatDetails(sections[1]) : string.Empty;
            _footer.text = sections.Length > 2 ? "<color=#765222>" + sections[2] + "</color>" : string.Empty;
        }

        private static string FormatDetails(string details)
        {
            var rows = details.Split('\n');
            for (int i = 0; i < rows.Length; i++)
            {
                var separator = rows[i].IndexOf(':');
                if (separator < 0) continue;
                rows[i] = "<b>" + rows[i].Substring(0, separator) + "</b><pos=37%>" +
                    rows[i].Substring(separator + 1).TrimStart();
            }
            return string.Join("\n", rows);
        }

        /// <summary>Hide the Certificate.</summary>
        public void Hide()
        {
            if (!IsShown) return;
            if (_pose != null) _pose.IsPresenting = false;
            gameObject.SetActive(false);
            Hidden?.Invoke();
        }

        private void LateUpdate()
        {
            var followsGrip = _pose != null && _pose.CanGrip;
            var visible = !followsGrip || _pose.HasGripped;
            foreach (var renderer in _renderers) renderer.forceRenderingOff = !visible;

            if (_presenter == null)
            {
                transform.position = _anchor();
                return;
            }

            var body = _presenter.transform;
            SetHeading(-body.forward);
            var bottomEdge = new Vector3(0f, -HeightMeters * 0.5f, EdgeDepthMeters);
            transform.position = followsGrip
                ? _pose.BottomContact - transform.TransformVector(bottomEdge)
                : _anchor();
        }

        private void SetHeading(Vector3 backward)
        {
            var level = Vector3.ProjectOnPlane(backward, Vector3.up);
            if (level.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(level, Vector3.up);
        }
    }
}
