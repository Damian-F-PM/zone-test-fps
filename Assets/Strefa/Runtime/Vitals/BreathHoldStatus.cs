using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Wstrzymanie oddechu (Shift w ADS na stojąco). Tłumi warstwę oddechu, puls zostaje. Zapas powietrza 3–8 s,
    /// krótszy przy wysokim tętnie; po puszczeniu tętno skacze, a po wyczerpaniu trzeba odczekać.
    /// Value = zapas powietrza 0..1.
    /// </summary>
    [Serializable]
    public sealed class BreathHoldStatus : PlayerStatus
    {
        [Tooltip("Zapas (s) w spoczynku i przy maksymalnym tętnie.")]
        public Vector2 HoldSeconds = new Vector2(8f, 3f);
        [Tooltip("Czas pełnego odzyskania zapasu (s).")]
        public float RefillSeconds = 5f;
        [Tooltip("Skok tętna po pełnym wykorzystaniu zapasu (BPM) i czas jego trwania (s).")]
        public float ReleaseSpike = 10f;
        public float SpikeSeconds = 6f;
        [Tooltip("Po wyczerpaniu zapas musi wrócić do tej wartości, zanim znowu da się wstrzymać.")]
        public float RetryFrom = 0.5f;
        [Tooltip("Szybkość narastania i zanikania tłumienia (1/s).")]
        public float BlendSpeed = 4f;

        [SerializeField, Range(0f, 1f)] private float air = 1f;
        private float _suppression, _used;
        private bool _exhausted;

        public override string DisplayName => "Wstrzymanie oddechu";
        public override float Value { get => air; set => air = Mathf.Clamp01(value); }
        public bool Holding { get; private set; }

        public override void Tick(VitalsModel model, in ExertionContext context, float dt)
        {
            var heart = model.Get<HeartRateStatus>();
            float capacity = Mathf.Lerp(HoldSeconds.x, HoldSeconds.y, heart != null ? heart.Intensity : 0f);
            if (_exhausted && air >= RetryFrom) _exhausted = false;

            bool hold = context.HoldBreath && !_exhausted && air > 0f;
            if (hold)
            {
                float used = dt / Mathf.Max(0.1f, capacity);
                air = Mathf.Max(0f, air - used);
                _used += used;
                if (air <= 0f) { _exhausted = true; hold = false; }
            }
            else air = Mathf.Min(1f, air + dt / Mathf.Max(0.1f, RefillSeconds));

            if (Holding && !hold && _used > 0.05f)
                model.AddModifier(this, VitalChannels.HeartRateOffset, ReleaseSpike * Mathf.Clamp01(_used), SpikeSeconds);
            if (!hold) _used = 0f;
            Holding = hold;
            _suppression = Mathf.MoveTowards(_suppression, hold ? 1f : 0f, BlendSpeed * dt);
        }

        public override void Contribute(StatTotals totals) => totals.Add(VitalChannels.BreathSuppression, _suppression);

        public override string Describe() => Holding ? $"wstrzymany, zapas {air:P0}" : _exhausted ? $"zadyszka, zapas {air:P0}" : $"zapas {air:P0}";
    }
}
