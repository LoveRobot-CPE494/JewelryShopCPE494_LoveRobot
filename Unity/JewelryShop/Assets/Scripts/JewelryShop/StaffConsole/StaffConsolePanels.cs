using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.UI;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Hides and shows the Staff Console panels with keys (spec 022): the rule lives in
    /// <see cref="ConsolePanelVisibility"/>, this applies it. Hidden panels stay active, so the
    /// scripts that find their texts keep updating them; they only turn transparent and stop
    /// blocking clicks. A panel left unwired is skipped with a warning.
    /// </summary>
    public sealed class StaffConsolePanels : MonoBehaviour
    {
        [Header("Panels (each needs a CanvasGroup)")]
        [SerializeField] private CanvasGroup _header;
        [SerializeField] private CanvasGroup _orderPanel;
        [SerializeField] private CanvasGroup _operatorPanel;
        [SerializeField] private CanvasGroup _callPanel;
        [SerializeField] private CanvasGroup _previewCaption;
        [Header("Texts")]
        [Tooltip("Shown while every Console Panel is hidden; never blocks clicks.")]
        [SerializeField] private Text _tabHint;
        [Tooltip("Lists the Z, X, C and Tab keys on the Operator Panel.")]
        [SerializeField] private Text _operatorPanelKeyList;
        [SerializeField] private Text _jumpAndSitKeys;
        [SerializeField] private Text _cameraKeys;
        [Header("State sources")]
        [Tooltip("Staff Link (Host): the Header shows on its own while it is lost.")]
        [SerializeField] private StaffLinkBehaviour _link;
        [Tooltip("Staff Call: the Call Panel shows on its own while Incoming.")]
        [SerializeField] private StaffCallBehaviour _call;

        private readonly ConsolePanelVisibility _visibility = new ConsolePanelVisibility();
        private Shortcuts _shortcuts;
        private bool _wasLinkConnected;
        private bool _wasIncoming;
        private bool _isHeaderBlocking, _isOrderBlocking, _isOperatorBlocking;
        private bool _isCallBlocking, _isCaptionBlocking;

        private void Awake()
        {
            _shortcuts = new Shortcuts();
            Warn(_header, "Header");
            Warn(_orderPanel, "Order Panel");
            Warn(_operatorPanel, "Operator Panel");
            Warn(_callPanel, "Call Panel");
            Warn(_previewCaption, "Preview Caption");
            Warn(_tabHint, "Tab hint");
            Warn(_operatorPanelKeyList, "Operator Panel key list");
            Warn(_jumpAndSitKeys, "Jump and Sit hint");
            Warn(_cameraKeys, "Camera hint");
            Warn(_link, "Staff Link");
            Warn(_call, "Staff Call");
            _isHeaderBlocking = Blocks(_header);
            _isOrderBlocking = Blocks(_orderPanel);
            _isOperatorBlocking = Blocks(_operatorPanel);
            _isCallBlocking = Blocks(_callPanel);
            _isCaptionBlocking = Blocks(_previewCaption);
            var staff = _shortcuts.Staff;
            if (_tabHint != null)
            {
                _tabHint.raycastTarget = false;
                _tabHint.text = ConsolePanelVisibility.TabHintText(
                    staff.ConsolePanelsToggle.EnglishKeyName());
            }
            if (_operatorPanelKeyList != null)
                _operatorPanelKeyList.text = ConsolePanelVisibility.KeyListText(
                    staff.OrderPanelToggle.EnglishKeyName(), staff.HeaderToggle.EnglishKeyName(),
                    staff.OperatorPanelToggle.EnglishKeyName(),
                    staff.ConsolePanelsToggle.EnglishKeyName());
            // ADR-0028: show the configured keys, even on a non-English keyboard layout.
            if (_jumpAndSitKeys != null)
                _jumpAndSitKeys.text = $"{staff.Jump.EnglishKeyName()}  Jump   ·   " +
                    $"{staff.Sit.EnglishKeyName()} — Sit on Rest Seat";
            if (_cameraKeys != null)
                _cameraKeys.text = $"{staff.LookHold.EnglishKeyName()} (hold)  Look\n" +
                    $"{staff.CameraCut.EnglishKeyName()}  Camera view   ·   " +
                    $"{staff.ResetLook.EnglishKeyName()} — Reset look";
        }

        private void OnEnable()
        {
            var staff = _shortcuts.Staff;
            staff.OrderPanelToggle.Enable();
            staff.HeaderToggle.Enable();
            staff.OperatorPanelToggle.Enable();
            staff.ConsolePanelsToggle.Enable();
            Apply();
        }

        private void OnDisable()
        {
            var staff = _shortcuts.Staff;
            staff.OrderPanelToggle.Disable();
            staff.HeaderToggle.Disable();
            staff.OperatorPanelToggle.Disable();
            staff.ConsolePanelsToggle.Disable();
        }

        private void OnDestroy() => _shortcuts.Dispose();

        private void Update()
        {
            var staff = _shortcuts.Staff;
            var isChanged = false;
            if (staff.OrderPanelToggle.WasPressedThisFrame())
            {
                _visibility.ToggleOrderPanel();
                isChanged = true;
            }
            if (staff.HeaderToggle.WasPressedThisFrame())
            {
                _visibility.ToggleHeader();
                isChanged = true;
            }
            if (staff.OperatorPanelToggle.WasPressedThisFrame())
            {
                _visibility.ToggleOperatorPanel();
                isChanged = true;
            }
            if (staff.ConsolePanelsToggle.WasPressedThisFrame())
            {
                _visibility.ToggleAll();
                isChanged = true;
            }
            var isLinkConnected = _link != null && _link.Facade != null
                && _link.Facade.IsConnected;
            var isIncoming = _call != null && _call.Session != null
                && _call.Session.State == StaffCallState.Incoming;
            if (isLinkConnected != _wasLinkConnected || isIncoming != _wasIncoming)
                isChanged = true;
            _wasLinkConnected = isLinkConnected;
            _wasIncoming = isIncoming;
            _visibility.SetLinkConnected(isLinkConnected);
            _visibility.SetIncoming(isIncoming);
            if (isChanged) Apply();
        }

        private void Apply()
        {
            SetVisible(_header, _visibility.IsHeaderVisible, _isHeaderBlocking);
            SetVisible(_orderPanel, _visibility.IsOrderPanelVisible, _isOrderBlocking);
            SetVisible(_operatorPanel, _visibility.IsOperatorPanelVisible, _isOperatorBlocking);
            SetVisible(_callPanel, _visibility.IsCallPanelVisible, _isCallBlocking);
            SetVisible(_previewCaption, _visibility.IsPreviewCaptionVisible, _isCaptionBlocking);
            if (_tabHint != null) _tabHint.enabled = _visibility.IsTabHintVisible;
        }

        // A shown panel blocks clicks only if it did in the scene (a caption stays click-through).
        private static void SetVisible(CanvasGroup group, bool isVisible, bool wasBlocking)
        {
            if (group == null) return;
            group.alpha = isVisible ? 1f : 0f;
            group.interactable = isVisible;
            group.blocksRaycasts = isVisible && wasBlocking;
        }

        private static bool Blocks(CanvasGroup group) => group != null && group.blocksRaycasts;

        private void Warn(Object field, string name)
        {
            if (field == null)
                Debug.LogWarning($"StaffConsolePanels: {name} not wired; skipped.", this);
        }
    }
}
