namespace JewelryShop.Core
{
    /// <summary>The D-Z Color Grade scale of the Diamond: where a letter sits on the strip and
    /// which of the five GIA groups it belongs to. A letter outside D-Z has neither.</summary>
    public static class ColorGradeScale
    {
        /// <summary>The label at the colorless end of the strip.</summary>
        public const string StartLabel = "D";

        /// <summary>The label at the light yellow end of the strip.</summary>
        public const string EndLabel = "Z";

        /// <summary>The grade's upper-case letter when it is within D-Z, ignoring spaces and
        /// case; false for an empty grade or a first letter outside D-Z.</summary>
        public static bool TryNormalize(string grade, out char letter)
        {
            letter = ' ';
            grade = grade?.Trim();
            if (string.IsNullOrEmpty(grade)) return false;
            letter = char.ToUpperInvariant(grade[0]);
            return letter >= 'D' && letter <= 'Z';
        }

        /// <summary>0 for D (colorless end) to 1 for Z (light yellow end). False for an empty
        /// grade or a first letter outside D-Z (no strip).</summary>
        public static bool TryPosition(string grade, out float position)
        {
            position = 0f;
            if (!TryNormalize(grade, out char letter)) return false;
            position = (letter - 'D') / (float)('Z' - 'D');
            return true;
        }

        /// <summary>The GIA group name ("colorless" ... "light"); "ungrouped" outside D-Z.
        /// </summary>
        public static string Group(string grade)
        {
            if (!TryNormalize(grade, out char letter)) return "ungrouped";
            if (letter <= 'F') return "colorless";
            if (letter <= 'J') return "near colorless";
            if (letter <= 'M') return "faint";
            if (letter <= 'R') return "very light";
            return "light";
        }
    }
}
