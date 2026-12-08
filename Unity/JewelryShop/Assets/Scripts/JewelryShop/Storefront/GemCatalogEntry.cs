using System;
using System.Collections.Generic;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The catalog facts of one Cut + Color; Gem Models and Gem Details
    /// (ADR-0013) read it.</summary>
    [CreateAssetMenu(menuName = "JewelryShop/Gem Catalog Entry")]
    public class GemCatalogEntry : ScriptableObject
    {
        [SerializeField] private string _gemName;
        [SerializeField] private GemCut _cut;
        [SerializeField] private GemColor _color;
        [SerializeField] private float _carat;
        [SerializeField] private string _clarity;
        [SerializeField] private string _origin;
        [SerializeField] private int _priceBaht;
        [SerializeField] private int _startingStockCount = 2;
        [Tooltip("Tray Hole ids of the real Gem Tray holding this Gem. Each hole belongs to one "
            + "Gem. Empty until filled in; once Robot Status arrives, a Gem with no hole is "
            + "sold out.")]
        [SerializeField] private int[] _trayHoleIds = Array.Empty<int>();

        [Tooltip("Colored Gems: the color in words, e.g. Royal blue. Leave empty when the Gem "
            + "has a Color Grade.")]
        [SerializeField] private string _colorQuality;
        [Tooltip("Diamond only: the D-Z Color Grade letter. Empty for every other Gem.")]
        [SerializeField] private string _colorGrade;
        [Tooltip("Diamond only: the Cut Grade, e.g. Excellent. Empty for every other Gem.")]
        [SerializeField] private string _cutGrade;
        [Tooltip("Plain words after the Clarity, e.g. minor inclusions at 10x.")]
        [SerializeField] private string _clarityExplanation;
        [Tooltip("The mineral, e.g. Corundum (the headline already names the gem).")]
        [SerializeField] private string _species;
        [Tooltip("Mohs hardness as text, e.g. 7.5–8.")]
        [SerializeField] private string _mohs;
        [Tooltip("Treatment in plain words, never trade codes, e.g. Heated.")]
        [SerializeField] private string _treatment;
        [Tooltip("Non-zero seed that places this Gem's Inclusions the same way every time.")]
        [SerializeField] private int _inclusionSeed;
        [SerializeField] private InclusionCount[] _inclusions;

        /// <summary>This entry's facts, as Gem Details and the Certificate read them.</summary>
        public GemDetails Details => new GemDetails(
            GemName, Key, Carat, Clarity, PriceBaht, ColorQuality, ColorGrade, CutGrade,
            ClarityExplanation, Species, Mohs, Treatment, Origin);

        /// <summary>Display name only; code never identifies a Gem by it.</summary>
        public string GemName => _gemName;

        /// <summary>Cut + Color: the Gem's identity.</summary>
        public GemKey Key => new GemKey(_cut, _color);

        /// <summary>Weight in carats.</summary>
        public float Carat => _carat;

        /// <summary>Clarity grade as shown to the Customer, e.g. "VS1".</summary>
        public string Clarity => _clarity;

        /// <summary>Where the gem comes from.</summary>
        public string Origin => _origin;

        /// <summary>Price of one Gem in baht.</summary>
        public int PriceBaht => _priceBaht;

        /// <summary>Stock Count at app start (ADR-0011).</summary>
        public int StartingStockCount => _startingStockCount;

        /// <summary>Tray Hole ids this Gem is paired with; empty by default. Each hole belongs
        /// to one Gem (a hole paired to two Gems is counted for both).</summary>
        public IReadOnlyList<int> TrayHoleIds => _trayHoleIds ?? Array.Empty<int>();

        /// <summary>Stock Count now (ADR-0045): from the Gem Tray once Robot Status arrived.
        /// With no <paramref name="stockCounts"/> it is the catalog's starting
        /// number.</summary>
        public int StockCountIn(StockCounts stockCounts) => stockCounts == null
            ? StartingStockCount
            : stockCounts.StockCount(Key, TrayHoleIds, StartingStockCount);

        /// <summary>Color in words for a colored Gem; empty for the Diamond.</summary>
        public string ColorQuality => _colorQuality ?? "";

        /// <summary>D-Z Color Grade letter; empty unless the Gem is the Diamond.</summary>
        public string ColorGrade => _colorGrade ?? "";

        /// <summary>Cut Grade; empty unless the Gem is the Diamond.</summary>
        public string CutGrade => _cutGrade ?? "";

        /// <summary>Plain-words meaning of the Clarity, without brackets.</summary>
        public string ClarityExplanation => _clarityExplanation ?? "";

        /// <summary>The mineral, e.g. "Corundum".</summary>
        public string Species => _species ?? "";

        /// <summary>Mohs hardness as text, e.g. "7.5–8".</summary>
        public string Mohs => _mohs ?? "";

        /// <summary>Treatment in plain words, e.g. "Heated".</summary>
        public string Treatment => _treatment ?? "";

        /// <summary>Seed for the Loupe View's Inclusion layout.</summary>
        public int InclusionSeed => _inclusionSeed;

        /// <summary>Kind and count of each Inclusion the Loupe View draws.</summary>
        public InclusionCount[] Inclusions => _inclusions ?? new InclusionCount[0];
    }
}
