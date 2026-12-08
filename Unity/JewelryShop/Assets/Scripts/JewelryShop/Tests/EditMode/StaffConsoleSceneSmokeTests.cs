using System.Linq;
using NUnit.Framework;
using JewelryShop.Networking;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JewelryShop.Tests
{
    // #116, #512: a scene save must not drop the Serving Spot, Cheryll's Room Point or the
    // Storefront zone (existence only).
    [TestFixture]
    public class StaffConsoleSceneSmokeTests
    {
        const string ScenePath = "Assets/Scenes/StaffConsole.unity";

        [TestCase("Serving Spot")]
        [TestCase("Cheryll Room Point")]
        public void StaffConsole_HasRequiredObject(string name)
        {
            Assert.That(HasInScene<Transform>(t => t.name == name), Is.True,
                $"missing required object: {name}");
        }

        [Test]
        public void StaffConsole_HasStorefrontZone()
        {
            Assert.That(HasInScene<StorefrontZone>(_ => true), Is.True,
                "missing required component: StorefrontZone");
        }

        private static bool HasInScene<T>(System.Func<T, bool> match) where T : Component
        {
            var open = SceneManager.GetSceneByPath(ScenePath);
            var wasOpen = open.isLoaded; // the Editor may have it open: leave it so
            var scene = wasOpen
                ? open
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                return scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<T>(true)).Any(match);
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
