using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace JewelryShop.Tests
{
    // #116: a scene save must not drop the Staff Door or Cheryll's Room Point (existence only).
    [TestFixture]
    public class StaffConsoleSceneSmokeTests
    {
        const string ScenePath = "Assets/Scenes/StaffConsole.unity";

        [TestCase("Staff Door")]
        [TestCase("Cheryll Room Point")]
        public void StaffConsole_HasRequiredObject(string name)
        {
            var open = SceneManager.GetSceneByPath(ScenePath);
            var wasOpen = open.isLoaded; // the Editor may have it open: leave it so
            var scene = wasOpen ? open : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Assert.That(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.Transform>(true))
                    .Any(t => t.name == name), Is.True, $"missing required object: {name}");
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
