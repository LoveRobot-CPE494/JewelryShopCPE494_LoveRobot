using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables of a body pocket (Loupe Pocket, later Card Pocket). Offsets are metres
    /// from the head, turned with the head's yaw only.</summary>
    [Serializable]
    public struct PocketSettings
    {
        /// <summary>Below the head.</summary>
        public float DownMeters;
        /// <summary>Sideways from the head; negative is the Customer's left.</summary>
        public float SideMeters;
        /// <summary>In front of the head.</summary>
        public float ForwardMeters;
        /// <summary>A hand this close to the pocket counts as near.</summary>
        public float NearMeters;

        /// <summary>The Loupe Pocket: chest-left.</summary>
        public static PocketSettings Defaults => new PocketSettings
        {
            DownMeters = 0.3f, SideMeters = -0.15f, ForwardMeters = 0.1f, NearMeters = 0.12f,
        };
    }

    /// <summary>Where a pocket sits, in world space.</summary>
    public readonly struct PocketPose
    {
        public readonly float X, Y, Z, YawDegrees;

        public PocketPose(float x, float y, float z, float yawDegrees)
        {
            X = x; Y = y; Z = z; YawDegrees = yawDegrees;
        }
    }

    /// <summary>Pocket rule: follows the head's position and yaw; pitch and roll never count.
    /// </summary>
    public static class PocketPlacement
    {
        /// <summary>Shortest horizontal part of forward that still gives the yaw.</summary>
        public const float MinForwardHorizontal = 0.35f;

        public static PocketPose Place(float headX, float headY, float headZ, float headYaw,
            PocketSettings settings)
        {
            var yaw = headYaw * (float)(Math.PI / 180.0);
            float sin = (float)Math.Sin(yaw), cos = (float)Math.Cos(yaw);
            // Forward is (sin, cos) on X,Z; right is (cos, -sin).
            return new PocketPose(
                headX + settings.ForwardMeters * sin + settings.SideMeters * cos,
                headY - settings.DownMeters,
                headZ + settings.ForwardMeters * cos - settings.SideMeters * sin,
                headYaw);
        }

        /// <summary>Yaw in degrees of the body's facing, from the head's forward and right vectors
        /// (world space). Forward's horizontal part gives it: roll cannot move it. When that part
        /// is shorter than <see cref="MinForwardHorizontal"/> (pitch past about 70 degrees, where
        /// forward turns noisy and flips at vertical), right gives it: pitch cannot move it.
        /// Pitch and roll cannot be told apart there, so roll may skew it.
        /// <paramref name="fallback"/> when right has no horizontal part either.
        /// </summary>
        public static float YawOf(float forwardX, float forwardZ, float rightX, float rightZ,
            float fallback)
        {
            if (forwardX * forwardX + forwardZ * forwardZ
                >= MinForwardHorizontal * MinForwardHorizontal)
                return (float)(Math.Atan2(forwardX, forwardZ) * 180.0 / Math.PI);
            if (rightX * rightX + rightZ * rightZ < 1e-6f) return fallback;
            return (float)(Math.Atan2(-rightZ, rightX) * 180.0 / Math.PI);
        }

        public static bool IsNear(PocketPose pocket, float handX, float handY, float handZ,
            PocketSettings settings)
        {
            float dx = handX - pocket.X, dy = handY - pocket.Y, dz = handZ - pocket.Z;
            return dx * dx + dy * dy + dz * dz <= settings.NearMeters * settings.NearMeters;
        }
    }
}
