using System.Collections.Generic;

namespace Strefa.Enemies
{
    /// <summary>Decyzja gracza o poddanym przeciwniku.</summary>
    public enum PrisonerFate
    {
        None = 0,
        /// <summary>Rozbrojony i puszczony: odchodzi.</summary>
        Released = 1,
        /// <summary>Związany: zostaje na miejscu.</summary>
        Bound = 2,
    }

    /// <summary>Jedna opcja planszy jeńca: napis w menu, skutek i tekst po wyborze.</summary>
    public readonly struct PrisonerOption
    {
        public readonly string Label;
        /// <summary>Skutek (<see cref="PrisonerFate.None"/>: zostaw, nic się nie zmienia).</summary>
        public readonly PrisonerFate Fate;
        public readonly string Outcome;

        public PrisonerOption(string label, PrisonerFate fate, string outcome)
        {
            Label = label; Fate = fate; Outcome = outcome;
        }
    }

    /// <summary>
    /// Plansza tekstowa przy poddanym (zaślepka pod przyszłe zdarzenia fabularne): 2–3 opcje zależnie od stanu jeńca (czysty C#).
    /// </summary>
    public static class PrisonerChoices
    {
        public static List<PrisonerOption> For(string name, PrisonerFate fate)
        {
            var list = new List<PrisonerOption>();
            if (fate == PrisonerFate.None)
            {
                list.Add(new PrisonerOption("Rozbrój i puść", PrisonerFate.Released, $"{name} wstaje powoli, patrzy na ciebie i odchodzi bez słowa."));
                list.Add(new PrisonerOption("Zwiąż", PrisonerFate.Bound, $"Wiążesz {name} ręce za plecami. Siedzi cicho."));
            }
            list.Add(new PrisonerOption("Zostaw", PrisonerFate.None, $"{name} nie spuszcza z ciebie wzroku."));
            return list;
        }

        public static string Title(string name, PrisonerFate fate) => fate == PrisonerFate.Bound ? $"Jeniec (związany): {name}" : $"Poddał się: {name}";
    }
}
