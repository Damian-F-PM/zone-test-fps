using System.Collections.Generic;
using System.Text;

namespace Strefa.Wyprawa
{
    public enum ExpeditionOutcome
    {
        /// <summary>Cel kontraktu przyniesiony do bazy.</summary>
        Success,
        /// <summary>Powrót bez celu.</summary>
        Failure,
        /// <summary>Śmierć w trakcie wyprawy.</summary>
        Died,
    }

    /// <summary>Raport z wyprawy: wynik kontraktu, czas, zmęczenie, co wróciło, rany i dziennik. Tekst do planszy końcowej.</summary>
    public sealed class ExpeditionReport
    {
        public readonly ContractDefinition Contract;
        public readonly ExpeditionOutcome Outcome;
        public readonly float TotalHours;
        public readonly float Fatigue;
        public readonly IReadOnlyList<ExpeditionLogEntry> Log;
        public readonly IReadOnlyList<string> BroughtBack;
        public readonly IReadOnlyList<string> Wounds;

        public ExpeditionReport(ContractDefinition contract, ExpeditionOutcome outcome, float totalHours, float fatigue,
            IReadOnlyList<ExpeditionLogEntry> log, IReadOnlyList<string> broughtBack, IReadOnlyList<string> wounds)
        {
            Contract = contract; Outcome = outcome; TotalHours = totalHours; Fatigue = fatigue;
            Log = log; BroughtBack = broughtBack; Wounds = wounds;
        }

        public bool Late => Contract != null && Contract.DeadlineHours > 0f && TotalHours > Contract.DeadlineHours;

        public string Headline => Outcome switch
        {
            ExpeditionOutcome.Success => Late ? "Kontrakt wykonany, ze spóźnieniem" : "Kontrakt wykonany",
            ExpeditionOutcome.Failure => "Powrót bez celu",
            _ => "Wyprawa zakończona śmiercią",
        };

        /// <summary>Pełny tekst raportu (nagłówek, wynik, liczby, dziennik).</summary>
        public string ToText() => $"RAPORT: {Contract?.Title ?? "wyprawa"}\n{Headline}\n" + Body();

        /// <summary>Treść raportu bez nagłówka (plansza końcowa ma nagłówek osobno): werdykt, liczby, dziennik.</summary>
        public string Body()
        {
            var sb = new StringBuilder();
            string verdict = Outcome == ExpeditionOutcome.Success ? Contract?.SuccessText : Contract?.FailureText;
            if (!string.IsNullOrEmpty(verdict)) sb.AppendLine(verdict);
            sb.AppendLine();
            sb.AppendLine($"Czas wyprawy: {TotalHours:0.#} h" + (Late ? $" (termin {Contract.DeadlineHours:0} h)" : ""));
            sb.AppendLine($"Zmęczenie z drogi: {Fatigue * 100f:0}%");
            sb.AppendLine("Rany: " + (Wounds.Count == 0 ? "brak" : string.Join(", ", Wounds)));
            sb.AppendLine("Przyniesione: " + (BroughtBack.Count == 0 ? "nic" : string.Join(", ", BroughtBack)));
            sb.AppendLine();
            sb.AppendLine("Dziennik:");
            foreach (var e in Log) sb.AppendLine($"  +{e.Hour:0.#} h  {e.Text}");
            return sb.ToString();
        }
    }
}
