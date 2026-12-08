using System.Linq;
using JewelryShop.Networking;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace JewelryShop.Tests
{
    // One music player per scene: two pick different random tracks and play over each other,
    // one in each ear when one is 3D. The Staff Console keeps its own and turns off the
    // Storefront Map's.
    [TestFixture]
    public class SingleMusicPerSceneTests
    {
        [TestCase("Assets/Scenes/Storefront.unity")]
        [TestCase("Assets/Scenes/StaffConsole.unity")]
        public void Scene_HasExactlyOneActiveMusicPlayer(string path)
        {
            var open = SceneManager.GetSceneByPath(path);
            var wasOpen = open.isLoaded; // the Editor may have it open: leave it so
            var scene = wasOpen ? open : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var active = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MusicBehaviour>(true))
                    .Where(music => music.gameObject.activeInHierarchy && music.enabled)
                    .Select(music => music.name).ToList();

                Assert.That(active, Has.Count.EqualTo(1), string.Join(", ", active));
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
