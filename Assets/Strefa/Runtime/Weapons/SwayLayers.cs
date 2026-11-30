using System;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Warstwa kołysania broni: czyta kanały statusów i zwraca kąty (x = lufa w dół, y = w prawo, z = przechył, stopnie).
    /// Nowy ruch broni (np. od rany albo zimna) = nowa podklasa na liście w <see cref="WeaponSway"/>.
    /// </summary>
    [Serializable]
    public abstract class SwayLayer
    {
        [Tooltip("Ile warstwy zostaje w pełnym celowaniu (0..1).")]
        public float AdsScale = 1f;
        [Tooltip("Mnożnik całej warstwy (strojenie).")]
        public float Strength = 1f;

        public abstract string DisplayName { get; }
        /// <summary>Bieżąca amplituda (°) do nakładki debugowej.</summary>
        public float Amplitude { get; protected set; }

        public abstract Vector3 Evaluate(PlayerVitals vitals, float time, float dt);

        /// <summary>Wygładza amplitudę, żeby skoki statusu (np. klawisze testowe) nie szarpały bronią.</summary>
        protected float SmoothAmplitude(float target, float dt, float tau = 0.3f)
        {
            Amplitude += (target * Strength - Amplitude) * (1f - Mathf.Exp(-dt / Mathf.Max(0.01f, tau)));
            return Amplitude;
        }

        protected static float Noise(float t, float seed) => (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f;
    }

    /// <summary>Oddech: ósemka góra–dół w rytmie oddechu; wstrzymanie oddechu ją tłumi.</summary>
    [Serializable]
    public sealed class BreathSwayLayer : SwayLayer
    {
        [Tooltip("Stosunek ruchu w bok do ruchu w pionie.")]
        public float Sideways = 0.35f;
        private float _phase;

        public BreathSwayLayer() { AdsScale = 0.7f; }
        public override string DisplayName => "oddech";

        public override Vector3 Evaluate(PlayerVitals vitals, float time, float dt)
        {
            float rate = vitals.Get(VitalChannels.BreathRate);
            if (rate <= 0f) rate = 12f;
            _phase = Mathf.Repeat(_phase + 2f * Mathf.PI * rate / 60f * dt, 2f * Mathf.PI);
            float a = SmoothAmplitude(vitals.Get(VitalChannels.BreathAmplitude) * (1f - vitals.Get(VitalChannels.BreathSuppression)), dt, 0.2f);
            return new Vector3(-a * Mathf.Sin(_phase), a * Sideways * Mathf.Sin(2f * _phase), 0f);
        }
    }

    /// <summary>Puls: krótkie szarpnięcie lufy przy każdym uderzeniu serca.</summary>
    [Serializable]
    public sealed class PulseSwayLayer : SwayLayer
    {
        [Tooltip("Narastanie i zanik szarpnięcia (s).")]
        public float Rise = 0.03f;
        public float Decay = 0.09f;
        public float Sideways = 0.3f;
        private float _phase, _sinceBeat = 10f, _side = 1f;

        public PulseSwayLayer() { AdsScale = 1f; }
        public override string DisplayName => "puls";

        public override Vector3 Evaluate(PlayerVitals vitals, float time, float dt)
        {
            float bpm = Mathf.Max(30f, vitals.Get(VitalChannels.PulseRate));
            _phase += bpm / 60f * dt;
            _sinceBeat += dt;
            if (_phase >= 1f) { _phase -= Mathf.Floor(_phase); _sinceBeat = 0f; _side = UnityEngine.Random.value < 0.5f ? -1f : 1f; }
            float shape = _sinceBeat < Rise ? _sinceBeat / Rise : Mathf.Exp(-(_sinceBeat - Rise) / Decay);
            float a = SmoothAmplitude(vitals.Get(VitalChannels.PulseAmplitude), dt) * shape;
            return new Vector3(-a, a * Sideways * _side, 0f);
        }
    }

    /// <summary>Drżenie: drobny szum kilku herców (zmęczone ręce, trochę przy zmęczeniu długim).</summary>
    [Serializable]
    public sealed class TremorSwayLayer : SwayLayer
    {
        public float Frequency = 8f;
        public TremorSwayLayer() { AdsScale = 0.8f; }
        public override string DisplayName => "drżenie";

        public override Vector3 Evaluate(PlayerVitals vitals, float time, float dt)
        {
            float a = SmoothAmplitude(vitals.Get(VitalChannels.Tremor), dt);
            return new Vector3(a * Noise(time * Frequency, 1.3f), a * Noise(time * Frequency, 7.7f), 0f);
        }
    }

    /// <summary>Opadanie: zmęczone ręce powoli opuszczają lufę, gracz koryguje myszą.</summary>
    [Serializable]
    public sealed class SagSwayLayer : SwayLayer
    {
        public override string DisplayName => "opadanie";

        public override Vector3 Evaluate(PlayerVitals vitals, float time, float dt)
        {
            float a = SmoothAmplitude(vitals.Get(VitalChannels.Sag), dt, 0.8f);
            return new Vector3(a, 0f, 0f);
        }
    }

    /// <summary>Dryf: wolne błądzenie lufy przy zmęczeniu długim.</summary>
    [Serializable]
    public sealed class DriftSwayLayer : SwayLayer
    {
        public float Frequency = 0.3f;
        public DriftSwayLayer() { AdsScale = 0.6f; }
        public override string DisplayName => "dryf";

        public override Vector3 Evaluate(PlayerVitals vitals, float time, float dt)
        {
            float a = SmoothAmplitude(vitals.Get(VitalChannels.Drift), dt, 1f);
            return new Vector3(a * Noise(time * Frequency, 3.1f), a * Noise(time * Frequency, 9.4f), 0f);
        }
    }
}
