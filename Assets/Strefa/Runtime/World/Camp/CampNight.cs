using System.Collections.Generic;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Noc w obozie bez MonoBehaviour: czynności zjadają czas do świtu, a sen dostaje to, co zostało. Rany żyją dalej
    /// (krwawią, bolą coraz mniej, krew wraca), więc spanie z krwawiącą raną kończy się źle. Za krótki sen = niewyspanie.
    /// Czyszczenie broni i zapis wykonuje komponent, który pokazuje obóz; model liczy czas i ciało, nie zna widoku.
    /// </summary>
    public static class CampNight
    {
        /// <summary>Krok symulacji ciała przy upływie godzin (s czasu gry).</summary>
        public const float StepSeconds = 60f;

        public static bool IsNight(CampSettings s, float hour) =>
            s.DuskHour > s.DawnHour ? hour >= s.DuskHour || hour < s.DawnHour : hour >= s.DuskHour && hour < s.DawnHour;

        /// <summary>Godziny do najbliższego świtu.</summary>
        public static float HoursUntilDawn(CampSettings s, float hour) => Mathf.Repeat(s.DawnHour - hour, 24f);

        /// <summary>Czas czynności: czekanie trwa do zmroku, sen do świtu, reszta tyle, ile w danych.</summary>
        public static float HoursOf(CampSettings s, CampActivity a, float hour) => a.Kind switch
        {
            CampActivityKind.WaitForDusk => Mathf.Repeat(s.DuskHour - hour, 24f),
            CampActivityKind.Sleep => HoursUntilDawn(s, hour),
            _ => a.Hours,
        };

        /// <summary>Rany do oczyszczenia i porządnego opatrzenia (bez samych opasek).</summary>
        public static List<Wound> UntreatedWounds(WoundsStatus wounds)
        {
            var list = new List<Wound>();
            if (wounds == null) return list;
            foreach (var w in wounds.Wounds)
                if (!w.Cleaned && w.Definition != null && !w.Definition.StopsBleedingOnPart) list.Add(w);
            return list;
        }

        public static List<Wound> Tourniquets(WoundsStatus wounds)
        {
            var list = new List<Wound>();
            if (wounds == null) return list;
            foreach (var w in wounds.Wounds)
                if (w.Definition != null && w.Definition.StopsBleedingOnPart) list.Add(w);
            return list;
        }

        /// <summary>Powód, dla którego czynność teraz nic nie da; null = można.</summary>
        public static string Refusal(CampSettings s, CampActivity a, float hour, WoundsStatus wounds, bool hasWeapon)
        {
            if (s == null || a == null) return "Brak danych obozu.";
            switch (a.Kind)
            {
                case CampActivityKind.Sleep:
                    return IsNight(s, hour) ? null : $"Za wcześnie na sen: zmrok o {Clock(s.DuskHour)}.";
                case CampActivityKind.WaitForDusk:
                    return IsNight(s, hour) ? "Już jest noc." : null;
            }
            if (IsNight(s, hour) && a.Hours > HoursUntilDawn(s, hour)) return "Nie zdążysz przed świtem.";
            switch (a.Kind)
            {
                case CampActivityKind.TreatWounds:
                    return UntreatedWounds(wounds).Count > 0 ? null : "Nie ma ran do opatrzenia.";
                case CampActivityKind.RemoveTourniquet:
                    return Tourniquets(wounds).Count > 0 ? null : "Nie masz założonej opaski.";
                case CampActivityKind.ServiceWeapon:
                    return hasWeapon ? null : "Nie masz broni.";
            }
            return null;
        }

        /// <summary>
        /// Wykonuje czynność: upływ czasu (ciało i zegar), potem skutek. Zwraca opis; broń i zapis zostają dla komponentu.
        /// </summary>
        public static string Apply(CampSettings s, CampActivity a, VitalsModel model, GameClock clock)
        {
            var wounds = model?.Get<WoundsStatus>();
            float hours = HoursOf(s, a, clock != null ? clock.Hours : 0f);
            string message = null;

            // Opatrunek działa od pierwszych minut, potem płynie czas czynności.
            switch (a.Kind)
            {
                case CampActivityKind.TreatWounds:
                {
                    var list = UntreatedWounds(wounds);
                    foreach (var w in list)
                    {
                        w.Bandaged = true;
                        w.ResidualBleed = 0f;
                        w.Cleaned = true;
                        w.PainScale *= s.TreatedPainScale;
                        if (w.Definition.Severe) w.EffectScale = Mathf.Min(w.EffectScale, s.TreatedEffectScale);
                    }
                    message = $"Rany oczyszczone i opatrzone ({list.Count}). Nie krwawią, bolą mniej.";
                    break;
                }
                case CampActivityKind.RemoveTourniquet:
                    foreach (var t in Tourniquets(wounds))
                    {
                        foreach (var w in wounds.Wounds)
                            if (w.Part == t.Part && w != t && w.Definition != null && !w.Definition.StopsBleedingOnPart) { w.Bandaged = true; w.ResidualBleed = 0f; }
                        wounds.Remove(t);
                    }
                    message = "Opaska zdjęta, rana pod nią porządnie opatrzona. Kończyna wraca do siebie.";
                    break;
                case CampActivityKind.ServiceWeapon:
                    message = "Broń wyczyszczona.";
                    break;
                case CampActivityKind.WaitForDusk:
                    message = "Zapadł zmrok.";
                    break;
            }

            Pass(model, clock, hours);
            if (wounds != null && wounds.Dead) return a.Kind == CampActivityKind.Sleep ? "Wykrwawiłeś się we śnie." : "Wykrwawiłeś się.";

            if (a.Kind == CampActivityKind.Sleep)
            {
                float rest = Mathf.Clamp01(hours / s.FullSleepHours);
                var debt = model.Get<SleepDebtStatus>();
                if (debt != null) debt.Value = 1f - rest;
                var fatigue = model.Get<LongFatigueStatus>();
                if (fatigue != null) fatigue.Value = 0f;
                var arms = model.Get<ArmFatigueStatus>();
                if (arms != null) arms.Value = 0f;
                message = rest >= 1f ? $"Przespałeś {hours:0.#} h. Świt, jesteś wypoczęty."
                    : $"Przespałeś tylko {hours:0.#} h. Świt, jesteś niewyspany.";
            }
            return message;
        }

        /// <summary>Upływ godzin gry: rany krwawią i goją się w krokach, zegar idzie do przodu.</summary>
        public static void Pass(VitalsModel model, GameClock clock, float hours)
        {
            float seconds = Mathf.Max(0f, hours) * 3600f;
            var wounds = model?.Get<WoundsStatus>();
            if (wounds != null)
            {
                var context = new ExertionContext();
                for (float t = 0f; t < seconds && !wounds.Dead; t += StepSeconds)
                {
                    float step = Mathf.Min(StepSeconds, seconds - t);
                    wounds.Tick(model, context, step);
                    wounds.Heal(step / 3600f);
                }
            }
            clock?.AdvanceGame(seconds);
        }

        public static string Clock(float hour)
        {
            float h = Mathf.Repeat(hour, 24f);
            return $"{Mathf.FloorToInt(h):00}:{Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f):00}";
        }
    }
}
