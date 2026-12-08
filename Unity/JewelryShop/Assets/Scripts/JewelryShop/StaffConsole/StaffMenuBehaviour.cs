using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// The Staff Console's in-game menu (spec 041): a top-right button and Escape open it, and
    /// while it is up the Staff input is suspended but the Staff Link and Call Panel keep running.
    /// The whole UI is built here at runtime; the rules live in <see cref="StaffMenuState"/>.
    /// </summary>
    public sealed class StaffMenuBehaviour : MonoBehaviour
    {
        private const float ScreenWidthPixels = 640f;

        [Tooltip("Staff Link (Host); the exit dialog shuts it down before the app closes.")]
        [SerializeField] private StaffLinkBehaviour _link;
        [Tooltip("Staff Call; the exit dialog reads its state and ends an active call.")]
        [SerializeField] private StaffCallBehaviour _call;
        [Tooltip("Optional: gives the default music volume before this PC saved its own.")]
        [SerializeField] private MusicConfig _musicConfig;

        private readonly StaffMenuState _state = new StaffMenuState();
        private readonly StaffExitSequence _exit = new StaffExitSequence();
        private bool _isQuitConfirmed;
        // The menu's own copy: StaffShortcuts.SetBlocked never touches it, so Escape keeps working.
        private Shortcuts _shortcuts;
        private Canvas _canvas;
        private Button _menuButton;
        private Text _menuButtonLabel;
        private GameObject _mainScreen;
        private GameObject _shortcutsScreenRoot;
        private StaffShortcutsScreen _shortcutsScreen;
        private GameObject _settingsScreenRoot;
        private StaffSettingsScreen _settingsScreen;
        private readonly StaffKeyCapture _capture = new StaffKeyCapture();
        private StaffShortcutsScreen.RowTarget _target;
        private GameObject _dialogRoot;
        private Text _dialogTitle;
        private Text _dialogBody;
        private Button _dialogCancel;
        private Button _dialogConfirm;
        private (StaffMenuScreen Screen, StaffMenuDialog Dialog, bool IsCapturing) _shown;

        private void Awake()
        {
            if (_link == null)
                Debug.LogWarning("StaffMenuBehaviour: Staff Link not wired; Exit cannot shut it "
                    + "down.", this);
            if (_call == null)
                Debug.LogWarning("StaffMenuBehaviour: Staff Call not wired; Exit cannot end a "
                    + "call.", this);
            _shortcuts = StaffShortcuts.Create(isBlockable: false);
            StaffDisplaySettings.ApplySaved();
            BuildUi();
            Refresh();
        }

        private void OnEnable()
        {
            _shortcuts.Staff.Menu.Enable();
            StaffShortcuts.Changed += OnShortcutsChanged;
            MusicStore.Changed += OnMusicChanged;
#if !UNITY_EDITOR
            // The window's X and Alt+F4; the Editor's Stop must not be held back by a dialog.
            Application.wantsToQuit += OnWantsToQuit;
#endif
        }

        private void OnDisable()
        {
            StaffShortcuts.Changed -= OnShortcutsChanged;
            MusicStore.Changed -= OnMusicChanged;
#if !UNITY_EDITOR
            Application.wantsToQuit -= OnWantsToQuit;
#endif
            MusicStore.Flush(); // a slider drag only writes to memory
            _capture.Cancel();
            _shortcuts.Staff.Menu.Disable();
            _state.CloseMenu();
            StaffShortcuts.SetBlocked(false);
        }

        private void OnDestroy()
        {
            _capture.Cancel();
            _shortcuts.Dispose();
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        private void Update()
        {
            if (_exit.IsRunning) TickExit();
            else if (_shortcuts.Staff.Menu.WasPressedThisFrame()) _state.PressEscape();
            StaffShortcuts.SetBlocked(_state.IsInputBlocked);
            if (!_state.IsCapturingKey && _capture.IsListening) _capture.Cancel();
            if (_state.Dialog == StaffMenuDialog.Exit && !_exit.IsRunning) ShowExitText();
            var now = (_state.Screen, _state.Dialog, _state.IsCapturingKey);
            if (now != _shown) Refresh();
        }

        private void BuildUi()
        {
            var canvasObject = new GameObject("Staff Menu Canvas", typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var menuButtonBox = StaffMenuUi.Box(canvasObject.transform, "Menu Button",
                StaffMenuUi.ButtonColor, new Vector2(150f, 44f), Vector2.one,
                new Vector2(-12f, -12f));
            menuButtonBox.pivot = Vector2.one;
            _menuButton = menuButtonBox.gameObject.AddComponent<Button>();
            _menuButton.targetGraphic = menuButtonBox.GetComponent<Image>();
            _menuButton.onClick.AddListener(_state.OpenMenu);
            _menuButtonLabel = StaffMenuUi.Label(menuButtonBox, "", 20, TextAnchor.MiddleCenter);
            var labelRect = _menuButtonLabel.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;

            _mainScreen = BuildScreen(canvasObject.transform, "Menu", "Main Screen");
            var stack = _mainScreen.transform;
            StaffMenuUi.Button(stack, "Shortcuts", () => _state.Show(StaffMenuScreen.Shortcuts));
            StaffMenuUi.Button(stack, "Settings", () => _state.Show(StaffMenuScreen.Settings));
            StaffMenuUi.Button(stack, "Exit", _state.RequestExit);
            StaffMenuUi.Button(stack, "Close Menu", _state.CloseMenu);

            _shortcutsScreenRoot = BuildScreen(canvasObject.transform, "Shortcuts",
                "Shortcuts Screen");
            _shortcutsScreen = new StaffShortcutsScreen(_shortcutsScreenRoot.transform,
                _shortcuts, BeginChange, _state.RequestResetShortcuts,
                () => _state.Show(StaffMenuScreen.Main));

            _settingsScreenRoot = BuildScreen(canvasObject.transform, "Settings",
                "Settings Screen");
            _settingsScreen = new StaffSettingsScreen(_settingsScreenRoot.transform,
                MusicConfig.SettingsOrDefaults(_musicConfig, this).DefaultVolume,
                () => _state.Show(StaffMenuScreen.Main));

            BuildDialog(canvasObject.transform);
        }

        // One dialog serves every confirmation: dimmed, centered, in front of every screen.
        private void BuildDialog(Transform canvas)
        {
            var dim = StaffMenuUi.Stretched(canvas, "Dialog");
            _dialogRoot = dim.gameObject;
            dim.gameObject.AddComponent<Image>().color = StaffMenuUi.DimColor;
            var box = StaffMenuUi.Box(dim, "Dialog Box", StaffMenuUi.PanelColor,
                new Vector2(ScreenWidthPixels, 0f), new Vector2(0.5f, 0.5f), Vector2.zero);
            StaffMenuUi.Stack(box, 24, 14);
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            _dialogTitle = StaffMenuUi.Label(box, "", 30, TextAnchor.MiddleCenter, 44f);
            _dialogBody = StaffMenuUi.Label(box, "", 22, TextAnchor.MiddleCenter, 90f);
            _dialogCancel = StaffMenuUi.Button(box, "Cancel", _state.DismissDialog);
            _dialogConfirm = StaffMenuUi.Button(box, "Confirm", ConfirmDialog);
            _dialogRoot.SetActive(false);
        }

        private void ConfirmDialog()
        {
            var dialog = _state.Dialog;
            _state.DismissDialog();
            if (dialog == StaffMenuDialog.ResetShortcuts)
            {
                StaffShortcuts.ResetAll();
                _shortcutsScreen.SetMessage("All shortcuts are back to their defaults.", false);
            }
            else if (dialog == StaffMenuDialog.Exit)
            {
                BeginExit();
            }
        }

        private StaffCallState CallState => _call != null && _call.Session != null
            ? _call.Session.State : StaffCallState.Idle;

        // The title-bar X and Alt+F4 land here: hold the quit back and ask first.
        private bool OnWantsToQuit()
        {
            if (_isQuitConfirmed) return true;
            _state.RequestExit();
            return false;
        }

        private void ShowExitText()
        {
            var text = StaffExitDialogText.For(CallState);
            _dialogTitle.text = text.Title;
            _dialogBody.text = text.Body;
            StaffMenuUi.SetText(_dialogConfirm, text.ConfirmLabel);
        }

        // Confirmed: end a Serving call, shut the Staff Link down, then close (ADR-0022).
        private void BeginExit()
        {
            _state.RequestExit(); // the dialog stays up, showing the progress
            _dialogBody.text = "Closing the Staff Console...";
            _dialogCancel.interactable = false;
            _dialogConfirm.interactable = false;
            _exit.Begin(StaffExitDialogText.EndsCall(CallState));
        }

        private void TickExit()
        {
            var isLinkShutDown = _link == null || _link.IsShutDown;
            switch (_exit.Tick(Time.unscaledDeltaTime, isLinkShutDown))
            {
                case StaffExitStep.HangUp:
                    if (_call != null) _call.HangUp();
                    break;
                case StaffExitStep.ShutDownLink:
                    if (_link != null) _link.ShutDown();
                    break;
                case StaffExitStep.Quit:
                    Quit();
                    break;
            }
        }

        private void Quit()
        {
            _isQuitConfirmed = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        private void BeginChange(StaffShortcutsScreen.RowTarget target)
        {
            _target = target;
            Listen();
        }

        private void Listen()
        {
            EventSystem.current?.SetSelectedGameObject(null); // Space must not click a button
            _state.BeginKeyCapture();
            if (!_state.IsCapturingKey) return;
            _shortcutsScreen.SetMessage(
                $"Press the new key for {_target.Label}. Escape cancels.", false);
            _capture.Start(_target.Action, _target.BindingIndex, OnKeyPressed);
        }

        private void OnKeyPressed(string path)
        {
            if (path == null) return;
            var verdict = ShortcutRebindRules.Evaluate(path, _target.CurrentPath,
                _shortcutsScreen.Entries(), ShortcutKeyName.EnglishKeyName);
            switch (verdict.Outcome)
            {
                case RebindOutcome.Accepted:
                    StaffShortcuts.Rebind(_target.Id, path);
                    _state.EndKeyCapture();
                    _shortcutsScreen.SetMessage($"{_target.Label} is now "
                        + ShortcutKeyName.EnglishKeyName(path) + ".", false);
                    break;
                case RebindOutcome.Unchanged:
                    _state.EndKeyCapture();
                    _shortcutsScreen.SetMessage($"{_target.Label} keeps its key.", false);
                    break;
                default:
                    _shortcutsScreen.SetMessage(verdict.Message, true);
                    _capture.Start(_target.Action, _target.BindingIndex, OnKeyPressed);
                    break;
            }
        }

        private void OnMusicChanged() => _settingsScreen.Refresh();

        private void OnShortcutsChanged()
        {
            _shortcutsScreen.Refresh();
            _menuButtonLabel.text = MenuButtonText();
        }

        private string MenuButtonText() => $"Menu ({_shortcuts.Staff.Menu.EnglishKeyName()})";

        // A centered panel with a title; a stack of its contents follows the title.
        private GameObject BuildScreen(Transform canvas, string title, string name)
        {
            var panel = StaffMenuUi.Box(canvas, name, StaffMenuUi.PanelColor,
                new Vector2(ScreenWidthPixels, 0f), new Vector2(0.5f, 0.5f), Vector2.zero);
            StaffMenuUi.Stack(panel, 20, 10);
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            StaffMenuUi.Label(panel, title, 32, TextAnchor.MiddleCenter, 48f);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        private void Refresh()
        {
            _shown = (_state.Screen, _state.Dialog, _state.IsCapturingKey);
            _menuButtonLabel.text = MenuButtonText();
            _mainScreen.SetActive(_state.Screen == StaffMenuScreen.Main);
            _shortcutsScreenRoot.SetActive(_state.Screen == StaffMenuScreen.Shortcuts);
            var isSettings = _state.Screen == StaffMenuScreen.Settings;
            if (_settingsScreenRoot.activeSelf && !isSettings) MusicStore.Flush();
            _settingsScreenRoot.SetActive(isSettings);
            if (isSettings) _settingsScreen.Refresh();
            _shortcutsScreen.SetInteractable(!_state.IsCapturingKey);
            if (_state.Screen != StaffMenuScreen.Shortcuts) _shortcutsScreen.SetMessage("", false);
            ShowDialog();
        }

        private void ShowDialog()
        {
            var isShown = _state.Dialog != StaffMenuDialog.None;
            var wasShown = _dialogRoot.activeSelf;
            _dialogRoot.SetActive(isShown);
            if (!isShown) return;
            if (_state.Dialog == StaffMenuDialog.ResetShortcuts)
            {
                _dialogTitle.text = "Reset all shortcuts?";
                _dialogBody.text = "Every Staff key goes back to its default.";
                StaffMenuUi.SetText(_dialogConfirm, "Reset All");
            }
            else if (!_exit.IsRunning)
            {
                ShowExitText();
            }
            // Cancel takes the focus, so a stray Enter or Space never confirms.
            if (!wasShown) EventSystem.current?.SetSelectedGameObject(_dialogCancel.gameObject);
        }
    }
}
