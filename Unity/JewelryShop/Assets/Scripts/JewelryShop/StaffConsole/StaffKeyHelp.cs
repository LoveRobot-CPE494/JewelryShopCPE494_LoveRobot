using System.Linq;
using JewelryShop.Core;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// The Staff Console key help: a corner hint names the toggle key, and the toggle shows or
    /// hides a panel listing every Staff key. The list is read from the Shortcut Config
    /// (ADR-0028) at start, so a rebinding shows with no edit; the labels live in
    /// <see cref="KeyHelp"/>. Starts hidden; an unwired part is skipped with a warning.
    /// </summary>
    public sealed class StaffKeyHelp : MonoBehaviour
    {
        private const string KeyboardMouse = "Keyboard&Mouse";

        [Tooltip("Always visible, such as \"H: Keys\"; never blocks clicks.")]
        [SerializeField] private Text _hint;
        [Tooltip("The panel root (background and list); inactive while hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("The key list inside the panel.")]
        [SerializeField] private Text _list;

        private Shortcuts _shortcuts;

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            var staff = _shortcuts.Staff;
            if (_hint == null) Warn("Hint");
            else
            {
                _hint.raycastTarget = false;
                _hint.text = KeyHelp.HintText(staff.KeyHelpToggle.EnglishKeyName());
            }
            if (_list == null) Warn("List");
            else
            {
                _list.raycastTarget = false;
                _list.text = KeyHelp.Text(KeyHelp.Rows(staff.Get().actions
                    .Select(a => (a.name, a.EnglishKeyNames(KeyboardMouse)))));
            }
            if (_panel == null) Warn("Panel");
            else _panel.SetActive(false);
        }

        private void OnEnable() => _shortcuts.Staff.KeyHelpToggle.Enable();

        private void OnDisable() => _shortcuts.Staff.KeyHelpToggle.Disable();

        private void OnDestroy() => _shortcuts.Dispose();

        private void Update()
        {
            if (_panel != null && _shortcuts.Staff.KeyHelpToggle.WasPressedThisFrame())
                _panel.SetActive(!_panel.activeSelf);
        }

        private void Warn(string name) =>
            Debug.LogWarning($"StaffKeyHelp: {name} not wired; skipped.", this);
    }
}
