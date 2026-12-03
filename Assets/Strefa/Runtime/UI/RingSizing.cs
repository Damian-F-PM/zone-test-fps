using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Rozmiar pierścienia kieszeni z jej pojemności (kratki): mała kieszonka to mały pierścień, komora plecaka duży.
    /// Gracz od razu widzi, ile może się zmieścić; wycinki dalej pokazują zajęte miejsce. Szerokość rośnie z pierwiastkiem
    /// pojemności (jak bok kieszeni) i jest przycięta, żeby pierścień mieścił się na ekranie.
    /// </summary>
    public static class RingSizing
    {
        /// <summary>Najwęższy pierścień (część szerokości ekranu).</summary>
        public const float MinWidth = 0.3f;
        /// <summary>Najszerszy pierścień (część szerokości ekranu).</summary>
        public const float MaxWidth = 0.72f;
        private const float Base = 0.24f, PerSide = 0.09f;

        /// <summary>Szerokość pierścienia (część ekranu) dla pojemności w kratkach.</summary>
        public static float WidthFor(int capacityCells) =>
            Mathf.Clamp(Base + PerSide * Mathf.Sqrt(Mathf.Max(0, capacityCells)), MinWidth, MaxWidth);
    }
}
