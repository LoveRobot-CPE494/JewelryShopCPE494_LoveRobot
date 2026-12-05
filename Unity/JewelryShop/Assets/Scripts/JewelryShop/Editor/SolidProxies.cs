using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JewelryShop.Editor
{
    /// <summary>
    /// A solid box under <see cref="Parent"/>: <see cref="Center"/> and <see cref="Size"/> are in
    /// meters, along the parent's axes (a scaled parent such as a world-space panel is handled).
    /// </summary>
    internal readonly struct SolidProxySpec
    {
        internal readonly string Parent, Name;
        internal readonly Vector3 Center, Size;

        internal SolidProxySpec(string parent, string name, Vector3 center, Vector3 size)
        {
            Parent = parent;
            Name = name;
            Center = center;
            Size = size;
        }
    }

    /// <summary>What a run of <see cref="SolidProxies.Apply"/> did.</summary>
    internal sealed class SolidProxyReport
    {
        internal readonly List<string> Added = new List<string>();
        internal readonly List<string> Updated = new List<string>();
        internal readonly List<string> MissingParents = new List<string>();
        internal int Unchanged;

        internal bool Changed => Added.Count + Updated.Count > 0;
    }

    /// <summary>
    /// Solid stand-ins for what a held Gem Model must not pass through (#410, research note
    /// Docs/research/solid-storefront-colliders.md). The list is the single source; the menu adds
    /// what is missing and running it twice changes nothing. The Editor pen stays with the human or
    /// the main session: this saves nothing in the scene, it only marks it dirty.
    /// </summary>
    internal static class SolidProxies
    {
        internal const string LayerName = "SolidProxy";
        internal const string ScenePath = "Assets/Scenes/Storefront.unity";
        internal const string StaffPrefabPath = "Assets/Prefabs/CheryllNetworked.prefab";
        internal const string StaffBodyBone = "Root";

        private const string Shop = "Storefront/TaxiShop";
        private const string Street = "Storefront/Street";
        private const float PanelDepthM = 0.04f;

        // Shop and Street sit at (2.43, 0, 1.91) and (2.43, 0, -0.64), unrotated and unscaled.
        internal static readonly SolidProxySpec[] Storefront =
        {
            // Interior
            Box(Shop, "Chandelier Proxy", 0f, 2.44f, 0.20f, 0.80f, 0.26f, 0.80f),
            Box(Shop, "Plant Left Proxy", -2.60f, 0.69f, -1.95f, 0.44f, 0.60f, 0.52f),
            Box(Shop, "Plant Right Proxy", 3.25f, 0.69f, -1.98f, 0.42f, 0.62f, 0.42f),
            Box(Shop, "Table Vase Proxy", -2.50f, 0.56f, -0.85f, 0.14f, 0.24f, 0.14f),
            Box(Shop, "Sconce Left High Proxy", -3.90f, 1.98f, -1.20f, 0.10f, 0.14f, 0.10f),
            Box(Shop, "Sconce Left Low A Proxy", -3.90f, 1.58f, -1.50f, 0.10f, 0.14f, 0.10f),
            Box(Shop, "Sconce Left Low B Proxy", -3.90f, 1.58f, -0.90f, 0.10f, 0.14f, 0.10f),
            Box(Shop, "Sconce Right High Proxy", 3.90f, 1.98f, -1.20f, 0.10f, 0.14f, 0.10f),
            Box(Shop, "Sconce Right Low A Proxy", 3.90f, 1.58f, -1.50f, 0.10f, 0.14f, 0.10f),
            Box(Shop, "Sconce Right Low B Proxy", 3.90f, 1.58f, -0.90f, 0.10f, 0.14f, 0.10f),
            Box(Shop, "Counter Sign Proxy", -3.01f, 1.96f, 1.18f, 0.80f, 0.14f, 0.05f),
            Box(Shop, "Counter Sign Pole Proxy", -3.00f, 1.60f, 1.18f, 0.06f, 0.62f, 0.06f),
            Box(Shop, "Back Wall Sign Top Proxy", 0.02f, 2.47f, 3.93f, 1.72f, 0.26f, 0.06f),
            Box(Shop, "Back Wall Sign Bottom Proxy", -0.08f, 2.03f, 3.93f, 1.00f, 0.10f, 0.06f),
            // World-space panels (centered pivot; the box follows the panel when it turns)
            Box("Storefront/Checkout/OrderPanel", "Panel Proxy", 0f, 0f, 0f, 0.60f, 0.60f, PanelDepthM),
            Box("Storefront/Staff Call Panel", "Panel Proxy", 0f, 0f, 0f, 0.80f, 0.60f, PanelDepthM),
            Box("Storefront/NetworkSettings", "Panel Proxy", 0f, 0f, 0f, 0.84f, 0.712f, PanelDepthM),
            // Doorstep: front corner pillars and plinths of the shop
            Box(Shop, "Pillar Front Left Proxy", -4.25f, 1.60f, -2.75f, 0.36f, 2.90f, 0.36f),
            Box(Shop, "Pillar Front Right Proxy", 4.25f, 1.60f, -2.75f, 0.36f, 2.90f, 0.36f),
            Box(Shop, "Plinth Front Left Proxy", -2.65f, 0.25f, -2.66f, 3.20f, 0.50f, 0.12f),
            Box(Shop, "Plinth Front Right Proxy", 2.65f, 0.25f, -2.66f, 3.20f, 0.50f, 0.12f),
            // Street: lamps, gate, flower beds
            Box(Street, "Lamp 1 Proxy", -1.30f, 0.62f, -0.75f, 0.20f, 1.24f, 0.20f),
            Box(Street, "Lamp 2 Proxy", 1.30f, 0.62f, -0.75f, 0.20f, 1.24f, 0.20f),
            Box(Street, "Lamp 3 Proxy", -1.30f, 0.62f, -2.05f, 0.20f, 1.24f, 0.20f),
            Box(Street, "Lamp 4 Proxy", 1.30f, 0.62f, -2.05f, 0.20f, 1.24f, 0.20f),
            Box(Street, "Lamp 5 Proxy", -1.30f, 0.62f, -3.35f, 0.20f, 1.24f, 0.20f),
            Box(Street, "Lamp 6 Proxy", 1.30f, 0.62f, -3.35f, 0.20f, 1.24f, 0.20f),
            Box(Street, "Gate Post Left Proxy", -1.20f, 1.14f, -3.25f, 0.12f, 2.00f, 0.12f),
            Box(Street, "Gate Post Right Proxy", 1.20f, 1.14f, -3.25f, 0.12f, 2.00f, 0.12f),
            Box(Street, "Gate Arch Proxy", 0f, 2.45f, -3.26f, 2.52f, 0.55f, 0.14f),
            Box(Street, "Flower Bed Left Proxy", -1.75f, 0.63f, -2.05f, 0.34f, 0.26f, 2.30f),
            Box(Street, "Flower Bed Right Proxy", 1.75f, 0.63f, -2.05f, 0.34f, 0.26f, 2.30f),
        };

        private static SolidProxySpec Box(string parent, string name,
            float x, float y, float z, float width, float height, float depth) =>
            new SolidProxySpec(parent, name, new Vector3(x, y, z), new Vector3(width, height, depth));

        [MenuItem("JewelryShop/Add Solid Proxies (Storefront)")]
        private static void Run()
        {
            int layer = LayerMask.NameToLayer(LayerName);
            if (layer < 0)
            {
                Debug.LogError($"SolidProxies: layer '{LayerName}' does not exist; create it first.");
                return;
            }
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
            {
                Debug.LogError($"SolidProxies: open {ScenePath} first; nothing was changed.");
                return;
            }
            var report = Apply(scene.GetRootGameObjects(), Storefront, layer);
            if (report.Changed) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"SolidProxies: scene: {report.Added.Count} added, {report.Updated.Count} updated, "
                + $"{report.Unchanged} unchanged, {report.MissingParents.Count} parents missing."
                + Lines("added", report.Added) + Lines("updated", report.Updated)
                + Lines("parent missing", report.MissingParents) + "\nSave the scene.");

            var prefab = PrefabUtility.LoadPrefabContents(StaffPrefabPath);
            try
            {
                string change = ApplyStaff(prefab, layer);
                if (change != null) PrefabUtility.SaveAsPrefabAsset(prefab, StaffPrefabPath);
                Debug.Log($"SolidProxies: {StaffPrefabPath}: {change ?? "unchanged"}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }

        private static string Lines(string title, List<string> items) =>
            items.Count == 0 ? "" : $"\n  {title}: " + string.Join(", ", items);

        /// <summary>
        /// Adds each missing box child under its parent (resolved from <paramref name="roots"/>),
        /// puts it on <paramref name="layer"/>, and fixes one that drifted from the list.
        /// </summary>
        internal static SolidProxyReport Apply(IEnumerable<GameObject> roots,
            IReadOnlyList<SolidProxySpec> specs, int layer)
        {
            var report = new SolidProxyReport();
            foreach (var spec in specs)
            {
                var parent = Find(roots, spec.Parent);
                if (parent == null)
                {
                    report.MissingParents.Add(spec.Parent);
                    continue;
                }
                var child = parent.Find(spec.Name);
                bool created = child == null;
                if (created)
                {
                    child = new GameObject(spec.Name).transform;
                    child.SetParent(parent, false);
                }
                // World scale 1 under a scaled parent, so the box is in meters.
                var scale = parent.lossyScale;
                var inverse = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
                var position = Vector3.Scale(spec.Center, inverse);
                var box = child.GetComponent<BoxCollider>();
                bool matches = !created && box != null && !box.isTrigger && box.center == Vector3.zero
                    && child.gameObject.layer == layer
                    && Near(box.size, spec.Size) && Near(child.localPosition, position)
                    && Near(child.localScale, inverse) && child.localRotation == Quaternion.identity;
                if (matches)
                {
                    report.Unchanged++;
                    continue;
                }
                if (box == null) box = child.gameObject.AddComponent<BoxCollider>();
                child.localPosition = position;
                child.localRotation = Quaternion.identity;
                child.localScale = inverse;
                child.gameObject.layer = layer;
                box.isTrigger = false;
                box.center = Vector3.zero;
                box.size = spec.Size;
                (created ? report.Added : report.Updated).Add($"{spec.Parent}/{spec.Name}");
            }
            return report;
        }

        /// <summary>
        /// The Staff avatar's body capsule moves with the avatar, so it gets a kinematic Rigidbody
        /// (a moved collider without one is a static that things cannot sweep against) and the
        /// proxy layer (so the Customer's CharacterController is never pushed by it).
        /// Returns what changed, or null.
        /// </summary>
        internal static string ApplyStaff(GameObject avatar, int layer)
        {
            var bone = avatar.GetComponentsInChildren<CapsuleCollider>(true)
                .FirstOrDefault(c => c.name == StaffBodyBone)?.transform;
            if (bone == null)
            {
                Debug.LogError($"SolidProxies: {avatar.name} has no '{StaffBodyBone}' with a capsule; nothing changed.");
                return null;
            }
            var changes = new List<string>();
            if (bone.gameObject.layer != layer)
            {
                bone.gameObject.layer = layer;
                changes.Add("layer");
            }
            var body = bone.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = bone.gameObject.AddComponent<Rigidbody>();
                changes.Add("Rigidbody");
            }
            if (!body.isKinematic || body.useGravity)
            {
                body.isKinematic = true;
                body.useGravity = false;
                changes.Add("kinematic");
            }
            return changes.Count == 0 ? null : string.Join(" + ", changes) + " set on " + StaffBodyBone;
        }

        internal static Transform Find(IEnumerable<GameObject> roots, string path)
        {
            var parts = path.Split('/');
            var top = roots.FirstOrDefault(r => r.name == parts[0])?.transform;
            return top == null || parts.Length == 1 ? top : top.Find(string.Join("/", parts.Skip(1)));
        }

        private static bool Near(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-8f;
    }
}
