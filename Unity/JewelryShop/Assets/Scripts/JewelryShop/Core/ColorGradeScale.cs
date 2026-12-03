namespace JewelryShop.Core
{
    /// <summary>The D-Z Color Grade scale of the Diamond: where a letter sits on the strip and
    /// which of the five GIA groups it belongs to. A letter outside D-Z has neither.</summary>
    public static class ColorGradeScale
    {
        /// <summary>0 for D (colorless end) to 1 for Z (light yellow end). False for an empty
        /// grade or a first letter outside D-Z (no strip).</summary>
        public static bool TryPosition(string grade, out float position)
        {
            position = 0f;
            if (string.IsNullOrEmpty(grade)) return false;
            char letter = char.ToUpperInvariant(grade[0]);
            if (letter < 'D' || letter > 'Z') return false;
            position = (letter - 'D') / (float)('Z' - 'D');
            return true;
        }

        /// <summary>The GIA group name ("colorless" ... "light"); "ungrouped" outside D-Z.
        /// </summary>
        public static string Group(string grade)
        {
            if (!TryPosition(grade, out _)) return "ungrouped";
            char letter = char.ToUpperInvariant(grade[0]);
            if (letter <= 'F') return "colorless";
            if (letter <= 'J') return "near colorless";
            if (letter <= 'M') return "faint";
            if (letter <= 'R') return "very light";
            return "light";
        }
    }
}
