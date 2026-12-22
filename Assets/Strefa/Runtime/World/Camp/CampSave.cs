using System;
using System.Collections.Generic;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Zapis stanu z noclegu (pierwsza wersja): czas gry, krew, rany, leki, niewyspanie i punkt mapy z obozem.
    /// Ekwipunek jeszcze nie jest zapisywany. Czysty C# + JSON (<see cref="JsonUtility"/>); dziś wyprawa trzyma go tylko w pamięci.
    /// </summary>
    [Serializable]
    public sealed class CampSave
    {
        [Serializable]
        public sealed class SavedWound
        {
            public string Id;
            public BodyPart Part;
            public float Age;
            public bool Bandaged;
            public float ResidualBleed;
            public bool Splinted;
            public float EffectScale = 1f;
            public float PainScale = 1f;
            public bool Cleaned;
            public float Healing;
            public int ProceduresDone;
            public float QualitySum;
            public float HealRate = 1f;
        }

        public int Day;
        public float SecondOfDay;
        public float Blood = 1f;
        public float PainkillerRelief;
        public float PainkillerSeconds;
        public float SleepDebt;
        public string NodeId;
        public List<SavedWound> Wounds = new List<SavedWound>();

        public static CampSave Capture(VitalsModel model, GameClock clock, string nodeId)
        {
            var save = new CampSave { NodeId = nodeId };
            if (clock != null) { save.Day = clock.Day; save.SecondOfDay = clock.SecondOfDay; }
            var wounds = model?.Get<WoundsStatus>();
            if (wounds != null)
            {
                save.Blood = wounds.Value;
                save.PainkillerRelief = wounds.PainkillerRelief;
                save.PainkillerSeconds = wounds.PainkillerSeconds;
                foreach (var w in wounds.Wounds)
                {
                    if (w.Definition == null) continue;
                    save.Wounds.Add(new SavedWound
                    {
                        Id = w.Definition.Id, Part = w.Part, Age = w.Age, Bandaged = w.Bandaged, ResidualBleed = w.ResidualBleed,
                        Splinted = w.Splinted, EffectScale = w.EffectScale, PainScale = w.PainScale, Cleaned = w.Cleaned, Healing = w.Healing,
                        ProceduresDone = w.ProceduresDone, QualitySum = w.QualitySum, HealRate = w.HealRate,
                    });
                }
            }
            var debt = model?.Get<SleepDebtStatus>();
            if (debt != null) save.SleepDebt = debt.Value;
            return save;
        }

        /// <summary>Przywraca stan ciała i zegara; <paramref name="lookup"/> zwraca rodzaj rany po id. Zwraca liczbę nieznanych ran.</summary>
        public int Restore(VitalsModel model, GameClock clock, Func<string, WoundDefinition> lookup)
        {
            clock?.Set(Day, SecondOfDay);
            int missing = 0;
            var wounds = model?.Get<WoundsStatus>();
            if (wounds != null)
            {
                wounds.Clear();
                wounds.Value = Blood;
                wounds.SetPainkillers(PainkillerRelief, PainkillerSeconds);
                foreach (var s in Wounds)
                {
                    var def = lookup?.Invoke(s.Id);
                    if (def == null) { missing++; continue; }
                    wounds.Add(new Wound(def, s.Part)
                    {
                        Age = s.Age, Bandaged = s.Bandaged, ResidualBleed = s.ResidualBleed, Splinted = s.Splinted,
                        EffectScale = s.EffectScale, PainScale = s.PainScale, Cleaned = s.Cleaned, Healing = s.Healing,
                        ProceduresDone = s.ProceduresDone, QualitySum = s.QualitySum, HealRate = s.HealRate,
                    });
                }
            }
            var debt = model?.Get<SleepDebtStatus>();
            if (debt != null) debt.Value = SleepDebt;
            return missing;
        }

        public string ToJson() => JsonUtility.ToJson(this, true);
        public static CampSave FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<CampSave>(json);
    }
}
