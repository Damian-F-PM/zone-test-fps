using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Jedna rana na ciele: rodzaj (dane), miejsce, wiek. Krwawienie i ból liczone z wieku.</summary>
    [Serializable]
    public sealed class Wound
    {
        public WoundDefinition Definition;
        public BodyPart Part;
        [Tooltip("Czas od zranienia (s).")] public float Age;
        [Tooltip("Opatrzona: nie krwawi (leczenie w terenie, kolejny etap).")] public bool Bandaged;

        public Wound() { }
        public Wound(WoundDefinition definition, BodyPart part) { Definition = definition; Part = part; }

        /// <summary>Bieżące krwawienie (część krwi na minutę).</summary>
        public float Bleed
        {
            get
            {
                if (Definition == null || Bandaged) return 0f;
                float clot = Definition.ClotSeconds > 0f ? Mathf.Clamp01(1f - Age / Definition.ClotSeconds) : 1f;
                return Definition.BleedPerMinute * clot;
            }
        }

        /// <summary>Bieżący ból 0..1: maleje z czasem do części stałej.</summary>
        public float Pain
        {
            get
            {
                if (Definition == null) return 0f;
                float r = Definition.PainResidual;
                return Definition.Pain * (r + (1f - r) * Mathf.Pow(0.5f, Age / Definition.PainHalfLife));
            }
        }

        public string Describe() =>
            $"{(Definition != null ? Definition.DisplayName : "?")} ({WoundDefinition.PartName(Part)}{(Bleed > 0f ? $", krwawi {Bleed * 100f:0.#}%/min" : "")})";
    }

    /// <summary>
    /// Rany i krew jako status gracza. Rany (dane z <see cref="WoundDefinition"/>) dokładają efekty do kanałów zależnie od
    /// części ciała; krwawienie obniża krew, ból i utrata krwi dają drżenie, tętno i wolniejszy ruch.
    /// Przy krwi poniżej progu postać umiera (<see cref="Dead"/>). Stoi pierwszy na liście statusów, żeby tętno widziało jego wkład.
    /// </summary>
    [Serializable]
    public sealed class WoundsStatus : PlayerStatus
    {
        [Tooltip("Powrót krwi na minutę, gdy nic nie krwawi.")]
        public float BloodRegenPerMinute = 0.01f;
        [Tooltip("Krew, przy której postać umiera (1 = pełna).")]
        [Range(0f, 1f)] public float DeathBlood = 0.55f;
        [Tooltip("Utrata krwi, od której zaczynają się objawy.")]
        [Range(0f, 1f)] public float SymptomsFromLoss = 0.1f;

        [Header("Objawy utraty krwi (przy progu śmierci)")]
        public float BloodLossTremor = 0.6f;
        public float BloodLossHeartRate = 40f;
        [Range(0f, 1f)] public float BloodLossMoveScale = 0.6f;

        [Header("Objawy bólu (przy bólu 1)")]
        public float PainTremor = 0.35f;
        public float PainHeartRate = 15f;

        [SerializeField, Range(0f, 1f)] private float blood = 1f;
        [SerializeField] private List<Wound> wounds = new List<Wound>();

        public override string DisplayName => "Krew";
        public override float Value { get => blood; set => blood = Mathf.Clamp01(value); }
        public IReadOnlyList<Wound> Wounds => wounds;
        public bool Dead => blood <= DeathBlood;
        public float BloodLoss => 1f - blood;
        /// <summary>Krwawienie ze wszystkich ran (część krwi na minutę).</summary>
        public float TotalBleed { get { float b = 0f; foreach (var w in wounds) b += w.Bleed; return b; } }
        /// <summary>Ból łączny 0..1: rany składają się jak niezależne prawdopodobieństwa.</summary>
        public float TotalPain { get { float keep = 1f; foreach (var w in wounds) keep *= 1f - Mathf.Clamp01(w.Pain); return 1f - keep; } }
        /// <summary>0 bez objawów, 1 na progu śmierci.</summary>
        public float BloodSymptoms => Mathf.InverseLerp(SymptomsFromLoss, 1f - DeathBlood, BloodLoss);

        /// <summary>Nowa rana; null, gdy rodzaj nie może trafić w tę część ciała.</summary>
        public Wound Inflict(WoundDefinition definition, BodyPart part)
        {
            if (definition == null || !definition.CanHit(part)) return null;
            var w = new Wound(definition, part);
            wounds.Add(w);
            return w;
        }

        /// <summary>Pełne wyleczenie (test, później: powrót do stanu sprzed rajdu).</summary>
        public void Clear()
        {
            wounds.Clear();
            blood = 1f;
        }

        public override void Tick(VitalsModel model, in ExertionContext context, float dt)
        {
            if (dt <= 0f) return;
            float bleed = TotalBleed;
            foreach (var w in wounds) w.Age += dt;
            float change = bleed > 0f ? -bleed : BloodRegenPerMinute;
            Value = blood + change * dt / 60f;
        }

        public override void Contribute(StatTotals totals)
        {
            foreach (var w in wounds)
            {
                if (w.Definition == null) continue;
                foreach (var e in w.Definition.Effects)
                    if (e != null && e.AppliesTo(w.Part)) totals.Add(WoundChannels.For(e.Kind), e.Value);
            }

            float pain = TotalPain;
            if (pain > 0f)
            {
                totals.Add(WoundChannels.Pain, pain);
                totals.Add(VitalChannels.Tremor, PainTremor * pain);
                totals.Add(VitalChannels.HeartRateOffset, PainHeartRate * pain);
            }

            if (BloodLoss > 0.001f) totals.Add(WoundChannels.BloodLoss, BloodLoss);
            float s = BloodSymptoms;
            if (s > 0f)
            {
                totals.Add(VitalChannels.Tremor, BloodLossTremor * s);
                totals.Add(VitalChannels.HeartRateOffset, BloodLossHeartRate * s);
                totals.Add(WoundChannels.MoveSpeedScale, Mathf.Lerp(1f, BloodLossMoveScale, s));
            }
        }

        public override string Describe()
        {
            string list = wounds.Count == 0 ? "bez ran" : string.Join("; ", wounds.ConvertAll(w => w.Describe()));
            return $"{blood:P0}, ból {TotalPain:P0}, {list}";
        }
    }
}
