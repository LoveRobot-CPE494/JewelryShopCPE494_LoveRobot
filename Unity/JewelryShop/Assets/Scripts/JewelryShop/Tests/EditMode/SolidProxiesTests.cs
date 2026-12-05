using System.Linq;
using JewelryShop.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace JewelryShop.Tests
{
    // #410: the solid stand-ins a held Gem Model cannot pass. The builder is tested on a throwaway
    // hierarchy; the scene and prefab checks fail until the menu
    // "JewelryShop > Add Solid Proxies (Storefront)" has run and the layer and matrix are set.
    [TestFixture]
    public class SolidProxiesTests
    {
        private const int Layer = 9;
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private Transform Parent(string name, float scale)
        {
            _root = new GameObject("Storefront");
            var parent = new GameObject(name).transform;
            parent.SetParent(_root.transform, false);
            parent.localScale = Vector3.one * scale;
            return parent;
        }

        private static SolidProxySpec Spec(string name = "Box Proxy") =>
            new SolidProxySpec("Storefront/Panel", name, new Vector3(0f, 0.1f, 0f), new Vector3(0.6f, 0.4f, 0.04f));

        [Test]
        public void Apply_ParentMissing_ReportsItAndAddsNothing()
        {
            _root = new GameObject("Storefront");

            var report = SolidProxies.Apply(new[] { _root }, new[] { Spec() }, Layer);

            Assert.That(report.MissingParents, Is.EqualTo(new[] { "Storefront/Panel" }));
            Assert.That(report.Changed, Is.False);
        }

        [Test]
        public void Apply_ScaledParent_BoxIsSolidInMetersOnTheLayer()
        {
            var parent = Parent("Panel", 0.002f); // a world-space canvas

            var report = SolidProxies.Apply(new[] { _root }, new[] { Spec() }, Layer);

            var child = parent.Find("Box Proxy");
            var box = child.GetComponent<BoxCollider>();
            Assert.That(report.Added, Is.EqualTo(new[] { "Storefront/Panel/Box Proxy" }));
            Assert.That(box.isTrigger, Is.False);
            Assert.That(child.gameObject.layer, Is.EqualTo(Layer));
            Assert.That(child.lossyScale.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(box.size, Is.EqualTo(new Vector3(0.6f, 0.4f, 0.04f)));
            Assert.That(child.position.y, Is.EqualTo(0.1f).Within(1e-4f), "0.1 m above the parent");
        }

        [Test]
        public void Apply_RunTwice_SecondRunChangesNothing()
        {
            var parent = Parent("Panel", 0.002f);
            var specs = new[] { Spec("A Proxy"), Spec("B Proxy") };
            SolidProxies.Apply(new[] { _root }, specs, Layer);

            var report = SolidProxies.Apply(new[] { _root }, specs, Layer);

            Assert.That(report.Changed, Is.False);
            Assert.That(report.Unchanged, Is.EqualTo(2));
            Assert.That(parent.childCount, Is.EqualTo(2));
            Assert.That(parent.Find("A Proxy").GetComponents<BoxCollider>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Apply_ProxyDriftedFromTheList_IsFixedAndReportedUpdated()
        {
            var parent = Parent("Panel", 1f);
            SolidProxies.Apply(new[] { _root }, new[] { Spec() }, Layer);
            var box = parent.Find("Box Proxy").GetComponent<BoxCollider>();
            box.size = Vector3.one;
            box.isTrigger = true;

            var report = SolidProxies.Apply(new[] { _root }, new[] { Spec() }, Layer);

            Assert.That(report.Updated, Is.EqualTo(new[] { "Storefront/Panel/Box Proxy" }));
            Assert.That(box.size, Is.EqualTo(new Vector3(0.6f, 0.4f, 0.04f)));
            Assert.That(box.isTrigger, Is.False);
        }

        [Test]
        public void ApplyStaff_BodyCapsule_MovesToTheLayerWithAKinematicBodyOnce()
        {
            _root = new GameObject("Avatar");
            var bone = new GameObject(SolidProxies.StaffBodyBone);
            bone.transform.SetParent(_root.transform);
            bone.AddComponent<CapsuleCollider>();

            string first = SolidProxies.ApplyStaff(_root, Layer);
            string second = SolidProxies.ApplyStaff(_root, Layer);

            var body = bone.GetComponent<Rigidbody>();
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.Null, "already done");
            Assert.That(bone.layer, Is.EqualTo(Layer));
            Assert.That(body.isKinematic, Is.True);
            Assert.That(body.useGravity, Is.False);
        }

        [Test]
        public void ApplyStaff_NoBodyCapsule_ChangesNothing()
        {
            _root = new GameObject("Avatar");
            new GameObject(SolidProxies.StaffBodyBone).transform.SetParent(_root.transform);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no 'Root'"));

            Assert.That(SolidProxies.ApplyStaff(_root, Layer), Is.Null);
            Assert.That(_root.GetComponentInChildren<Rigidbody>(), Is.Null);
        }

        [Test]
        public void List_NamesAreUniquePerParent() =>
            Assert.That(SolidProxies.Storefront.GroupBy(s => s.Parent + "/" + s.Name).Where(g => g.Count() > 1)
                .Select(g => g.Key), Is.Empty);

        // The wiring the main session does through the Editor: the layer, and its row of the matrix.
        [Test]
        public void SolidProxyLayer_IsCreatedAndIgnoresTheCustomerBodyButMeetsDefault()
        {
            int layer = LayerMask.NameToLayer(SolidProxies.LayerName);
            Assert.That(layer, Is.GreaterThanOrEqualTo(0), $"create the layer '{SolidProxies.LayerName}'");

            var scene = OpenStorefront(out bool opened);
            try
            {
                var body = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CharacterController>(true)).First();
                Assert.That(Physics.GetIgnoreLayerCollision(layer, body.gameObject.layer), Is.True,
                    "the Customer's CharacterController must not collide with proxies");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            Assert.That(Physics.GetIgnoreLayerCollision(layer, 0), Is.False, "held Gem Models (Default) collide");
        }

        [Test]
        public void StaffAvatarPrefab_BodyCapsule_IsOnTheProxyLayerWithAKinematicBody()
        {
            var avatar = AssetDatabase.LoadAssetAtPath<GameObject>(SolidProxies.StaffPrefabPath);
            var bone = avatar.GetComponentsInChildren<Transform>(true).First(t => t.name == SolidProxies.StaffBodyBone);

            Assert.That(bone.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer(SolidProxies.LayerName)));
            Assert.That(bone.GetComponent<Rigidbody>()?.isKinematic, Is.True);
            Assert.That(bone.GetComponent<CapsuleCollider>().isTrigger, Is.False);
        }

        // Scene checks. The scene is opened here and closed unsaved; a scene already open in the
        // Editor is read as it is and never changed or closed.
        private static Scene OpenStorefront(out bool opened)
        {
            var scene = SceneManager.GetSceneByPath(SolidProxies.ScenePath);
            opened = !scene.isLoaded;
            return opened ? EditorSceneManager.OpenScene(SolidProxies.ScenePath, OpenSceneMode.Additive) : scene;
        }

        // The list is complete: with it applied to a throwaway copy of the scene, no reachable part
        // of any TaxiShop or Street mesh is left without a solid collider. Passes before the menu ran.
        [Test]
        public void Storefront_WithTheListApplied_LeavesNoReachablePartUncovered()
        {
            Assume.That(SceneManager.GetSceneByPath(SolidProxies.ScenePath).isLoaded, Is.False,
                "Storefront is open in the Editor; this check changes the scene in memory");
            var scene = OpenStorefront(out _);
            try
            {
                var report = SolidProxies.Apply(scene.GetRootGameObjects(), SolidProxies.Storefront, 0);

                Assert.That(report.MissingParents, Is.Empty);
                Assert.That(SolidCoverage.Uncovered(scene), Is.Empty);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void SavedStorefront_HasEveryProxyAndLeavesNoReachablePartUncovered()
        {
            var scene = OpenStorefront(out bool opened);
            try
            {
                int layer = LayerMask.NameToLayer(SolidProxies.LayerName);
                var roots = scene.GetRootGameObjects();
                var wrong = SolidProxies.Storefront.Where(s =>
                {
                    var box = SolidProxies.Find(roots, s.Parent)?.Find(s.Name)?.GetComponent<BoxCollider>();
                    return box == null || box.isTrigger || box.gameObject.layer != layer;
                }).Select(s => s.Parent + "/" + s.Name);

                Assert.That(wrong, Is.Empty, "run JewelryShop > Add Solid Proxies (Storefront), then save");
                Assert.That(SolidCoverage.Uncovered(scene), Is.Empty);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Screens: every fixed world-space panel is solid. The Gem Details Panel is placed beside
        // the held Gem Model on purpose, so a solid one would trap its own Gem Model.
        [Test]
        public void SavedStorefront_FixedWorldSpacePanels_AreSolid()
        {
            var scene = OpenStorefront(out bool opened);
            try
            {
                var solidless = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true))
                    .Where(c => c.renderMode == RenderMode.WorldSpace
                        && !SolidCoverage.PathOf(c.transform).StartsWith("Storefront/GemDetails"))
                    .Where(c => !c.GetComponentsInChildren<Collider>(true).Any(k => k.enabled && !k.isTrigger))
                    .Select(c => SolidCoverage.PathOf(c.transform));

                Assert.That(solidless, Is.Empty);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
