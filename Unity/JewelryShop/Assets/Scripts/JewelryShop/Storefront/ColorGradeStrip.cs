using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The D-Z Color Grade strip (spec #289): while the Gem Details Panel is open on a
    /// Gem with a Color Grade, a strip from colorless to light yellow shows with a marker at
    /// the grade's letter. Look only; the strip hides for every other Gem and with the panel.
    /// </summary>
    // TODO(#341): delete with its Storefront scene object; the Color tile's bar replaces it.
    public class ColorGradeStrip : MonoBehaviour
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private const int TextureWidth = 32;

        [Tooltip("The Gem Details Panel; unwired = no strip (the panel is unaffected).")]
        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("Unscaled strip root, placed under the panel; toggled active. "
            + "The quad and the marker are its children.")]
        [SerializeField] private GameObject _strip;
        [Tooltip("Moved along the strip's local X, D at -width/2 to Z at +width/2.")]
        [SerializeField] private Transform _marker;
        [Tooltip("Gets the colorless-to-light-yellow gradient; empty = plain strip.")]
        [SerializeField] private Renderer _stripRenderer;
        [Tooltip("Metres: the strip's length, centered on the strip root.")]
        [SerializeField] private float _widthM = 0.20f;

        private Texture2D _texture;
        private bool _hasWarned;
        private bool _hasWarnedRenderer;

        private bool IsWired => _details != null && _strip != null && _marker != null;

        private void OnEnable()
        {
            if (!IsWired)
            {
                if (_hasWarned) return;
                _hasWarned = true;
                Debug.LogWarning(
                    "ColorGradeStrip: details, strip or marker is unwired; no strip.", this);
                return;
            }
            _strip.SetActive(false);
            ApplyGradient();
        }

        private void OnDisable()
        {
            if (_strip != null) _strip.SetActive(false);
            if (_stripRenderer != null) _stripRenderer.SetPropertyBlock(null);
            if (_texture != null) Destroy(_texture);
            _texture = null;
        }

        private void LateUpdate()
        {
            if (!IsWired) return;
            float position = 0f;
            bool show = _details.Flow.IsOpen
                && ColorGradeScale.TryPosition(_details.Flow.Shown.ColorGrade, out position);
            if (_strip.activeSelf != show) _strip.SetActive(show);
            if (!show) return;
            var local = _marker.localPosition;
            local.x = (position - 0.5f) * _widthM;
            _marker.localPosition = local;
        }

        private void ApplyGradient()
        {
            if (_stripRenderer == null)
            {
                if (_hasWarnedRenderer) return;
                _hasWarnedRenderer = true;
                Debug.LogWarning("ColorGradeStrip: strip renderer is unwired; plain strip.", this);
                return;
            }
            _texture = new Texture2D(TextureWidth, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "ColorGradeStripGradient",
            };
            var yellow = new Color(1f, 0.92f, 0.45f);
            for (int x = 0; x < TextureWidth; x++)
                _texture.SetPixel(x, 0, Color.Lerp(Color.white, yellow, x / (TextureWidth - 1f)));
            _texture.Apply();
            var block = new MaterialPropertyBlock();
            block.SetTexture(BaseMap, _texture);
            block.SetTexture(MainTex, _texture);
            _stripRenderer.SetPropertyBlock(block);
        }
    }
}
