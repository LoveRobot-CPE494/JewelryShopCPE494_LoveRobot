using System;

namespace JewelryShop.Core
{
    /// <summary>
    /// The Scale and Speed the operator picked in the Robot Panel (ADR-0026, #238). They last for
    /// the app run, in memory, and survive Teleop scene reloads; the HUD (#239) reads them.
    /// </summary>
    public sealed class TeleopChoices
    {
        /// <summary>The one instance of the app run.</summary>
        public static TeleopChoices Shared { get; } = new TeleopChoices();

        /// <summary>The Scales on offer. The Bridge never accepts more than 1x.</summary>
        public static readonly float[] Scales = { 0.25f, 0.5f, 1f };

        /// <summary>The Speeds on offer, percent (ADR-0026: no 100 %).</summary>
        public static readonly int[] Speeds = { 10, 30, 50 };

        /// <summary>Sent with the next Engage; 1x until changed.</summary>
        public float Scale { get; private set; } = 1f;

        /// <summary>Last Speed picked, percent; null until one is (Robot Status carries none).</summary>
        public int? SpeedPercent { get; private set; }

        /// <summary>False, and nothing changes, for a Scale that is not on offer.</summary>
        public bool TrySetScale(float scale)
        {
            if (!IsScale(scale)) return false;
            Scale = scale;
            return true;
        }

        /// <summary>False, and nothing changes, for a Speed that is not on offer.</summary>
        public bool TrySetSpeed(int percent)
        {
            if (Array.IndexOf(Speeds, percent) < 0) return false;
            SpeedPercent = percent;
            return true;
        }

        public static bool IsScale(float scale) => Array.IndexOf(Scales, scale) >= 0;
    }
}
