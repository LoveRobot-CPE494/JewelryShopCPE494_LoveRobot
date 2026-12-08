using System.Linq;
using NUnit.Framework;
using JewelryShop.Storefront;
using JewelryShop.Teleop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace JewelryShop.Tests
{
    // Smoke test (#357): the Teleop scene's Simulator must switch itself off on a real headset.
    [TestFixture]
    public class TeleopSceneSmokeTests
    {
        const string ScenePath = "Assets/Scenes/Teleop.unity";
        Scene _scene;

        [OneTimeSetUp]
        public void OpenScene() => _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.CloseScene(_scene, true);

        [Test]
        public void Simulator_HasAutoOffPointingAtIt()
        {
            var sim = _scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<XRInteractionSimulator>(true)).Single();
            var autoOff = sim.GetComponent<SimulatorAutoOff>();
            Assert.That(autoOff, Is.Not.Null, "SimulatorAutoOff on the Simulator GameObject (#357)");
            Assert.That(new SerializedObject(autoOff).FindProperty("_simulator").objectReferenceValue, Is.SameAs(sim),
                "_simulator wired (#357)");
        }

        T[] All<T>() where T : Component => _scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        // #385 asks for this wiring check; the hide itself runs only on the headset. The Grip
        // Models must stay active: Teleop reads the grip pose they track.
        [Test]
        public void PassthroughController_InScene_WiresOnlyTheTouchPlusModels()
        {
            var passthrough = All<PassthroughController>().Single();
            var wired = new SerializedObject(passthrough).FindProperty("_controllerModels");
            Assert.That(wired, Is.Not.Null, "_controllerModels field (#358)");
            var models = Enumerable.Range(0, wired.arraySize)
                .Select(i => wired.GetArrayElementAtIndex(i).objectReferenceValue as GameObject)
                .ToArray();
            Assert.That(models, Has.Length.EqualTo(2), "two Touch Plus models wired (#385)");
            foreach (var hand in new[] { "Left", "Right" })
            {
                var grip = All<ControllerGripModel>().Single(
                    m => m.transform.parent.name == hand + " Controller Visual");
                Assert.That(grip.gameObject.activeSelf && grip.enabled, Is.True,
                    hand + " Grip Model active and enabled (#385)");
                var touchPlus = grip.transform.Find("TouchPlus_" + hand);
                Assert.That(models, Does.Contain(touchPlus.gameObject), hand + " Touch Plus wired");
                Assert.That(touchPlus.gameObject.activeSelf, Is.True,
                    hand + " Touch Plus active in the scene; hidden only at runtime");
            }
        }

        // AR Mode shows the Touch Plus model at the grip pose, as in the Storefront (#358).
        [TestCase("Left", true)]
        [TestCase("Right", false)]
        public void Controller_HasGripModelWiredToItsOwnHand(string hand, bool left)
        {
            var model = All<ControllerGripModel>().SingleOrDefault(
                m => m.transform.parent.name == hand + " Controller Visual");
            Assert.That(model, Is.Not.Null, "Grip Model under each Controller Visual (#358)");
            var serialized = new SerializedObject(model);
            Assert.That(serialized.FindProperty("_isLeftHand").boolValue, Is.EqualTo(left));
            Assert.That((serialized.FindProperty("_aim").objectReferenceValue as Transform)?.name,
                Is.EqualTo(hand + " Controller"));
            Assert.That(model.transform.lossyScale, Is.EqualTo(Vector3.one), "not mirrored");
            // The grip pose is applied relative to the aim Controller, so the Visual between them
            // must add nothing: the starter asset's (0,180,0) turn and -5 cm made the model face
            // backwards, which looked like a mirror image on the Quest 3S (#358).
            var visual = model.transform.parent;
            Assert.That(visual.localPosition, Is.EqualTo(Vector3.zero), "Visual not offset (#358)");
            Assert.That(Quaternion.Angle(visual.localRotation, Quaternion.identity), Is.LessThan(0.1f),
                "Visual not turned (#358)");
            var touchPlus = model.transform.Find("TouchPlus_" + hand);
            Assert.That(touchPlus, Is.Not.Null, "Touch Plus model under Grip Model");
            Assert.That(touchPlus.localScale, Is.EqualTo(Vector3.one), "Touch Plus model not flipped (#358)");
            var universal = visual.Find("UniversalController");
            Assert.That(universal, Is.Not.Null, "UniversalController under Controller Visual");
            Assert.That(universal.gameObject.activeSelf, Is.False,
                "UniversalController hidden (#358)");
        }
    }
}
