using System.IO;
using JewelryShop.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelryShop.Tests
{
    /// <summary>The cheat sheet page (ADR-0028) matches the Shortcut Config.</summary>
    [TestFixture]
    public sealed class ShortcutCheatSheetTests
    {
        [Test]
        public void CommittedPage_MatchesTheAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                XriShortcutRepoint.ShortcutsPath);
            var page = File.ReadAllText(Path.GetFullPath(
                Path.Combine(Application.dataPath, ShortcutCheatSheet.PagePath)));
            Assert.That(page.Replace("\r\n", "\n"), Is.EqualTo(ShortcutCheatSheet.Build(asset)),
                "Run JewelryShop > Write Shortcut Cheat Sheet and commit SHORTCUTS.md.");
        }

        [Test]
        public void Build_SmallAsset_FollowsTheRules()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                var map = asset.AddActionMap("Pad");
                var move = map.AddAction("Move");
                move.AddCompositeBinding("2DVector")
                    .With("up", "<Keyboard>/w", "Keyboard&Mouse")
                    .With("down", "<Keyboard>/s", "Keyboard&Mouse");
                var fire = map.AddAction("A|B");
                fire.AddBinding("<Mouse>/leftButton");           // no group: by device
                fire.AddBinding("<XRController>{RightHand}/primaryButton");
                fire.AddBinding("<Keyboard>/space", groups: "Keyboard&Mouse;XR");
                map.AddAction("Idle").AddBinding("");

                var page = ShortcutCheatSheet.Build(asset);

                StringAssert.Contains("## Pad", page);
                StringAssert.Contains("| Move | 2DVector (W, S) | - |", page);
                StringAssert.Contains("| A\\|B | Left Button [Mouse]<br>Space [Keyboard] | " +
                    "primaryButton [RightHand XR Controller]<br>Space [Keyboard] |", page);
                StringAssert.Contains("| Idle | - | (unbound) |", page);
                StringAssert.Contains("Write Shortcut Cheat Sheet", page);
                StringAssert.DoesNotContain("\r", page);
            }
            finally { Object.DestroyImmediate(asset); }
        }
    }
}
