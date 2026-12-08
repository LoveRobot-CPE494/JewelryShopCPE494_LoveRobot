using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JewelryShop.Core
{
    /// <summary>
    /// The slots of the left Hand Menu, the Robot Panel (ADR-0026, #238): Enable, Disable, Clear
    /// Error, Resume, Preset, Speed, Scale. Each slot sends exactly one contract command through
    /// <c>send</c> (UDP 9000). Slots the Bridge would refuse are disabled with a reason. The lists
    /// are rebuilt in place by <see cref="Refresh"/>, so the slots always match Robot Status.
    /// </summary>
    public sealed class LeftHandMenu
    {
        private readonly RobotPanel _panel;
        private readonly TeleopChoices _choices;
        private readonly Action<byte[]> _send;
        private readonly List<HandMenuSlot> _root = new List<HandMenuSlot>();
        private readonly List<HandMenuSlot> _presets = new List<HandMenuSlot>();
        private readonly List<HandMenuSlot> _speeds = new List<HandMenuSlot>();
        private readonly List<HandMenuSlot> _scales = new List<HandMenuSlot>();
        private readonly StringBuilder _signature = new StringBuilder();
        private string _built;

        public LeftHandMenu(RobotPanel panel, TeleopChoices choices, Action<byte[]> send)
        {
            _panel = panel ?? throw new ArgumentNullException(nameof(panel));
            _choices = choices ?? throw new ArgumentNullException(nameof(choices));
            _send = send ?? throw new ArgumentNullException(nameof(send));
        }

        /// <summary>The top level; hand it to <see cref="HandMenu"/> once, it updates in place.</summary>
        public IReadOnlyList<HandMenuSlot> Root => _root;

        /// <summary>
        /// Rebuilds the slots when Robot Status, the link or a choice changed since the last call;
        /// true when it did, so the caller can tell the menu to redraw.
        /// </summary>
        public bool Refresh(double nowSeconds)
        {
            var view = _panel.View(nowSeconds);
            var signature = Signature(view);
            if (signature == _built) return false;
            _built = signature;
            Build(view, nowSeconds);
            return true;
        }

        private string Signature(RobotPanelView v)
        {
            var s = _signature.Clear();
            s.Append(v.LinkAlive).Append('|').Append(v.Mode).Append('|').Append(v.StopLatched)
                .Append('|').Append(_choices.Scale).Append('|').Append(_choices.SpeedPercent);
            if (v.Running != null)
                s.Append('|').Append(v.Running.Id).Append(',').Append(v.Running.Step)
                    .Append(',').Append(v.Running.Of);
            foreach (var p in v.Presets)
                s.Append('|').Append(p.Id).Append(',').Append(p.Name).Append(',').Append(p.Valid)
                    .Append(',').Append(p.Reason);
            return s.ToString();
        }

        private void Build(RobotPanelView v, double now)
        {
            _root.Clear();
            _root.Add(Command("Enable", PanelButton.Enable, RobotPanelCommands.Enable, v, now));
            _root.Add(Command("Disable", PanelButton.Disable, RobotPanelCommands.Disable, v, now));
            _root.Add(Command("Clear Error", PanelButton.ClearError, RobotPanelCommands.ClearError, v, now));
            _root.Add(Command("Resume", PanelButton.Resume, RobotPanelCommands.Resume, v, now));
            BuildPresets(v, now);
            BuildSpeeds(v, now);
            BuildScales();
            _root.Add(new HandMenuSlot("Preset >", _presets));
            _root.Add(new HandMenuSlot("Speed >", _speeds));
            _root.Add(new HandMenuSlot("Scale >", _scales));
        }

        private HandMenuSlot Command(string label, PanelButton button, Func<byte[]> message,
            RobotPanelView v, double now)
        {
            var enabled = _panel.IsEnabled(button, now);
            return new HandMenuSlot(label, () => Send(message()), enabled,
                enabled ? null : Reason(v));
        }

        private void BuildPresets(RobotPanelView v, double now)
        {
            _presets.Clear();
            foreach (var p in v.Presets)
            {
                var id = p.Id;
                var isRunning = v.Running != null && v.Running.Id == id;
                var enabled = _panel.IsEnabled(PanelButton.Preset, now, id);
                var label = isRunning
                    ? $"{p.Name} (step {v.Running.Step} of {v.Running.Of})" : p.Name;
                var reason = enabled ? null
                    : isRunning ? "Running"
                    : !p.Valid ? p.Reason
                    : Reason(v);
                _presets.Add(new HandMenuSlot(label, () => Send(RobotPanelCommands.Preset(id)),
                    enabled, reason, isCurrent: isRunning));
            }
            if (_presets.Count == 0)
                _presets.Add(new HandMenuSlot("No Presets", () => { }, false,
                    "Robot Status lists none"));
        }

        private void BuildSpeeds(RobotPanelView v, double now)
        {
            _speeds.Clear();
            var enabled = _panel.IsEnabled(PanelButton.Speed, now);
            foreach (var percent in TeleopChoices.Speeds)
            {
                var chosen = percent;
                _speeds.Add(new HandMenuSlot(percent + " %", () =>
                {
                    if (_choices.TrySetSpeed(chosen)) Send(RobotPanelCommands.Speed(chosen));
                }, enabled, enabled ? null : Reason(v), isCurrent: _choices.SpeedPercent == percent));
            }
        }

        // Scale is the Quest's own choice, sent with the next Engage: always available.
        private void BuildScales()
        {
            _scales.Clear();
            foreach (var scale in TeleopChoices.Scales)
            {
                var chosen = scale;
                _scales.Add(new HandMenuSlot(scale.ToString("0.##", CultureInfo.InvariantCulture) + "x", () => _choices.TrySetScale(chosen),
                    isCurrent: _choices.Scale == scale));
            }
        }

        private void Send(byte[] message)
        {
            if (message != null) _send(message);
        }

        private static string Reason(RobotPanelView v) =>
            !v.LinkAlive ? "No robot link"
            : v.Mode == "disabled" ? "Robot disabled: Enable first"
            : v.Mode != "enabled" ? "Robot not enabled"
            : v.StopLatched ? "Stop latched: Resume first"
            : v.Running != null ? "Preset running"
            : "Not available";
    }
}
