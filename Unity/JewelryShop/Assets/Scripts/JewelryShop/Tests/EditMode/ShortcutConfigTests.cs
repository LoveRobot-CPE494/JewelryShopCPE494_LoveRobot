using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using JewelryShop.ShortcutConfig;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelryShop.Tests
{
    /// <summary>Guards the Shortcut Config (ADR-0028): every key lives in one asset.</summary>
    [TestFixture]
    public sealed class ShortcutConfigTests
    {
        // shortcut: GemModelKeyRotator migrates in #276, MG400Teleop in #277; #279 empties
        // this list.
        private static readonly string[] s_notMigrated =
        {
            "Storefront/GemModelKeyRotator.cs",
            "Teleop/MG400Teleop.cs",
        };

        // Strings and comments are blanked first so text about a key is not a read of one.
        // shortcut: an interpolated string's {holes} are blanked too, and `using` aliases of
        // Keyboard/Mouse are not followed; upgrade when someone needs either.
        private static readonly Regex s_blanked = new Regex(
            @"@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])'|//[^\n]*|/\*.*?\*/",
            RegexOptions.Singleline);
        private static readonly Regex s_directRead = new Regex(
            @"\b(Keyboard|Mouse|Gamepad|Pointer|Touchscreen)\.current\b|\bInput\.Get(Key|Mouse)|" +
            @"InputSystem\.Key\b");
        // The Key enum, found only where InputSystem is imported: GemKey properties and
        // ExpressionKey are also called Key.
        private static readonly Regex s_keyEnum = new Regex(@"(?<![\w.])Key\.|\(Key\)");

        private Shortcuts _shortcuts;

        [SetUp] public void SetUp() => _shortcuts = new Shortcuts();
        // Dispose() calls Destroy, which edit mode forbids.
        [TearDown] public void TearDown() => Object.DestroyImmediate(_shortcuts.asset);

        [TestCase("Move", "<Keyboard>/w,<Keyboard>/s,<Keyboard>/a,<Keyboard>/d")]
        [TestCase("Run", "<Keyboard>/leftShift,<Keyboard>/rightShift")]
        [TestCase("Jump", "<Keyboard>/space")]
        [TestCase("Gesture1", "<Keyboard>/1")]
        [TestCase("Gesture2", "<Keyboard>/2")]
        [TestCase("Gesture3", "<Keyboard>/3")]
        [TestCase("Gesture4", "<Keyboard>/4")]
        [TestCase("Gesture5", "<Keyboard>/5")]
        [TestCase("Gesture6", "<Keyboard>/6")]
        [TestCase("IdleLock", "<Keyboard>/7")]
        [TestCase("LookAt", "<Keyboard>/8")]
        [TestCase("Focus", "<Keyboard>/f")]
        [TestCase("ResetLook", "<Keyboard>/r")]
        [TestCase("ClickWalkToggle", "<Keyboard>/m")]
        [TestCase("CameraCut", "<Keyboard>/v")]
        [TestCase("MicToggle", "<Keyboard>/t")]
        [TestCase("LookHold", "<Mouse>/rightButton")]
        [TestCase("Look", "<Mouse>/delta")]
        [TestCase("Click", "<Mouse>/leftButton")]
        [TestCase("Point", "<Mouse>/position")]
        public void StaffAction_Bindings_AreUnchanged(string action, string expected)
        {
            var paths = _shortcuts.Staff.Get().FindAction(action, true).bindings
                .Where(b => !b.isComposite).Select(b => b.path);
            Assert.That(paths, Is.EquivalentTo(expected.Split(',')));
        }

        // Keyboard layouts (Thai) change the display name; the hint must stay English.
        [TestCase("MicToggle", "T")]
        [TestCase("Focus", "F")]
        public void EnglishKeyName_IsTheBindingPathKey(string action, string expected)
        {
            Assert.That(_shortcuts.Staff.Get().FindAction(action, true).EnglishKeyName(),
                Is.EqualTo(expected));
        }

        [Test]
        public void Staff_Map_HasNoOtherActions()
        {
            Assert.That(_shortcuts.Staff.Get().actions.Count, Is.EqualTo(20));
        }

        [Test]
        public void Asset_HasKeyboardMouseAndXrSchemes()
        {
            Assert.That(_shortcuts.asset.controlSchemes.Select(s => s.name),
                Is.EquivalentTo(new[] { "Keyboard&Mouse", "XR" }));
        }

        [Test]
        public void EveryMapAndScheme_HasNoSharedBinding()
        {
            foreach (var map in _shortcuts.asset.actionMaps)
            foreach (var scheme in _shortcuts.asset.controlSchemes)
            {
                var seen = new Dictionary<string, string>();
                // A binding with no group counts toward every scheme.
                foreach (var b in map.bindings.Where(b => !b.isComposite &&
                    (b.groups == "" || b.groups.Split(';').Contains(scheme.bindingGroup))))
                {
                    if (seen.TryGetValue(b.effectivePath, out var other) && other != b.action)
                        Assert.Fail($"{map.name}/{scheme.name}: {b.effectivePath} is bound to " +
                            $"both {other} and {b.action}.");
                    seen[b.effectivePath] = b.action;
                }
            }
        }

        [Test]
        public void RuntimeCode_DoesNotReadTheKeyboardOrMouseDirectly()
        {
            var offenders = RuntimeScripts().Where(f => !s_notMigrated.Any(f.EndsWith))
                .Where(f => ReadsInputDirectly(File.ReadAllText(f)));
            Assert.That(offenders, Is.Empty,
                "Read input through the Shortcut Config (ADR-0028), not directly.");
        }

        [Test]
        public void NotMigratedFiles_AreStillCaughtByTheGuard()
        {
            // Fails when a ticket migrates a file: remove its row from the allowlist then.
            foreach (var file in s_notMigrated)
            {
                var path = RuntimeScripts().SingleOrDefault(f => f.EndsWith(file));
                Assert.That(path, Is.Not.Null, file);
                Assert.That(ReadsInputDirectly(File.ReadAllText(path)), Is.True, file);
            }
        }

        [TestCase("var k = Keyboard.current;", true)]
        [TestCase("var p = Gamepad.current;", true)]
        [TestCase("if (Input.GetKeyDown(KeyCode.A)) {}", true)]
        [TestCase("var s = \"a\"; if (UnityEngine.InputSystem.Key.G == k) {}", true)]
        [TestCase("// Keyboard.current is forbidden", false)]
        [TestCase("var x = 1; /* Mouse.current */", false)]
        [TestCase("var s = \"Keyboard.current\";", false)]
        [TestCase("Debug.Log(Mouse.current); // trailing", true)]
        [TestCase("using UnityEngine.InputSystem; var k = Key.Digit1;", true)]
        [TestCase("using UnityEngine.InputSystem; var k = (Key)3;", true)]
        [TestCase("var t = \"Cut: \" + Key.Cut + shown.Key.Color + ExpressionKey.Happy;", false)]
        [TestCase("var t = (Key)3;", false)]
        public void ReadsInputDirectly_Source_IsClassified(string source, bool expected)
        {
            Assert.That(ReadsInputDirectly(source), Is.EqualTo(expected));
        }

        private static string[] RuntimeScripts()
        {
            return Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs",
                    SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/'))
                .Where(f => !f.Contains("/Tests/") && !f.Contains("/Editor/"))
                .ToArray();
        }

        private static bool ReadsInputDirectly(string source)
        {
            var code = s_blanked.Replace(source, " ");
            return s_directRead.IsMatch(code) ||
                (code.Contains("using UnityEngine.InputSystem;") && s_keyEnum.IsMatch(code));
        }
    }
}
