namespace Strefa.Wyprawa
{
    /// <summary>
    /// Wymienialny widok ekranów wyprawy (dziś placeholder IMGUI: <see cref="ExpeditionGuiView"/>). Metody Draw* woła komponent
    /// w OnGUI i dostaje polecenie z kliknięcia; <see cref="ReadKeys"/> woła w Update (cyfry, Enter, Esc). Mechanika siedzi w modelach
    /// ekranów i w <see cref="ExpeditionDirector"/>, więc wymiana grafiki jej nie rusza.
    /// </summary>
    public interface IExpeditionView
    {
        ExpeditionCommand DrawBriefing(BriefingScreen screen);
        ExpeditionCommand DrawMap(TravelMapScreen screen);
        ExpeditionCommand DrawEvent(EventScreen screen);
        ExpeditionCommand DrawCamp(CampScreen screen);
        ExpeditionCommand DrawReport(ReportScreen screen);
        /// <summary>Linia stanu wyprawy w rogu ekranu.</summary>
        void DrawHud(string line);
        /// <summary>Podpowiedź pod celownikiem (np. „Stół odprawy   F: odprawa”).</summary>
        void DrawHint(string text);
        /// <summary>Zaciemnienie przy przejściu (0: brak, 1: czerń).</summary>
        void DrawFade(float alpha);
        /// <summary>Klawisze dla otwartego ekranu: cyfry 1–9 (wybór), Enter (przyjmij / jeszcze raz), Esc (wróć).</summary>
        ExpeditionCommand ReadKeys(ExpeditionScreenKind screen, bool canGoBack);
    }
}
