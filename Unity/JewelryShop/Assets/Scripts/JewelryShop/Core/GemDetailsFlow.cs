using System;
using System.Collections.Generic;
using System.Globalization;

namespace JewelryShop.Core
{
    /// <summary>The catalog facts the Gem Details Panel shows (ADR-0013), copied from a
    /// Gem Catalog Entry so Core stays free of Unity types.</summary>
    public readonly struct GemDetails
    {
        /// <summary>Copies one Gem Catalog Entry's facts. The quality texts are empty when the
        /// Gem has none (a colored Gem has no Color Grade or Cut Grade).</summary>
        public GemDetails(
            string name, GemKey key, float carat, string clarity, string origin, int priceBaht,
            string colorQuality = "", string colorGrade = "", string cutGrade = "",
            string clarityExplanation = "")
        {
            Name = name; Key = key; Carat = carat; Clarity = clarity; Origin = origin;
            PriceBaht = priceBaht;
            ColorQuality = colorQuality ?? ""; ColorGrade = colorGrade ?? "";
            CutGrade = cutGrade ?? ""; ClarityExplanation = clarityExplanation ?? "";
        }

        /// <summary>Display name, the panel heading.</summary>
        public string Name { get; }

        /// <summary>Cut + Color: the Gem's identity.</summary>
        public GemKey Key { get; }

        /// <summary>Weight in carats.</summary>
        public float Carat { get; }

        /// <summary>Clarity grade, e.g. "VS1".</summary>
        public string Clarity { get; }

        /// <summary>Where the gem comes from.</summary>
        public string Origin { get; }

        /// <summary>Price of one Gem in baht.</summary>
        public int PriceBaht { get; }

        /// <summary>Color in words for a colored Gem; empty for the Diamond.</summary>
        public string ColorQuality { get; }

        /// <summary>D-Z Color Grade letter; empty for a colored Gem.</summary>
        public string ColorGrade { get; }

        /// <summary>Cut Grade; empty for a colored Gem.</summary>
        public string CutGrade { get; }

        /// <summary>Plain words after the Clarity; empty when there are none.</summary>
        public string ClarityExplanation { get; }

        /// <summary>Panel text: the name as heading, the facts and quality lines, the Price
        /// last. A quality line with no data is left out.</summary>
        public string[] Lines()
        {
            var lines = new List<string>
            {
                Name,
                "Cut: " + Key.Cut,
                "Color: " + Key.Color,
            };
            if (ColorGrade.Length > 0)
                lines.Add("Color Grade: " + ColorGrade + " (" + ColorGroup(ColorGrade) + ")");
            else if (ColorQuality.Length > 0) lines.Add("Color quality: " + ColorQuality);
            if (CutGrade.Length > 0) lines.Add("Cut Grade: " + CutGrade);
            lines.Add("Carat: " + Carat.ToString("0.##", CultureInfo.InvariantCulture));
            lines.Add(ClarityExplanation.Length > 0
                ? "Clarity: " + Clarity + " (" + ClarityExplanation + ")"
                : "Clarity: " + Clarity);
            lines.Add("Origin: " + Origin);
            lines.Add(OrderPanelText.FormatBaht(PriceBaht));
            return lines.ToArray();
        }

        // GIA groups; a letter outside D-Z reads "ungrouped" rather than a wrong group.
        private static string ColorGroup(string grade)
        {
            char letter = char.ToUpperInvariant(grade[0]);
            if (letter >= 'D' && letter <= 'F') return "colorless";
            if (letter >= 'G' && letter <= 'J') return "near colorless";
            if (letter >= 'K' && letter <= 'M') return "faint";
            if (letter >= 'N' && letter <= 'R') return "very light";
            if (letter >= 'S' && letter <= 'Z') return "light";
            return "ungrouped";
        }
    }

    /// <summary>When the Gem Details Panel is open: A toggles it while a Gem Model is held;
    /// letting go closes it. <see cref="Opened"/> is the hook for the opening effects.</summary>
    public sealed class GemDetailsFlow
    {
        private GemDetails? _held;
        private bool _hasOpened;

        /// <summary>Raised each time the panel opens, with the entry it shows.</summary>
        public event Action<GemDetails> Opened;

        /// <summary>Whether the Gem Details Panel is showing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The entry on show; meaningful while <see cref="IsOpen"/>.</summary>
        public GemDetails Shown { get; private set; }

        /// <summary>Whether the "Press A for details" hint belongs on screen: a Gem Model is held
        /// and the panel has never been opened this session (004-03).</summary>
        public bool ShowsHint => _held != null && !_hasOpened;

        /// <summary>A Gem Model was grabbed; the panel starts closed for it.</summary>
        public void Grabbed(GemDetails details)
        {
            _held = details;
            IsOpen = false;
        }

        /// <summary>The Gem Model was let go; the panel closes.</summary>
        public void Released()
        {
            _held = null;
            IsOpen = false;
        }

        /// <summary>A toggles the panel while a Gem Model is held; otherwise does nothing.</summary>
        public void APressed()
        {
            if (IsOpen) { IsOpen = false; return; }
            if (_held == null) return;
            Shown = _held.Value;
            IsOpen = true;
            _hasOpened = true;
            Opened?.Invoke(Shown);
        }
    }
}
