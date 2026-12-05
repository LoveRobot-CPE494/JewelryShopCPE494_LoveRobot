using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Editor
{
    /// <summary>
    /// Finds the parts of scene meshes a held Gem Model can be pushed into: connected pieces
    /// ("islands") of a mesh that no solid, non-trigger collider covers (#410). A TaxiShop mesh is
    /// merged by material, so a renderer says nothing; its islands do.
    /// </summary>
    internal static class SolidCoverage
    {
        /// <summary>Smaller pieces cannot hold a 5 cm Gem Model.</summary>
        internal const float MinIslandMeters = 0.08f;

        /// <summary>A collider's reach is grown by this: decor that stands out less than a Gem Model
        /// is wide cannot be touched before the collider is.</summary>
        internal const float SkinMeters = 0.04f;

        private const float ThinMeters = 0.02f;
        private const float CoveredShare = 0.5f;

        /// <summary>What a Customer's hand can reach: the shop interior and the doorstep street, up to 2.5 m.</summary>
        internal static readonly Bounds[] ReachZones =
        {
            new Bounds(new Vector3(2.43f, 1.25f, 2.66f), new Vector3(8f, 2.5f, 6.5f)),
            new Bounds(new Vector3(2.45f, 1.25f, -2.545f), new Vector3(8.9f, 2.5f, 3.91f)),
        };

        /// <summary>Left open on purpose; the reason is the research note's section 2.</summary>
        internal static readonly Bounds[] Excluded =
        {
            // Display Case glass and its corner posts: #376 decides whether the sides stay open.
            new Bounds(new Vector3(2.43f, 1.2f, 5.41f), new Vector3(1.65f, 0.7f, 0.95f)),
            // Front doorway: a ring trim around an opening that must stay open.
            new Bounds(new Vector3(2.43f, 1.2f, -0.6f), new Vector3(2.5f, 2.5f, 0.4f)),
            // Staff Spot placeholder plate: its collider is off on purpose; the Staff avatar's capsule stands there.
            new Bounds(new Vector3(3.77f, 0.94f, 5.06f), new Vector3(0.7f, 1.9f, 0.2f)),
        };

        /// <summary>Hollow room shell; the TaxiShop's ten-centimeter Wall boxes stop a Gem Model at it.</summary>
        private const string WallShell = "Storefront/TaxiShop/Wall_Cream";

        /// <summary>Describes every reachable, uncovered island of the scene's "Storefront" root.</summary>
        internal static List<string> Uncovered(Scene scene)
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Storefront");
            var found = new List<string>();
            if (root == null) return found;
            var solids = root.GetComponentsInChildren<Collider>(false)
                .Where(c => c.enabled && !c.isTrigger && !(c is MeshCollider)).Select(WorldBounds).ToList();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (renderer.GetComponentInParent<XRBaseInteractable>() != null) continue; // held things
                if (PathOf(renderer.transform) == WallShell) continue;
                var own = renderer.GetComponent<MeshCollider>();
                if (own != null && own.enabled && !own.isTrigger && own.sharedMesh != null) continue;
                foreach (var island in Islands(renderer.transform, filter.sharedMesh))
                {
                    if (!IsReachable(island) || solids.Any(s => Covers(s, island))) continue;
                    found.Add($"{PathOf(renderer.transform)} at {island.center:F2}, size {island.size:F2}");
                }
            }
            return found;
        }

        private static bool IsReachable(Bounds island) =>
            Mathf.Max(island.size.x, island.size.y, island.size.z) >= MinIslandMeters
            && ReachZones.Any(z => z.Contains(island.center))
            && !Excluded.Any(z => z.Contains(island.center));

        private static bool Covers(Bounds solid, Bounds island)
        {
            solid.Expand(2f * SkinMeters);
            island.extents = Vector3.Max(island.extents, Vector3.one * ThinMeters);
            var overlap = Vector3.Max(Vector3.zero,
                Vector3.Min(island.max, solid.max) - Vector3.Max(island.min, solid.min));
            float volume = island.size.x * island.size.y * island.size.z;
            return overlap.x * overlap.y * overlap.z >= CoveredShare * volume;
        }

        // Pieces joined by a shared vertex position (1 mm weld), as world bounds.
        private static IEnumerable<Bounds> Islands(Transform owner, Mesh mesh)
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var ids = new Dictionary<Vector3Int, int>();
            var vertexId = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 1000f);
                if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count;
                vertexId[i] = id;
            }
            var parent = Enumerable.Range(0, ids.Count).ToArray();
            int Find(int x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                parent[Find(vertexId[triangles[i + 1]])] = Find(vertexId[triangles[i]]);
                parent[Find(vertexId[triangles[i + 2]])] = Find(vertexId[triangles[i]]);
            }
            var islands = new Dictionary<int, Bounds>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int island = Find(vertexId[i]);
                var point = owner.TransformPoint(vertices[i]);
                if (islands.TryGetValue(island, out var bounds)) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                islands[island] = bounds;
            }
            return islands.Values;
        }

        // Collider.bounds is empty in an Editor-opened scene; work it out from the shape.
        internal static Bounds WorldBounds(Collider collider)
        {
            Bounds local;
            switch (collider)
            {
                case BoxCollider b: local = new Bounds(b.center, b.size); break;
                case SphereCollider s: local = new Bounds(s.center, Vector3.one * 2f * s.radius); break;
                case CapsuleCollider k:
                    var size = Vector3.one * 2f * k.radius;
                    size[k.direction] = Mathf.Max(k.height, 2f * k.radius);
                    local = new Bounds(k.center, size);
                    break;
                default: return new Bounds(collider.transform.position, Vector3.zero);
            }
            var world = new Bounds(collider.transform.TransformPoint(local.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2 & 1) * 2 - 1);
                world.Encapsulate(collider.transform.TransformPoint(local.center + Vector3.Scale(local.extents, sign)));
            }
            return world;
        }

        internal static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
