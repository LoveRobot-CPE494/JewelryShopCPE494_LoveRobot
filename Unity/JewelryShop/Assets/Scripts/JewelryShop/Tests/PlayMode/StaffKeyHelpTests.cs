using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.StaffConsole;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace JewelryShop.Tests
{
    // The hint, panel and list are built in memory; keys go into a fake keyboard.
    [TestFixture]
    public class StaffKeyHelpTests
    {
        private GameObject _root;
        private Keyboard _keyboard;
        private Text _hint, _list;
        private GameObject _panel;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("KeyHelpTestRoot");
            // The runner may be unfocused while it feeds the simulated keyboard.
            var settings = InputSystem.settings;
            _originalBackgroundBehavior = settings.backgroundBehavior;
            _originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onAfterUpdate += _keyboard.MakeCurrent;
            _hint = Label("Hint", _root);
            _panel = new GameObject("Panel");
            _panel.transform.SetParent(_root.transform);
            _list = Label("List", _panel);
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.onAfterUpdate -= _keyboard.MakeCurrent;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _originalBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _originalEditorInputBehavior;
            Object.DestroyImmediate(_root);
        }

        [UnityTest]
        public IEnumerator Update_TogglePressedTwice_ShowsThenHidesThePanelAndTheHintStays()
        {
            Start();
            Assert.That(_hint.text, Is.EqualTo("H: Keys"));
            Assert.That(_hint.raycastTarget, Is.False, "the hint never blocks clicks");
            Assert.That(_panel.activeSelf, Is.False, "starts hidden");

            yield return Tap(Key.H);
            Assert.That(_panel.activeSelf, Is.True);
            Assert.That(_hint.enabled && _hint.gameObject.activeInHierarchy, Is.True);

            yield return Tap(Key.H);
            Assert.That(_panel.activeSelf, Is.False);
            Assert.That(_hint.enabled && _hint.gameObject.activeInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator Awake_StaffMap_FillsTheListFromItsBindings()
        {
            Start();
            yield return null;
            StringAssert.StartsWith("<b>WASD</b>   Walk\n", _list.text);
            StringAssert.Contains("<b>H</b>   Show or hide this key list", _list.text);
            StringAssert.Contains("<b>MOUSE RIGHT BUTTON</b>   Hold to look around", _list.text);
        }

        [UnityTest]
        public IEnumerator Awake_PartsUnwired_WarnOnceAndNothingThrows()
        {
            _hint = null;
            _list = null;
            Object.DestroyImmediate(_panel);
            _panel = null;
            LogAssert.Expect(LogType.Warning, new Regex("Hint not wired; skipped"));
            LogAssert.Expect(LogType.Warning, new Regex("List not wired; skipped"));
            LogAssert.Expect(LogType.Warning, new Regex("Panel not wired; skipped"));
            Start();
            yield return Tap(Key.H);
            LogAssert.NoUnexpectedReceived();
        }

        private void Start()
        {
            var go = new GameObject("Staff Key Help");
            go.transform.SetParent(_root.transform);
            go.SetActive(false);
            var component = go.AddComponent<StaffKeyHelp>();
            SetField(component, "_hint", _hint);
            SetField(component, "_panel", _panel);
            SetField(component, "_list", _list);
            go.SetActive(true);
        }

        private static Text Label(string name, GameObject parent)
        {
            var text = new GameObject(name).AddComponent<Text>();
            text.transform.SetParent(parent.transform);
            return text;
        }

        // Queued without InputSystem.Update so the next frame's own update sees a fresh press.
        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType()
                .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);
    }
}
