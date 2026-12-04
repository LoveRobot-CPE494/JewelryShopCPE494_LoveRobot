using System.Linq;
using NUnit.Framework;
using JewelryShop.Storefront;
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
            var touchPlus = model.transform.Find("TouchPlus_" + hand);
            Assert.That(touchPlus, Is.Not.Null, "Touch Plus model under Grip Model");
            // The imported mesh is a mirror image of the real Controller (seen on Quest 3S).
            Assert.That(touchPlus.localScale, Is.EqualTo(new Vector3(-1f, 1f, 1f)),
                "Touch Plus model flipped on X (#358)");
            var universal = model.transform.parent.Find("UniversalController");
            Assert.That(universal, Is.Not.Null, "UniversalController under Controller Visual");
            Assert.That(universal.gameObject.activeSelf, Is.False,
                "UniversalController hidden (#358)");
        }
    }
}
