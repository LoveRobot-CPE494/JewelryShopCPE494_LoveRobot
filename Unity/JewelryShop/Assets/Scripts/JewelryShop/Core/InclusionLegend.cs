using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>The Loupe View's legend line, e.g. "Inclusions: pinpoints, needle" (ADR-0029).
    /// </summary>
    public static class InclusionLegend
    {
        /// <summary>The line for these counts: kinds in catalog order, plural unless the count is
        /// 1, a count of zero or less left out; "No inclusions" when none remain.</summary>
        public static string Line(IReadOnlyList<InclusionCount> counts)
        {
            var names = new List<string>();
            if (counts != null)
            {
                foreach (var entry in counts)
                    if (entry.Count > 0) names.Add(Name(entry.Kind, entry.Count));
            }
            return names.Count == 0 ? "No inclusions" : "Inclusions: " + string.Join(", ", names);
        }

        /// <summary>The kind and one plain line, e.g. "Needle: a thin crystal inside the stone".
        /// </summary>
        public static string Callout(InclusionKind kind)
        {
            var name = Name(kind, 1);
            return char.ToUpperInvariant(name[0]) + name.Substring(1) + ": " + PlainLine(kind);
        }

        private static string PlainLine(InclusionKind kind)
        {
            switch (kind)
            {
                case InclusionKind.Pinpoint: return "a tiny dot of crystal inside the stone";
                case InclusionKind.Needle: return "a thin crystal inside the stone";
                case InclusionKind.Silk: return "fine fibers that give the stone a soft sheen";
                case InclusionKind.Feather: return "a small crack that looks like a feather";
                default: return "a hazy patch of tiny specks";
            }
        }

        // Silk is a mass noun: no plural.
        private static string Name(InclusionKind kind, int count)
        {
            switch (kind)
            {
                case InclusionKind.Pinpoint: return count == 1 ? "pinpoint" : "pinpoints";
                case InclusionKind.Needle: return count == 1 ? "needle" : "needles";
                case InclusionKind.Silk: return "silk";
                case InclusionKind.Feather: return count == 1 ? "feather" : "feathers";
                default: return count == 1 ? "cloud" : "clouds";
            }
        }
    }
}
