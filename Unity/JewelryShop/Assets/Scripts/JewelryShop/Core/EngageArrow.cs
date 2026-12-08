namespace JewelryShop.Core
{
    /// <summary>The Engage Arrow's place: where the right Controller was at Engage (tracking
    /// space) and the Engage yaw; <see cref="TeleopSession"/> builds it at Engage and exposes it
    /// through <see cref="TeleopHudState"/>.</summary>
    public sealed class EngageArrow
    {
        /// <summary>The Controller position at Engage, tracking space (metres).</summary>
        public readonly float X, Y, Z;

        /// <summary>The Engage yaw sent in the <c>engage</c> message: degrees clockwise from
        /// above.</summary>
        public readonly float YawDegrees;

        /// <summary>Makes the arrow for one Engage.</summary>
        public EngageArrow(float x, float y, float z, float yawDegrees)
        {
            X = x;
            Y = y;
            Z = z;
            YawDegrees = yawDegrees;
        }
    }
}
