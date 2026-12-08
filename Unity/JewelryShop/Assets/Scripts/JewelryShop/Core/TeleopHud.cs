using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>What the Teleop HUD shows now (ADR-0026). Built by
    /// <see cref="TeleopSession.HudState"/>; the view only renders it.</summary>
    public sealed class TeleopHudState
    {
        /// <summary>The app mode the HUD shows (the hint is for AR Mode only).</summary>
        public AppMode Mode;

        /// <summary>The arm follows the right Controller.</summary>
        public bool IsEngaged;

        /// <summary>The scale sent with the next Engage: 0.25, 0.5 or 1.</summary>
        public float Scale = 1f;

        /// <summary>The pump mode last asked of the Bridge; Off is holding.</summary>
        public PumpMode Pump;

        /// <summary>Robot Status arrived within the link timeout.</summary>
        public bool LinkAlive;

        /// <summary>Robot Status mode: "enabled", "disabled", "error" or "unknown".</summary>
        public string RobotMode = "unknown";

        /// <summary>The error id from Robot Status; 0 for none.</summary>
        public int ErrorId;

        /// <summary>The Bridge's Stop latch is set.</summary>
        public bool StopLatched;

        /// <summary>Why the last Engage ended; None before the first end.</summary>
        public TeleopEndReason LastEnd;

        /// <summary>Thai hint to start Engage; null when it should not show.</summary>
        public string Hint;

        /// <summary>The HUD Boot is running.</summary>
        public bool IsBooting;

        /// <summary>Seconds since the HUD Boot began; 0 when none runs.</summary>
        public double BootElapsedSeconds;

        /// <summary>The link check of the boot: Robot Status arrives.</summary>
        public bool IsBootLinkOk;

        /// <summary>The robot-mode check of the boot: the robot is enabled.</summary>
        public bool IsBootModeOk;

        /// <summary>The pump check of the boot: the link is alive and Robot Status reports the
        /// pump (a held Gem Piece is no fault).</summary>
        public bool IsBootPumpOk;

        /// <summary>The Engage Arrow (#587); null while not Engaged.</summary>
        public EngageArrow EngageArrow;
    }

    /// <summary>The HUD Boot's timing (ADR-0026): black for at most
    /// <see cref="MaxBlackSeconds"/>, then a flicker-on, then the pre-flight ticks.</summary>
    public static class HudBootLook
    {
        public const double MaxBlackSeconds = 0.5;
        private const double FullBlackSeconds = 0.3;
        private const double FlickerEndSeconds = 1.0;
        private const double FirstTickSeconds = 1.0;
        private const double TickSpacingSeconds = 0.3;

        /// <summary>Opacity of the black panel on the camera: 1, then fading out by 0.5 s.
        /// </summary>
        public static float BlackAlpha(double seconds)
        {
            if (seconds >= MaxBlackSeconds) return 0f;
            if (seconds <= FullBlackSeconds) return 1f;
            var fadeSeconds = MaxBlackSeconds - FullBlackSeconds;
            return (float)(1.0 - (seconds - FullBlackSeconds) / fadeSeconds);
        }

        /// <summary>Brightness of the HUD frames: off, a few quick flickers, then steady on.
        /// </summary>
        public static float FrameAlpha(double seconds)
        {
            if (seconds < 0.35) return 0f;
            if (seconds >= FlickerEndSeconds) return 1f;
            var step = (int)((seconds - 0.35) / 0.08);   // fixed pattern, no randomness
            return step % 3 == 1 ? 0.2f : step % 3 == 2 ? 0.7f : 1f;
        }

        /// <summary>Whether check 0 (link), 1 (robot mode) or 2 (pump) has come online.</summary>
        public static bool IsTickRevealed(int index, double seconds) =>
            seconds >= FirstTickSeconds + index * TickSpacingSeconds;
    }

    /// <summary>How a HUD Notice is coloured: cyan/white, amber, red.</summary>
    public enum HudNoticeKind { Info, Warning, Error }

    /// <summary>One HUD Notice and how visible it is now.</summary>
    public readonly struct HudNotice
    {
        /// <summary>The label, English for codes and Thai for sentences.</summary>
        public readonly string Text;

        /// <summary>Selects the colour: cyan, amber or red.</summary>
        public readonly HudNoticeKind Kind;

        /// <summary>Opacity 0..1, falling as this Notice fades.</summary>
        public readonly float Alpha;

        /// <summary>Makes a Notice with its text, colour kind and current opacity.</summary>
        public HudNotice(string text, HudNoticeKind kind, float alpha)
        {
            Text = text;
            Kind = kind;
            Alpha = alpha;
        }
    }

    /// <summary>
    /// HUD Notices (ADR-0026): short messages for a change, each fading on its own. Feed it every
    /// frame's state; the first state is the baseline and raises none. Short labels and codes are
    /// English ("ENGAGED", "STOP", "ERR 23").
    /// </summary>
    public sealed class HudNotices
    {
        public const double LifeSeconds = 2.5;
        private const double FadeSeconds = 0.7;
        private const int MaxShown = 3;

        private readonly List<(string text, HudNoticeKind kind, double at)> _notices =
            new List<(string, HudNoticeKind, double)>();
        private readonly List<HudNotice> _active = new List<HudNotice>();
        private TeleopHudState _prev;

        /// <summary>Raised when a Notice starts, for the sound.</summary>
        public event Action<HudNoticeKind> Raised;

        /// <summary>The Notices showing now, oldest first, with their own fade.</summary>
        public IReadOnlyList<HudNotice> Active => _active;

        /// <summary>Takes this frame's state, raises Notices for what changed and fades the
        /// rest.</summary>
        public void Observe(TeleopHudState state, double now)
        {
            if (_prev != null) Detect(_prev, state, now);
            _prev = state;
            _notices.RemoveAll(notice => now - notice.at >= LifeSeconds);
            while (_notices.Count > MaxShown) _notices.RemoveAt(0);
            _active.Clear();
            foreach (var notice in _notices)
            {
                var left = LifeSeconds - (now - notice.at);
                _active.Add(new HudNotice(notice.text, notice.kind,
                    (float)Math.Max(0, Math.Min(1, left / FadeSeconds))));
            }
        }

        private void Detect(TeleopHudState before, TeleopHudState after, double now)
        {
            if (!before.IsEngaged && after.IsEngaged) Add("ENGAGED", HudNoticeKind.Info, now);
            if (before.IsEngaged && !after.IsEngaged)
            {
                if (after.LastEnd == TeleopEndReason.Stopped)
                    Add("STOP", HudNoticeKind.Error, now);
                else Add("DISENGAGED", HudNoticeKind.Warning, now);
            }
            else if (after.LastEnd == TeleopEndReason.Stopped && before.LastEnd != after.LastEnd)
                Add("STOP", HudNoticeKind.Error, now);   // Stop while not Engaged
            if (after.ErrorId != 0 && after.ErrorId != before.ErrorId)
                Add("ERR " + after.ErrorId, HudNoticeKind.Error, now);
            if (before.LinkAlive && !after.LinkAlive) Add("LINK LOST", HudNoticeKind.Warning, now);
            if (!before.LinkAlive && after.LinkAlive) Add("LINK OK", HudNoticeKind.Info, now);
            if (!before.StopLatched && after.StopLatched)
                Add("หุ่นยนต์ถูกล็อกด้วย Stop กด Resume ที่เมนูซ้าย", HudNoticeKind.Warning, now);
        }

        private void Add(string text, HudNoticeKind kind, double now)
        {
            _notices.Add((text, kind, now));
            Raised?.Invoke(kind);
        }
    }
}
