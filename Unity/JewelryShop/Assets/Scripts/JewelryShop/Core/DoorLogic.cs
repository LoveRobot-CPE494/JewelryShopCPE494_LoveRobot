using System;

namespace JewelryShop.Core
{
    /// <summary>Front Door rules (#110): proximity and time in, eased swing, doorway-blocker and
    /// sound cue out. The caller supplies deltaSeconds and whether any avatar is in
    /// range.</summary>
    public class DoorLogic
    {
        private readonly float _openSeconds;
        private readonly float _closeDelaySeconds;
        private float _progress;      // 0 closed .. 1 open, linear in time
        private float _emptySeconds;  // time since the last avatar left
        private bool _isFinishingOpen; // an opening, once started, runs to fully open
        private bool _isClosing;
        private bool _hasRung;        // the bell rang for this opening; cleared when fully closed

        /// <summary>Swing time (open or close) and the wait after the last avatar leaves.</summary>
        public DoorLogic(float openSeconds = 0.8f, float closeDelaySeconds = 1.5f)
        {
            _openSeconds = Math.Max(1e-4f, openSeconds);
            _closeDelaySeconds = Math.Max(0f, closeDelaySeconds);
        }

        /// <summary>0 (closed) to 1 (fully open), smoothstep eased.</summary>
        public float OpenFraction => _progress * _progress * (3f - 2f * _progress);

        /// <summary>True only when the leaves are fully open and not yet closing; the
        /// doorway collider is off then, and on in every other state.</summary>
        public bool IsDoorwayOpen => _progress >= 1f && !_isClosing;

        /// <summary>True when an avatar at this horizontal offset is within range. Height is
        /// ignored so a head at 1.6 m counts like a root at the floor.</summary>
        public static bool IsWithinHorizontalRange(float deltaXM, float deltaZM, float rangeM) =>
            deltaXM * deltaXM + deltaZM * deltaZM <= rangeM * rangeM;

        /// <summary>Advances the door; returns true on the tick a closed door starts to open
        /// (the shop bell), once per opening. Reopening mid-close does not ring again. An
        /// opening finishes even if the avatar leaves; the close delay counts from the
        /// moment the last avatar left, so the door closes at the later of that and full
        /// open.</summary>
        public bool Tick(bool isAnyInRange, float deltaSeconds)
        {
            bool isBellDue = false;
            if (isAnyInRange)
            {
                isBellDue = !_hasRung;
                _hasRung = true;
                _isFinishingOpen = true;
                _emptySeconds = 0f;
            }
            else
            {
                _emptySeconds += deltaSeconds;
            }
            _isClosing = !isAnyInRange && !_isFinishingOpen && _emptySeconds >= _closeDelaySeconds;

            float step = deltaSeconds / _openSeconds;
            if (_isFinishingOpen)
            {
                _progress = Math.Min(1f, _progress + step);
                if (_progress >= 1f) _isFinishingOpen = false;
            }
            else if (_isClosing)
            {
                _progress = Math.Max(0f, _progress - step);
                if (_progress <= 0f) _hasRung = false;
            }
            return isBellDue;
        }
    }
}
