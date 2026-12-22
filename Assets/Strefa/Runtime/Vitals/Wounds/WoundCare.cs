using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Rodzaj czynności pierwszej pomocy: na każde obrażenie jeden oczywisty przedmiot.</summary>
    public enum TreatmentKind
    {
        /// <summary>Bandaż: zatrzymuje krwawienie jednej rany; na krwotoku przesiąka.</summary>
        Dressing,
        /// <summary>Opaska uciskowa (staza) na kończynę: od razu zatrzymuje całe krwawienie tej kończyny, ale ją upośledza.</summary>
        Tourniquet,
        /// <summary>Szyna: słabsze efekty i ból złamania albo skręcenia.</summary>
        Splint,
        /// <summary>Leki przeciwbólowe: mniej bólu na jakiś czas, ale oględziny przestają go pokazywać.</summary>
        Painkiller,
        /// <summary>Stymulant: chwila sił mimo ran i zmęczenia, potem zjazd.</summary>
        Stimulant,
    }

    /// <summary>Parametry jednej czynności leczenia (dane przedmiotu, <see cref="TreatmentAction"/>).</summary>
    [Serializable]
    public sealed class TreatmentSpec
    {
        public TreatmentKind Kind = TreatmentKind.Dressing;
        [Tooltip("Czas czynności bez bólu (s).")]
        [Min(0f)] public float Seconds = 6f;
        [Tooltip("Ból wydłuża czynność: czas × (1 + PainSlowdown × ból).")]
        [Min(0f)] public float PainSlowdown = 0.6f;

        [Header("Opatrunek")]
        [Tooltip("Krwawienie (część krwi na minutę), które opatrunek zatrzymuje w całości; silniejsze przesiąka.")]
        [Min(0f)] public float StopsBleedUpTo = 0.05f;
        [Tooltip("Część krwawienia, która zostaje, gdy rana jest za silna na ten opatrunek.")]
        [Range(0f, 1f)] public float ResidualBleed = 0.5f;

        [Header("Opaska uciskowa")]
        [Tooltip("Id „rany” z katalogu, która opisuje założoną opaskę (efekty upośledzonej kończyny, ból).")]
        public string ConditionId = "tourniquet";

        [Header("Szyna")]
        [Tooltip("Siła efektów złamania lub skręcenia w szynie (1 = bez zmian).")]
        [Range(0f, 1f)] public float SplintEffectScale = 0.45f;
        [Range(0f, 1f)] public float SplintPainScale = 0.6f;

        [Header("Leki przeciwbólowe")]
        [Range(0f, 1f)] public float PainRelief = 0.7f;
        [Min(0f)] public float ReliefSeconds = 600f;

        [Header("Stymulant")]
        [Min(0f)] public float StimulantSeconds = 180f;
    }

    /// <summary>
    /// Pierwsza pomoc bez MonoBehaviour (rana zostaje, leczy się w obozie i bazie): wybór rany, której dotyczy czynność (najgorsza pasująca), odmowa z powodem,
    /// czas zależny od bólu i sam skutek. Gracz wybiera przedmiot, model wybiera ranę.
    /// </summary>
    public static class WoundCare
    {
        /// <summary>Część krwawienia, która zostanie pod tym opatrunkiem (0 = zatrzyma).</summary>
        public static float ResidualAfter(Wound w, TreatmentSpec spec) =>
            w.Definition.BleedPerMinute <= spec.StopsBleedUpTo ? 0f : spec.ResidualBleed;

        /// <summary>
        /// Rana do opatrzenia: najsilniej krwawiąca, na której ten opatrunek coś poprawi
        /// (drugi bandaż na przesiąknięty nic nie da).
        /// </summary>
        public static Wound DressingTarget(WoundsStatus status, TreatmentSpec spec)
        {
            Wound best = null;
            float bestBleed = 0f;
            foreach (var w in status.Wounds)
            {
                if (w.Definition == null || w.Definition.StopsBleedingOnPart) continue;
                float current = w.Bandaged ? w.ResidualBleed : 1f;
                if (ResidualAfter(w, spec) >= current) continue;
                float b = status.BleedOf(w);
                if (b > bestBleed) { best = w; bestBleed = b; }
            }
            return best;
        }

        /// <summary>Kończyna do opaski: najsilniej krwawiąca, bez opaski. Null, gdy krwawią tylko głowa lub tułów (albo nic).</summary>
        public static BodyPart? TourniquetTarget(WoundsStatus status)
        {
            BodyPart? best = null;
            float bestBleed = 0f;
            foreach (BodyPart part in Enum.GetValues(typeof(BodyPart)))
            {
                if (!WoundDefinition.IsLimb(part)) continue;
                float b = status.BleedOf(part);
                if (b > bestBleed) { best = part; bestBleed = b; }
            }
            return best;
        }

        /// <summary>Rana do szyny: najbardziej bolesne złamanie lub skręcenie bez szyny.</summary>
        public static Wound SplintTarget(WoundsStatus status)
        {
            Wound best = null;
            foreach (var w in status.Wounds)
                if (!w.Splinted && w.Definition != null && w.Definition.Splintable && (best == null || w.Pain > best.Pain)) best = w;
            return best;
        }

        /// <summary>Powód, dla którego czynność nic nie da (przedmiot zostaje w kieszeni); null = można.</summary>
        public static string Refusal(WoundsStatus status, TreatmentSpec spec)
        {
            if (status == null || spec == null) return "Nie ma kogo leczyć.";
            switch (spec.Kind)
            {
                case TreatmentKind.Dressing:
                    if (DressingTarget(status, spec) != null) return null;
                    return status.TotalBleed > 0f ? NeedsMore(status) : "Nic nie krwawi.";
                case TreatmentKind.Tourniquet:
                    if (TourniquetTarget(status) != null) return null;
                    return status.TotalBleed > 0f ? "Krwawi głowa albo tułów: opaski tam nie założysz, potrzebny opatrunek." : "Nic nie krwawi.";
                case TreatmentKind.Splint:
                    return SplintTarget(status) == null ? "Nie ma złamania ani skręcenia do usztywnienia." : null;
                case TreatmentKind.Stimulant:
                    return status.StimulantActive ? "Stymulant jeszcze działa." : null;
                default:
                    return null;
            }
        }

        /// <summary>Co pomoże na krwawienie, którego bandaż nie zatrzyma.</summary>
        private static string NeedsMore(WoundsStatus status) => TourniquetTarget(status) != null
            ? "Bandaż tu nie wystarczy: potrzebna opaska uciskowa." : "Bandaż tu nie wystarczy: tę ranę trzeba opatrzyć w obozie.";

        /// <summary>Czas czynności: ból wydłuża (drżą ręce).</summary>
        public static float Duration(WoundsStatus status, TreatmentSpec spec) =>
            spec == null ? 0f : spec.Seconds * (1f + spec.PainSlowdown * (status != null ? status.TotalPain : 0f));

        /// <summary>
        /// Skutek czynności. Zwraca opis do komunikatu, a <paramref name="used"/> mówi, czy przedmiot się zużył.
        /// <paramref name="conditions"/> zwraca rodzaj „rany” po id (opaska uciskowa).
        /// </summary>
        public static string Apply(WoundsStatus status, TreatmentSpec spec, Func<string, WoundDefinition> conditions, out bool used)
        {
            used = false;
            string refusal = Refusal(status, spec);
            if (refusal != null) return refusal;
            switch (spec.Kind)
            {
                case TreatmentKind.Dressing:
                {
                    var w = DressingTarget(status, spec);
                    w.ResidualBleed = Mathf.Min(w.Bandaged ? w.ResidualBleed : 1f, ResidualAfter(w, spec));
                    w.Bandaged = true;
                    bool holds = w.ResidualBleed <= 0f;
                    used = true;
                    string where = $"{w.Definition.DisplayName} ({WoundDefinition.PartName(w.Part)})";
                    return holds ? $"Opatrzone: {where}." : $"Opatrunek przesiąka: {where} wciąż krwawi. {NeedsMore(status)}";
                }
                case TreatmentKind.Tourniquet:
                {
                    var part = TourniquetTarget(status).Value;
                    var condition = conditions?.Invoke(spec.ConditionId);
                    if (condition == null || status.Inflict(condition, part) == null) return $"Brak danych opaski „{spec.ConditionId}”.";
                    used = true;
                    return $"Opaska uciskowa: {WoundDefinition.PartName(part)}. Krwawienie stoi, kończyna drętwieje.";
                }
                case TreatmentKind.Splint:
                {
                    var w = SplintTarget(status);
                    w.Splinted = true;
                    w.EffectScale = Mathf.Min(w.EffectScale, spec.SplintEffectScale);
                    w.PainScale = Mathf.Min(w.PainScale, spec.SplintPainScale);
                    used = true;
                    return $"Szyna: {w.Definition.DisplayName} ({WoundDefinition.PartName(w.Part)}).";
                }
                case TreatmentKind.Stimulant:
                    status.TakeStimulant(spec.StimulantSeconds);
                    used = true;
                    return "Stymulant działa. Nie czujesz zmęczenia, serce wali.";
                default:
                    status.TakePainkiller(spec.PainRelief, spec.ReliefSeconds);
                    used = true;
                    return status.RawPain > 0.05f ? "Leki połknięte, ból zelżał." : "Leki połknięte. Nic nie bolało.";
            }
        }
    }
}
