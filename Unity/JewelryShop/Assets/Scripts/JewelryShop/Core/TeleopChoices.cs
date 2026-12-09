using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>
    /// The Scale and Speed the operator picked in the Robot Panel (ADR-0026, #238); the HUD
    /// (#239) reads them. Plain data: the Teleop Choices asset keeps one for the app run, so the
    /// picks survive Teleop scene reloads.
    /// </summary>
    public sealed class TeleopChoices
    {
        /// <summary>The Scales on offer. The Bridge never accepts more than 1x.</summary>
        public static IReadOnlyList<float> Scales { get; } =
            Array.AsReadOnly(new[] { 0.025f, 0.05f, 0.1f, 0.25f, 0.5f, 1f });

        /// <summary>The Speeds on offer, percent (ADR-0026: no 100 %).</summary>
        public static IReadOnlyList<int> SpeedsPercent { get; } =
            Array.AsReadOnly(new[] { 10, 30, 50 });

        /// <summary>Sent with the next Engage; 1x until changed.</summary>
        public float Scale { get; private set; } = 1f;

        /// <summary>
        /// The last Speed picked, percent; null until one is. Robot Status carries no speed, so
        /// this is the pick, not a speed the Bridge confirmed.
        /// </summary>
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
            if (!Contains(SpeedsPercent, percent)) return false;
            SpeedPercent = percent;
            return true;
        }

        public static bool IsScale(float scale) => Contains(Scales, scale);

        private static bool Contains<T>(IReadOnlyList<T> list, T value)
        {
            foreach (var item in list)
                if (EqualityComparer<T>.Default.Equals(item, value)) return true;
            return false;
        }
    }
}
