using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Jak źle jest z częścią ciała (kolor na sylwetce oględzin).</summary>
    public enum PartSeverity { None, Treated, Hurt, Bleeding }

    /// <summary>Wynik oględzin jednej części ciała: opis słowami zamiast liczb.</summary>
    public sealed class PartReport
    {
        public BodyPart Part;
        public PartSeverity Severity;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>
    /// Oględziny zamiast paska HP: opis ran słowami (krwawi / sączy się / leje się krew, boli / bardzo boli,
    /// opatrzona, w szynie, opaska od N min) i ogólny stan z ilości krwi. Leki przeciwbólowe ukrywają ból.
    /// </summary>
    public static class WoundInspection
    {
        /// <summary>Kolejność części na liście: od głowy do nóg.</summary>
        public static readonly BodyPart[] Order = { BodyPart.Head, BodyPart.Torso, BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg };

        public static string BleedWord(float bleedPerMinute) =>
            bleedPerMinute <= 0f ? null
            : bleedPerMinute < 0.015f ? "sączy się"
            : bleedPerMinute < 0.06f ? "krwawi"
            : "leje się krew";

        public static string PainWord(float pain) =>
            pain < 0.05f ? null
            : pain < 0.25f ? "lekko boli"
            : pain < 0.55f ? "boli"
            : "bardzo boli";

        /// <summary>Ogólny stan z ilości krwi i leków (bez liczb).</summary>
        public static string General(WoundsStatus status)
        {
            if (status == null) return "";
            float blood = status.Value;
            string state = blood >= 0.95f ? "Czujesz się normalnie."
                : blood >= 0.85f ? "Lekko kręci się w głowie."
                : blood >= 0.72f ? "Jesteś blady, ręce drżą, serce wali."
                : "Ciemno przed oczami. Zostało niewiele krwi.";
            // Krew z nieobejrzanej rany nie zdradza się w opisie: tego gracz dowie się z oględzin.
            if (status.KnownBleed > 0f) state += " Wciąż tracisz krew.";
            if (status.HasUnchecked) state += " Coś cię trafiło, nie wiesz jeszcze, jak mocno.";
            if (status.PainMasked) state += " Po lekach nic nie czujesz: ból nie mówi, co jest źle.";
            if (status.StimulantActive) state += " Rozpiera cię energia, serce wali.";
            return state;
        }

        /// <summary>Raporty części ciała z ranami (od głowy do nóg); części bez ran pomija.</summary>
        public static List<PartReport> Inspect(WoundsStatus status)
        {
            var result = new List<PartReport>();
            if (status == null) return result;
            foreach (var part in Order)
            {
                PartReport report = null;
                float partPain = 0f;
                foreach (var w in status.Wounds)
                {
                    if (w.Part != part || w.Definition == null) continue;
                    report ??= new PartReport { Part = part };
                    partPain = Mathf.Max(partPain, w.Pain);
                    report.Lines.Add(w.Unchecked ? UncheckedLine : Line(status, w));
                    report.Severity = Worse(report.Severity, w.Unchecked ? PartSeverity.Hurt : SeverityOf(status, w));
                }
                if (report == null) continue;
                string pain = status.PainMasked ? "nie czujesz bólu (leki)" : PainWord(partPain * (1f - status.PainkillerStrength));
                if (pain != null) report.Lines.Add(Capitalize(pain) + ".");
                result.Add(report);
            }
            return result;
        }

        /// <summary>Opis nieobejrzanej rany: wiadomo tylko, gdzie trafiło.</summary>
        public const string UncheckedLine = "Coś tu trafiło. Trzeba obejrzeć.";

        private static string Line(WoundsStatus status, Wound w)
        {
            if (w.Definition.StopsBleedingOnPart)
                return $"{w.Definition.DisplayName}: założona {Ago(w.Age)}.";
            var parts = new List<string>();
            string bleed = BleedWord(status.BleedOf(w));
            if (bleed != null) parts.Add(w.Bandaged ? $"opatrunek przesiąka, {bleed}" : bleed);
            else if (w.Bandaged) parts.Add("opatrzona");
            else if (status.HasTourniquet(w.Part) && w.Bleed > 0f) parts.Add("krwawienie zatrzymane opaską");
            if (w.Splinted) parts.Add("w szynie");
            string healing = HealingWord(w);
            if (healing != null) parts.Add(healing);
            return parts.Count == 0 ? $"{w.Definition.DisplayName}." : $"{w.Definition.DisplayName}: {string.Join(", ", parts)}.";
        }

        /// <summary>Gojenie słowami; ciężka rana bez leczenia mówi, że sama nie przejdzie.</summary>
        public static string HealingWord(Wound w)
        {
            if (w?.Definition == null) return null;
            if (w.Definition.Severe && !w.Cleaned) return "wymaga leczenia w obozie";
            if (w.Definition.Severe && w.Healing <= 0f) return "do końca zagoi się w bazie";
            return w.Healing >= 0.6f ? "prawie zagojona" : w.Healing >= 0.1f ? "goi się" : null;
        }

        private static PartSeverity SeverityOf(WoundsStatus status, Wound w)
        {
            if (status.BleedOf(w) > 0f) return PartSeverity.Bleeding;
            if (w.Bandaged || w.Splinted || w.Definition.StopsBleedingOnPart || (w.Bleed > 0f && status.HasTourniquet(w.Part))) return PartSeverity.Treated;
            return PartSeverity.Hurt;
        }

        private static PartSeverity Worse(PartSeverity a, PartSeverity b) => (int)a >= (int)b ? a : b;

        /// <summary>„przed chwilą”, „minutę temu”, „3 minuty temu”, „12 minut temu”.</summary>
        public static string Ago(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            if (m < 1) return "przed chwilą";
            if (m == 1) return "minutę temu";
            bool few = m % 10 >= 2 && m % 10 <= 4 && (m % 100 < 12 || m % 100 > 14);
            return $"{m} {(few ? "minuty" : "minut")} temu";
        }

        private static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
    }
}
