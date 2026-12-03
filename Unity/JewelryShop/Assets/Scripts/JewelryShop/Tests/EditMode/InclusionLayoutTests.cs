using System;
using System.Collections.Generic;
using System.Linq;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class InclusionLayoutTests
    {
        // Vertices of the Gem Model meshes (Stone4 = Round, Stone1 = Emerald), in centimeters as
        // imported. The Visual child's scale of 0.1 makes one unit 1 mm in the Gem Model.
        private static readonly float[] RoundMesh =
        {
            -21.3f,5.8f,-12.3f, -21.3f,5.8f,12.3f, -15.4f,17.8f,-8.9f, -15.4f,17.8f,8.9f,
            -1.2f,-28.6f,-0.7f, -1.2f,-28.6f,0.7f, 0,-28.6f,-1.3f, 0,-28.6f,1.3f,
            0,5.8f,-24.5f, 0,5.8f,24.5f, 0,17.8f,-17.8f, 0,17.8f,17.8f,
            1.2f,-28.6f,-0.7f, 1.2f,-28.6f,0.7f, 15.4f,17.8f,-8.9f, 15.4f,17.8f,8.9f,
            21.3f,5.8f,-12.3f, 21.3f,5.8f,12.3f,
        };

        private static readonly float[] EmeraldMesh =
        {
            -18.1f,13.4f,-0.5f, -18.1f,13.4f,0.5f, -17.8f,-12.2f,-0.5f, -17.8f,-12.2f,0.5f,
            -11.1f,8.9f,-3.6f, -11.1f,8.9f,3.7f, -10.9f,-7.7f,-3.7f, -10.9f,-7.7f,3.6f,
            0.1f,-24.8f,-0.5f, 0.1f,-24.8f,0.5f, 0.1f,-15.4f,-3.7f, 0.1f,-15.4f,3.6f,
            0.1f,16.5f,-3.6f, 0.1f,16.5f,3.7f, 0.1f,25.8f,-0.5f, 0.1f,25.8f,0.5f,
            11.1f,-7.7f,-3.7f, 11.1f,-7.7f,3.6f, 11.3f,8.9f,-3.6f, 11.3f,8.9f,3.7f,
            18f,-12.2f,-0.5f, 18f,-12.2f,0.5f, 18.2f,13.4f,-0.5f, 18.2f,13.4f,0.5f,
        };

        private static readonly InclusionCount[] EveryKind =
        {
            new InclusionCount(InclusionKind.Pinpoint, 6),
            new InclusionCount(InclusionKind.Needle, 4),
            new InclusionCount(InclusionKind.Silk, 5),
            new InclusionCount(InclusionKind.Feather, 4),
            new InclusionCount(InclusionKind.Cloud, 3),
        };

        private static readonly InclusionVec3 RoundSize = SizeOf(RoundMesh);

        private static InclusionVec3 SizeOf(float[] mesh)
        {
            var lo = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            var hi = new[] { float.MinValue, float.MinValue, float.MinValue };
            for (int i = 0; i < mesh.Length; i++)
            {
                lo[i % 3] = Math.Min(lo[i % 3], mesh[i]);
                hi[i % 3] = Math.Max(hi[i % 3], mesh[i]);
            }

            return new InclusionVec3(
                (hi[0] - lo[0]) * 0.001f, (hi[1] - lo[1]) * 0.001f, (hi[2] - lo[2]) * 0.001f);
        }

        private static IReadOnlyList<PlacedInclusion> Layout(
            int seed, params InclusionCount[] counts) =>
            InclusionLayout.Place(counts, seed, RoundSize);

        private static float[] LongAxis(PlacedInclusion p)
        {
            InclusionQuat q = p.Rotation;
            return new[]
            {
                2f * (q.X * q.Y - q.W * q.Z),
                1f - 2f * (q.X * q.X + q.Z * q.Z),
                2f * (q.Y * q.Z + q.W * q.X),
            };
        }

        private static float AngleDegrees(PlacedInclusion a, PlacedInclusion b)
        {
            float[] u = LongAxis(a), v = LongAxis(b);
            float dot = Math.Abs(u[0] * v[0] + u[1] * v[1] + u[2] * v[2]);
            return (float)(Math.Acos(Math.Min(1f, dot)) * 180.0 / Math.PI);
        }

        // The eight corners of the Inclusion's rotated box, relative to the bounding box center.
        private static IEnumerable<float[]> Corners(PlacedInclusion p)
        {
            InclusionQuat q = p.Rotation;
            for (int c = 0; c < 8; c++)
            {
                float x = (c & 1) == 0 ? -p.Size.X / 2 : p.Size.X / 2;
                float y = (c & 2) == 0 ? -p.Size.Y / 2 : p.Size.Y / 2;
                float z = (c & 4) == 0 ? -p.Size.Z / 2 : p.Size.Z / 2;
                // v + 2w(u x v) + 2 u x (u x v)
                float tx = 2 * (q.Y * z - q.Z * y);
                float ty = 2 * (q.Z * x - q.X * z);
                float tz = 2 * (q.X * y - q.Y * x);
                yield return new[]
                {
                    p.Position.X + x + q.W * tx + (q.Y * tz - q.Z * ty),
                    p.Position.Y + y + q.W * ty + (q.Z * tx - q.X * tz),
                    p.Position.Z + z + q.W * tz + (q.X * ty - q.Y * tx),
                };
            }
        }

        // The stone itself: the convex hull of the mesh, as inward-facing planes.
        private static List<float[]> HullPlanes(float[] mesh)
        {
            var lo = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            var hi = new[] { float.MinValue, float.MinValue, float.MinValue };
            for (int i = 0; i < mesh.Length; i++)
            {
                lo[i % 3] = Math.Min(lo[i % 3], mesh[i]);
                hi[i % 3] = Math.Max(hi[i % 3], mesh[i]);
            }

            var pts = new List<double[]>();
            for (int i = 0; i < mesh.Length; i += 3)
            {
                pts.Add(new[]
                {
                    (mesh[i] - (lo[0] + hi[0]) / 2) * 0.001,
                    (mesh[i + 1] - (lo[1] + hi[1]) / 2) * 0.001,
                    (mesh[i + 2] - (lo[2] + hi[2]) / 2) * 0.001,
                });
            }

            var planes = new List<float[]>();
            for (int a = 0; a < pts.Count; a++)
            for (int b = a + 1; b < pts.Count; b++)
            for (int c = b + 1; c < pts.Count; c++)
            {
                double[] u = Sub(pts[b], pts[a]), w = Sub(pts[c], pts[a]);
                double[] n =
                {
                    u[1] * w[2] - u[2] * w[1],
                    u[2] * w[0] - u[0] * w[2],
                    u[0] * w[1] - u[1] * w[0],
                };
                double len = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
                if (len < 1e-12) continue;
                for (int k = 0; k < 3; k++) n[k] /= len;
                double off = n[0] * pts[a][0] + n[1] * pts[a][1] + n[2] * pts[a][2];
                double max = double.MinValue, min = double.MaxValue;
                foreach (double[] p in pts)
                {
                    double s = n[0] * p[0] + n[1] * p[1] + n[2] * p[2] - off;
                    max = Math.Max(max, s);
                    min = Math.Min(min, s);
                }

                if (max <= 1e-7)
                    planes.Add(new[] { (float)n[0], (float)n[1], (float)n[2], (float)off });
                else if (min >= -1e-7)
                    planes.Add(new[] { (float)-n[0], (float)-n[1], (float)-n[2], (float)-off });
            }

            return planes;
        }

        private static double[] Sub(double[] a, double[] b) =>
            new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };

        private static bool Inside(List<float[]> planes, float[] p) =>
            planes.All(pl => pl[0] * p[0] + pl[1] * p[1] + pl[2] * p[2] <= pl[3] + 1e-7f);

        [Test]
        public void Place_SameInput_SameResult()
        {
            var first = Layout(7, EveryKind);
            var second = Layout(7, EveryKind);
            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Place_DifferentSeeds_Differ()
        {
            Assert.That(Layout(1, EveryKind), Is.Not.EqualTo(Layout(2, EveryKind)));
        }

        [Test]
        public void Place_FixedSeed_GivesFixedPlacement()
        {
            // Pins the generator: a change here changes every Gem's Inclusions on every device.
            PlacedInclusion first = Layout(42, new InclusionCount(InclusionKind.Pinpoint, 1))[0];
            Assert.That(first.Position.X, Is.EqualTo(-0.004311f).Within(0.0001f));
            Assert.That(first.Position.Y, Is.EqualTo(-0.005039f).Within(0.0001f));
            Assert.That(first.Position.Z, Is.EqualTo(0.00108f).Within(0.0001f));
        }

        [Test]
        public void Place_Counts_GivesTheRequestedKindsAndCounts()
        {
            var placed = Layout(3, EveryKind);
            foreach (InclusionCount entry in EveryKind)
            {
                Assert.That(
                    placed.Count(p => p.Kind == entry.Kind),
                    Is.EqualTo(entry.Count),
                    entry.Kind.ToString());
            }

            Assert.That(placed.Count, Is.EqualTo(EveryKind.Sum(e => e.Count)));
        }

        [Test]
        public void Place_EmptyList_GivesNone()
        {
            Assert.That(Layout(3), Is.Empty);
        }

        [Test]
        public void Place_NullList_GivesNone()
        {
            Assert.That(InclusionLayout.Place(null, 3, RoundSize), Is.Empty);
        }

        [TestCase(0)]
        [TestCase(-2)]
        public void Place_ZeroOrNegativeCount_PlacesNothingForIt(int count)
        {
            var placed = Layout(
                3,
                new InclusionCount(InclusionKind.Cloud, count),
                new InclusionCount(InclusionKind.Pinpoint, 2));
            Assert.That(
                placed.Select(p => p.Kind),
                Is.EqualTo(new[] { InclusionKind.Pinpoint, InclusionKind.Pinpoint }));
        }

        [TestCase(0f, 1f, 1f)]
        [TestCase(1f, -1f, 1f)]
        [TestCase(1f, 1f, float.NaN)]
        [TestCase(float.PositiveInfinity, 1f, 1f)]
        public void Place_SideNotAboveZero_PlacesNothing(float x, float y, float z)
        {
            var placed = InclusionLayout.Place(EveryKind, 3, new InclusionVec3(x, y, z));
            Assert.That(placed, Is.Empty);
        }

        [TestCase(GemCut.Round)]
        [TestCase(GemCut.Emerald)]
        public void Place_AnySeed_FullExtentInsideTheRealStone(GemCut cut)
        {
            float[] mesh = cut == GemCut.Round ? RoundMesh : EmeraldMesh;
            var stone = HullPlanes(mesh);
            InclusionVec3 size = SizeOf(mesh);
            for (int seed = -50; seed < 150; seed++)
            {
                foreach (PlacedInclusion p in InclusionLayout.Place(EveryKind, seed, size))
                {
                    foreach (float[] corner in Corners(p))
                    {
                        Assert.That(Inside(stone, corner), Is.True, $"{cut} seed {seed} {p.Kind}");
                    }
                }
            }
        }

        [TestCase(GemCut.Round)]
        [TestCase(GemCut.Emerald)]
        public void Place_AnySeed_FullExtentInsideTheInnerEllipsoid(GemCut cut)
        {
            InclusionVec3 size = SizeOf(cut == GemCut.Round ? RoundMesh : EmeraldMesh);
            for (int seed = 0; seed < 100; seed++)
            {
                foreach (PlacedInclusion p in InclusionLayout.Place(EveryKind, seed, size))
                {
                    foreach (float[] c in Corners(p))
                    {
                        float nx = c[0] / (InclusionLayout.InnerFraction * size.X / 2);
                        float ny = c[1] / (InclusionLayout.InnerFraction * size.Y / 2);
                        float nz = c[2] / (InclusionLayout.InnerFraction * size.Z / 2);
                        Assert.That(
                            nx * nx + ny * ny + nz * nz,
                            Is.LessThanOrEqualTo(1f),
                            $"{cut} seed {seed}");
                    }
                }
            }
        }

        [Test]
        public void Place_TooLittleRoomShrinksNotDrops()
        {
            var tiny = new InclusionVec3(0.001f, 0.001f, 0.001f);
            var placed = InclusionLayout.Place(EveryKind, 5, tiny);
            Assert.That(placed.Count, Is.EqualTo(EveryKind.Sum(e => e.Count)));
            Assert.That(placed.All(p => p.Size.Y > 0f && p.Size.Y < 0.001f));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(7)]
        public void Place_Silk_EveryNeedleCrossesAnotherAtSixtyDegrees(int count)
        {
            for (int seed = 0; seed < 30; seed++)
            {
                var silk = Layout(seed, new InclusionCount(InclusionKind.Silk, count));
                foreach (PlacedInclusion needle in silk)
                {
                    var crossing = silk.Where(o => !o.Equals(needle)
                        && o.Position.X == needle.Position.X
                        && o.Position.Y == needle.Position.Y
                        && o.Position.Z == needle.Position.Z);
                    Assert.That(
                        crossing,
                        Is.Not.Empty,
                        $"count {count} seed {seed}: a needle crosses nothing");
                    foreach (PlacedInclusion other in crossing)
                    {
                        Assert.That(
                            AngleDegrees(needle, other),
                            Is.EqualTo(60f).Within(0.1f),
                            $"count {count} seed {seed}");
                    }
                }
            }
        }

        [Test]
        public void Place_OneSilk_IsOneNeedle()
        {
            var silk = Layout(9, new InclusionCount(InclusionKind.Silk, 1));
            Assert.That(silk.Count, Is.EqualTo(1));
            Assert.That(silk[0].Size.Y, Is.GreaterThan(silk[0].Size.X * 5f), "thin and long");
        }
    }
}
