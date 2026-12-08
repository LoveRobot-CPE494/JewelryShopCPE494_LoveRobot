using System.Linq;
using NUnit.Framework;
using JewelryShop.Core;
using JewelryShop.Storefront;
using UnityEditor;

namespace JewelryShop.Tests
{
    // Gem catalog (#76): the 11 entries exist, are distinct by Cut + Color, and match #74's table.
    [TestFixture]
    public class GemCatalogTests
    {
        private const string Folder = "Assets/Data/GemCatalog";
        private const int CatalogSize = 11;

        private static GemCatalogEntry[] Entries() =>
            AssetDatabase.FindAssets("t:GemCatalogEntry", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GemCatalogEntry>)
                .ToArray();

        [Test]
        public void Catalog_Loaded_HasElevenEntriesDistinctByCutAndColor()
        {
            var keys = Entries().Select(e => e.Key).ToArray();
            Assert.That(keys.Length, Is.EqualTo(CatalogSize));
            Assert.That(keys.Distinct().Count(), Is.EqualTo(CatalogSize), "duplicate Cut + Color");
        }

        [TestCase(GemCut.Round, GemColor.Red, "Ruby", 1.02f, "Eye-clean", "Mogok, Myanmar", 45900)]
        [TestCase(GemCut.Round, GemColor.Blue, "Blue Sapphire", 1.15f, "Eye-clean",
            "Sri Lanka", 38500)]
        [TestCase(GemCut.Round, GemColor.Clear, "Diamond", 0.50f, "VS1", "Botswana", 52000)]
        [TestCase(GemCut.Round, GemColor.Pink, "Pink Sapphire", 0.90f, "Eye-clean",
            "Madagascar", 21900)]
        [TestCase(GemCut.Round, GemColor.Purple, "Amethyst", 2.10f, "Eye-clean", "Brazil", 3900)]
        [TestCase(GemCut.Emerald, GemColor.Green, "Emerald", 1.30f, "Slightly included",
            "Colombia", 49000)]
        [TestCase(GemCut.Emerald, GemColor.Yellow, "Yellow Sapphire", 1.50f, "Eye-clean",
            "Chanthaburi, Thailand", 27500)]
        [TestCase(GemCut.Emerald, GemColor.Blue, "London Blue Topaz", 3.00f, "Eye-clean",
            "Brazil", 4500)]
        [TestCase(GemCut.Emerald, GemColor.Orange, "Citrine", 2.40f, "Eye-clean", "Brazil", 2900)]
        [TestCase(GemCut.Round, GemColor.Green, "Tsavorite", 0.85f, "Eye-clean", "Tsavo, Kenya",
            69000)]
        [TestCase(GemCut.Emerald, GemColor.Red, "Red Spinel", 1.10f, "Eye-clean",
            "Mogok, Myanmar", 58000)]
        public void Catalog_EntryForCutAndColor_MatchesTable(GemCut cut, GemColor color,
            string name, float carat, string clarity, string origin, int priceBaht)
        {
            var e = Entries().SingleOrDefault(x => x.Key.Equals(new GemKey(cut, color)));
            Assert.That(e, Is.Not.Null, $"{color} {cut}");
            Assert.That(e.GemName, Is.EqualTo(name));
            Assert.That(e.Carat, Is.EqualTo(carat).Within(0.001f));
            Assert.That(e.Clarity, Is.EqualTo(clarity));
            Assert.That(e.Origin, Is.EqualTo(origin));
            Assert.That(e.PriceBaht, Is.EqualTo(priceBaht));
            Assert.That(e.StartingStockCount, Is.EqualTo(2));
        }

        private const string NoneVisible = "no inclusions visible to the naked eye";
        private const string SlightlyVisible =
            "small inclusions you can see when you look closely";

        // 023 spec table: color line, clarity explanation and Inclusions of each Gem.
        [TestCase(GemCut.Round, GemColor.Clear, "", "F", "Excellent", "minor inclusions at 10x",
            "0:3,1:1")]
        [TestCase(GemCut.Round, GemColor.Blue, "Deep blue", "", "", NoneVisible,
            "0:2")]
        [TestCase(GemCut.Emerald, GemColor.Blue, "London blue", "", "", NoneVisible,
            "0:1")]
        [TestCase(GemCut.Round, GemColor.Red, "Deep red", "", "", NoneVisible,
            "2:5")]
        [TestCase(GemCut.Round, GemColor.Pink, "Vivid pink", "", "", NoneVisible,
            "2:4")]
        [TestCase(GemCut.Emerald, GemColor.Yellow, "Vivid yellow", "", "", NoneVisible,
            "2:4")]
        [TestCase(GemCut.Emerald, GemColor.Green, "Vivid green", "", "", SlightlyVisible,
            "3:3,4:1")]
        [TestCase(GemCut.Emerald, GemColor.Orange, "Golden orange", "", "", NoneVisible, "0:1")]
        [TestCase(GemCut.Round, GemColor.Purple, "Deep purple", "", "", NoneVisible, "0:2")]
        [TestCase(GemCut.Round, GemColor.Green, "Vivid green", "", "", NoneVisible, "0:2")]
        [TestCase(GemCut.Emerald, GemColor.Red, "Vivid red", "", "", NoneVisible, "0:1")]
        public void Catalog_EntryForCutAndColor_MatchesQualityTable(GemCut cut, GemColor color,
            string colorQuality, string colorGrade, string cutGrade, string explanation,
            string inclusions)
        {
            var e = Entries().Single(x => x.Key.Equals(new GemKey(cut, color)));
            Assert.That(e.ColorQuality, Is.EqualTo(colorQuality));
            Assert.That(e.ColorGrade, Is.EqualTo(colorGrade));
            Assert.That(e.CutGrade, Is.EqualTo(cutGrade));
            Assert.That(e.ClarityExplanation, Is.EqualTo(explanation));
            Assert.That(string.Join(",", e.Inclusions.Select(i => $"{(int)i.Kind}:{i.Count}")),
                Is.EqualTo(inclusions));
            Assert.That(e.InclusionSeed, Is.Not.Zero);
        }

