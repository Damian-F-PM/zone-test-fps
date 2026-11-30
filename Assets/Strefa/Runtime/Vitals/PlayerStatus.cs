using System;

namespace Strefa.Vitals
{
    /// <summary>
    /// Status gracza: komponent w duchu komponentów przedmiotów (w inspektorze lista Statuses, wybór typu z menu).
    /// Ma własną wartość, liczy ją w <see cref="Tick"/> i oddaje wpływ przez kanały w <see cref="Contribute"/>.
    /// Nowy status (rana, zimno, strach) = nowa podklasa; dodawany i usuwany w trakcie gry przez <see cref="VitalsModel"/>.
    /// </summary>
    [Serializable]
    public abstract class PlayerStatus
    {
        public abstract string DisplayName { get; }
        /// <summary>Bieżąca wartość w jednostkach statusu (BPM, 0..1...).</summary>
        public abstract float Value { get; set; }

        /// <summary>Krok symulacji. Kanały w <paramref name="model"/> zawierają już efekty czasowe i wkłady statusów wcześniej na liście.</summary>
        public abstract void Tick(VitalsModel model, in ExertionContext context, float dt);

        /// <summary>Wkład do kanałów po kroku.</summary>
        public virtual void Contribute(StatTotals totals) { }

        /// <summary>Krótki opis do nakładki debugowej.</summary>
        public virtual string Describe() => $"{Value:0.00}";
    }
}
