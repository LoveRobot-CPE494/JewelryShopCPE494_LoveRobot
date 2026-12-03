using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class PocketPlacementTests
    {
        private static readonly PocketSettings s_settings = new PocketSettings
        {
            DownMeters = 0.3f, SideMeters = -0.2f, ForwardMeters = 0.1f, NearMeters = 0.1f,
        };

        [Test]
        public void Place_FacingNorth_LandsDownLeftAndForward()
        {
            var pocket = PocketPlacement.Place(1f, 1.6f, 2f, 0f, s_settings);
            Assert.That(pocket.X, Is.EqualTo(0.8f).Within(1e-4f));   // left is -X when facing +Z
            Assert.That(pocket.Y, Is.EqualTo(1.3f).Within(1e-4f));
            Assert.That(pocket.Z, Is.EqualTo(2.1f).Within(1e-4f));
            Assert.That(pocket.YawDegrees, Is.EqualTo(0f));
        }

        [Test]
        public void Place_PositiveSide_IsTheRightHand()
        {
            var right = s_settings;
            right.SideMeters = 0.2f;
            Assert.That(PocketPlacement.Place(0f, 1.6f, 0f, 0f, right).X,
                Is.EqualTo(0.2f).Within(1e-4f));
            // Facing east (+X), right is -Z.
            Assert.That(PocketPlacement.Place(0f, 1.6f, 0f, 90f, right).Z,
                Is.EqualTo(-0.2f).Within(1e-4f));
        }

        [Test]
        public void Place_TurningTheHead_TurnsThePocketAroundIt()
        {
            var pocket = PocketPlacement.Place(0f, 1.6f, 0f, 90f, s_settings);   // facing east
            Assert.That(pocket.X, Is.EqualTo(0.1f).Within(1e-4f));        // forward 0.1 east
            Assert.That(pocket.Z, Is.EqualTo(0.2f).Within(1e-4f));        // left of east is +Z
            Assert.That(pocket.YawDegrees, Is.EqualTo(90f));
        }

        // Head axes after roll, then pitch (positive looks down), then yaw: Unity's Z, X, Y order.
        private static (float fx, float fz, float rx, float rz) Axes(
            float yawDegrees, float pitchDegrees, float rollDegrees)
        {
            const float toRad = (float)(System.Math.PI / 180.0);
            float cr = (float)System.Math.Cos(rollDegrees * toRad);
            float sr = (float)System.Math.Sin(rollDegrees * toRad);
            float cp = (float)System.Math.Cos(pitchDegrees * toRad);
            float sp = (float)System.Math.Sin(pitchDegrees * toRad);
            float cy = (float)System.Math.Cos(yawDegrees * toRad);
            float sy = (float)System.Math.Sin(yawDegrees * toRad);
            // Local forward (0,0,1) is untouched by roll; pitch then yaw turn it.
            var forward = (x: cp * sy, z: cp * cy);
            // Local right (1,0,0): roll tilts it to (cr, sr, 0); pitch moves y,z; yaw turns x,z.
            float rightY = sr * cp, rightZ = sr * sp;
            var right = (x: cr * cy + rightZ * sy, z: -cr * sy + rightZ * cy);
            return (forward.x, forward.z, right.x, right.z);
        }

        private static float YawOfHead(float yaw, float pitch, float roll, float fallback = 7f)
        {
            var a = Axes(yaw, pitch, roll);
            return PocketPlacement.YawOf(a.fx, a.fz, a.rx, a.rz, fallback);
        }

        [Test]
        public void YawOf_AnyPitchIncludingVerticalAndBeyond_KeepsTheBodyYaw()
        {
            foreach (var pitch in new[] { 0f, 30f, 85f, 90f, 100f, -90f, -100f })
                Assert.That(YawOfHead(40f, pitch, 0f), Is.EqualTo(40f).Within(0.01f),
                    $"pitch {pitch}");
        }

        [Test]
        public void YawOf_RollUpToSixtyDegreesPitch_KeepsTheBodyYaw()
        {
            foreach (var pitch in new[] { 0f, 30f, 60f })
            foreach (var roll in new[] { 0f, -30f, 30f })
                Assert.That(YawOfHead(40f, pitch, roll), Is.EqualTo(40f).Within(0.01f),
                    $"pitch {pitch} roll {roll}");
        }

        [Test]
        public void YawOf_NoHorizontalDirection_KeepsPreviousYaw()
            => Assert.That(PocketPlacement.YawOf(0f, 0f, 0f, 0f, 7f), Is.EqualTo(7f));

        [Test]
        public void IsNear_InsideDistanceTrue_OutsideFalse()
        {
            var pocket = PocketPlacement.Place(0f, 1.6f, 0f, 0f, s_settings);
            Assert.That(PocketPlacement.IsNear(
                pocket, pocket.X + 0.09f, pocket.Y, pocket.Z, s_settings), Is.True);
            Assert.That(PocketPlacement.IsNear(
                pocket, pocket.X, pocket.Y + 0.11f, pocket.Z, s_settings), Is.False);
        }
    }
}
