using System;
using Strefa.Vitals;
using UnityEngine;
using UnityEngine.Serialization;

namespace Strefa.Enemies
{
    /// <summary>
    /// Rany przeciwnika: ten sam model co u gracza (<see cref="WoundsStatus"/>: rany z katalogu, krwawienie, śmierć z utraty krwi),
    /// bez części tylko dla gracza (drżenie, tętno, kanały). Do tego dwie sztuczki zamiast symulacji: trafienie w mózg albo serce
    /// zabija od razu, a ból ponad <see cref="KnockdownPain"/> (np. dwa postrzały w tułów) powala: przeciwnik pada z bólu.
    /// Na etapie manekina „pada” znaczy „ginie” (ranny na ziemi: później).
    /// </summary>
    [Serializable]
    public sealed class EnemyVitals
    {
        [Tooltip("Ból (0..1, rany składają się jak niezależne prawdopodobieństwa), przy którym przeciwnik pada z bólu.")]
        [FormerlySerializedAs("ShockPain")]
        [Range(0f, 1f)] public float KnockdownPain = 0.9f;

        [SerializeField] private WoundsStatus wounds = new WoundsStatus();
        [SerializeField] private bool killed;
        [SerializeField] private string cause = "";

        public WoundsStatus Wounds => wounds;
        public bool Dead => killed;
        /// <summary>Przyczyna śmierci (do nakładki); pusta, gdy żyje.</summary>
        public string Cause => cause;

        /// <summary>Zadaje skutek trafienia. Zwraca ranę (null, gdy katalog nie zna rodzaju albo przeciwnik już nie żyje).</summary>
        public Wound Apply(HitOutcome outcome, WoundCatalog catalog)
        {
            if (killed) return null;
            var definition = catalog != null && !string.IsNullOrEmpty(outcome.WoundId) ? catalog.Get(outcome.WoundId) : null;
            var wound = definition != null ? wounds.Inflict(definition, outcome.Part) : null;
            if (outcome.Lethal) Kill(outcome.Describe());
            else Check();
            return wound;
        }

        /// <summary>Upływ czasu: krwawienie, zanik bólu, śmierć z utraty krwi.</summary>
        public void Tick(float dt)
        {
            if (killed || dt <= 0f) return;
            var context = new ExertionContext();
            wounds.Tick(null, context, dt);
            Check();
        }

        public void Kill(string why)
        {
            if (killed) return;
            killed = true;
            cause = why ?? "";
        }

        private void Check()
        {
            if (wounds.Dead) Kill("wykrwawienie");
            else if (wounds.RawPain >= KnockdownPain) Kill("padł z bólu");
        }

        public string Describe() => killed ? $"nie żyje ({cause}); {wounds.Describe()}" : wounds.Describe();
    }
}
