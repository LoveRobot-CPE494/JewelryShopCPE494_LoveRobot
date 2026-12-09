using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.StaffConsole;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace JewelryShop.Tests
{
    // Panels are plain CanvasGroups built in memory; keys go into a fake keyboard. The Staff Link
    // and Staff Call are left unwired, so each test expects their two warnings.
    [TestFixture]
    public class StaffConsolePanelsTests
    {
        private GameObject _root;
        private Keyboard _keyboard;
        private CanvasGroup _header, _orderPanel, _operatorPanel, _callPanel, _caption;
        private Text _tabHint, _keyList, _jumpAndSitKeys, _cameraKeys;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("PanelsTestRoot");
            // The runner may be unfocused while it feeds the simulated keyboard.
            var settings = InputSystem.settings;
            _originalBackgroundBehavior = settings.backgroundBehavior;
            _originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onAfterUpdate += _keyboard.MakeCurrent;
            _header = Group("Header");
            _orderPanel = Group("Order Panel");
            _operatorPanel = Group("Operator Panel");
            _callPanel = Group("Call Panel");
            _caption = Group("Preview Caption");
            _tabHint = Label("Tab hint");
            _keyList = Label("Key list");
            _jumpAndSitKeys = Label("Jump and Sit keys");
            _cameraKeys = Label("Camera keys");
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
        public IEnumerator Key_HidesItsPanelWithoutDeactivatingItAndShowsItAgain()
        {
            Start();
            yield return Tap(Key.Z);

            Assert.That(_orderPanel.alpha, Is.EqualTo(0f));
            Assert.That(_orderPanel.interactable, Is.False);
            Assert.That(_orderPanel.gameObject.activeInHierarchy, Is.True);
            Assert.That(_header.alpha, Is.EqualTo(1f), "other panels stay");

            yield return Tap(Key.Z);
            Assert.That(_orderPanel.alpha, Is.EqualTo(1f));
            Assert.That(_orderPanel.interactable, Is.True);
        }

        [UnityTest]
        public IEnumerator HiddenPanel_StopsBlockingRaycastsAndBlocksAgainWhenShown()
        {
            _header.blocksRaycasts = true;
            Start();
            yield return Tap(Key.X);
            Assert.That(_header.blocksRaycasts, Is.False);

            yield return Tap(Key.X);
            Assert.That(_header.blocksRaycasts, Is.True);
        }

        [UnityTest]
        public IEnumerator ShownPanel_ThatDidNotBlockInTheScene_StillDoesNotBlock()
        {
            _caption.blocksRaycasts = false;
            Start();
            yield return Tap(Key.Z, Key.X, Key.C);
            yield return Tap(Key.Tab);
            yield return Tap(Key.Tab);
            Assert.That(_caption.blocksRaycasts, Is.False);
        }

        [UnityTest]
        public IEnumerator AllConsolePanelsHidden_ShowsTheTabHintOnItsBindingAndHidesTheCaption()
        {
            Start();
            Assert.That(_tabHint.text, Is.EqualTo(ConsolePanelVisibility.TabHintText("TAB")));
            Assert.That(_keyList.text, Is.EqualTo(
                ConsolePanelVisibility.KeyListText("Z", "X", "C", "TAB")));
            Assert.That(_tabHint.raycastTarget, Is.False, "the hint never blocks clicks");
            Assert.That(_tabHint.enabled, Is.False);
            Assert.That(_caption.alpha, Is.EqualTo(1f));

            yield return Tap(Key.Z);
            yield return Tap(Key.X);
            yield return Tap(Key.C);

            Assert.That(_tabHint.enabled, Is.True);
            Assert.That(_caption.alpha, Is.EqualTo(0f));
            Assert.That(_callPanel.alpha, Is.EqualTo(1f), "Z, X and C leave the Call Panel");
        }

        [UnityTest]
        public IEnumerator Tab_HidesEverythingThenShowsEverything()
        {
            Start();
            yield return Tap(Key.Tab);
            Assert.That(_callPanel.alpha, Is.EqualTo(0f));
            Assert.That(_header.alpha, Is.EqualTo(0f));

            yield return Tap(Key.Tab);
            Assert.That(_callPanel.alpha, Is.EqualTo(1f));
            Assert.That(_header.alpha, Is.EqualTo(1f));
        }

        [Test]
        public void OperatorPanel_ShowsSitWithMovementAndResetLookWithCamera()
        {
            Start();

            Assert.That(_jumpAndSitKeys.text, Does.Contain("B — Sit on Rest Seat"));
            Assert.That(_cameraKeys.text, Does.Contain("R — Reset look"));
        }

        [UnityTest]
        public IEnumerator UnwiredPanel_IsSkippedWithAWarningAndTheOthersWork()
        {
            _header = null;
            Start(isHeaderWired: false);
            yield return Tap(Key.X);
            yield return Tap(Key.Z);

            Assert.That(_orderPanel.alpha, Is.EqualTo(0f));
        }

        private void Start(bool isHeaderWired = true)
        {
            var panels = new GameObject("Staff Console Panels");
            panels.transform.SetParent(_root.transform);
            panels.SetActive(false);
            var component = panels.AddComponent<StaffConsolePanels>();
            if (isHeaderWired) SetField(component, "_header", _header);
            SetField(component, "_orderPanel", _orderPanel);
            SetField(component, "_operatorPanel", _operatorPanel);
            SetField(component, "_callPanel", _callPanel);
            SetField(component, "_previewCaption", _caption);
            SetField(component, "_tabHint", _tabHint);
            SetField(component, "_operatorPanelKeyList", _keyList);
            SetField(component, "_jumpAndSitKeys", _jumpAndSitKeys);
            SetField(component, "_cameraKeys", _cameraKeys);
            if (!isHeaderWired) ExpectWarning("Header");
            ExpectWarning("Staff Link");
            ExpectWarning("Staff Call");
            panels.SetActive(true);
        }

        private static void ExpectWarning(string name) =>
            LogAssert.Expect(LogType.Warning, new Regex($"{name} not wired; skipped"));

        private CanvasGroup Group(string name)
        {
            var group = new GameObject(name).AddComponent<CanvasGroup>();
            group.transform.SetParent(_root.transform);
            return group;
        }

        private Text Label(string name)
        {
            var text = new GameObject(name).AddComponent<Text>();
            text.transform.SetParent(_root.transform);
            return text;
        }

        // Queued without InputSystem.Update so the next frame's own update sees a fresh press.
        private IEnumerator Tap(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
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
