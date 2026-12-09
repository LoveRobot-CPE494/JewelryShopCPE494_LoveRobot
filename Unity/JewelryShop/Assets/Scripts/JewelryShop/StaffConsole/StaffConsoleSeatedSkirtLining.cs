using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>Darkens the covered hip and upper thigh area in the seated pose.</summary>
    public sealed class StaffConsoleSeatedSkirtLining : MonoBehaviour
    {
        private static readonly int s_seated = Animator.StringToHash("Seated");
        private static readonly int s_baseColor = Shader.PropertyToID("_Color");
        private static readonly int s_shadeColor = Shader.PropertyToID("_ShadeColor");
        private static readonly Color s_liningColor = new Color(0.01f, 0.01f, 0.012f);

        private Animator _animator;
        private SkinnedMeshRenderer _skin;
        private Mesh _originalMesh;
        private Mesh _linedMesh;
        private Material[] _originalMaterials;
        private MaterialPropertyBlock _lining;
        private int _liningSlot;
        private bool _isLiningVisible;

        internal void Init(Animator animator)
        {
            if (!animator.isHuman) return;
            _animator = animator;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _skin = GetComponentsInChildren<SkinnedMeshRenderer>()
                .FirstOrDefault(renderer => renderer.sharedMesh != null &&
                    renderer.sharedMaterials.Any(IsSkinMaterial) &&
                    System.Array.IndexOf(renderer.bones, hips) >= 0);
            if (_skin == null || knee == null)
            {
                Debug.LogWarning("The seated skirt lining needs Cheryll's body mesh and knee.",
                    this);
                return;
            }

            _originalMesh = _skin.sharedMesh;
            _originalMaterials = _skin.sharedMaterials;
            var skinSlot = System.Array.FindIndex(_originalMaterials, IsSkinMaterial);
            var bones = _skin.bones;
            var kneeIndex = System.Array.IndexOf(bones, knee);
            if (kneeIndex < 0 || !_originalMesh.isReadable)
            {
                Debug.LogWarning("The seated skirt lining needs a readable skinned body mesh.",
                    this);
                return;
            }
            var bindPoses = _originalMesh.bindposes;
            var hipHeight = bindPoses[System.Array.IndexOf(bones, hips)].inverse
                .MultiplyPoint3x4(Vector3.zero).y;
            var kneeHeight = bindPoses[kneeIndex].inverse.MultiplyPoint3x4(Vector3.zero).y;
            var lowerEdge = Mathf.Lerp(kneeHeight, hipHeight, 0.35f);
            var upperEdge = hipHeight + 0.025f;
            var vertices = _originalMesh.vertices;
            var triangles = _originalMesh.GetTriangles(skinSlot);
            var originalSkin = new List<int>(triangles.Length);
            var lining = new List<int>();
            for (var index = 0; index < triangles.Length; index += 3)
            {
                var first = triangles[index];
                var second = triangles[index + 1];
                var third = triangles[index + 2];
                var height = (vertices[first].y + vertices[second].y + vertices[third].y) / 3f;
                var section = height >= lowerEdge && height <= upperEdge ? lining : originalSkin;
                section.Add(first);
                section.Add(second);
                section.Add(third);
            }
            if (lining.Count == 0)
            {
                Debug.LogWarning("No body triangles matched the seated skirt lining.", this);
                return;
            }

            _linedMesh = Instantiate(_originalMesh);
            _liningSlot = _linedMesh.subMeshCount++;
            _linedMesh.SetTriangles(originalSkin, skinSlot, false);
            _linedMesh.SetTriangles(lining, _liningSlot, false);
            _skin.sharedMesh = _linedMesh;
            _skin.sharedMaterials = _originalMaterials.Append(_originalMaterials[skinSlot])
                .ToArray();
            _lining = new MaterialPropertyBlock();
            _lining.SetColor(s_baseColor, s_liningColor);
            _lining.SetColor(s_shadeColor, s_liningColor);
        }

        private static bool IsSkinMaterial(Material material) =>
            material != null && material.name.Contains("_SKIN") && material.HasProperty(s_baseColor);

        private void LateUpdate()
        {
            if (_linedMesh == null) return;
            var isSeated = _animator.GetBool(s_seated);
            if (isSeated == _isLiningVisible) return;

            _skin.SetPropertyBlock(isSeated ? _lining : null, _liningSlot);
            _isLiningVisible = isSeated;
        }

        private void OnDisable()
        {
            if (_linedMesh != null && _skin != null)
                _skin.SetPropertyBlock(null, _liningSlot);
            _isLiningVisible = false;
        }

        private void OnDestroy()
        {
            if (_linedMesh == null) return;
            if (_skin != null && _skin.sharedMesh == _linedMesh)
            {
                _skin.sharedMesh = _originalMesh;
                _skin.sharedMaterials = _originalMaterials;
            }
            Destroy(_linedMesh);
        }
    }
}
