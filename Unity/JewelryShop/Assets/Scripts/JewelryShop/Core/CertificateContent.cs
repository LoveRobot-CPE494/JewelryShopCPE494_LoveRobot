using System;
using System.Collections.Generic;
using System.Globalization;

namespace JewelryShop.Core
{
    /// <summary>
    /// The shop's own joke Certificate for a Gem (ADR-0033): built from <see cref="GemDetails"/>
    /// through the Gem Details panel content. It names no real laboratory and carries no report
    /// number. Pure text; the Storefront hologram draws it.
    /// </summary>
    public readonly struct CertificateContent
    {
        /// <summary>The issuing "institute", printed at the top.</summary>
        public const string Institute = "LoveRobot Gemological Institute of Vibes";

        /// <summary>The signature line.</summary>
        public const string Signature = "Certified by the Gem Gods";

        /// <summary>Builds the Certificate for one Gem, dated <paramref name="date"/>.</summary>
        public static CertificateContent Build(GemDetails details, DateTime date)
        {
            var panel = GemDetailsContent.Build(details);
            var lines = new List<string>
            {
                "Gem: " + details.Name,
                "Carat: " + panel.Carat.Grade,
                "Cut: " + details.Key.Cut,
                "Color: " + panel.Color.Grade,
                "Clarity: " + panel.Clarity.Grade,
            };
            var cutGrade = details.CutGrade.Trim();
            if (cutGrade.Length > 0) lines.Add("Cut Grade: " + cutGrade);
            return new CertificateContent(
                lines, date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
        }

        private CertificateContent(IReadOnlyList<string> lines, string date)
        {
            Lines = lines; Date = date;
        }

        /// <summary>The Gem's lines: name, carat, Cut, Color, Clarity and, when it has one, Cut
        /// Grade.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>The date line, e.g. "6 December 2026".</summary>
        public string Date { get; }

        /// <summary>The whole Certificate as plain text.</summary>
        public string ToPlainText() => string.Join("\n",
            Institute, "Certificate of Sparkle", "", string.Join("\n", Lines), "",
            Signature, Date);
    }
}
