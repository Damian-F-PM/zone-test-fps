using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Zmęczenie rąk 0..1. Rośnie, gdy broń jest w górze, proporcjonalnie do jej momentu siły (masa razy ramię,
    /// tłumik wydłuża ramię); w ADS szybciej, jedną ręką dwa razy szybciej, przy zmęczeniu długim szybciej.
    /// Opada w low/high ready, na pasie i przy podparciu. Daje drżenie i opadanie lufy.
    /// </summary>
    [Serializable]
    public sealed class ArmFatigueStatus : PlayerStatus
    {
        [Tooltip("Moment odniesienia (kg·m): karabinek ok. 3,4 kg ze środkiem masy 0,4 m od stopki.")]
        public float ReferenceMoment = 1.36f;
        [Tooltip("Czas do pełnego zmęczenia z bronią odniesienia w ADS (s).")]
        public float SecondsToFullInAds = 60f;
        [Tooltip("Mnożnik narastania w ADS względem broni w górze z biodra.")]
        public float AdsFactor = 1.3f;
        public float OneHandedFactor = 2f;
        [Tooltip("O ile szybciej narasta przy zmęczeniu długim = 1.")]
        public float LongFatigueFactor = 1f;
        [Tooltip("Czas powrotu z 1 do 0 przy opuszczonej broni (s); na pasie i podparciu szybciej.")]
        public float SecondsToRecover = 15f;
        public float SlungRecoveryFactor = 1.5f;

        [Header("Wpływ na broń przy zmęczeniu 1 (rośnie z kwadratem)")]
        public float Tremor = 0.4f;
        public float Sag = 1.5f;

        [SerializeField, Range(0f, 1f)] private float value;

        public override string DisplayName => "Zmęczenie rąk";
        public override float Value { get => value; set => this.value = Mathf.Clamp01(value); }

        /// <summary>Szybkość zmiany (1/s) bez mnożnika czasu: dodatnia = męczy, ujemna = odpoczywa.</summary>
        public float Rate(in ExertionContext c, float longFatigue)
        {
            bool loaded = c.WeaponRaised && !c.Supported && !c.Slung;
            if (!loaded)
                return -(1f / Mathf.Max(0.1f, SecondsToRecover)) * (c.Slung || c.Supported ? SlungRecoveryFactor : 1f);
            float baseRate = 1f / (Mathf.Max(0.1f, SecondsToFullInAds) * AdsFactor);
            float moment = c.WeaponMoment > 0f ? c.WeaponMoment / Mathf.Max(0.01f, ReferenceMoment) : 1f;
            float ads = Mathf.Lerp(1f, AdsFactor, Mathf.Clamp01(c.Ads));
            return baseRate * moment * ads * (c.OneHanded ? OneHandedFactor : 1f) * (1f + LongFatigueFactor * longFatigue);
        }

        public override void Tick(VitalsModel model, in ExertionContext context, float dt)
        {
            var fatigue = model.Get<LongFatigueStatus>();
            float rate = Rate(context, fatigue != null ? fatigue.Value : 0f);
            if (rate > 0f) rate *= model.Get(VitalChannels.FatigueRateScale);
            Value = value + rate * dt;
        }

        public override void Contribute(StatTotals totals)
        {
            float k = value * value;
            totals.Add(VitalChannels.Tremor, Tremor * k);
            totals.Add(VitalChannels.Sag, Sag * k);
        }
    }
}
