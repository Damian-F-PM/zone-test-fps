using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Wstrząs po trafieniu kulą (czysty C#, część <see cref="WoundsStatus"/>): przez kilka sekund drżenie rąk i wyższe tętno,
    /// w ostatniej sekundzie słabnie. Kolejne trafienie przedłuża wstrząs do dłuższego z czasów i bierze silniejsze objawy.
    /// </summary>
    [Serializable]
    public sealed class HitShock
    {
        [Tooltip("Ostatnie sekundy wstrząsu: objawy słabną do zera.")]
        [Min(0f)] public float FadeSeconds = 1f;

        [SerializeField] private float remaining;
        [SerializeField] private float tremor;
        [SerializeField] private float heartRate;

        /// <summary>Pozostały czas wstrząsu (s).</summary>
        public float Remaining => remaining;
        public bool Active => remaining > 0f;
        /// <summary>Siła objawów 0..1 (1 do ostatniej sekundy, potem spada).</summary>
        public float Strength => remaining <= 0f ? 0f : FadeSeconds > 0f ? Mathf.Clamp01(remaining / FadeSeconds) : 1f;
        public float Tremor => tremor * Strength;
        public float HeartRate => heartRate * Strength;

        /// <summary>Nowy wstrząs: <paramref name="seconds"/> s drżenia o sile <paramref name="tremorDegrees"/> i tętna +<paramref name="heartRateOffset"/>.</summary>
        public void Start(float seconds, float tremorDegrees, float heartRateOffset)
        {
            if (seconds <= 0f) return;
            if (!Active) { tremor = 0f; heartRate = 0f; }
            remaining = Mathf.Max(remaining, seconds);
            tremor = Mathf.Max(tremor, tremorDegrees);
            heartRate = Mathf.Max(heartRate, heartRateOffset);
        }

        public void Tick(float dt)
        {
            if (dt > 0f) remaining = Mathf.Max(0f, remaining - dt);
        }

        public void Clear() { remaining = 0f; tremor = 0f; heartRate = 0f; }

        public void Contribute(StatTotals totals)
        {
            if (!Active) return;
            totals.Add(VitalChannels.Tremor, Tremor);
            totals.Add(VitalChannels.HeartRateOffset, HeartRate);
        }
    }
}
