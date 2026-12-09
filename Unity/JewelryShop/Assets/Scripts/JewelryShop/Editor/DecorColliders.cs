using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.AI.Navigation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace JewelryShop.Editor
{
    /// <summary>
    /// #527: Cheryll's run goes around floor decor. Adds a non-trigger Box Collider child to each
    /// piece of decor that has none (decor is merged by material, so a merged mesh is split into
    /// its connected parts, one box each), sets the agent and capsule radius to 0.35 m and re-bakes
    /// <c>NavMesh-TaxiFull</c> in the open StaffConsole scene. Re-running changes nothing.
    /// </summary>
    internal static class DecorColliders
    {
        internal const string ScenePath = "Assets/Scenes/StaffConsole.unity";
        /// <summary>Name prefix of every box this script adds (the shop's own are "X Collider").</summary>
        internal const string BoxPrefix = "Collider_";
        internal const float RadiusMeters = 0.35f;
        // Above the 0.3 m agent climb, so a bed is an obstacle, not a step.
        private const float BedHeightMeters = 0.4f;
        // Only floor decor blocks the route; a vase on a shelf does not.
        private const float MaxFloorGapMeters = 0.5f;

        // shortcut: decor is found by renderer name, a rename in the art pass breaks the match
        // (the run warns "no object named"); upgrade to a marker component if that happens.
        private static readonly DecorSpec[] Specs =
        {
            new DecorSpec("Sofa_Teal", split: false),
            new DecorSpec("Vase_Blue", split: true),
            // Posts only: the beams overhead must not become boxes. Tall and thin.
            new DecorSpec("Pergola_White", split: true,
                keep: b => Mathf.Max(b.size.x, b.size.z) <= 0.4f && b.size.y >= 1f),
            new DecorSpec("Garden_Soil", split: true, fixedHeight: BedHeightMeters),
            new DecorSpec("Flower_", split: true, fixedHeight: BedHeightMeters, prefix: true),
        };

        private readonly struct DecorSpec
        {
            internal readonly string Name;
            internal readonly bool Split, Prefix;
            internal readonly float FixedHeight; // 0 = the part's own height
            internal readonly Func<Bounds, bool> Keep;

            internal DecorSpec(string name, bool split, float fixedHeight = 0f, bool prefix = false,
                Func<Bounds, bool> keep = null)
            {
                Name = name;
                Split = split;
                FixedHeight = fixedHeight;
                Prefix = prefix;
                Keep = keep;
            }
        }

        [MenuItem("JewelryShop/Staff Console/Add Decor Colliders And Rebake NavMesh")]
        private static void Run()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
            {
                Debug.LogError($"DecorColliders: open {ScenePath} first; nothing was changed.");
                return;
            }

            var report = new List<string>();
            AddBoxes(scene, report);
            SetCapsuleRadius(scene, report);
            var radiusOk = SetAgentRadius(report);
            EditorSceneManager.MarkSceneDirty(scene);

            if (radiusOk && TryFindSurface(scene, out var surface))
            {
                NavMeshAssetManager.instance.StartBakingSurfaces(new UnityEngine.Object[] { surface });
                report.Add("re-bake of the NavMeshSurface started (async; the asset is written when "
                    + "the progress bar ends)");
            }
            else
                report.Add("NOT re-baked: agent radius is not " + RadiusMeters
                    + " or the scene has no NavMeshSurface");

            Debug.Log("DecorColliders:\n - " + string.Join("\n - ", report)
                + "\nSave the scene when the bake finishes.");
        }

        private static void AddBoxes(Scene scene, List<string> report)
        {
            var filters = new List<MeshFilter>();
            foreach (var root in scene.GetRootGameObjects())
                filters.AddRange(root.GetComponentsInChildren<MeshFilter>(true));

            var soilBoxes = new List<Bounds>(); // world bounds, so flowers on a bed add no box
            foreach (var spec in Specs)
            {
                var found = 0;
                foreach (var filter in filters)
                {
                    var name = filter.name;
                    if (!(spec.Prefix ? name.StartsWith(spec.Name, StringComparison.Ordinal)
                            : name == spec.Name) || filter.sharedMesh == null) continue;
                    found++;
                    var added = AddBoxesTo(filter, spec, soilBoxes, report);
                    report.Add($"{name}: {added} box(es) added");
                }
                if (found == 0) report.Add($"WARNING: no object named {spec.Name}{(spec.Prefix ? "*" : "")}");
            }
        }

        private static int AddBoxesTo(MeshFilter filter, DecorSpec spec, List<Bounds> soilBoxes,
            List<string> report)
        {
            var t = filter.transform;
            if (Vector3.Dot(t.up, Vector3.up) < 0.99f)
            {
                report.Add($"WARNING: {filter.name} is tilted; no box added");
                return 0;
            }
            var parts = spec.Split ? SplitParts(filter.sharedMesh)
                : new List<Bounds> { filter.sharedMesh.bounds };
            var added = 0;
            for (var i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                if (spec.Keep != null && !spec.Keep(part)) continue;
                var bottom = t.TransformPoint(new Vector3(part.center.x, part.min.y, part.center.z)).y;
                if (bottom > MaxFloorGapMeters) continue;

                var center = part.center;
                var size = part.size;
                if (spec.FixedHeight > 0f)
                {
                    size.y = spec.FixedHeight / Mathf.Abs(t.lossyScale.y);
                    center.y = part.min.y + size.y / 2f;
                }
                var world = WorldBounds(t, center, size);
                var isSoil = spec.Name == "Garden_Soil";
                if (spec.Prefix && soilBoxes.Exists(s => s.Contains(world.center))) continue;
                if (isSoil) soilBoxes.Add(world);

                var boxName = $"{BoxPrefix}{filter.name}_{i}";
                if (t.Find(boxName) != null) continue; // idempotent
                var go = new GameObject(boxName);
                go.transform.SetParent(t, false);
                var box = go.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
                added++;
            }
            return added;
        }

        private static Bounds WorldBounds(Transform t, Vector3 center, Vector3 size)
        {
            var bounds = new Bounds(t.TransformPoint(center), Vector3.zero);
            for (var i = 0; i < 8; i++)
            {
                var corner = center + Vector3.Scale(size / 2f, new Vector3(
                    (i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                bounds.Encapsulate(t.TransformPoint(corner));
            }
            return bounds;
        }

        /// <summary>
        /// The connected parts of a mesh (triangles sharing a vertex position), as bounds in the
        /// mesh's own space. Vertices are welded to 1 mm so UV and normal seams do not split a part.
        /// </summary>
        internal static List<Bounds> SplitParts(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var parent = new int[vertices.Length];
            for (var i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }
            var firstAt = new Dictionary<Vector3Int, int>();
            for (var i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 1000f);
                if (firstAt.TryGetValue(key, out var first)) parent[Find(i)] = Find(first);
                else firstAt[key] = i;
            }
            for (var i = 0; i + 2 < triangles.Length; i += 3)
            {
                parent[Find(triangles[i + 1])] = Find(triangles[i]);
                parent[Find(triangles[i + 2])] = Find(triangles[i]);
            }

            var byRoot = new Dictionary<int, Bounds>();
            var order = new List<int>();
            for (var i = 0; i < vertices.Length; i++)
            {
                var root = Find(i);
                if (byRoot.TryGetValue(root, out var b)) { b.Encapsulate(vertices[i]); byRoot[root] = b; }
                else { byRoot[root] = new Bounds(vertices[i], Vector3.zero); order.Add(root); }
            }
            var parts = new List<Bounds>();
            foreach (var root in order)
            {
                var b = byRoot[root];
                if (b.size.x < 0.02f && b.size.z < 0.02f) continue; // a stray vertex or sliver
                parts.Add(b);
            }
            return parts;
        }

        private static void SetCapsuleRadius(Scene scene, List<string> report)
        {
            var set = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var controller in root.GetComponentsInChildren<CharacterController>(true))
                {
                    // Cheryll's is the one on the Staff Console movement (the XR rig has its own).
                    if (controller.GetComponent("StaffConsoleMovement") == null) continue;
                    controller.radius = RadiusMeters;
                    set++;
                }
            report.Add(set == 0 ? "WARNING: no StaffConsoleMovement CharacterController found"
                : $"CharacterController radius {RadiusMeters} on {set} object(s) "
                  + "(at runtime it comes from StaffMovementConfig, already 0.35)");
        }

        // The surface uses agent type 0 (Humanoid); its radius lives in ProjectSettings, not the scene.
        private static bool SetAgentRadius(List<string> report)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (assets.Length > 0)
            {
                var so = new SerializedObject(assets[0]);
                var settings = so.FindProperty("m_Settings");
                for (var i = 0; settings != null && i < settings.arraySize; i++)
                {
                    var element = settings.GetArrayElementAtIndex(i);
                    if (element.FindPropertyRelative("agentTypeID").intValue != 0) continue;
                    element.FindPropertyRelative("agentRadius").floatValue = RadiusMeters;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            var radius = NavMesh.GetSettingsByID(0).agentRadius;
            var ok = Mathf.Approximately(radius, RadiusMeters);
            report.Add(ok ? $"NavMesh agent radius (type 0, Humanoid) is {RadiusMeters}"
                : $"ERROR: NavMesh agent radius is {radius}; set Humanoid radius to {RadiusMeters} in "
                  + "Window > AI > Navigation > Agents, then run this again");
            return ok;
        }

        internal static bool TryFindSurface(Scene scene, out NavMeshSurface surface)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                surface = root.GetComponentInChildren<NavMeshSurface>(true);
                if (surface != null) return true;
            }
            surface = null;
            return false;
        }
    }
}
