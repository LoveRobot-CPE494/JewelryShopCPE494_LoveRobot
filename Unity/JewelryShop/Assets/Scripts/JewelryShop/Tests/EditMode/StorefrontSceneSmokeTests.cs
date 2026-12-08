using System.Linq;
using NUnit.Framework;
using JewelryShop.Core;
using JewelryShop.Storefront;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace JewelryShop.Tests
{
    // Smoke test (#23): the Storefront is complete as a Customer sees it. Paths are the 005-03 names.
    [TestFixture]
    public class StorefrontSceneSmokeTests
    {
        const string ScenePath = "Assets/Scenes/Storefront.unity";
        const string Slots = "Storefront/DisplayCase/GemModelPositions";
        Scene _scene;

        [OneTimeSetUp]
        public void OpenScene() => _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.CloseScene(_scene, true);

        // Hierarchy path from a scene root; never a bare name ("Greybox" repeats on purpose).
        Transform Find(string path)
        {
            var parts = path.Split('/');
            var t = _scene.GetRootGameObjects().FirstOrDefault(r => r.name == parts[0])?.transform;
            return t == null || parts.Length == 1 ? t : t.Find(string.Join("/", parts.Skip(1)));
        }

        Transform[] Gems()
        {
            var slots = Find(Slots);
            Assert.That(slots, Is.Not.Null, Slots);
            return slots.Cast<Transform>().SelectMany(s => s.Cast<Transform>()).ToArray();
        }

        [TestCase("Storefront/CustomerSpawnPoint")]
        [TestCase("Storefront/DisplayCase")]
        [TestCase(Slots)]
        [TestCase("Storefront/Checkout")]
        [TestCase("Storefront/Checkout/CheckoutCounter")]
        [TestCase("Storefront/Checkout/CardTerminal")]
        [TestCase("Storefront/Checkout/CardTerminal/TapZone")]
        [TestCase("Storefront/Checkout/PaymentCard")]
        [TestCase("Storefront/StaffCallButton")]
        [TestCase("Storefront/StaffSpot")]
        public void Storefront_HasRequiredObject(string path) =>
            Assert.That(Find(path), Is.Not.Null, $"missing required object: {path}");

        // #116: a scene save must not drop the Front Door, the Street or its four boundary walls.
        [Test]
        public void FrontDoor_Exists_WithDoorBehaviour() =>
            Assert.That(Find("Storefront/TaxiShop/Front Door")?.GetComponent<DoorBehaviour>(), Is.Not.Null);

        [Test]
        public void Street_Exists() => Assert.That(Find("Storefront/Street"), Is.Not.Null);

        // Existence and a live collider only: the human tunes position and size.
        [TestCase("Wall North")]
        [TestCase("Wall South")]
        [TestCase("Wall East")]
        [TestCase("Wall West")]
        public void StreetBounds_WallHasEnabledSolidBoxCollider(string wall)
        {
            var box = Find("Storefront/Street Bounds/" + wall)?.GetComponent<BoxCollider>();
            Assert.That(box, Is.Not.Null, wall);
            Assert.That(box.enabled && !box.isTrigger, Is.True, $"{wall}: enabled, not a trigger");
        }

        // Decor rule (007): only Gem Models, the Payment Card and pocket tools (the Loupe) are
        // grabbable, plus the paper Receipt pulled from the Card Terminal (#550); shelf crystals are not.
        [Test]
        public void OnlyGemModelsPaymentCardAndPocketItems_AreGrabbable()
        {
            var card = Find("Storefront/Checkout/PaymentCard");
            var strays = All<XRGrabInteractable>()
                .Where(g => g.GetComponentInParent<GemModel>() == null && g.transform != card
                    && g.GetComponent<PocketItem>() == null && g.GetComponent<ReceiptSlip>() == null)
                .Select(g => g.name);
            Assert.That(strays, Is.Empty, "grabbable Decor");
        }

        [Test]
        public void Storefront_HasXrOriginAndNoCameraOutsideIt()
        {
            var origins = _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<XROrigin>(true)).ToArray();
            Assert.That(origins.Length, Is.EqualTo(1), "expected exactly one XR Origin");
            var strays = _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true))
                .Where(c => !c.transform.IsChildOf(origins[0].transform)).Select(c => c.name);
            Assert.That(strays, Is.Empty, "Camera outside the XR Origin");
        }

        [Test]
        public void DisplayCase_HoldsExactlyNineGemModels()
        {
            var slots = Find(Slots);
            Assert.That(slots, Is.Not.Null, $"missing required object: {Slots}");
            Assert.That(slots.childCount, Is.EqualTo(9), "gem slots");
            foreach (Transform s in slots) Assert.That(s.childCount, Is.EqualTo(1), $"{s.name}: one Gem Model");
        }

        [Test]
        public void GemModels_AreGrabbableRigidbodies()
        {
            foreach (var g in Gems())
            {
                Assert.That(g.GetComponent<XRGrabInteractable>(), Is.Not.Null, $"{g.parent.name}: XRGrabInteractable");
                Assert.That(g.GetComponent<Rigidbody>(), Is.Not.Null, $"{g.parent.name}: Rigidbody");
            }
        }

        // Scene check on purpose: #376 asks that no glass or lid stops a ray-grabbed Gem Model
        // on its way up to the Controller.
        [Test]
        public void DisplayCase_SpaceAboveTheGemModels_HoldsNoSolidCollider()
        {
            var top = WorldBounds(Find("Storefront/DisplayCase/Greybox").GetComponent<Collider>());
            var above = new Bounds(top.center + Vector3.up * (top.extents.y + 0.32f),
                new Vector3(top.size.x, 0.6f, top.size.z)); // 2 cm up to 62 cm above the top
            var blockers = All<Collider>()
                .Where(c => c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger)
                .Where(c => c.GetComponentInParent<GemModel>() == null)
                .Where(c => WorldBounds(c).Intersects(above))
                .Select(c => c.name);

            Assert.That(blockers, Is.Empty);
        }

        // Collider.bounds is empty in an Editor-opened scene; work it out from the shape.
        private static Bounds WorldBounds(Collider c)
        {
            Bounds local;
            switch (c)
            {
                case BoxCollider b: local = new Bounds(b.center, b.size); break;
                case SphereCollider s:
                    local = new Bounds(s.center, Vector3.one * 2f * s.radius);
                    break;
                case CapsuleCollider k:
                    var size = Vector3.one * 2f * k.radius;
                    size[k.direction] = Mathf.Max(k.height, 2f * k.radius);
                    local = new Bounds(k.center, size);
                    break;
                case MeshCollider m when m.sharedMesh != null: local = m.sharedMesh.bounds; break;
                default: return new Bounds(c.transform.position, Vector3.zero);
            }
            var world = new Bounds(c.transform.TransformPoint(local.min), Vector3.zero);
            for (var i = 0; i < 8; i++)
                world.Encapsulate(c.transform.TransformPoint(new Vector3(
                    (i & 1) == 0 ? local.min.x : local.max.x,
                    (i & 2) == 0 ? local.min.y : local.max.y,
                    (i & 4) == 0 ? local.min.z : local.max.z)));
            return world;
        }

        // Scene-wiring check on purpose: #76 asks the smoke test to catch an unwired position.
        [Test]
        public void GemModels_Wired_PointAtDistinctEntriesOfTheirOwnCut()
        {
            var keys = new System.Collections.Generic.List<GemKey>();
            foreach (var g in Gems())
            {
                var model = g.GetComponent<GemModel>();
                Assert.That(model, Is.Not.Null, $"{g.parent.name}: GemModel component");
                Assert.That(model.TryGetKey(out var key), Is.True,
                    $"{g.parent.name}: catalog entry wired (#76)");
                // GemModel_Round / GemModel_Emerald: the mesh's Cut must match the entry's Cut.
                var sourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g.gameObject);
                var sourceName = System.IO.Path.GetFileNameWithoutExtension(sourcePath);
                Assert.That(sourceName, Does.EndWith(key.Cut.ToString()),
                    $"{g.parent.name}: {key} wired to a {sourceName}");
                keys.Add(key);
            }
            Assert.That(keys.Distinct().Count(), Is.EqualTo(9), "9 distinct Cut + Color");
        }

        T[] All<T>() where T : Component => _scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        [TestCase("Left")]
        [TestCase("Right")]
        public void Controller_HasGemModelKeyRotatorWiredToItsOwnHand(string hand)
        {
            var rotator = All<GemModelKeyRotator>().SingleOrDefault(r => r.name == hand + " Controller");
            Assert.That(rotator, Is.Not.Null, "GemModelKeyRotator on each Controller (#189)");
            var serialized = new SerializedObject(rotator);
            var interactor = serialized.FindProperty("_interactor").objectReferenceValue as NearFarInteractor;
            Assert.That(interactor, Is.Not.Null, "_interactor wired");
            Assert.That(interactor.transform.IsChildOf(rotator.transform), Is.True, "own interactor");
            var visual = serialized.FindProperty("_controllerVisual").objectReferenceValue as Transform;
            Assert.That(visual, Is.Not.Null, "_controllerVisual wired (#61)");
            Assert.That(visual.name, Is.EqualTo(hand + " Controller Visual"));
            Assert.That(serialized.FindProperty("_simulator").objectReferenceValue, Is.Not.Null);
        }

        [TestCase("Left", true)]
        [TestCase("Right", false)]
        public void Controller_HasGripModelWiredToItsOwnHand(string hand, bool left)
        {
            var model = All<ControllerGripModel>().SingleOrDefault(
                m => m.transform.parent.name == hand + " Controller Visual");
            Assert.That(model, Is.Not.Null, "Grip Model under each Controller Visual (#122)");
            var serialized = new SerializedObject(model);
            Assert.That(serialized.FindProperty("_isLeftHand").boolValue, Is.EqualTo(left));
            Assert.That((serialized.FindProperty("_aim").objectReferenceValue as Transform)?.name,
                Is.EqualTo(hand + " Controller"));
            Assert.That(model.transform.lossyScale, Is.EqualTo(Vector3.one), "not mirrored");
        }

        // ADR-0021: left stick walks, right stick teleports, nothing turns.
        [TestCase("Left", true)]
        [TestCase("Right", false)]
        public void Controller_StickWalksOnTheLeftAndTeleportsOnTheRight(string hand, bool walks)
        {
            var manager = All<MonoBehaviour>().Single(
                m => m.GetType().Name == "ControllerInputActionManager" && m.name == hand + " Controller");
            Assert.That(new SerializedObject(manager).FindProperty("m_SmoothMotionEnabled").boolValue,
                Is.EqualTo(walks));
        }

        [Test]
        public void TurnProviders_AreOff()
        {
            Assert.That(All<SnapTurnProvider>().Where(p => p.enabled), Is.Empty);
            Assert.That(All<ContinuousTurnProvider>().Where(p => p.enabled), Is.Empty);
        }

        [Test]
        public void Simulator_TracksBothControllers()
        {
            var sim = new SerializedObject(All<XRInteractionSimulator>().Single());
            Assert.That(sim.FindProperty("m_LeftControllerIsTracked").boolValue, Is.True);
            Assert.That(sim.FindProperty("m_LeftControllerTrackingState").intValue, Is.EqualTo(3));
            Assert.That(sim.FindProperty("m_RightControllerIsTracked").boolValue, Is.True);
        }

        [Test]
        public void Simulator_PointAndClickIsOn()
        {
            var sim = _scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<XRInteractionSimulator>(true)).Single();
            Assert.That(sim.usePointAndClick, Is.True, "Point And Click stays on (#59)");
        }

        [Test]
        public void Simulator_HasAutoOffPointingAtIt()
        {
            var sim = _scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<XRInteractionSimulator>(true)).Single();
            var autoOff = sim.GetComponent<SimulatorAutoOff>();
            Assert.That(autoOff, Is.Not.Null, "SimulatorAutoOff on the Simulator GameObject (#120)");
            Assert.That(new SerializedObject(autoOff).FindProperty("_simulator").objectReferenceValue, Is.SameAs(sim),
                "_simulator wired (#120)");
        }
    }
}
