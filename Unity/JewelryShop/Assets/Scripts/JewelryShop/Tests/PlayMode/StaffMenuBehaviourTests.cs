using System.Collections;
using System.Text.RegularExpressions;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using JewelryShop.StaffConsole;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace JewelryShop.Tests
{
    // Keys go into a fake keyboard. The Staff Link and Staff Call are left unwired, so each test
    // expects their two warnings.
    [TestFixture]
    public sealed class StaffMenuBehaviourTests
    {
        private GameObject _root;
        private GameObject _eventSystem;
        private Keyboard _keyboard;
        private Shortcuts _staff;
        private string _originalPrefsKey;
        private string _originalDisplayKey, _originalMusicVolumeKey, _originalMusicMutedKey;
        private string _originalMusicOnKey;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;

        [SetUp]
        public void SetUp()
        {
            _originalPrefsKey = StaffShortcuts.PrefsKey;
            StaffShortcuts.PrefsKey = "JewelryShop.Test.StaffMenuOverrides";
            PlayerPrefs.DeleteKey(StaffShortcuts.PrefsKey);
            _originalDisplayKey = StaffDisplaySettings.PrefsKey;
            StaffDisplaySettings.PrefsKey = "JewelryShop.Test.StaffDisplay";
            _originalMusicOnKey = MusicStore.OnKey;
            _originalMusicMutedKey = MusicStore.MutedKey;
            _originalMusicVolumeKey = MusicStore.VolumeKey;
            MusicStore.OnKey = "JewelryShop.Test.Music.On";
            MusicStore.MutedKey = "JewelryShop.Test.Music.Muted";
            MusicStore.VolumeKey = "JewelryShop.Test.Music.Volume";
            foreach (var key in new[] { StaffDisplaySettings.PrefsKey, MusicStore.OnKey,
                MusicStore.MutedKey, MusicStore.VolumeKey }) PlayerPrefs.DeleteKey(key);
            StaffShortcuts.ResetRuntimeState();
            var settings = InputSystem.settings;
            _originalBackgroundBehavior = settings.backgroundBehavior;
            _originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onAfterUpdate += _keyboard.MakeCurrent;
            _eventSystem = new GameObject("TestEventSystem", typeof(EventSystem));
            _root = new GameObject("MenuTestRoot");
            _staff = StaffShortcuts.Create();
            _staff.Staff.Enable();
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link not wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Staff Call not wired"));
            _root.AddComponent<StaffMenuBehaviour>();
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.onAfterUpdate -= _keyboard.MakeCurrent;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _originalBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _originalEditorInputBehavior;
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_eventSystem);
            _staff.Staff.Disable();
            _staff.Dispose();
            StaffShortcuts.ResetRuntimeState();
            PlayerPrefs.DeleteKey(StaffShortcuts.PrefsKey);
            StaffShortcuts.PrefsKey = _originalPrefsKey;
            foreach (var key in new[] { StaffDisplaySettings.PrefsKey, MusicStore.OnKey,
                MusicStore.MutedKey, MusicStore.VolumeKey }) PlayerPrefs.DeleteKey(key);
            StaffDisplaySettings.PrefsKey = _originalDisplayKey;
            MusicStore.OnKey = _originalMusicOnKey;
            MusicStore.MutedKey = _originalMusicMutedKey;
            MusicStore.VolumeKey = _originalMusicVolumeKey;
        }

        [UnityTest]
        public IEnumerator Escape_OpensTheMenuAndBlocksTheStaffKeys()
        {
            Assert.That(MainScreen().activeSelf, Is.False);

            yield return Tap(Key.Escape);

            Assert.That(MainScreen().activeSelf, Is.True);
            yield return Tap(Key.Z);
            Assert.That(_staff.Staff.OrderPanelToggle.WasPressedThisFrame(), Is.False);
            Assert.That(_staff.Staff.OrderPanelToggle.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Escape_AgainClosesTheMenuAndTheStaffKeysWorkAgain()
        {
            yield return Tap(Key.Escape);
            yield return Tap(Key.Escape);

            Assert.That(MainScreen().activeSelf, Is.False);
            Assert.That(_staff.Staff.OrderPanelToggle.enabled, Is.True);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Z));
            yield return null;
            Assert.That(_staff.Staff.OrderPanelToggle.WasPressedThisFrame(), Is.True);
        }

        [UnityTest]
        public IEnumerator MenuButton_OpensTheMenu()
        {
            var button = _root.GetComponentInChildren<Button>(true);
            button.onClick.Invoke();
            yield return null;

            Assert.That(MainScreen().activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator Shortcuts_ListsTheEffectiveKeysAndMouseInputs()
        {
            yield return OpenShortcuts();

            Assert.That(KeyTextOf("Move forward"), Is.EqualTo("W"));
            Assert.That(KeyTextOf("Microphone"), Is.EqualTo("T"));
            Assert.That(KeyTextOf("Look Around (hold)"), Does.StartWith("Mouse"));
            Assert.That(ChangeButtonOf("Look Around (hold)"), Is.Null);
        }

        [UnityTest]
        public IEnumerator Change_ThenAnUnusedKey_RebindsEveryConsumerAndTheList()
        {
            yield return OpenShortcuts();

            ChangeButtonOf("Microphone").onClick.Invoke();
            yield return Tap(Key.Q);
            yield return Settle();

            Assert.That(_staff.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("Q"));
            Assert.That(KeyTextOf("Microphone"), Is.EqualTo("Q"));
            Assert.That(StaffShortcuts.HasOverrides, Is.True);
        }

        [UnityTest]
        public IEnumerator Change_ThenAKeyInUse_NamesTheConflictKeepsTheKeyAndKeepsListening()
        {
            yield return OpenShortcuts();
            ChangeButtonOf("Microphone").onClick.Invoke();

            yield return Tap(Key.W);
            yield return Settle();

            Assert.That(MessageText(), Does.Contain("already used by Move forward"));
            Assert.That(_staff.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("T"));
            yield return Tap(Key.Q);
            yield return Settle();
            Assert.That(_staff.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("Q"));
        }

        [UnityTest]
        public IEnumerator Escape_WhileChanging_KeepsTheOldKeyAndTheShortcutsScreen()
        {
            yield return OpenShortcuts();
            ChangeButtonOf("Microphone").onClick.Invoke();

            yield return Tap(Key.Escape);
            yield return Tap(Key.Q);

            Assert.That(_staff.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("T"));
            Assert.That(FindInactive("Shortcuts Screen").activeSelf, Is.True);
            Assert.That(StaffShortcuts.HasOverrides, Is.False);
        }

        [UnityTest]
        public IEnumerator Reset_AsksFirstThenRestoresTheShippedKeys()
        {
            yield return OpenShortcuts();
            ChangeButtonOf("Microphone").onClick.Invoke();
            yield return Tap(Key.Q);
            yield return Settle();

            FindInactive("Reset All to Defaults").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(FindInactive("Dialog").activeSelf, Is.True);
            FindInactive("Cancel").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(_staff.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("Q"));

            FindInactive("Reset All to Defaults").GetComponent<Button>().onClick.Invoke();
            yield return null;
            FindInactive("Confirm").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(_staff.Staff.MicToggle.EnglishKeyName(), Is.EqualTo("T"));
            Assert.That(KeyTextOf("Microphone"), Is.EqualTo("T"));
            Assert.That(StaffShortcuts.HasOverrides, Is.False);
        }

        [UnityTest]
        public IEnumerator Settings_Mute_SharesTheMusicStoreAndLeavesMusicOnAlone()
        {
            MusicStore.SetOn(false);
            yield return OpenSettings();

            FindInactive("Mute").GetComponent<Button>().onClick.Invoke();
            yield return null;

            Assert.That(MusicStore.IsMuted, Is.True);
            Assert.That(MusicStore.IsOn, Is.False, "the shop-wide switch is the Operator Panel's");
            Assert.That(FindInactive("Unmute"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Settings_VolumeSlider_WritesAndFollowsTheSharedVolume()
        {
            yield return OpenSettings();
            var slider = FindInactive("Settings Screen").GetComponentInChildren<Slider>(true);

            slider.value = 0.7f;
            Assert.That(MusicStore.Volume(0.2f), Is.EqualTo(0.7f).Within(0.001f));

            MusicStore.SetVolume(0.3f); // the Operator Panel's slider moved it
            Assert.That(slider.value, Is.EqualTo(0.3f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator Settings_FreshProfile_KeepsTheStartupDisplayAndSavesAChoice()
        {
            Assert.That(PlayerPrefs.HasKey(StaffDisplaySettings.PrefsKey), Is.False);
            yield return OpenSettings();
            Assert.That(PlayerPrefs.HasKey(StaffDisplaySettings.PrefsKey), Is.False);

            FindInactive("Windowed").GetComponent<Button>().onClick.Invoke();
            Assert.That(PlayerPrefs.GetString(StaffDisplaySettings.PrefsKey), Is.EqualTo("Windowed"));

            FindInactive("Borderless Fullscreen").GetComponent<Button>().onClick.Invoke();
            Assert.That(PlayerPrefs.GetString(StaffDisplaySettings.PrefsKey),
                Is.EqualTo("BorderlessFullscreen"));
        }

        [UnityTest]
        public IEnumerator Exit_FromTheMenu_OpensTheDialogWithCancelFocusedAndEscapeDismissesIt()
        {
            yield return Tap(Key.Escape);
            FindInactive("Exit").GetComponent<Button>().onClick.Invoke();
            yield return null;

            Assert.That(FindInactive("Dialog").activeSelf, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(FindInactive("Cancel")));
            Assert.That(DialogText(), Does.Contain("Staff Link will be closed"));
            Assert.That(_staff.Staff.OrderPanelToggle.enabled, Is.False, "input stays blocked");

            yield return Tap(Key.Escape);

            Assert.That(FindInactive("Dialog").activeSelf, Is.False);
            Assert.That(FindInactive("Main Screen").activeSelf, Is.True, "the menu is still up");
        }

        [UnityTest]
        public IEnumerator Exit_Cancel_KeepsTheConsoleRunning()
        {
            yield return Tap(Key.Escape);
            FindInactive("Exit").GetComponent<Button>().onClick.Invoke();
            yield return null;

            FindInactive("Cancel").GetComponent<Button>().onClick.Invoke();
            yield return null;

            Assert.That(FindInactive("Dialog").activeSelf, Is.False);
            Assert.That(FindInactive("Main Screen").activeSelf, Is.True);
        }

        private static string DialogText()
        {
            var texts = FindInactive("Dialog").GetComponentsInChildren<Text>(true);
            return string.Join(" | ", System.Array.ConvertAll(texts, t => t.text));
        }

        private IEnumerator OpenSettings()
        {
            yield return Tap(Key.Escape);
            FindInactive("Settings").GetComponent<Button>().onClick.Invoke();
            yield return null;
        }

        private IEnumerator OpenShortcuts()
        {
            yield return Tap(Key.Escape);
            FindInactive("Shortcuts").GetComponent<Button>().onClick.Invoke();
            yield return null;
        }

        private static string KeyTextOf(string row) =>
            FindInactive(row).GetComponentsInChildren<Text>()[1].text;

        private static Button ChangeButtonOf(string row) =>
            FindInactive(row).GetComponentInChildren<Button>();

        private static string MessageText()
        {
            var screen = FindInactive("Shortcuts Screen");
            var texts = screen.GetComponentsInChildren<Text>(true);
            return string.Join(" | ", System.Array.ConvertAll(texts, t => t.text));
        }

        // The key capture waits 50 ms for a better match before it settles.
        private static WaitForSecondsRealtime Settle() => new WaitForSecondsRealtime(0.3f);

        private static GameObject MainScreen() => GameObject.Find("Main Screen")
            ?? FindInactive("Main Screen");

        private static GameObject FindInactive(string name)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
            return null;
        }

        private IEnumerator Tap(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }
    }
}
