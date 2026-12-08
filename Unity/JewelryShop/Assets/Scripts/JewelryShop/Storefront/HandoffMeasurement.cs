using System;
using System.Collections.Generic;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The tuning of the new-turn handoff (#386). The defaults are untested proposals
    /// from the research; tune them on the headset.</summary>
    [Serializable]
    public sealed class HandoffSettings
    {
        /// <summary>Length of the countdown before measuring starts.</summary>
        public float CountdownSeconds = 3f;
        /// <summary>How long the head must stay still before the measurement applies.</summary>
        public float StillSeconds = 0.5f;
        /// <summary>Largest head movement inside the still window.</summary>
        public float MaxMoveMeters = 0.02f;
        /// <summary>Largest head rotation inside the still window.</summary>
        public float MaxTurnDegrees = 3f;
        /// <summary>Wait for a still head before Hold still and a new countdown.</summary>
        public float TimeoutSeconds = 5f;
        /// <summary>Largest head pitch, up or down, that still counts as looking ahead.</summary>
        public float MaxPitchDegrees = 60f;
        /// <summary>The eye height the measured head is moved to.</summary>
        public float EyeHeightMeters = 1.6f;
    }

    /// <summary>The decision logic of the new-turn handoff (#386): a countdown, then wait for a
    /// still, level, tracked head, then the eye-height offset. Plain C#, driven with samples and
    /// time so tests need no scene.</summary>
    public sealed class HandoffMeasurement
    {
        /// <summary>Where the measurement is: counting down, waiting for a still head, or
        /// done.</summary>
        public enum Phase { Countdown, Measuring, Done }

        /// <summary>Which text the Customer should see.</summary>
        public enum Hint
        {
            /// <summary>The normal instruction.</summary>
            Prompt,
            /// <summary>The last wait timed out; shown through the restarted countdown.</summary>
            HoldStill,
            /// <summary>The head is still but pitched too far up or down.</summary>
            LookAhead,
        }

        private struct Sample
        {
            public float TimeSeconds;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private readonly HandoffSettings _settings;
        private readonly List<Sample> _samples = new List<Sample>();
        private float _startSeconds;
        private float _lastSampleSeconds;
        private float _windowStartSeconds = -1f;

        /// <summary>Creates a measurement that reads its tuning from the given settings.</summary>
        public HandoffMeasurement(HandoffSettings settings) => _settings = settings;

        /// <summary>The text to show now.</summary>
        public Hint CurrentHint { get; private set; }

        /// <summary>The offset to store once <see cref="Phase.Done"/>: eye height minus head
        /// Y.</summary>
        public float FloorOffsetYMeters { get; private set; }

        /// <summary>Seconds left of the current countdown, never below 0.</summary>
        public float CountdownRemainingSeconds(float nowSeconds) =>
            Mathf.Max(0f, _startSeconds + _settings.CountdownSeconds - nowSeconds);

        /// <summary>Starts or restarts the countdown (the first start, a tracking-origin
        /// change).</summary>
        public void Restart(float nowSeconds)
        {
            _startSeconds = nowSeconds;
            _lastSampleSeconds = nowSeconds;
            CurrentHint = Hint.Prompt;
            ResetWindow();
        }

        /// <summary>Feeds one head sample in tracking space. Applies only when the whole window
        /// is covered by tracked samples that are still and level. A frame gap longer than the
        /// window, or a lost head, restarts the window.</summary>
        public Phase Tick(float nowSeconds, Vector3 position, Quaternion rotation,
            bool isTracked = true)
        {
            var gapSeconds = nowSeconds - _lastSampleSeconds;
            _lastSampleSeconds = nowSeconds;
            if (!isTracked || gapSeconds > _settings.StillSeconds) ResetWindow();
            if (isTracked)
            {
                if (_windowStartSeconds < 0f) _windowStartSeconds = nowSeconds;
                _samples.Add(new Sample
                    { TimeSeconds = nowSeconds, Position = position, Rotation = rotation });
                _samples.RemoveAll(s => s.TimeSeconds < nowSeconds - _settings.StillSeconds);
            }

            if (nowSeconds - _startSeconds < _settings.CountdownSeconds) return Phase.Countdown;
            if (CurrentHint == Hint.HoldStill) CurrentHint = Hint.Prompt;

            if (isTracked && IsStill(nowSeconds))
            {
                var pitchDegrees = Mathf.Asin(Mathf.Clamp(
                    (rotation * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
                if (Mathf.Abs(pitchDegrees) <= _settings.MaxPitchDegrees)
                {
                    FloorOffsetYMeters = _settings.EyeHeightMeters - position.y;
                    return Phase.Done;
                }
                CurrentHint = Hint.LookAhead;
            }
            else if (CurrentHint == Hint.LookAhead)
            {
                CurrentHint = Hint.Prompt; // the head moved again; the pitch complaint is stale
            }

            if (nowSeconds - _startSeconds - _settings.CountdownSeconds > _settings.TimeoutSeconds)
            {
                var hint = CurrentHint == Hint.LookAhead ? Hint.LookAhead : Hint.HoldStill;
                Restart(nowSeconds);
                CurrentHint = hint;
                return Phase.Countdown;
            }
            return Phase.Measuring;
        }

        private void ResetWindow()
        {
            _samples.Clear();
            _windowStartSeconds = -1f;
        }

        // Real spread: every pair of samples in the window must be within both limits.
        private bool IsStill(float nowSeconds)
        {
            if (_windowStartSeconds < 0f
                || nowSeconds - _windowStartSeconds < _settings.StillSeconds) return false;
            for (var i = 0; i < _samples.Count; i++)
            for (var j = i + 1; j < _samples.Count; j++)
            {
                if (Vector3.Distance(_samples[i].Position, _samples[j].Position)
                        >= _settings.MaxMoveMeters
                    || Quaternion.Angle(_samples[i].Rotation, _samples[j].Rotation)
                        >= _settings.MaxTurnDegrees)
                    return false;
            }
            return true;
        }
    }
}
