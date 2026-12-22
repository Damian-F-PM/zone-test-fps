using System.Collections.Generic;
using Strefa.Vitals;
using Strefa.World;

namespace Strefa.Wyprawa
{
    /// <summary>Wiersz czynności w obozie: czas i powód blokady.</summary>
    public sealed class CampActivityRow
    {
        public int Index;
        public CampActivity Activity;
        public bool Enabled;
        /// <summary>Powód blokady, null gdy dostępna.</summary>
        public string Reason;
        /// <summary>Tekst przycisku: „1. Wyczyść broń (1,5 h)”.</summary>
        public string Text;
    }

    /// <summary>
    /// Model ekranu obozu (placeholder zamiast scenki): godzina, stan ran i czynności nocy z <see cref="CampNight"/>.
    /// Nie wie, jak jest rysowany; diegetyczny obóz podmienia tylko widok (<see cref="IExpeditionView.DrawCamp"/>).
    /// </summary>
    public sealed class CampScreen
    {
        private readonly List<CampActivityRow> _rows = new List<CampActivityRow>();
        private readonly List<string> _body = new List<string>();
        public string Title { get; private set; }
        /// <summary>Godzina i czas do świtu albo godzina zmroku.</summary>
        public string Time { get; private set; }
        /// <summary>Stan ciała ważny przed snem: krwawienie, opaska, rany do opatrzenia.</summary>
        public IReadOnlyList<string> Body => _body;
        public IReadOnlyList<CampActivityRow> Rows => _rows;
        /// <summary>Wynik ostatniej czynności (pusty, gdy nic jeszcze nie zrobiono).</summary>
        public string Message { get; private set; }

        public static CampScreen Build(CampSettings settings, string place, GameClock clock, WoundsStatus wounds, bool hasWeapon, string message)
        {
            float hour = clock.Hours;
            var s = new CampScreen
            {
                Title = string.IsNullOrEmpty(place) ? "Obóz" : $"Obóz: {place}",
                Time = CampNight.IsNight(settings, hour)
                    ? $"{clock}, do świtu {ExpeditionRules.Hours(CampNight.HoursUntilDawn(settings, hour))}"
                    : $"{clock}, zmrok o {CampNight.Clock(settings.DuskHour)}",
                Message = message ?? "",
            };
            if (wounds != null && wounds.TotalBleed > 0f) s._body.Add("Krwawisz! Sen bez opatrzenia może cię zabić.");
            if (CampNight.Tourniquets(wounds).Count > 0) s._body.Add("Masz założoną opaskę uciskową.");
            int untreated = CampNight.UntreatedWounds(wounds).Count;
            if (untreated > 0) s._body.Add($"Rany do opatrzenia: {untreated}.");

            for (int i = 0; i < settings.Activities.Count; i++)
            {
                var a = settings.Activities[i];
                string reason = CampNight.Refusal(settings, a, hour, wounds, hasWeapon);
                float hours = CampNight.HoursOf(settings, a, hour);
                s._rows.Add(new CampActivityRow
                {
                    Index = i, Activity = a, Enabled = reason == null, Reason = reason,
                    Text = $"{i + 1}. {a.Label}" + (reason == null && hours > 0f ? $" ({ExpeditionRules.Hours(hours)})" : ""),
                });
            }
            return s;
        }

        /// <summary>Dostępna czynność pod indeksem (0: klawisz 1); null, gdy zablokowana albo poza zakresem.</summary>
        public CampActivity ActivityAt(int index) =>
            index >= 0 && index < _rows.Count && _rows[index].Enabled ? _rows[index].Activity : null;
    }
}
