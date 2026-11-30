using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Tętno (BPM). Cel wynika z wysiłku ruchu, kucania w ruchu i obciążenia; rośnie szybko, opada wolno,
    /// tym wolniej, im większe zmęczenie długie. Daje oddech (rytm i głębokość) i puls (szarpnięcie lufy przy uderzeniu serca).
    /// </summary>
    [Serializable]
    public sealed class HeartRateStatus : PlayerStatus
    {
        [Header("Cel tętna (BPM)")]
        public float Rest = 65f;
        public float Walk = 90f;
        public float Sprint = 160f;
        [Tooltip("Cel przy sprincie taktycznym.")]
        public float TacticalSprint = 185f;
        [Tooltip("Dodatek za ruch w kucaniu.")]
        public float CrouchMove = 10f;
        [Tooltip("Dodatek przy pełnym ładunku w ruchu; na stojąco 30% tego.")]
        public float FullLoad = 25f;
        public float Min = 55f;
        public float Max = 190f;

        [Header("Dochodzenie do celu (stała czasowa, s)")]
        public float RiseTime = 4f;
        public float FallTime = 20f;
        [Tooltip("O ile razy dłużej opada przy zmęczeniu długim = 1.")]
        public float FatigueFallSlowdown = 1.5f;

        [Header("Wpływ na broń")]
        public Vector2 BreathPerMinute = new Vector2(12f, 40f);
        [Tooltip("Amplituda oddechu (°) w spoczynku i przy maksymalnym tętnie.")]
        public Vector2 BreathAmplitude = new Vector2(0.12f, 1.2f);
        [Tooltip("Tętno, od którego widać puls, i amplituda pulsu (°) przy maksimum.")]
        public float PulseVisibleFrom = 100f;
        public float PulseAmplitude = 0.45f;

        [SerializeField] private float bpm = 65f;
        public float Target { get; private set; } = 65f;

        public override string DisplayName => "Tętno";
        public override float Value { get => bpm; set => bpm = Mathf.Clamp(value, Min, Max); }
        /// <summary>0 = spoczynek (70), 1 = maksimum (180).</summary>
        public float Intensity => Mathf.InverseLerp(70f, 180f, bpm);

        public float TargetFor(in ExertionContext c, float offset)
        {
            float e = c.MoveEffort;
            float t = e <= 0.4f ? Mathf.Lerp(Rest, Walk, e / 0.4f) : Mathf.Lerp(Walk, Sprint, (e - 0.4f) / 0.6f);
            if (c.TacticalSprint && c.Moving) t = Mathf.Max(t, TacticalSprint);
            if (c.Crouched && c.Moving) t += CrouchMove;
            t += FullLoad * Mathf.Max(0f, c.LoadRatio) * (c.Moving ? 1f : 0.3f);
            return Mathf.Clamp(t + offset, Min, Max);
        }

        public override void Tick(VitalsModel model, in ExertionContext context, float dt)
        {
            Target = TargetFor(context, model.Get(VitalChannels.HeartRateOffset));
            var fatigue = model.Get<LongFatigueStatus>();
            float fall = FallTime * (1f + FatigueFallSlowdown * (fatigue != null ? fatigue.Value : 0f));
            float tau = Target > bpm ? RiseTime : fall;
            Value = bpm + (Target - bpm) * (1f - Mathf.Exp(-dt / Mathf.Max(0.01f, tau)));
        }

        public override void Contribute(StatTotals totals)
        {
            float n = Intensity;
            totals.Add(VitalChannels.BreathRate, Mathf.Lerp(BreathPerMinute.x, BreathPerMinute.y, n));
            totals.Add(VitalChannels.BreathAmplitude, Mathf.Lerp(BreathAmplitude.x, BreathAmplitude.y, Mathf.Pow(n, 1.3f)));
            totals.Add(VitalChannels.PulseRate, bpm);
            float pulse = Mathf.Clamp01((bpm - PulseVisibleFrom) / Mathf.Max(1f, Max - 10f - PulseVisibleFrom));
            totals.Add(VitalChannels.PulseAmplitude, PulseAmplitude * Mathf.Pow(pulse, 1.5f));
        }

        public override string Describe() => $"{bpm:0} BPM (cel {Target:0})";
    }
}
