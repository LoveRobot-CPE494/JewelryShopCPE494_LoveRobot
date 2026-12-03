using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>A plain 3D vector for Inclusion data; Core has no engine types.</summary>
    public readonly struct InclusionVec3
    {
        /// <summary>X component.</summary>
        public readonly float X;
        /// <summary>Y component.</summary>
        public readonly float Y;
        /// <summary>Z component.</summary>
        public readonly float Z;

        /// <summary>A vector from its components.</summary>
        public InclusionVec3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    /// <summary>A rotation as quaternion components, in the order of Unity's Quaternion.</summary>
    public readonly struct InclusionQuat
    {
        /// <summary>X component.</summary>
        public readonly float X;
        /// <summary>Y component.</summary>
        public readonly float Y;
        /// <summary>Z component.</summary>
        public readonly float Z;
        /// <summary>W component.</summary>
        public readonly float W;

        /// <summary>A rotation from its components.</summary>
        public InclusionQuat(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
    }

    /// <summary>One placed Inclusion. Its mesh is a unit shape whose long axis is local Y; scale
    /// the unit shape by <see cref="Size"/>, rotate it, then move it to
    /// <see cref="Position"/>.</summary>
    public readonly struct PlacedInclusion
    {
        /// <summary>The kind of Inclusion.</summary>
        public readonly InclusionKind Kind;
        /// <summary>The center, relative to the center of the Gem's bounding box.</summary>
        public readonly InclusionVec3 Position;
        /// <summary>How the Inclusion is turned.</summary>
        public readonly InclusionQuat Rotation;
        /// <summary>The full extent along its own axes, before rotation.</summary>
        public readonly InclusionVec3 Size;

        /// <summary>A placed Inclusion.</summary>
        public PlacedInclusion(
            InclusionKind kind, InclusionVec3 position, InclusionQuat rotation, InclusionVec3 size)
        {
            Kind = kind; Position = position; Rotation = rotation; Size = size;
        }
    }

    /// <summary>
    /// Places a Gem's Inclusions: the same input always gives the same result, on every runtime.
    /// </summary>
    /// <remarks>
    /// Inner part: the ellipsoid centered on the Gem's bounding box whose semi-axes are
    /// <see cref="InnerFraction"/> of the box's half sizes. A Gem narrows to its culet, so the box
    /// is too loose; at 0.45 the ellipsoid stays inside the real stone of both Cuts (Round,
    /// Emerald)
    /// with margin. Every Inclusion's full extent (its rotated box corners) lies inside it:
    /// an Inclusion that would stick out is scaled down about the Gem's center, never moved out.
    /// Silk is laid in crossing groups: two needles sharing one center at 60 degrees, or three
    /// (like rutile) when the count is odd and above 1; one silk alone is a single needle.
    /// </remarks>
    public static class InclusionLayout
    {
        /// <summary>The inner part's semi-axes, as a share of half the Gem's bounding box.
        /// </summary>
        public const float InnerFraction = 0.45f;

        private const int Attempts = 12;
        private const float SilkAngleRadians = (float)(Math.PI / 3.0);

        /// <summary>
        /// The Inclusions for these counts. A null list, counts of zero or less, or a Gem size with
        /// any side not above zero (or not a number) places nothing; the caller warns about a bad
        /// size.
        /// </summary>
        public static IReadOnlyList<PlacedInclusion> Place(
            IReadOnlyList<InclusionCount> counts, int seed, InclusionVec3 gemSize)
        {
            var result = new List<PlacedInclusion>();
            if (counts == null || !(gemSize.X > 0f && gemSize.Y > 0f && gemSize.Z > 0f)
                || float.IsInfinity(gemSize.X) || float.IsInfinity(gemSize.Y)
                || float.IsInfinity(gemSize.Z))
            {
                return result;
            }

            var rng = new Rng(seed);
            foreach (InclusionCount entry in counts)
            {
                int left = entry.Count;
                while (left > 0)
                {
                    int groupSize = 1;
                    if (entry.Kind == InclusionKind.Silk && left > 1)
                    {
                        groupSize = left == 3 ? 3 : 2;
                    }

                    PlaceGroup(entry.Kind, groupSize, rng, gemSize, result);
                    left -= groupSize;
                }
            }

            return result;
        }

        private static void PlaceGroup(
            InclusionKind kind, int groupSize, Rng rng, InclusionVec3 gemSize,
            List<PlacedInclusion> result)
        {
            float semiX = InnerFraction * gemSize.X * 0.5f;
            float semiY = InnerFraction * gemSize.Y * 0.5f;
            float semiZ = InnerFraction * gemSize.Z * 0.5f;

            Box[] best = null;
            float bestFit = -1f;
            for (int attempt = 0; attempt < Attempts && bestFit < 1f; attempt++)
            {
                var center = RandomInBall(rng);
                center = new V(center.X * semiX, center.Y * semiY, center.Z * semiZ);
                Box[] group = MakeGroup(kind, groupSize, rng, gemSize, center);
                float fit = FitFactor(group, semiX, semiY, semiZ);
                if (fit > bestFit) { bestFit = fit; best = group; }
            }

            float scale = Math.Min(1f, bestFit);
            foreach (Box box in best)
            {
                result.Add(new PlacedInclusion(
                    kind,
                    new InclusionVec3(
                        box.Center.X * scale, box.Center.Y * scale, box.Center.Z * scale),
                    new InclusionQuat(
                        box.Rotation.X, box.Rotation.Y, box.Rotation.Z, box.Rotation.W),
                    new InclusionVec3(box.Size.X * scale, box.Size.Y * scale, box.Size.Z * scale)));
            }
        }

        // Sizes are shares of the mean side of the Gem's bounding box: x, y (long axis), z.
        private static V BaseSize(InclusionKind kind)
        {
            switch (kind)
            {
                case InclusionKind.Pinpoint: return new V(0.05f, 0.05f, 0.05f);
                case InclusionKind.Needle: return new V(0.012f, 0.30f, 0.012f);
                case InclusionKind.Silk: return new V(0.008f, 0.25f, 0.008f);
                case InclusionKind.Feather: return new V(0.18f, 0.25f, 0.012f);
                default: return new V(0.30f, 0.22f, 0.16f); // Cloud
            }
        }

        private static Box[] MakeGroup(
            InclusionKind kind, int groupSize, Rng rng, InclusionVec3 gemSize, V center)
        {
            float meanSide = (gemSize.X + gemSize.Y + gemSize.Z) / 3f;
            float jitter = rng.Range(0.75f, 1.25f);
            V b = BaseSize(kind);
            var size = new V(
                b.X * meanSide * jitter, b.Y * meanSide * jitter, b.Z * meanSide * jitter);

            // A long axis that follows the Gem's long sides keeps a thin Gem (the Emerald) from
            // shrinking every Inclusion.
            V dir = Normalize(new V(
                rng.Range(-1f, 1f) * gemSize.X,
                rng.Range(-1f, 1f) * gemSize.Y,
                rng.Range(-1f, 1f) * gemSize.Z), new V(0f, 1f, 0f));

            var boxes = new Box[groupSize];
            if (kind == InclusionKind.Silk && groupSize > 1)
            {
                // Needles turn about the Gem's thinnest axis, so a flat Gem keeps them in its
                // plane.
                V thin = gemSize.X <= gemSize.Y && gemSize.X <= gemSize.Z ? new V(1f, 0f, 0f)
                    : gemSize.Y <= gemSize.Z ? new V(0f, 1f, 0f) : new V(0f, 0f, 1f);
                V axis = Normalize(
                    Sub(thin, Scale(dir, Dot(thin, dir))),
                    Normalize(Cross(dir, new V(1f, 0.37f, 0.11f)), new V(0f, 0f, 1f)));
                V side = Cross(axis, dir);
                for (int i = 0; i < groupSize; i++)
                {
                    float angle = SilkAngleRadians * i;
                    V d = Add(
                        Scale(dir, (float)Math.Cos(angle)), Scale(side, (float)Math.Sin(angle)));
                    boxes[i] = new Box(center, TurnLongAxisTo(d, rng.Range(0f, 6.2831853f)), size);
                }
            }
            else
            {
                boxes[0] = new Box(center, TurnLongAxisTo(dir, rng.Range(0f, 6.2831853f)), size);
            }

            return boxes;
        }

        // The factor (above 1 when there is room) that brings the farthest corner onto the
        // inner part.
        private static float FitFactor(Box[] group, float semiX, float semiY, float semiZ)
        {
            float worst = 0f;
            foreach (Box box in group)
            {
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new V(
                        (corner & 1) == 0 ? -box.Size.X * 0.5f : box.Size.X * 0.5f,
                        (corner & 2) == 0 ? -box.Size.Y * 0.5f : box.Size.Y * 0.5f,
                        (corner & 4) == 0 ? -box.Size.Z * 0.5f : box.Size.Z * 0.5f);
                    V p = Add(box.Center, Rotate(box.Rotation, local));
                    float nx = p.X / semiX, ny = p.Y / semiY, nz = p.Z / semiZ;
                    worst = Math.Max(worst, (float)Math.Sqrt(nx * nx + ny * ny + nz * nz));
                }
            }

            // A margin keeps float rounding from putting a corner a hair outside.
            return worst <= 0f ? float.MaxValue : 0.999f / worst;
        }

        private static V RandomInBall(Rng rng)
        {
            while (true)
            {
                var p = new V(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f));
                if (Dot(p, p) <= 1f) return p;
            }
        }

        // Rotation taking local +Y to dir, then rolled about Y (applied first) by rollRadians.
        private static Q TurnLongAxisTo(V dir, float rollRadians)
        {
            Q toDir;
            float d = dir.Y;
            if (d < -0.99999f)
            {
                toDir = new Q(1f, 0f, 0f, 0f);
            }
            else
            {
                // Half-way vector method: the quaternion (1 + dot, cross) between Y and dir.
                toDir = NormalizeQ(new Q(dir.Z, 0f, -dir.X, 1f + d));
            }

            float half = rollRadians * 0.5f;
            return Mul(toDir, new Q(0f, (float)Math.Sin(half), 0f, (float)Math.Cos(half)));
        }

        private static V Rotate(Q q, V v)
        {
            var u = new V(q.X, q.Y, q.Z);
            V t = Scale(Cross(u, v), 2f);
            return Add(Add(v, Scale(t, q.W)), Cross(u, t));
        }

        private static Q Mul(Q a, Q b) => new Q(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        private static Q NormalizeQ(Q q)
        {
            float n = (float)Math.Sqrt(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W);
            return new Q(q.X / n, q.Y / n, q.Z / n, q.W / n);
        }

        private static V Normalize(V v, V fallback)
        {
            float n = (float)Math.Sqrt(Dot(v, v));
            return n < 1e-4f ? fallback : new V(v.X / n, v.Y / n, v.Z / n);
        }

        private static float Dot(V a, V b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        private static V Cross(V a, V b) =>
            new V(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        private static V Add(V a, V b) => new V(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        private static V Sub(V a, V b) => new V(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        private static V Scale(V a, float s) => new V(a.X * s, a.Y * s, a.Z * s);

        private readonly struct V
        {
            public readonly float X, Y, Z;
            public V(float x, float y, float z) { X = x; Y = y; Z = z; }
        }

        private readonly struct Q
        {
            public readonly float X, Y, Z, W;
            public Q(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        }

        private readonly struct Box
        {
            public readonly V Center;
            public readonly Q Rotation;
            public readonly V Size;
            public Box(V center, Q rotation, V size)
            {
                Center = center;
                Rotation = rotation;
                Size = size;
            }
        }

        // SplitMix64: fixed arithmetic, so the stream is the same on every runtime.
        private sealed class Rng
        {
            private ulong _state;

            public Rng(int seed) { _state = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL; }

            public float Range(float min, float max)
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return min + (max - min) * ((z >> 40) / 16777216f);
            }
        }
    }
}
