using System;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Zmęczenie długie 0..1 (minuty i godziny). Rośnie przy wysokim tętnie i dużym obciążeniu, opada bardzo wolno
    /// tylko w spoczynku. Daje złą pozycję strzelecką: kolba niżej w dołku, przyrządy nie w osi oka, wolniejsze ADS
    /// i powrót po odrzucie, wolny dryf lufy.
    /// </summary>
    [Serializable]
    public sealed class LongFatigueStatus : PlayerStatus
    {
        [Tooltip("Tętno, powyżej którego wysiłek męczy.")]
        public float StrainFrom = 100f;
        [Tooltip("Narastanie na jednostkę wysiłku (1/s). Domyślnie: ok. 8 min sprintu z pełnym ładunkiem = 0,5.")]
        public float GainRate = 3.7e-4f;
        [Tooltip("Opadanie w spoczynku (1/s). Domyślnie: z 1 do 0 w ok. 55 min.")]
        public float RecoveryRate = 3e-4f;
        [Tooltip("Spoczynek = stoi i tętno poniżej tego.")]
        public float RestBelowBpm = 95f;

        [Header("Wpływ na broń przy zmęczeniu 1")]
        public float Drift = 0.6f;
        public float Tremor = 0.08f;
        [Tooltip("Ile wolniej ADS i powrót po odrzucie (0,4 = o 40%).")]
        public float Slowdown = 0.4f;
        [Tooltip("Od jakiego zmęczenia zaczyna się psuć pozycja.")]
        public float PostureFrom = 0.15f;

        [Header("Chwyt broni")]
        [Tooltip("Przejście z chwytu wypoczętego (lewa dłoń daleko na łożu, pochylenie) do zmęczonego (dłoń przy gnieździe magazynka, wyprostowany): od..do zmęczenia.")]
        public Vector2 TiredGripRange = new Vector2(0.6f, 0.8f);

        [SerializeField, Range(0f, 1f)] private float value;

        /// <summary>0 = chwyt wypoczęty, 1 = zmęczony; płynnie w <see cref="TiredGripRange"/>.</summary>
        public float GripFatigue(float fatigue) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TiredGripRange.x, TiredGripRange.y, fatigue));

        public override string DisplayName => "Zmęczenie długie";
        public override float Value { get => value; set => this.value = Mathf.Clamp01(value); }

        /// <summary>Wysiłek na sekundę: nadwyżka tętna (na 60 BPM) razy (1 + obciążenie).</summary>
        public float Strain(float bpm, float loadRatio) => Mathf.Max(0f, (bpm - StrainFrom) / 60f) * (1f + Mathf.Max(0f, loadRatio));

        public override void Tick(VitalsModel model, in ExertionContext context, float dt)
        {
            var heart = model.Get<HeartRateStatus>();
            float bpm = heart != null ? heart.Value : 65f;
            float scale = model.FatigueTimeScale * model.Get(VitalChannels.FatigueRateScale);
            float gain = GainRate * Strain(bpm, context.LoadRatio) * scale;
            bool resting = !context.Moving && bpm < RestBelowBpm;
            float loss = resting ? RecoveryRate * model.FatigueTimeScale : 0f;
            Value = value + (gain - loss) * dt;
        }

        public override void Contribute(StatTotals totals)
        {
            totals.Add(VitalChannels.Drift, Drift * value);
            totals.Add(VitalChannels.Tremor, Tremor * value);
            totals.Add(VitalChannels.GripFatigue, GripFatigue(value));
            totals.Add(VitalChannels.PostureError, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PostureFrom, 1f, value)));
            totals.Add(VitalChannels.AdsSpeedScale, 1f - Slowdown * value);
            totals.Add(VitalChannels.RecoilRecoveryScale, 1f - Slowdown * value);
        }
    }
}
