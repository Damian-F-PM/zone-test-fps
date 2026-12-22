using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Zabieg przy ranie w obozie albo bazie. Wyjęcie kuli i szycie to minigry, reszta to krótkie animacje.</summary>
    public enum ProcedureKind { ExtractBullet, Disinfect, Stitch, SetBone }

    /// <summary>
    /// Prawdziwe leczenie (nie pierwsza pomoc) bez MonoBehaviour: kolejność zabiegów z danych rany, ich czas, drżenie dłoni
    /// i skutek. Jakość zabiegów zmienia tylko szybkość gojenia: gorsza robota nigdy nie zabija.
    /// </summary>
    public static class WoundTreatment
    {
        /// <summary>Tempo gojenia przy najgorszej i najlepszej jakości zabiegów.</summary>
        public const float WorstHealRate = 0.5f, BestHealRate = 1.25f;

        /// <summary>Następny zabieg przy ranie; null, gdy nic już nie trzeba.</summary>
        public static ProcedureKind? Next(Wound w)
        {
            var list = w?.Definition != null ? w.Definition.Procedures : null;
            return list != null && w.ProceduresDone < list.Count ? list[w.ProceduresDone] : (ProcedureKind?)null;
        }

        public static string Label(ProcedureKind kind) => kind switch
        {
            ProcedureKind.ExtractBullet => "wyjmij kulę",
            ProcedureKind.Disinfect => "odkaź",
            ProcedureKind.Stitch => "zszyj",
            _ => "nastaw i usztywnij",
        };

        /// <summary>Czas zabiegu w godzinach gry.</summary>
        public static float Hours(ProcedureKind kind) => kind switch
        {
            ProcedureKind.ExtractBullet => 0.75f,
            ProcedureKind.Disinfect => 0.25f,
            ProcedureKind.Stitch => 0.5f,
            _ => 0.75f,
        };

        /// <summary>Drżenie dłoni 0..1: ból (leki go zmniejszają), utrata krwi i zmęczenie.</summary>
        public static float Tremor(WoundsStatus status, float longFatigue) =>
            status == null ? 0f : Mathf.Clamp01(0.7f * status.TotalPain + 0.4f * status.BloodSymptoms + 0.3f * Mathf.Clamp01(longFatigue));

        /// <summary>
        /// Skutek zabiegu o jakości 0..1. Krwawienie staje od pierwszego zabiegu; po ostatnim rana jest wyleczona w obozie:
        /// boli mniej, ciężka słabiej przeszkadza, a tempo gojenia zależy od średniej jakości. True, gdy to był ostatni zabieg.
        /// </summary>
        public static bool Complete(Wound w, float quality, float painScale, float severeEffectScale)
        {
            if (Next(w) == null) return false;
            w.Unchecked = false;
            w.Bandaged = true;
            w.ResidualBleed = 0f;
            w.QualitySum += Mathf.Clamp01(quality);
            w.ProceduresDone++;
            if (Next(w) != null) return false;
            w.Cleaned = true;
            w.PainScale *= painScale;
            if (w.Definition.Severe) w.EffectScale = Mathf.Min(w.EffectScale, severeEffectScale);
            w.HealRate = Mathf.Lerp(WorstHealRate, BestHealRate, w.QualitySum / w.ProceduresDone);
            return true;
        }

        /// <summary>Zdejmuje opaskę; rany na tej kończynie zostają opatrzone.</summary>
        public static void RemoveTourniquet(WoundsStatus status, Wound tourniquet)
        {
            foreach (var w in status.Wounds)
                if (w.Part == tourniquet.Part && w != tourniquet && w.Definition != null && !w.Definition.StopsBleedingOnPart) { w.Bandaged = true; w.ResidualBleed = 0f; }
            status.Remove(tourniquet);
        }
    }
}
