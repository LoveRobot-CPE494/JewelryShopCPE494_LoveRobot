using System;
using System.Collections.Generic;
using System.Globalization;

namespace JewelryShop.Core
{
    /// <summary>A grade bar: where the marker sits (0 to 1) and the labels at its two ends.
    /// </summary>
    public readonly struct GradeBar
    {
        /// <summary>Builds a bar; <paramref name="position"/> runs 0 (start) to 1 (end).</summary>
        public GradeBar(float position, string startLabel, string endLabel)
        {
            Position = position; StartLabel = startLabel; EndLabel = endLabel;
        }

        /// <summary>0 at the start end of the bar to 1 at the other end.</summary>
        public float Position { get; }

        /// <summary>Text at the start end, e.g. "Poor".</summary>
        public string StartLabel { get; }

        /// <summary>Text at the far end, e.g. "Excellent".</summary>
        public string EndLabel { get; }
    }

    /// <summary>One 4C tile of the Gem Details Panel: label, text, an optional sub-line and an
    /// optional grade bar.</summary>
    public readonly struct GemTile
    {
        /// <summary>Builds a tile; a null <paramref name="bar"/> means the tile has no bar.
        /// </summary>
        public GemTile(string label, string text, string subLine = "", GradeBar? bar = null)
        {
            Label = label ?? ""; Text = text ?? ""; SubLine = subLine ?? ""; Bar = bar;
        }

        /// <summary>Tile title: Cut, Color, Clarity or Carat.</summary>
        public string Label { get; }

        /// <summary>The main text of the tile.</summary>
        public string Text { get; }

        /// <summary>Small text under the main text; empty when there is none.</summary>
        public string SubLine { get; }

        /// <summary>The grade bar; null when the tile has none.</summary>
        public GradeBar? Bar { get; }

        /// <summary>Whether the tile draws a grade bar.</summary>
        public bool HasBar => Bar.HasValue;
    }

    /// <summary>Everything the Gem Details Panel shows, built from <see cref="GemDetails"/>
    /// (spec #336). Pure text and numbers; the Storefront view draws them.</summary>
    public readonly struct GemDetailsContent
    {
        private static readonly string[] CutScale =
            { "Poor", "Fair", "Good", "Very Good", "Excellent" };

        private static readonly string[] ClarityScale =
            { "FL", "IF", "VVS1", "VVS2", "VS1", "VS2", "SI1", "SI2", "I1", "I2", "I3" };

        /// <summary>Builds the panel content. An empty or unknown grade gives its tile no bar.
        /// </summary>
        public static GemDetailsContent Build(GemDetails details)
        {
            string clarity = details.Clarity.Trim();
            string cutGrade = details.CutGrade.Trim();
            string colorGrade = details.ColorGrade.Trim();
            string colorQuality = details.ColorQuality.Trim();
            string carat = details.Carat.ToString("0.##", CultureInfo.InvariantCulture);

            bool hasColorBar = ColorGradeScale.TryNormalize(colorGrade, out char letter);
            string colorPart = hasColorBar
                ? letter.ToString()
                : (colorGrade.Length > 0 ? colorGrade : colorQuality);
            string colorText = hasColorBar
                ? colorPart + " · " + Capitalize(ColorGradeScale.Group(colorGrade))
                : (colorPart.Length > 0 ? colorPart : details.Key.Color.ToString());
            GradeBar? colorBar = null;
            if (ColorGradeScale.TryPosition(colorGrade, out float colorPosition))
                colorBar = new GradeBar(
                    colorPosition, ColorGradeScale.StartLabel, ColorGradeScale.EndLabel);

            var summary = new List<string>();
            foreach (var part in new[]
                { colorPart, clarity, cutGrade.Length > 0 ? cutGrade + " cut" : "" })
                if (part.Length > 0) summary.Add(part);

            return new GemDetailsContent(
                carat + " ct " + details.Name,
                string.Join(" · ", summary),
                OrderPanelText.FormatBaht(details.PriceBaht),
                new GemTile("Cut",
                    details.Key.Cut + " cut" + (cutGrade.Length > 0 ? " · " + cutGrade : ""), "",
                    BarOn(CutScale, cutGrade)),
                new GemTile("Color", colorText, "", colorBar),
                new GemTile("Clarity", clarity, details.ClarityExplanation.Trim(),
                    BarOn(ClarityScale, clarity)),
                new GemTile("Carat", carat + " ct"));
        }

        private GemDetailsContent(
            string headline, string summary, string price,
            GemTile cut, GemTile color, GemTile clarity, GemTile carat)
        {
            Headline = headline; Summary = summary; Price = price;
            Cut = cut; Color = color; Clarity = clarity; Carat = carat;
        }

        /// <summary>Carat and name, e.g. "0.5 ct Round Diamond".</summary>
        public string Headline { get; }

        /// <summary>One line of the Gem's grades, e.g. "F · VS1 · Excellent cut".</summary>
        public string Summary { get; }

        /// <summary>The Price text, baht format.</summary>
        public string Price { get; }

        /// <summary>The Cut tile.</summary>
        public GemTile Cut { get; }

        /// <summary>The Color tile.</summary>
        public GemTile Color { get; }

        /// <summary>The Clarity tile.</summary>
        public GemTile Clarity { get; }

        /// <summary>The Carat tile.</summary>
        public GemTile Carat { get; }

        /// <summary>The whole panel as plain lines (headline, summary, Price, one line per
        /// tile); the stand-in for panels without tiles.</summary>
        public string ToPlainText()
        {
            var lines = new List<string> { Headline, Summary, Price };
            foreach (var tile in new[] { Cut, Color, Clarity, Carat })
                lines.Add(tile.Label + ": " + tile.Text
                    + (tile.SubLine.Length > 0 ? " (" + tile.SubLine + ")" : ""));
            return string.Join("\n", lines);
        }

        // Exact grade only, ignoring case and spaces; the scale runs 0 at its first entry.
        private static GradeBar? BarOn(string[] scale, string grade)
        {
            int index = Array.FindIndex(scale,
                s => string.Equals(s, grade, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return null;
            return new GradeBar(
                index / (float)(scale.Length - 1), scale[0], scale[scale.Length - 1]);
        }

        private static string Capitalize(string text) =>
            text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
