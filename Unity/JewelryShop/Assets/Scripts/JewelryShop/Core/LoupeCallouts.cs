using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>One named part of a Cut with its plain line. <see cref="Fraction"/> is a point on
    /// the Gem as a share of its mesh bounding box: each axis -0.5 to 0.5 from the box center
    /// (the frame of <see cref="InclusionLayout"/>).</summary>
    public readonly struct CutPart
    {
        /// <summary>The part's name, e.g. "Table".</summary>
        public readonly string Name;
        /// <summary>One plain line about the part.</summary>
        public readonly string Line;
        /// <summary>The point as a share of the bounding box.</summary>
        public readonly InclusionVec3 Fraction;

        /// <summary>A part.</summary>
        public CutPart(string name, string line, InclusionVec3 fraction)
        {
            Name = name; Line = line; Fraction = fraction;
        }
    }

    /// <summary>A Loupe View callout: its label text and the point it names, relative to the
    /// center of the Gem's bounding box, in mesh units.</summary>
    public readonly struct LoupeCallout
    {
        /// <summary>The label text.</summary>
        public readonly string Text;
        /// <summary>The point the callout names.</summary>
        public readonly InclusionVec3 Point;

        /// <summary>A callout.</summary>
        public LoupeCallout(string text, InclusionVec3 point) { Text = text; Point = point; }
    }

    /// <summary>Builds the Loupe View's callouts (ADR-0029).</summary>
    public static class LoupeCallouts
    {
        /// <summary>The Cut's parts first, then one callout per Inclusion kind that is placed
        /// (anchored on its first placed Inclusion), at most <paramref name="cap"/>. A part with
        /// an empty name or line is skipped and does not use up the cap.</summary>
        public static IReadOnlyList<LoupeCallout> Build(IReadOnlyList<CutPart> parts,
            IReadOnlyList<PlacedInclusion> placed, InclusionVec3 gemSize, int cap)
        {
            var list = new List<LoupeCallout>();
            if (parts != null)
            {
                foreach (var part in parts)
                {
                    if (list.Count >= cap) return list;
                    if (string.IsNullOrWhiteSpace(part.Name) || string.IsNullOrWhiteSpace(part.Line))
                        continue;
                    list.Add(new LoupeCallout(part.Name + ": " + part.Line,
                        new InclusionVec3(part.Fraction.X * gemSize.X, part.Fraction.Y * gemSize.Y,
                            part.Fraction.Z * gemSize.Z)));
                }
            }
            if (placed == null) return list;
            var seen = new HashSet<InclusionKind>();
            foreach (var item in placed)
            {
                if (list.Count >= cap) break;
                if (!seen.Add(item.Kind)) continue;
                list.Add(new LoupeCallout(InclusionLegend.Callout(item.Kind), item.Position));
            }
            return list;
        }
    }
}
