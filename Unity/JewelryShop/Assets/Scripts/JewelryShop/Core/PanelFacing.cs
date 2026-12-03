using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables of a panel that turns to face the Customer.</summary>
    [Serializable]
    public struct PanelFacingSettings
    {
        /// <summary>Ease rate per second; higher turns faster.</summary>
        public float Smoothing;
        /// <summary>The panel keeps its yaw while the head is closer than this (m, horizontal).</summary>
        public float StopDistanceMeters;

        public static PanelFacingSettings Defaults => new PanelFacingSettings
        {
            Smoothing = 12f,
            StopDistanceMeters = 0.2f,
        };
    }

    /// <summary>Turning rule for a world-space panel that faces the Customer.</summary>
    public static class PanelFacing
    {
        /// <summary>
        /// The next world yaw in degrees. Only x and z count, so the head's height changes
        /// nothing. The panel's forward points away from the head, the side a world-space
        /// panel is read from. <paramref name="snap"/> jumps straight to the target.
        /// </summary>
        public static float NextYaw(float panelX, float panelZ, float headX, float headZ,
            float currentYaw, float deltaSeconds, bool snap, PanelFacingSettings s)
        {
            var dx = panelX - headX;
            var dz = panelZ - headZ;
            if (Math.Sqrt(dx * dx + dz * dz) < s.StopDistanceMeters) return currentYaw;

            var target = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
            if (snap) return target;
            // Shortest way round, so a turn across 180 degrees never swings the long way.
            var blend = 1f - (float)Math.Exp(-s.Smoothing * deltaSeconds);
            return currentYaw + LookAt.Normalize(target - currentYaw) * blend;
        }
    }
}
