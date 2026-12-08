using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>One slot of a Hand Menu: data only. It either runs an action or opens a submenu.</summary>
    public sealed class HandMenuSlot
    {
        /// <summary>The Back slot every level ends in, at the bottom.</summary>
        internal static readonly HandMenuSlot Back = new HandMenuSlot("Back", () => { }) { IsBack = true };

        /// <summary>A slot that runs <paramref name="action"/> when selected.</summary>
        public HandMenuSlot(string label, Action action, bool isEnabled = true,
            string reason = null, string icon = null, bool isCurrent = false)
        {
            Label = label;
            Action = action;
            IsEnabled = isEnabled;
            Reason = reason;
            Icon = icon;
            IsCurrent = isCurrent;
        }

        /// <summary>A slot that opens <paramref name="submenu"/> when selected.</summary>
        public HandMenuSlot(string label, IReadOnlyList<HandMenuSlot> submenu,
            bool isEnabled = true, string reason = null, string icon = null)
        {
            Label = label;
            Submenu = submenu;
            IsEnabled = isEnabled;
            Reason = reason;
            Icon = icon;
        }

        public string Label { get; }

        /// <summary>A name for an icon, for the day there is art; null for now.</summary>
        public string Icon { get; }

        /// <summary>False: the slot highlights but selecting it does nothing.</summary>
        public bool IsEnabled { get; }

        /// <summary>Why the slot is disabled, shown while it is highlighted.</summary>
        public string Reason { get; }

        /// <summary>Marks the slot of the mode the headset is in; selecting it does nothing.</summary>
        public bool IsCurrent { get; }

        public bool IsBack { get; private set; }

        public Action Action { get; }

        public IReadOnlyList<HandMenuSlot> Submenu { get; }
    }

    /// <summary>The three numbers that make a Hand Menu feel right. Tilt is 0..1 of the stick's throw.</summary>
    public readonly struct HandMenuTuning
    {
        public HandMenuTuning(float selectThreshold, float dwellSeconds, float centreThreshold)
        {
            SelectThreshold = selectThreshold;
            DwellSeconds = dwellSeconds;
            CentreThreshold = centreThreshold;
        }

        /// <summary>ADR-0026: about 70 % tilt, about 0.15 s, centre below 25 %.</summary>
        public static HandMenuTuning Default => new HandMenuTuning(0.7f, 0.15f, 0.25f);

        /// <summary>Tilt past this starts the dwell on the slot in that direction.</summary>
        public float SelectThreshold { get; }

        /// <summary>How long the stick must stay on a slot before it highlights.</summary>
        public float DwellSeconds { get; }

        /// <summary>Tilt below this counts as the stick back at centre (release).</summary>
        public float CentreThreshold { get; }
    }

    /// <summary>
    /// The rules of a radial Hand Menu (ADR-0026), with no engine in them. Position 0 is always Back
    /// at the bottom; the level's slots follow clockwise, evenly spaced. A slot highlights once the
    /// stick has stayed on it past the select threshold for the dwell; letting the stick return to
    /// centre selects the highlighted slot. A flick through a slot selects nothing.
    /// </summary>
    public sealed class HandMenu
    {
        private readonly List<IReadOnlyList<HandMenuSlot>> _levels = new List<IReadOnlyList<HandMenuSlot>>();
        private readonly IReadOnlyList<HandMenuSlot> _root;
        private int _candidate = -1;
        private float _heldSeconds;
        private string _stickLabel;   // the label under the stick, to spot a slot that changed
        private int _shownCount;      // SlotCount when the level was last shown

        public HandMenu(IReadOnlyList<HandMenuSlot> root, HandMenuTuning tuning)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            Tuning = tuning;
            _levels.Add(root);
        }

        /// <summary>Raised when the menu opens (Teleop ends Engage on it, 019-03).</summary>
        public event Action Opened;

        /// <summary>Raised when the menu closes.</summary>
        public event Action Closed;

        /// <summary>Read on every tick, so a headset-side tuning change takes effect at once.</summary>
        public HandMenuTuning Tuning { get; set; }

        public bool IsOpen { get; private set; }

        /// <summary>How many submenus deep the menu is; 0 at the top level.</summary>
        public int Depth => _levels.Count - 1;

        /// <summary>Changes whenever the slots on show change, so a view knows to rebuild.</summary>
        public int LevelVersion { get; private set; }

        /// <summary>The highlighted position (0 is Back); -1 when none.</summary>
        public int Highlighted { get; private set; } = -1;

        /// <summary>Back plus the slots of this level.</summary>
        public int SlotCount => _levels[_levels.Count - 1].Count + 1;

        /// <summary>Position 0 is Back; 1.. are this level's slots in order.</summary>
        public HandMenuSlot SlotAt(int position) =>
            position == 0 ? HandMenuSlot.Back : _levels[_levels.Count - 1][position - 1];

        /// <summary>
        /// Where a position sits, in degrees clockwise from straight up, 0 to 360. Back is 180.
        /// </summary>
        public float AngleOf(int position) =>
            (180f + position * 360f / SlotCount) % 360f;

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            ResetToTop();
            Opened?.Invoke();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ResetToTop();
            Closed?.Invoke();
        }

        /// <summary>
        /// The slots of the shown levels changed under the menu (live Robot Status): the view
        /// redraws. The stick keeps its dwell and highlight while the slot under it is still the
        /// same (same count, same label); otherwise it starts over, so no stale highlight picks a
        /// slot that moved.
        /// </summary>
        public void Refresh()
        {
            var under = Highlighted >= 0 ? Highlighted : _candidate;
            var same = SlotCount == _shownCount
                && (under < 0 || SlotAt(under).Label == _stickLabel);
            if (!same) ClearStick();
            Shown();
        }

        public void Toggle()
        {
            if (IsOpen) Close(); else Open();
        }

        /// <summary>Feed the stick (x right, y up, each -1..1) once per frame.</summary>
        public void Tick(float x, float y, float deltaSeconds)
        {
            if (!IsOpen) return;
            var tuning = Tuning;
            var tilt = (float)Math.Sqrt(x * x + y * y);
            if (tilt >= tuning.SelectThreshold)
            {
                var sector = SectorOf(x, y);
                if (sector != _candidate)
                {
                    _candidate = sector;
                    _stickLabel = SlotAt(sector).Label;
                    _heldSeconds = 0f;
                    // Moving on to another slot: the old highlight is not the slot being left from.
                    if (sector != Highlighted) Highlighted = -1;
                }
                _heldSeconds += deltaSeconds;
                if (_heldSeconds >= tuning.DwellSeconds) Highlighted = sector;
            }
            else if (tilt < tuning.CentreThreshold)
            {
                var chosen = Highlighted;
                ClearStick();
                if (chosen >= 0) Select(chosen);
            }
            else
            {
                // Coming back through the band: nothing new highlights, a held highlight stays.
                _candidate = -1;
                _heldSeconds = 0f;
            }
        }

        private void Select(int position)
        {
            var slot = SlotAt(position);
            if (slot.IsBack)
            {
                if (_levels.Count > 1) Pop(); else Close();
                return;
            }
            if (!slot.IsEnabled || slot.IsCurrent) return;
            if (slot.Submenu != null) { Push(slot.Submenu); return; }
            slot.Action?.Invoke();
            Close();
        }

        private void Push(IReadOnlyList<HandMenuSlot> submenu)
        {
            _levels.Add(submenu);
            Shown();
        }

        private void Pop()
        {
            _levels.RemoveAt(_levels.Count - 1);
            Shown();
        }

        private void ResetToTop()
        {
            _levels.Clear();
            _levels.Add(_root);
            Shown();
            ClearStick();
        }

        private void Shown()
        {
            _shownCount = SlotCount;
            LevelVersion++;
        }

        private void ClearStick()
        {
            Highlighted = -1;
            _candidate = -1;
            _stickLabel = null;
            _heldSeconds = 0f;
        }

        // The nearest position to the stick's direction.
        private int SectorOf(float x, float y)
        {
            var degrees = Math.Atan2(x, y) * 180.0 / Math.PI;           // clockwise from up
            var fromBack = ((degrees - 180.0) % 360.0 + 360.0) % 360.0;  // clockwise from Back
            var width = 360.0 / SlotCount;
            return (int)Math.Round(fromBack / width) % SlotCount;
        }
    }
}
