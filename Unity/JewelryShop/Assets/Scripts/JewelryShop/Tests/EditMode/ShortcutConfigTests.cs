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
        // Clashes the XRI samples already had, copied unchanged (#278): XRI shares one control
        // between alternative actions and its own components enable only the one in use. The
        // empty path is XRI's unbound gaze placeholder.
        private static readonly HashSet<string> s_copiedXriClashes = new HashSet<string>
        {
            "XRI Head|<XRHMD>/centerEyePosition",
            "XRI Head|<XRHMD>/centerEyeRotation",
            "XRI Head|",
            "XRI Head|<XRHMD>/trackingState",
            "XRI Head|<XRHMD>/isTracked",
            "XRI Left Interaction|<MetaAimHand>{LeftHand}/indexPressed",
            "XRI Left Interaction|<KHRSimpleController>{LeftHand}/select",
            "XRI Left Interaction|<XRHandDevice>{LeftHand}/pinchTouched",
            "XRI Left Interaction|<MetaAimHand>{LeftHand}/pinchStrengthIndex",
            "XRI Left Interaction|<XRHandDevice>{LeftHand}/pinchValue",
            "XRI Left Interaction|<XRController>{LeftHand}/{TriggerButton}",
            "XRI Left Interaction|<XRController>{LeftHand}/{Trigger}",
            "XRI Left Interaction|<XRController>{LeftHand}/{Primary2DAxis}",
            "XRI Left Locomotion|<XRController>{LeftHand}/{Primary2DAxis}",
            "XRI Left Locomotion|<XRController>{LeftHand}/{GripButton}",
            "XRI Right Interaction|<MetaAimHand>{RightHand}/indexPressed",
            "XRI Right Interaction|<KHRSimpleController>{RightHand}/select",
            "XRI Right Interaction|<AndroidMouseInteraction>/click",
            "XRI Right Interaction|<XRHandDevice>{RightHand}/pinchTouched",
            "XRI Right Interaction|<MetaAimHand>{RightHand}/pinchStrengthIndex",
            "XRI Right Interaction|<XRHandDevice>{RightHand}/pinchValue",
            "XRI Right Interaction|<XRController>{RightHand}/{TriggerButton}",
            "XRI Right Interaction|<XRController>{RightHand}/{Trigger}",
            "XRI Right Interaction|<XRController>{RightHand}/{Primary2DAxis}",
            "XRI Right Locomotion|<XRController>{RightHand}/{Primary2DAxis}",
            "XRI Right Locomotion|<XRController>{RightHand}/{GripButton}",
            "Touchscreen Gestures|<TouchscreenGestureInputController>/tapStartPosition",
            "Touchscreen Gestures|<Mouse>/press",
            "Touchscreen Gestures|<Mouse>/position",
            "Android Mouse Interaction|<AndroidMouseInteraction>/click",
            "Controller|<Keyboard>/i",
            "Controller|<Keyboard>/k",
            "Controller|<Keyboard>/j",
            "Controller|<Keyboard>/l",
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
        [TestCase("ObjectLook", "<Keyboard>/e")]
        [TestCase("ResetLook", "<Keyboard>/r")]
        [TestCase("ClickWalkToggle", "<Keyboard>/m")]
        [TestCase("CameraCut", "<Keyboard>/v")]
        [TestCase("CameraZoom", "<Mouse>/scroll")]
        [TestCase("MicToggle", "<Keyboard>/t")]
        [TestCase("LookHold", "<Mouse>/rightButton")]
        [TestCase("Look", "<Mouse>/delta")]
        [TestCase("Click", "<Mouse>/leftButton")]
        [TestCase("Point", "<Mouse>/position")]
        [TestCase("OrderPanelToggle", "<Keyboard>/z")]
        [TestCase("HeaderToggle", "<Keyboard>/x")]
        [TestCase("OperatorPanelToggle", "<Keyboard>/c")]
        [TestCase("ConsolePanelsToggle", "<Keyboard>/tab")]
        [TestCase("ReturnCard", "<Keyboard>/g")]
        [TestCase("Certificate", "<Keyboard>/y")]
        [TestCase("Menu", "<Keyboard>/escape")]
        public void StaffAction_Bindings_AreUnchanged(string action, string expected)
        {
            var paths = _shortcuts.Staff.Get().FindAction(action, true).bindings
                .Where(b => !b.isComposite).Select(b => b.path);
            Assert.That(paths, Is.EquivalentTo(expected.Split(',')));
        }

        [TestCase("Storefront", "GemDetails", "<Keyboard>/f|Keyboard&Mouse")]
        [TestCase("Storefront", "RollHold", "<Keyboard>/leftAlt|Keyboard&Mouse")]
        [TestCase("Storefront", "Roll", "<Mouse>/delta|Keyboard&Mouse")]
        [TestCase("Storefront", "RollScroll", "<Mouse>/scroll|Keyboard&Mouse")]
        [TestCase("Storefront", "Warp", "<XRController>{LeftHand}/{Primary2DAxisClick}|XR")]
        [TestCase("Storefront", "NewTurn", "<XRController>{LeftHand}/secondaryButton|XR")]
        [TestCase("Storefront", "DevReturnCard", "<Keyboard>/u|Keyboard&Mouse")]
        [TestCase("Storefront", "DevCertificate", "<Keyboard>/o|Keyboard&Mouse")]
        [TestCase("Teleop", "Grip",
            "<Keyboard>/g|Keyboard&Mouse,<XRController>{RightHand}/{GripButton}|XR")]
        [TestCase("Teleop", "Trigger",
            "<Keyboard>/t|Keyboard&Mouse,<XRController>{RightHand}/{TriggerButton}|XR")]
        [TestCase("Teleop", "Home", "<Keyboard>/h|Keyboard&Mouse")]
        [TestCase("Teleop", "Engage",
            "<Keyboard>/e|Keyboard&Mouse,<XRController>{RightHand}/primaryButton|XR")]
        [TestCase("Teleop", "Stop",
            "<Keyboard>/space|Keyboard&Mouse,<XRController>{RightHand}/secondaryButton|XR")]
        [TestCase("Teleop", "UpDown", "<Keyboard>/f|Keyboard&Mouse,<Keyboard>/r|Keyboard&Mouse")]
        [TestCase("Teleop", "StickNudge", "<XRController>{RightHand}/{Primary2DAxis}|XR")]
        [TestCase("Teleop", "Position", "<XRController>{RightHand}/devicePosition|XR")]
        [TestCase("Storefront", "HandMenuToggle",
            "<Keyboard>/b|Keyboard&Mouse,<XRController>{RightHand}/{Primary2DAxisClick}|XR")]
        [TestCase("Storefront", "HandMenuStick",
            "<Keyboard>/numpad8|Keyboard&Mouse,<Keyboard>/numpad2|Keyboard&Mouse," +
            "<Keyboard>/numpad4|Keyboard&Mouse,<Keyboard>/numpad6|Keyboard&Mouse," +
            "<XRController>{RightHand}/{Primary2DAxis}|XR")]
        [TestCase("Teleop", "HandMenuToggle",
            "<Keyboard>/b|Keyboard&Mouse,<XRController>{RightHand}/{Primary2DAxisClick}|XR")]
        [TestCase("Teleop", "LeftHandMenuToggle",
            "<Keyboard>/v|Keyboard&Mouse,<XRController>{LeftHand}/{Primary2DAxisClick}|XR")]
        [TestCase("Teleop", "LeftHandMenuStick",
            "<Keyboard>/numpad8|Keyboard&Mouse,<Keyboard>/numpad2|Keyboard&Mouse," +
            "<Keyboard>/numpad4|Keyboard&Mouse,<Keyboard>/numpad6|Keyboard&Mouse," +
            "<XRController>{LeftHand}/{Primary2DAxis}|XR")]
        [TestCase("Controller Model", "Left Grip Position",
            "<XRController>{LeftHand}/devicePosition|XR")]
        [TestCase("Controller Model", "Left Grip Rotation",
            "<XRController>{LeftHand}/deviceRotation|XR")]
        [TestCase("Controller Model", "Right Grip Position",
            "<XRController>{RightHand}/devicePosition|XR")]
        [TestCase("Controller Model", "Right Grip Rotation",
            "<XRController>{RightHand}/deviceRotation|XR")]
        [TestCase("Controller Model", "Left Tracking State",
            "<XRController>{LeftHand}/trackingState|XR")]
        [TestCase("Controller Model", "Right Tracking State",
            "<XRController>{RightHand}/trackingState|XR")]
        public void SceneAction_Bindings_AreUnchanged(string map, string action, string expected)
        {
            var paths = _shortcuts.asset.FindActionMap(map, true).FindAction(action, true).bindings
                .Where(b => !b.isComposite).Select(b => $"{b.path}|{b.groups}");
            Assert.That(paths, Is.EquivalentTo(expected.Split(',')));
        }

        [Test]
        public void NewTurn_LeftY_NeedsATwoSecondHold()
        {
            var binding = _shortcuts.Storefront.NewTurn.bindings.Single();
            Assert.That(binding.interactions, Is.EqualTo("Hold(duration=2)"));
        }

        [TestCase("Storefront", 10)]
        [TestCase("Teleop", 11)]
        [TestCase("Controller Model", 6)]
        public void SceneMap_HasNoOtherActions(string map, int count)
        {
            Assert.That(_shortcuts.asset.FindActionMap(map, true).actions.Count, Is.EqualTo(count));
        }

        // ADR-0028 (amended 2026-12-05): the Quest Controller grabs with the Trigger and activates
        // with the Grip; UI Press stays on the Trigger. Other devices keep the sample's bindings.
        [TestCase("Select", "TriggerButton")]
        [TestCase("Select Value", "Trigger")]
        [TestCase("Activate", "GripButton")]
        [TestCase("Activate Value", "Grip")]
        [TestCase("UI Press", "TriggerButton")]
        [TestCase("UI Press Value", "Trigger")]
        public void XriInteraction_QuestControllerButton_IsSwapped(string action, string control)
        {
            foreach (var side in new[] { "Left", "Right" })
            {
                var paths = _shortcuts.asset.FindActionMap($"XRI {side} Interaction", true)
                    .FindAction(action, true).bindings
                    .Select(binding => binding.path)
                    .Where(path => path.StartsWith("<XRController>"));
                var expected = $"<XRController>{{{side}Hand}}/{{{control}}}";
                Assert.That(paths, Is.EqualTo(new[] { expected }), $"{side} {action}");
            }
        }

        [TestCase("Starter Assets/XRI Default Input Actions")]
        [TestCase("XR Interaction Simulator/XR Interaction Controller Controls")]
        [TestCase("XR Interaction Simulator/XR Interaction Hand Controls")]
        [TestCase("XR Interaction Simulator/XR Interaction Simulator Controls")]
        public void CopiedXriMaps_MatchTheSample(string sample)
        {
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                $"Assets/Samples/XR Interaction Toolkit/3.6.1/{sample}.inputactions");
            Assert.That(source, Is.Not.Null);
            foreach (var map in source.actionMaps)
            {
                var copy = _shortcuts.asset.FindActionMap(map.name, true);
                Assert.That(copy.actions.Select(Describe), Is.EqualTo(map.actions.Select(Describe)));
                Assert.That(copy.bindings.Select(Describe),
                    Is.EqualTo(map.bindings.Select(b => Describe(SwapGrabButton(b)))));
            }
        }

        // The one deliberate change to the copied maps (ADR-0028, amended 2026-12-05): Select and
        // Activate trade the Quest Controller's Grip and Trigger, so the Trigger grabs.
        private static readonly Dictionary<string, string> s_grabSwap =
            new Dictionary<string, string>
        {
            ["Select|{GripButton}"] = "{TriggerButton}",
            ["Select Value|{Grip}"] = "{Trigger}",
            ["Activate|{TriggerButton}"] = "{GripButton}",
            ["Activate Value|{Trigger}"] = "{Grip}",
        };

        private static InputBinding SwapGrabButton(InputBinding binding)
        {
            var path = binding.path;
            var slash = path?.LastIndexOf('/') ?? -1;
            if (slash < 0 || !path.StartsWith("<XRController>")) return binding;
            var key = $"{binding.action}|{path.Substring(slash + 1)}";
            if (s_grabSwap.TryGetValue(key, out var control))
                binding.path = path.Substring(0, slash + 1) + control;
            return binding;
        }

        private static string Describe(InputAction a) =>
            $"{a.name}|{a.type}|{a.expectedControlType}|{a.processors}|{a.interactions}" +
            $"|{a.wantsInitialStateCheck}";

        private static string Describe(InputBinding b) =>
            $"{b.name}|{b.path}|{b.interactions}|{b.processors}|{b.groups}|{b.action}" +
            $"|{b.isComposite}|{b.isPartOfComposite}";

        // Keyboard layouts (Thai) change the display name; the hint must stay English.
        [TestCase("MicToggle", "T")]
        [TestCase("Focus", "F")]
        [TestCase("FaceCustomer", "9")]
        public void EnglishKeyName_IsTheBindingPathKey(string action, string expected)
        {
            Assert.That(_shortcuts.Staff.Get().FindAction(action, true).EnglishKeyName(),
                Is.EqualTo(expected));
        }

        [Test]
        public void Staff_Map_HasNoOtherActions()
        {
            Assert.That(_shortcuts.Staff.Get().actions.Count, Is.EqualTo(30));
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
                    (string.IsNullOrEmpty(b.groups) || b.groups.Split(';').Contains(scheme.bindingGroup))))
                {
                    var path = b.effectivePath ?? "";
                    if (seen.TryGetValue(path, out var other) && other != b.action &&
                        !s_copiedXriClashes.Contains($"{map.name}|{path}"))
                        Assert.Fail($"{map.name}/{scheme.name}: {path} is bound to " +
                            $"both {other} and {b.action}.");
                    seen[path] = b.action;
                }
            }
        }

        [Test]
        public void RuntimeCode_DoesNotReadTheKeyboardOrMouseDirectly()
        {
            var offenders = RuntimeScripts()
                .Where(f => ReadsInputDirectly(File.ReadAllText(f)));
            Assert.That(offenders, Is.Empty,
                "Read input through the Shortcut Config (ADR-0028), not directly.");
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
