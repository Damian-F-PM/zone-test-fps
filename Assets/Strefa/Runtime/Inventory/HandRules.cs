namespace Strefa.Inventory
{
    /// <summary>
    /// Ile rąk potrzebuje przedmiot w dłoni (dane: tag przedmiotu). Przedmiot dwuręczny (łom, wytrychy, lina) zabiera obie ręce:
    /// broń idzie na pas na plecy. Reszta (latarka, butelka, bandaż, klucz) jest w jednej ręce, broń zostaje w drugiej.
    /// </summary>
    public static class HandRules
    {
        public const string TwoHandsTag = "Hands.Two";

        public static bool NeedsBothHands(ItemDefinition definition) => definition != null && definition.Tags.Has(TwoHandsTag);
        public static bool NeedsBothHands(ItemInstance item) => item != null && NeedsBothHands(item.Definition);
    }

    /// <summary>Co zrobić, gdy gracz sięga po przedmiot, a w dłoni już coś trzyma.</summary>
    public enum HeldSwap
    {
        /// <summary>Dłoń pusta: sięgnięcie od razu.</summary>
        Take,
        /// <summary>Trzymany wraca najpierw do kieszeni (pochodzenia albo pierwszej z miejscem), potem sięgnięcie.</summary>
        ReturnThenTake,
        /// <summary>Trzymanego nie ma gdzie schować: zostaje w dłoni, sięgnięcia nie ma (komunikat: upuść).</summary>
        Refuse,
    }

    public static class HeldSwapRules
    {
        /// <param name="held">Przedmiot w dłoni (null: pusta).</param>
        /// <param name="returnTarget">Kieszeń, do której wróciłby trzymany (<see cref="HandReturn.Target"/>; null: brak miejsca).</param>
        public static HeldSwap Decide(ItemInstance held, Pocket returnTarget) =>
            held == null ? HeldSwap.Take : returnTarget != null ? HeldSwap.ReturnThenTake : HeldSwap.Refuse;

        /// <summary>
        /// Cyfra / F na kieszeni z przedmiotem w dłoni: do pustej kieszeni (w której się mieści) trzymany idzie od razu,
        /// do kieszeni z rzeczami otwiera się pierścień (wybór rzeczy = zamiana, pozycja „Schowaj tutaj” = schowanie).
        /// </summary>
        public static bool StoreDirectly(ItemInstance held, Pocket pocket) => held != null && pocket != null && pocket.IsEmpty;
    }
}
