using System;

namespace JewelryShop.Core
{
    /// <summary>The kinds of natural mark inside a Gem. Catalog entries save these values, so add
    /// new kinds at the end.</summary>
    public enum InclusionKind { Pinpoint, Needle, Silk, Feather, Cloud }

    /// <summary>How many Inclusions of one kind a Gem has. Fields are public so that Unity can
    /// save them in a Gem Catalog Entry.</summary>
    [Serializable]
    public struct InclusionCount
    {
        /// <summary>The kind of Inclusion.</summary>
        public InclusionKind Kind;

        /// <summary>How many of them.</summary>
        public int Count;

        /// <summary>This many Inclusions of this kind.</summary>
        public InclusionCount(InclusionKind kind, int count) { Kind = kind; Count = count; }
    }
}
