using System.Linq;
using NUnit.Framework;
using JewelryShop.Storefront;
using UnityEditor;
using UnityEditor.SceneManagement;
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
    }
}
