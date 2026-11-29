using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Operator aid: a bobbing gold arrow over a floor ring showing where click-to-walk is
    /// heading. Built at runtime as a plain local object (no network components, no colliders),
    /// so the Quest never sees it.
    /// </summary>
    public sealed class StaffConsoleTargetMarker : MonoBehaviour
    {
        private const float RingLiftMeters = 0.02f; // above the floor, so it does not z-fight

        private TargetMarkerSettings _shape;
        private Transform _arrow;
        private Material _material;
        private Mesh _arrowMesh;
        private Mesh _ringMesh;

        /// <summary>Makes a hidden marker at the scene root in this shape and colour.</summary>
        public static StaffConsoleTargetMarker Create(TargetMarkerSettings shape, Color color)
        {
            var root = new GameObject("Click-to-walk Target Marker");
            var marker = root.AddComponent<StaffConsoleTargetMarker>();
            marker._shape = shape;
            marker._arrowMesh = ArrowMesh(shape);
            marker._ringMesh = RingMesh(shape);
            marker._arrow = marker.AddPart("Arrow", marker._arrowMesh, color);
            marker._arrow.localPosition = Vector3.up * shape.ArrowTipHeightMeters;
            var ring = marker.AddPart("Ring", marker._ringMesh, color);
            ring.localPosition = Vector3.up * RingLiftMeters;
            root.SetActive(false);
            return marker;
        }

        /// <summary>Shows the marker with the ring at this floor point.</summary>
        public void Show(Vector3 floorPoint)
        {
            transform.position = floorPoint;
            gameObject.SetActive(true);
        }

        /// <summary>Hides the marker.</summary>
        public void Hide()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void Update()
        {
            var phase = Time.time * 2f * Mathf.PI / _shape.BobPeriodSeconds;
            _arrow.localPosition = Vector3.up *
                (_shape.ArrowTipHeightMeters + _shape.BobMeters * Mathf.Sin(phase));
        }

        private void OnDestroy()
        {
            Destroy(_material);
            Destroy(_arrowMesh);
            Destroy(_ringMesh);
        }

        // A primitive brings the project's default material for the active render pipeline
        // (no Shader.Find, which build stripping can break); only its collider is unwanted.
        private Transform AddPart(string partName, Mesh mesh, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            DestroyImmediate(part.GetComponent<Collider>()); // gone before the next click raycast
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = part.GetComponent<MeshRenderer>();
            if (_material == null)
            {
                _material = new Material(meshRenderer.sharedMaterial) { color = color };
                _material.name = "Click-to-walk Target Marker";
            }

            meshRenderer.sharedMaterial = _material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            part.transform.SetParent(transform, false);
            return part.transform;
        }

        // Pyramid with its tip at the origin, pointing down; the lid is its top.
        private static Mesh ArrowMesh(TargetMarkerSettings shape)
        {
            var segments = shape.Segments;
            var vertices = new Vector3[segments + 2];
            var tip = segments;
            var lid = segments + 1;
            vertices[tip] = Vector3.zero;
            vertices[lid] = Vector3.up * shape.ArrowLengthMeters;
            var triangles = new int[segments * 6];
            for (var i = 0; i < segments; i++)
            {
                var angle = 2f * Mathf.PI * i / segments;
                vertices[i] = new Vector3(Mathf.Cos(angle) * shape.ArrowRadiusMeters,
                    shape.ArrowLengthMeters, Mathf.Sin(angle) * shape.ArrowRadiusMeters);
                var next = (i + 1) % segments;
                SetTriangle(triangles, i * 6, tip, i, next);
                SetTriangle(triangles, i * 6 + 3, lid, next, i);
            }

            return BuildMesh("Target Arrow", vertices, triangles);
        }

        // Flat annulus facing up.
        private static Mesh RingMesh(TargetMarkerSettings shape)
        {
            var segments = shape.Segments;
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (var i = 0; i < segments; i++)
            {
                var angle = 2f * Mathf.PI * i / segments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i] = direction * shape.RingInnerRadiusMeters;
                vertices[segments + i] = direction * shape.RingOuterRadiusMeters;
                var next = (i + 1) % segments;
                SetTriangle(triangles, i * 6, i, next, segments + i);
                SetTriangle(triangles, i * 6 + 3, next, segments + next, segments + i);
            }

            return BuildMesh("Target Ring", vertices, triangles);
        }

        private static void SetTriangle(int[] triangles, int at, int a, int b, int c)
        {
            triangles[at] = a;
            triangles[at + 1] = b;
            triangles[at + 2] = c;
        }

        private static Mesh BuildMesh(string meshName, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = meshName, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
