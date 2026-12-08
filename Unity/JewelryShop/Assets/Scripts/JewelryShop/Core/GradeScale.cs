using System;

namespace JewelryShop.Core
{
    /// <summary>One grade scale of the Gem Details Panel, worst step first, best last, with the
    /// Grade Sentence of each step (spec #336). The single table of Grade Sentences.</summary>
    public sealed class GradeScale
    {
        /// <summary>The Diamond's Cut Grade scale.</summary>
        public static readonly GradeScale Cut = new GradeScale(
            new[] { "Poor", "Fair", "Good", "Very Good", "Excellent" },
            new[]
            {
                "Cut too shallow or too deep, so it looks dull.",
                "Cut loses some light, so the sparkle is limited.",
                "Cut returns most of the light, so it sparkles well.",
                "Nearly the top cut, so it sparkles brightly.",
                "Cut to the top standard, so it sparkles fully.",
            });

        /// <summary>The Diamond's Color Grade scale, K to D; L-Z sit on K ("K or lower").
        /// </summary>
        public static readonly GradeScale Color = new GradeScale(
            new[] { "K", "J", "I", "H", "G", "F", "E", "D" },
            new[]
            {
                "A faint yellow tint shows when you look closely.",
                "Looks white when set; a slight warmth up close.",
                "Looks white; a faint warmth only from the side.",
                "Looks white to most eyes.",
                "Looks white in a ring or setting.",
                "Looks completely white.",
                "Looks completely white; only an expert sees a tint.",
                "Completely clear, the rarest white.",
            },
            "K or lower");

        /// <summary>The Diamond's Clarity scale, I3 to FL.</summary>
        public static readonly GradeScale Clarity = new GradeScale(
            new[] { "I3", "I2", "I1", "SI2", "SI1", "VS2", "VS1", "VVS2", "VVS1", "IF", "FL" },
            new[]
            {
                "Heavy marks you see at once; they may weaken it.",
                "Large marks, easy to see, that dull the sparkle.",
                "Marks you can see with your eye.",
                "Marks you can often see if you look closely.",
                "Small marks under a loupe; seldom seen by eye.",
                "Clean to your eye; small marks show under a loupe.",
                "Clean to your eye; tiny marks only under a loupe.",
                "Very tiny marks, hard to find even under a loupe.",
                "Marks so tiny that experts struggle to find them.",
                "Nothing inside; only tiny marks on the surface.",
                "Flawless: no marks inside or outside at all.",
            });

        /// <summary>The plain-word Clarity scale of colored Gems.</summary>
        public static readonly GradeScale ColoredClarity = new GradeScale(
            new[] { "Heavily included", "Moderately", "Slightly", "Eye-clean" },
            new[]
            {
                "Many marks you can see, and they dim the stone.",
                "Some marks you can see by eye if you look.",
                "Small marks you can find if you look closely.",
                "Nothing you can see without a loupe.",
            });

        /// <summary>The Grade Sentence of a Color Grade from L to Z.</summary>
        public const string ColorBelowKSentence = "A light yellow tint you can see.";

        private const string IncludedSuffix = " included";

        private readonly string[] _sentences;

        private GradeScale(string[] steps, string[] sentences, string startLabel = null)
        {
            Steps = steps; _sentences = sentences; StartLabel = startLabel ?? steps[0];
        }

        /// <summary>The step names, worst first.</summary>
        public string[] Steps { get; }

        /// <summary>Label under the worst end; "K or lower" for Color.</summary>
        public string StartLabel { get; }

        /// <summary>Label under the best end.</summary>
        public string EndLabel => Steps[Steps.Length - 1];

        /// <summary>The Grade Sentence of step <paramref name="index"/>.</summary>
        public string Sentence(int index) => _sentences[index];

        /// <summary>The row for <paramref name="grade"/> on this scale: its sentence, step and
        /// Grade Tag; false when the grade is on no step.</summary>
        public bool TryRow(string label, string grade, string text, out GemRow row)
        {
            int step = IndexOf(grade);
            row = step < 0 ? default
                : new GemRow(label, Sentence(step), text, this, step, Steps[step]);
            return step >= 0;
        }

        /// <summary>The step a grade names, ignoring case, spaces and a trailing "included";
        /// -1 when it is on no step.</summary>
        public int IndexOf(string grade)
        {
            string key = Normalize(grade);
            return Array.FindIndex(Steps, s => Normalize(s) == key);
        }

        private static string Normalize(string text)
        {
            text = (text ?? "").Trim().ToLowerInvariant();
            return text.EndsWith(IncludedSuffix)
                ? text.Substring(0, text.Length - IncludedSuffix.Length) : text;
        }
    }
}
