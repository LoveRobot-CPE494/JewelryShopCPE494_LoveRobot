using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Teleop
{
    /// <summary>
    /// The Teleop HUD view (ADR-0026, #239): it only renders a <see cref="TeleopHudState"/> and the
    /// HUD Notices that <see cref="MG400Teleop"/> hands it. Helmet layout: top left mode,
    /// robot mode and error, link and Stop latch;
    /// top right Engage, Scale and pump; lower centre Notices; the centre stays clear. The root follows the head with a smooth lag. Cyan/white, amber for
    /// warnings, red for errors. Unwired parts are skipped with one warning.
    /// </summary>
    public sealed class TeleopHudPanel : MonoBehaviour
    {
        internal static readonly Color s_cyan = new Color(0.35f, 0.9f, 1f);
        private static readonly Color s_white = new Color(0.95f, 0.98f, 1f);
        private static readonly Color s_amber = new Color(1f, 0.75f, 0.2f);
        private static readonly Color s_red = new Color(1f, 0.3f, 0.3f);

        [Header("Follow")]
        [Tooltip("The head (XR camera). Empty = Camera.main. This object is moved to follow it, so "
            + "put the panels under it as children, in front of the head.")]
        [SerializeField] private Transform _head;
        [Tooltip("How fast the HUD catches up with the head (per second); lower = more lag.")]
        [SerializeField, Range(1f, 20f)] private float _followRate = 6f;

        [Header("Top left")]
        [SerializeField] private TMP_Text _modeText;
        [SerializeField] private TMP_Text _robotText;
        [SerializeField] private TMP_Text _linkText;
        [SerializeField] private TMP_Text _stopText;

        [Header("Top right")]
        [SerializeField] private TMP_Text _engageText;
        [SerializeField] private TMP_Text _scaleText;
        [SerializeField] private TMP_Text _pumpText;

        [Header("Lower centre")]
        [Tooltip("Up to three HUD Notices, oldest first; each fades on its own. Also the Thai "
            + "hint line (below, optional).")]
        [SerializeField] private TMP_Text[] _noticeTexts;
        [SerializeField] private TMP_Text _hintText;

        [Header("HUD Boot")]
        [Tooltip("Black panel attached to the camera, in front of the near plane and over all "
            + "else; faded by this view (no passthrough API needed). Empty = no black.")]
        [SerializeField] private CanvasGroup _bootBlack;
        [Tooltip("Parent of every HUD panel: flickers on at boot. Empty = no flicker.")]
        [SerializeField] private CanvasGroup _frames;
        [Tooltip("The pre-flight list: link, robot mode and pump with a tick or a cross.")]
        [SerializeField] private TMP_Text _bootText;

        [Tooltip("Thai text uses this (Assets/Fonts/NotoSansThai SDF.asset). Empty = each text "
            + "keeps its own font.")]
        [SerializeField] private TMP_FontAsset _thaiFont;

        private bool _hasSnapped;
        private bool _hasWarned;

        private void Awake()
        {
            if (_thaiFont == null) return;
            foreach (var text in new[] { _hintText, _modeText, _stopText, _bootText })
                if (text != null) text.font = _thaiFont;
            if (_noticeTexts != null)
                foreach (var text in _noticeTexts) if (text != null) text.font = _thaiFont;
        }

        private void Start()
        {
            if (_modeText == null || _robotText == null || _linkText == null || _stopText == null
                || _engageText == null || _scaleText == null || _pumpText == null
                || _noticeTexts == null || _noticeTexts.Length == 0 || _hintText == null)
                Warn("some HUD texts are not wired; those parts are not drawn.");
            if (_frames == null || _bootBlack == null || _bootText == null)
                Warn("HUD Boot parts (frames, black panel, check list) not all wired; the boot "
                    + "shows without them.");
        }

        private void LateUpdate()
        {
            if (_head == null && Camera.main != null) _head = Camera.main.transform;
            if (_head == null) return;
            var k = _hasSnapped ? 1f - Mathf.Exp(-_followRate * Time.unscaledDeltaTime) : 1f;
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, _head.position, k),
                Quaternion.Slerp(transform.rotation, _head.rotation, k));
            _hasSnapped = true;
        }

        /// <summary>Draws this frame: the state and the Notices showing now.</summary>
        public void Render(TeleopHudState state, IReadOnlyList<HudNotice> notices)
        {
            var bootSeconds = state.IsBooting ? state.BootElapsedSeconds : double.MaxValue;
            if (_bootBlack != null)
                _bootBlack.alpha = state.IsBooting ? HudBootLook.BlackAlpha(bootSeconds) : 0f;
            if (_frames != null)
                _frames.alpha = state.IsBooting ? HudBootLook.FrameAlpha(bootSeconds) : 1f;
            Set(_bootText, state.IsBooting ? BootList(state, bootSeconds) : "", s_cyan);

            Set(_modeText, "MODE " + (state.Mode == AppMode.Ar ? "AR" : "GAME"), s_cyan);
            Set(_robotText, state.ErrorId != 0 ? "ROBOT " + state.RobotMode.ToUpperInvariant()
                + "  ERR " + state.ErrorId : "ROBOT " + state.RobotMode.ToUpperInvariant(),
                state.ErrorId != 0 || state.RobotMode == "error" ? s_red
                : state.RobotMode == "enabled" ? s_cyan : s_amber);
            // Not alive is amber and wrapped in brackets, so it differs by shape as well as colour.
            Set(_linkText, state.LinkAlive ? "LINK  OK" : "[ LINK  NOT ALIVE ]",
                state.LinkAlive ? s_cyan : s_amber);
            Set(_stopText, state.StopLatched ? "STOP LATCHED" : "", s_red);

            Set(_engageText, state.IsEngaged ? "ENGAGED" : "NOT ENGAGED",
                state.IsEngaged ? s_cyan : s_white);
            Set(_scaleText, "SCALE " + state.Scale.ToString("0.##") + "x", s_cyan);
            Set(_pumpText, "PUMP " + (state.Pump == PumpMode.Suck ? "SUCKING"
                : state.Pump == PumpMode.Blow ? "BLOWING" : "HOLDING"),
                state.Pump == PumpMode.Blow ? s_amber : s_cyan);
            Set(_hintText, state.Hint ?? "", s_white);

            if (_noticeTexts == null) return;
            for (var i = 0; i < _noticeTexts.Length; i++)
            {
                if (i >= notices.Count) { Set(_noticeTexts[i], "", s_white); continue; }
                var notice = notices[i];
                var color = notice.Kind == HudNoticeKind.Error ? s_red
                    : notice.Kind == HudNoticeKind.Warning ? s_amber : s_cyan;
                color.a = notice.Alpha;
                Set(_noticeTexts[i], notice.Text, color);
            }
        }

        private static string BootList(TeleopHudState s, double t) =>
            Check("LINK", s.IsBootLinkOk, 0, t) + "\n" + Check("ROBOT MODE", s.IsBootModeOk, 1, t)
            + "\n" + Check("PUMP", s.IsBootPumpOk, 2, t);

        // ASCII ticks and crosses: no dependence on a font having the glyphs.
        private static string Check(string label, bool ok, int index, double seconds) =>
            HudBootLook.IsTickRevealed(index, seconds) ? label + "  " + (ok ? "[ OK ]" : "[ X ]")
                : label + "  [ .. ]";

        private static void Set(TMP_Text text, string value, Color color)
        {
            if (text == null) return;
            if (text.text != value) text.text = value;
            text.color = color;
        }

        private void Warn(string message)
        {
            if (_hasWarned) return;
            _hasWarned = true;
            Debug.LogWarning("[TeleopHud] " + message, this);
        }
    }
}
