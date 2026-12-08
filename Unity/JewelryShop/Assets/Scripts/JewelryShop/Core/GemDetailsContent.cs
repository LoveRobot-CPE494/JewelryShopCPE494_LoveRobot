using System.Collections.Generic;
using System.Globalization;

namespace JewelryShop.Core
{
    /// <summary>One grade row of the Gem Details Panel: label, Grade Sentence, technical grade
    /// and an optional scale with the Gem's step on it.</summary>
    public readonly struct GemRow
    {
        /// <summary>Builds a row; a null <paramref name="scale"/> means the row has no dots.
        /// </summary>
        public GemRow(string label, string sentence, string grade,
            GradeScale scale = null, int step = -1, string tag = "")
        {
            Label = label ?? ""; Sentence = sentence ?? ""; Grade = grade ?? "";
            Scale = scale; Step = scale == null ? -1 : step; Tag = tag ?? "";
        }

        /// <summary>Row title: Cut, Color, Clarity or Carat.</summary>
        public string Label { get; }

        /// <summary>The plain-words line, e.g. "Looks completely white."</summary>
        public string Sentence { get; }

        /// <summary>The technical grade, e.g. "F · Colorless".</summary>
        public string Grade { get; }

        /// <summary>The scale to draw as dots; null when the row has none.</summary>
        public GradeScale Scale { get; }

        /// <summary>The Gem's step on <see cref="Scale"/>, 0 = worst; -1 without a scale.
        /// </summary>
        public int Step { get; }

        /// <summary>The Grade Tag text: the step's name.</summary>
        public string Tag { get; }

        /// <summary>Whether the row draws dots and a Grade Tag.</summary>
        public bool HasScale => Scale != null;
    }

    /// <summary>Everything the Gem Details Panel shows, built from <see cref="GemDetails"/>
    /// (spec #336). Pure text and numbers; the Storefront view draws them.</summary>
    public readonly struct GemDetailsContent
    {
        private const float GramsPerCarat = 0.2f;

        /// <summary>Builds the panel content. An empty or unknown grade gives its row no scale.
        /// </summary>
        public static GemDetailsContent Build(GemDetails details)
        {
            var info = new List<string>();
            if (details.Species.Length > 0) info.Add(details.Species);
            if (details.Mohs.Length > 0) info.Add("Mohs " + details.Mohs);
            if (details.Treatment.Length > 0) info.Add(details.Treatment);
            if (details.Origin.Length > 0) info.Add("from " + details.Origin);

            return new GemDetailsContent(
                FormatCarat(details.Carat) + " ct " + details.Name,
                string.Join(" · ", info),
                OrderPanelText.FormatBaht(details.PriceBaht),
                CutRow(details), ColorRow(details), ClarityRow(details),
                CaratRow(details.Carat));
        }

        private GemDetailsContent(string headline, string info, string price,
            GemRow cut, GemRow color, GemRow clarity, GemRow carat)
        {
            Headline = headline; Info = info; Price = price;
            Cut = cut; Color = color; Clarity = clarity; Carat = carat;
        }

        /// <summary>Carat and name, e.g. "0.5 ct Round Diamond".</summary>
        public string Headline { get; }

        /// <summary>Species · Mohs · Treatment · origin, e.g. "Beryl · Mohs 7.5–8 · Oiled (minor)
        /// · from Colombia"; parts the Gem lacks are left out.</summary>
        public string Info { get; }

        /// <summary>The Price text, baht format.</summary>
        public string Price { get; }

        /// <summary>The Cut row.</summary>
        public GemRow Cut { get; }

        /// <summary>The Color row.</summary>
        public GemRow Color { get; }

        /// <summary>The Clarity row.</summary>
        public GemRow Clarity { get; }

        /// <summary>The Carat row.</summary>
        public GemRow Carat { get; }

        /// <summary>The whole panel as plain lines (headline, info, Price, one line per row);
        /// the stand-in for panels without rows.</summary>
        public string ToPlainText()
        {
            var lines = new List<string> { Headline, Info, Price };
            foreach (var row in new[] { Cut, Color, Clarity, Carat })
                lines.Add(row.Label + ": " + row.Grade
                    + (row.Sentence.Length > 0 ? " (" + row.Sentence + ")" : ""));
            return string.Join("\n", lines);
        }

        private static GemRow CutRow(GemDetails d)
        {
            string cutGrade = d.CutGrade.Trim();
            string cutName = d.Key.Cut + " cut";
            if (GradeScale.Cut.TryRow("Cut", cutGrade, cutName + " · " + cutGrade, out var row))
                return row;
            // A colored Gem has no Cut Grade: the sentence comes from the cut's name.
            return new GemRow("Cut", d.Key.Cut == GemCut.Round
                ? "Classic round facets that give the most sparkle."
                : "Long, stepped facets that show off the color.", cutName);
        }

        private static GemRow ColorRow(GemDetails d)
        {
            string grade = d.ColorGrade.Trim();
            string quality = d.ColorQuality.Trim();
            if (ColorGradeScale.TryNormalize(grade, out char letter))
            {
                bool isBelowK = letter > 'K';
                int step = isBelowK ? 0 : GradeScale.Color.IndexOf(letter.ToString());
                string group = ColorGradeScale.Group(grade);
                return new GemRow("Color",
                    isBelowK ? GradeScale.ColorBelowKSentence : GradeScale.Color.Sentence(step),
                    letter + " · " + char.ToUpperInvariant(group[0]) + group.Substring(1),
                    GradeScale.Color, step,
                    isBelowK ? GradeScale.Color.StartLabel : letter.ToString());
            }
            string text = grade.Length > 0 ? grade
                : (quality.Length > 0 ? quality : d.Key.Color.ToString());
            return new GemRow("Color",
                quality.Length > 0 ? "Looks " + quality.ToLowerInvariant() + " in the light." : "",
                text);
        }

        private static GemRow ClarityRow(GemDetails d)
        {
            string clarity = d.Clarity.Trim();
            foreach (var scale in new[] { GradeScale.Clarity, GradeScale.ColoredClarity })
            {
                if (scale.TryRow("Clarity", clarity, clarity, out var row)) return row;
            }
            return new GemRow("Clarity", "", clarity);
        }

        // 1 carat = 0.2 g.
        private static GemRow CaratRow(float carat)
        {
            // Round first: float noise makes 5 ct a hair over 1 g.
            float g = (float)System.Math.Round(carat * GramsPerCarat, 2);
            string grams = g.ToString("0.##", CultureInfo.InvariantCulture);
            string lead = carat == 0.5f ? "Half a carat"
                : FormatCarat(carat) + (carat == 1f ? " carat" : " carats");
            return new GemRow("Carat",
                lead + ": " + grams + (g > 1f ? " grams." : " gram."),
                FormatCarat(carat) + " ct");
        }

        internal static string FormatCarat(float carat) =>
            carat.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
