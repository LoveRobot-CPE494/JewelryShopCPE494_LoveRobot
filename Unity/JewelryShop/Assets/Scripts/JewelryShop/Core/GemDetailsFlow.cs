using System;

namespace JewelryShop.Core
{
    /// <summary>The catalog facts the Gem Details Panel shows (ADR-0013), copied from a
    /// Gem Catalog Entry so Core stays free of Unity types.</summary>
    public readonly struct GemDetails
    {
        /// <summary>Copies one Gem Catalog Entry's facts. The quality texts are empty when the
        /// Gem has none (a colored Gem has no Color Grade or Cut Grade).</summary>
        public GemDetails(
            string name, GemKey key, float carat, string clarity, int priceBaht,
            string colorQuality = "", string colorGrade = "", string cutGrade = "",
            string clarityExplanation = "", string species = "", string mohs = "",
            string treatment = "", string origin = "")
        {
            Name = name; Key = key; Carat = carat; Clarity = clarity ?? "";
            PriceBaht = priceBaht;
            ColorQuality = colorQuality ?? ""; ColorGrade = colorGrade ?? "";
            CutGrade = cutGrade ?? ""; ClarityExplanation = clarityExplanation ?? "";
            Species = species ?? ""; Mohs = mohs ?? ""; Treatment = treatment ?? "";
            Origin = origin ?? "";
        }

        /// <summary>Display name, the panel heading.</summary>
        public string Name { get; }

        /// <summary>Cut + Color: the Gem's identity.</summary>
        public GemKey Key { get; }

        /// <summary>Weight in carats.</summary>
        public float Carat { get; }

        /// <summary>Clarity grade, e.g. "VS1".</summary>
        public string Clarity { get; }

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

        /// <summary>The mineral, e.g. "Corundum"; empty when unknown.</summary>
        public string Species { get; }

        /// <summary>Mohs hardness as text, e.g. "7.5–8"; empty when unknown.</summary>
        public string Mohs { get; }

        /// <summary>The treatment in plain words, e.g. "Heated"; empty when unknown.</summary>
        public string Treatment { get; }

        /// <summary>Where the Gem comes from; empty when unknown.</summary>
        public string Origin { get; }
    }

    /// <summary>When the Gem Details Panel is open: the held Gem Model entering the Viewing Zone
    /// opens it, leaving closes it (ADR-0031); letting go closes it too. <see cref="Opened"/>
    /// is the hook for the opening effects.</summary>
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

        /// <summary>Whether the "Bring the Gem up to your eyes" hint belongs on screen: a Gem
        /// Model is held and the panel has never been opened this session (004-03).</summary>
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

        /// <summary>The Simulator stand-in (F): toggles the panel while a Gem Model is held;
        /// otherwise does nothing.</summary>
        public void Toggle()
        {
            if (IsOpen) { IsOpen = false; return; }
            Open();
        }

        /// <summary>The held Gem Model entered the Viewing Zone (an edge, not a level): opens.
        /// </summary>
        public void ZoneEntered() { if (!IsOpen) Open(); }

        /// <summary>The held Gem Model left the Viewing Zone (an edge, not a level): closes.
        /// </summary>
        public void ZoneLeft() => IsOpen = false;

        private void Open()
        {
            if (_held == null) return;
            Shown = _held.Value;
            IsOpen = true;
            _hasOpened = true;
            Opened?.Invoke(Shown);
        }
    }
}