        // #463: species, Mohs hardness and treatment of each Gem (the mineral, not the gem name).
        [TestCase(GemCut.Round, GemColor.Clear, "Diamond (carbon)", "10", "Untreated")]
        [TestCase(GemCut.Round, GemColor.Blue, "Corundum", "9", "Heated")]
        [TestCase(GemCut.Round, GemColor.Red, "Corundum", "9", "Heated")]
        [TestCase(GemCut.Round, GemColor.Pink, "Corundum", "9", "Heated")]
        [TestCase(GemCut.Emerald, GemColor.Yellow, "Corundum", "9", "Heated")]
        [TestCase(GemCut.Emerald, GemColor.Green, "Beryl", "7.5–8", "Oiled (minor)")]
        [TestCase(GemCut.Emerald, GemColor.Blue, "Topaz", "8", "Irradiated, then heated")]
        [TestCase(GemCut.Emerald, GemColor.Orange, "Quartz", "7", "Heated")]
        [TestCase(GemCut.Round, GemColor.Purple, "Quartz", "7", "No known treatment")]
        [TestCase(GemCut.Round, GemColor.Green, "Garnet (grossular)", "7–7.5", "None")]
        [TestCase(GemCut.Emerald, GemColor.Red, "Spinel", "8", "None")]
        public void Catalog_EntryForCutAndColor_MatchesSpeciesMohsTreatment(GemCut cut,
            GemColor color, string species, string mohs, string treatment)
        {
            var e = Entries().Single(x => x.Key.Equals(new GemKey(cut, color)));
            Assert.That(e.Species, Is.EqualTo(species));
            Assert.That(e.Mohs, Is.EqualTo(mohs));
            Assert.That(e.Treatment, Is.EqualTo(treatment));
        }

        [Test]
        public void Catalog_Loaded_OnlyTheDiamondHasGradesAndSeedsDiffer()
        {
            var entries = Entries();
            var graded = entries.Where(e => e.ColorGrade != "" || e.CutGrade != "").ToArray();
            Assert.That(graded.Select(e => e.GemName), Is.EqualTo(new[] { "Diamond" }));
            Assert.That(entries.Select(e => e.InclusionSeed).Distinct().Count(),
                Is.EqualTo(CatalogSize));
        }

        // Fallback pairing (ADR-0045 amendment): used until Robot Status names the holes.
        [TestCase(GemCut.Round, GemColor.Red, "1,2")]
        [TestCase(GemCut.Emerald, GemColor.Red, "3,4")]
        [TestCase(GemCut.Emerald, GemColor.Blue, "6,5")]
        [TestCase(GemCut.Round, GemColor.Blue, "8,7")]
        [TestCase(GemCut.Round, GemColor.Green, "9,10")]
        [TestCase(GemCut.Emerald, GemColor.Green, "11,12")]
        [TestCase(GemCut.Round, GemColor.Clear, "")]
        [TestCase(GemCut.Round, GemColor.Pink, "")]
        [TestCase(GemCut.Round, GemColor.Purple, "")]
        [TestCase(GemCut.Emerald, GemColor.Orange, "")]
        [TestCase(GemCut.Emerald, GemColor.Yellow, "")]
        public void Catalog_EntryForCutAndColor_HasTheFallbackTrayHoles(GemCut cut, GemColor color,
            string holes)
        {
            var e = Entries().Single(x => x.Key.Equals(new GemKey(cut, color)));
            Assert.That(string.Join(",", e.TrayHoleIds), Is.EqualTo(holes));
        }

        [Test]
        public void TrayHoleIds_NewEntry_IsEmpty()
        {
            var entry = UnityEngine.ScriptableObject.CreateInstance<GemCatalogEntry>();
            try { Assert.That(entry.TrayHoleIds, Is.Empty); }
            finally { UnityEngine.Object.DestroyImmediate(entry); }
        }

        [Test]
        public void StockCountIn_NoStockCounts_IsTheStartingStockCount()
        {
            var entry = UnityEngine.ScriptableObject.CreateInstance<GemCatalogEntry>();
            try { Assert.That(entry.StockCountIn(null), Is.EqualTo(entry.StartingStockCount)); }
            finally { UnityEngine.Object.DestroyImmediate(entry); }
        }
    }
}
