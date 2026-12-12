using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Shows the open paper Gift Bag (ADR-0005), built in code, for its prep.</summary>
    public class GiftBagView : MonoBehaviour
    {
        private const float WallThicknessM = 0.004f;
        private const float RopeThicknessM = 0.008f;
        private const float LoopHeightRatio = 0.3f;

        [Tooltip("The packing surface spot the bag stands on (its position and facing).")]
        [SerializeField] private Transform _placement;
        [SerializeField] private float _widthM = 0.2f;
        [SerializeField] private float _depthM = 0.1f;
        [SerializeField] private float _heightM = 0.25f;
        [SerializeField] private Color _paper = new Color(0.78f, 0.6f, 0.38f);

        private GiftBagPrep _prep;
        private Material _material;
        private GameObject _bag;
        private int _shownOpenedCount;
        private bool _hasWarnedPlacement;

        /// <summary>Follow <paramref name="prep"/> (null to stop), dropping any bag.</summary>
        public void Bind(GiftBagPrep prep)
        {
            if (_prep != null) _prep.Changed -= Refresh;
            if (_bag != null) Destroy(_bag);
            _bag = null;
            _shownOpenedCount = 0;
            _prep = prep;
            if (_prep != null) _prep.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_prep != null) _prep.Changed -= Refresh;
            if (_material != null) Destroy(_material);
        }

        private void Refresh()
        {
            var isShown = _prep != null && _prep.State != GiftBagState.Hidden;
            if (!isShown)
            {
                if (_bag != null) _bag.SetActive(false);
                return;
            }
            if (_bag == null || _shownOpenedCount != _prep.OpenedCount)
            {
                if (_bag != null) Destroy(_bag);
                _bag = Build();
                _shownOpenedCount = _prep.OpenedCount;
            }
            _bag.SetActive(true);
        }

        private GameObject Build()
        {
            var root = new GameObject("Gift Bag");
            if (_placement == null && !_hasWarnedPlacement)
            {
                _hasWarnedPlacement = true;
                Debug.LogWarning("GiftBagView: placement is unwired; the bag stands at the view.",
                    this);
            }
            root.transform.SetParent(_placement != null ? _placement : transform, false);
            Part(root, "Base", new Vector3(0f, WallThicknessM / 2f, 0f),
                new Vector3(_widthM, WallThicknessM, _depthM));
            Part(root, "Front", new Vector3(0f, _heightM / 2f, -_depthM / 2f),
                new Vector3(_widthM, _heightM, WallThicknessM));
            Part(root, "Back", new Vector3(0f, _heightM / 2f, _depthM / 2f),
                new Vector3(_widthM, _heightM, WallThicknessM));
            Part(root, "Left", new Vector3(-_widthM / 2f, _heightM / 2f, 0f),
                new Vector3(WallThicknessM, _heightM, _depthM));
            Part(root, "Right", new Vector3(_widthM / 2f, _heightM / 2f, 0f),
                new Vector3(WallThicknessM, _heightM, _depthM));
            Handle(root, "Handle Front", -_depthM / 2f);
            Handle(root, "Handle Back", _depthM / 2f);
            return root;
        }

        // A rope loop rising from one wall's top: two posts and a bar, outside the opening.
        private void Handle(GameObject root, string name, float zM)
        {
            var loopHeightM = _heightM * LoopHeightRatio;
            var postXM = _widthM * 0.25f;
            var post = new Vector3(RopeThicknessM, loopHeightM, RopeThicknessM);
            Part(root, name + " L", new Vector3(-postXM, _heightM + loopHeightM / 2f, zM), post);
            Part(root, name + " R", new Vector3(postXM, _heightM + loopHeightM / 2f, zM), post);
            Part(root, name + " Bar", new Vector3(0f, _heightM + loopHeightM, zM),
                new Vector3(_widthM * 0.5f + RopeThicknessM, RopeThicknessM, RopeThicknessM));
        }

        private void Part(GameObject root, string name, Vector3 localPosition, Vector3 scale)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(root.transform, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localScale = scale;
            var partRenderer = cube.GetComponent<Renderer>();
            if (_material == null)
            {
                _material = new Material(partRenderer.sharedMaterial) { color = _paper };
                if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", _paper);
            }
            partRenderer.sharedMaterial = _material;
        }
    }
}
