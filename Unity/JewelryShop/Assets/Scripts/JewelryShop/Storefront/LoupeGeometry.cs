using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The hand-held magnifying glass's lens, for the Loupe View. The part sizes apply
    /// only from the context menu, so parts placed by hand in the prefab keep their pose.
    /// </summary>
    public class LoupeGeometry : MonoBehaviour
    {
        [SerializeField] private Transform _frontRim;
        [SerializeField] private Transform _frontLens;
        [SerializeField] private Transform _backLens;
        [SerializeField] private Transform _handle;
        [SerializeField, Min(0.01f)] private float _lensDiameterM = 0.08f;
        [SerializeField, Min(0.01f)] private float _handleLengthM = 0.06f;
        [SerializeField, Min(0.001f)] private float _handleDiameterM = 0.012f;
        [SerializeField, Min(0.001f)] private float _rimThicknessM = 0.004f;

        public Transform LensCenter => _frontRim;
        public float LensDiameterM => _lensDiameterM;

        [ContextMenu("Apply Dimensions")]
        private void ApplyDimensions()
        {
            if (_frontRim == null || _frontLens == null || _backLens == null || _handle == null)
                return;

            _frontRim.localScale = new Vector3(
                _lensDiameterM, _rimThicknessM * 0.5f, _lensDiameterM);
            var glassDiameter = Mathf.Max(0.005f, _lensDiameterM - _rimThicknessM * 2f);
            _frontLens.localScale = new Vector3(glassDiameter, 0.001f, glassDiameter);
            _backLens.localScale = new Vector3(glassDiameter, 0.001f, glassDiameter);
            _frontRim.localPosition = new Vector3(0f, 0f, _lensDiameterM * 0.16f);
            _frontLens.localPosition = _frontRim.localPosition + Vector3.forward * 0.001f;
            _backLens.localPosition = _frontRim.localPosition - Vector3.forward * 0.004f;

            _handle.localScale = new Vector3(
                _handleDiameterM, _handleLengthM * 0.5f, _handleDiameterM);
            _handle.localPosition = new Vector3(
                0f, -(_lensDiameterM + _handleLengthM) * 0.5f + 0.003f,
                _frontRim.localPosition.z - 0.004f);
        }
    }
}
