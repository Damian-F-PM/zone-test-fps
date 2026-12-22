using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Niewyspanie po krótkim noclegu (0 = wyspany, 1 = noc bez snu). Drobna kara: lekkie drżenie i wolniejsze celowanie.
    /// Rośnie w drodze, zostaje do następnego noclegu (ustawia je obóz, <see cref="Strefa.World.CampNight"/>).
    /// </summary>
    [Serializable]
    public sealed class SleepDebtStatus : PlayerStatus
    {
        [Tooltip("Drżenie rąk przy niewyspaniu 1 (°).")]
        public float Tremor = 0.12f;
        [Tooltip("Mnożnik szybkości celowania przy niewyspaniu 1.")]
        [Range(0f, 1f)] public float AdsSpeedScale = 0.85f;

        [SerializeField, Range(0f, 1f)] private float value;

        public override string DisplayName => "Niewyspanie";
        public override float Value { get => value; set => this.value = Mathf.Clamp01(value); }

        public override void Tick(VitalsModel model, in ExertionContext context, float dt) { }

        public override void Contribute(StatTotals totals)
        {
            if (value <= 0f) return;
            totals.Add(VitalChannels.Tremor, Tremor * value);
            totals.Add(VitalChannels.AdsSpeedScale, Mathf.Lerp(1f, AdsSpeedScale, value));
        }

        public override string Describe() => value <= 0f ? "wyspany" : $"{value:P0}";
    }
}
