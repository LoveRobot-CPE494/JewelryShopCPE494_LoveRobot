using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Teleop
{
    /// <summary>
    /// The Engage Arrow view (ADR-0026, #587): a flat cyan arrow about 15 cm long, fixed where
    /// the right Controller was at Engage and pointing along the Engage yaw (the arm's front),
    /// with a short label. Drawn from <see cref="TeleopHudState.EngageArrow"/>, built at runtime
    /// (no art asset), depth-tested. Put this on an object under the XR Origin's Camera Offset,
    /// the parent of the Controllers: the Controller position is in that space.
    /// </summary>
    public sealed class EngageArrowView : MonoBehaviour
    {
        /// <summary>The label: "the arm's front".</summary>
        public const string Label = "ด้านหน้าแขน";

        private const float LengthM = 0.15f;
        private const float ShaftHalfWidthM = 0.01f;
        private const float HeadHalfWidthM = 0.025f;
        private const float HeadLengthM = 0.05f;

        [Tooltip("Thai label uses this (Assets/Fonts/NotoSansThai SDF.asset). Empty = the default "
            + "TMP font, which may not draw Thai.")]
        [SerializeField] private TMP_FontAsset _thaiFont;

        private GameObject _arrow;
        private Mesh _mesh;
        private Material _material;

        /// <summary>Hides the arrow (the Teleop scene is disabled, so no more frames come).
        /// </summary>
        public void Hide()
        {
            if (_arrow != null && _arrow.activeSelf) _arrow.SetActive(false);
        }

        /// <summary>Draws this frame: the arrow while Engaged, nothing otherwise.</summary>
        public void Render(TeleopHudState state)
        {
            var place = state.EngageArrow;
            if (place == null)
            {
                Hide();
                return;
            }
            if (_arrow == null && !Build()) return;
            _arrow.transform.SetLocalPositionAndRotation(new Vector3(place.X, place.Y, place.Z),
                Quaternion.Euler(0f, place.YawDegrees, 0f));
            if (!_arrow.activeSelf) _arrow.SetActive(true);
        }

        private bool Build()
        {
            var shader = Shader.Find("Sprites/Default");   // unlit, vertex colour, depth-tested
            if (shader == null)
            {
                Debug.LogWarning("[EngageArrow] Shader 'Sprites/Default' not found; no arrow.",
                    this);
                return false;
            }
            _material = new Material(shader) { color = TeleopHudPanel.s_cyan };
            _mesh = new Mesh { name = "EngageArrow" };
            var shaftEnd = LengthM - HeadLengthM;
            // Lying flat in X/Z, +Z forward, seen from above; the tail is the Controller spot.
            _mesh.vertices = new[]
            {
                new Vector3(-ShaftHalfWidthM, 0f, 0f), new Vector3(-ShaftHalfWidthM, 0f, shaftEnd),
                new Vector3(ShaftHalfWidthM, 0f, shaftEnd), new Vector3(ShaftHalfWidthM, 0f, 0f),
                new Vector3(-HeadHalfWidthM, 0f, shaftEnd), new Vector3(0f, 0f, LengthM),
                new Vector3(HeadHalfWidthM, 0f, shaftEnd),
            };
            _mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 };
            _mesh.RecalculateBounds();

            _arrow = new GameObject("Engage Arrow");
            _arrow.transform.SetParent(transform, false);
            _arrow.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _arrow.AddComponent<MeshRenderer>().sharedMaterial = _material;

            var label = new GameObject("Label");
            label.transform.SetParent(_arrow.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, LengthM + 0.03f);
            // Flat, readable from above.
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var text = label.AddComponent<TextMeshPro>();
            if (_thaiFont != null) text.font = _thaiFont;
            else Debug.LogWarning("[EngageArrow] No Thai font wired; the label may not draw.",
                this);
            text.text = Label;
            text.color = TeleopHudPanel.s_cyan;
            text.fontSize = 4f;   // with scale 0.1: letters about 4 cm tall
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            label.transform.localScale = Vector3.one * 0.1f;
            return true;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
