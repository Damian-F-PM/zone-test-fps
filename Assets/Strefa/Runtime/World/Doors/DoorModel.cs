using System;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Stan zamka. Zepsuty (wyważony, podważony) nie da się już zamknąć i zostawia ślad.</summary>
    public enum DoorLock { Locked, Unlocked, Broken }

    /// <summary>Sposób przejścia przez zamknięte drzwi.</summary>
    public enum DoorMethod { Pick, Pry, Kick }

    /// <summary>
    /// Parametry drzwi (dane, strojone w Inspectorze i w generatorze sceny). Ten sam typ drzwi
    /// przechodzi się kilkoma sposobami, które różnią się czasem, hałasem i sprzętem.
    /// </summary>
    [Serializable]
    public sealed class DoorSpec
    {
        public bool StartsLocked = true;
        [Tooltip("Id klucza, który otwiera zamek od razu i cicho (pusty: drzwi bez klucza w grze).")]
        public string KeyId = "";

        [Header("Wytrych (cicho, wolno)")]
        [Tooltip("Czas otwierania wytrychem dobrej jakości, bez drżenia rąk (s).")]
        [Min(0.1f)] public float PickSeconds = 8f;
        [Tooltip("Drżenie rąk (kanał Tremor, °), przy którym wytrych idzie dwa razy wolniej.")]
        [Min(0.01f)] public float PickTremorHalving = 0.4f;
        [Tooltip("Zasięg hałasu przy otwarciu zamka wytrychem (m).")]
        [Min(0f)] public float PickNoise = 3f;

        [Header("Łom (szybciej, głośno, zostaje ślad)")]
        public bool CanPry = true;
        [Min(0.1f)] public float PrySeconds = 4f;
        [Tooltip("Zasięg hałasu w trakcie podważania (m).")]
        [Min(0f)] public float PryNoise = 15f;

        [Header("Kopniak (natychmiast, bardzo głośno)")]
        [Tooltip("Wytrzymałość drzwi na kopniaki: 0,5 słabe, 1 zwykłe, 2 solidne, 100 stalowe.")]
        [Min(0.01f)] public float KickStrength = 1f;
        [Tooltip("Uszkodzenie framugi po jednym kopniaku siłą 1 w drzwi o wytrzymałości 1 (1 = wyważone).")]
        [Range(0f, 1f)] public float FrameDamagePerKick = 0.34f;
        [Tooltip("Szansa na wyważenie od razu przy sile = wytrzymałości (skalowana ich stosunkiem).")]
        [Range(0f, 1f)] public float KickLuckChance = 0.15f;
        [Min(0f)] public float KickNoise = 35f;
    }

    /// <summary>Wynik jednego kroku czynności przy drzwiach.</summary>
    public readonly struct DoorStep
    {
        /// <summary>Zamek przestał blokować w tym kroku.</summary>
        public readonly bool Opened;
        /// <summary>Zasięg hałasu tego kroku (m); 0 = cicho.</summary>
        public readonly float Noise;
        public readonly string Message;

        public DoorStep(bool opened, float noise, string message) { Opened = opened; Noise = noise; Message = message; }
        public static readonly DoorStep None = new DoorStep(false, 0f, null);
    }

    /// <summary>Logika drzwi bez MonoBehaviour: zamek, postęp wytrycha i łomu, uszkodzenie framugi.</summary>
    public sealed class DoorModel
    {
        public DoorSpec Spec { get; }
        public DoorLock Lock { get; private set; }
        public bool IsOpen { get; private set; }
        /// <summary>Postęp wytrycha 0..1. Przerwanie go zeruje (zapadki wracają).</summary>
        public float PickProgress { get; private set; }
        /// <summary>Postęp łomu 0..1. Zostaje po przerwaniu (framuga już wygięta).</summary>
        public float PryProgress { get; private set; }
        /// <summary>Uszkodzenie framugi od kopniaków 0..1.</summary>
        public float FrameDamage { get; private set; }
        /// <summary>Widoczne ślady włamania (łom, kopniaki).</summary>
        public bool Marked { get; private set; }

        public bool CanOpen => Lock != DoorLock.Locked;

        public DoorModel(DoorSpec spec)
        {
            Spec = spec ?? new DoorSpec();
            Lock = Spec.StartsLocked ? DoorLock.Locked : DoorLock.Unlocked;
        }

        /// <summary>Otwiera albo zamyka skrzydło; false, gdy zamek blokuje.</summary>
        public bool ToggleOpen()
        {
            if (!CanOpen) return false;
            IsOpen = !IsOpen;
            return true;
        }

        /// <summary>Klucz: pasujący otwiera zamek od razu i cicho, inny nie robi nic.</summary>
        public DoorStep UseKey(string keyId)
        {
            if (Lock != DoorLock.Locked) return DoorStep.None;
            if (string.IsNullOrEmpty(Spec.KeyId) || keyId != Spec.KeyId) return new DoorStep(false, 0f, "Klucz nie pasuje");
            Lock = DoorLock.Unlocked;
            return new DoorStep(true, 0f, "Zamek otwarty kluczem");
        }

        /// <summary>Krok otwierania wytrychem. <paramref name="quality"/> 0..1+, <paramref name="tremor"/> drżenie rąk (°).</summary>
        public DoorStep Pick(float dt, float quality, float tremor)
        {
            if (Lock != DoorLock.Locked || dt <= 0f) return DoorStep.None;
            PickProgress = Mathf.Clamp01(PickProgress + dt * PickRate(quality, tremor));
            if (PickProgress < 1f) return DoorStep.None;
            Lock = DoorLock.Unlocked;
            return new DoorStep(true, Spec.PickNoise, "Zamek otwarty wytrychem");
        }

        /// <summary>Postęp wytrycha na sekundę; drżenie rąk spowalnia (przy <see cref="DoorSpec.PickTremorHalving"/> dwa razy).</summary>
        public float PickRate(float quality, float tremor) =>
            Mathf.Max(0f, quality) / Spec.PickSeconds / (1f + Mathf.Max(0f, tremor) / Spec.PickTremorHalving);

        /// <summary>Przerwanie wytrycha: postęp przepada.</summary>
        public void InterruptPick() => PickProgress = 0f;

        /// <summary>Krok podważania łomem. Hałas trwa przez całą czynność; koniec psuje zamek.</summary>
        public DoorStep Pry(float dt, float quality)
        {
            if (Lock != DoorLock.Locked || dt <= 0f) return DoorStep.None;
            if (!Spec.CanPry) return new DoorStep(false, 0f, "Łom nie ma tu zaczepienia");
            PryProgress = Mathf.Clamp01(PryProgress + dt * Mathf.Max(0f, quality) / Spec.PrySeconds);
            Marked = true;
            if (PryProgress < 1f) return new DoorStep(false, Spec.PryNoise, null);
            Lock = DoorLock.Broken;
            return new DoorStep(true, Spec.PryNoise * 1.5f, "Zamek wyłamany łomem");
        }

        /// <summary>
        /// Kopniak siłą <paramref name="power"/> (1 = zdrowy, stojący). <paramref name="roll"/> 0..1 losuje szczęśliwe trafienie.
        /// Niezamknięte drzwi po prostu się otwierają.
        /// </summary>
        public DoorStep Kick(float power, float roll)
        {
            float noise = Spec.KickNoise;
            if (IsOpen) return new DoorStep(false, noise * 0.3f, null);
            if (Lock != DoorLock.Locked)
            {
                IsOpen = true;
                return new DoorStep(true, noise * 0.5f, "Drzwi otwarte kopniakiem");
            }
            float ratio = Mathf.Max(0f, power) / Spec.KickStrength;
            FrameDamage = Mathf.Clamp01(FrameDamage + Spec.FrameDamagePerKick * ratio);
            Marked = true;
            bool lucky = roll < Spec.KickLuckChance * Mathf.Min(ratio, 1f);
            if (FrameDamage < 1f && !lucky)
                return new DoorStep(false, noise, ratio < 0.05f ? "Drzwi ani drgną" : "Framuga trzeszczy");
            Lock = DoorLock.Broken;
            FrameDamage = 1f;
            IsOpen = true;
            return new DoorStep(true, noise, "Drzwi wyważone");
        }

        public string Describe()
        {
            string state = Lock switch
            {
                DoorLock.Locked => "zamknięte na klucz",
                DoorLock.Broken => "zamek wyłamany",
                _ => "niezamknięte",
            };
            string extra = Lock == DoorLock.Locked && (PryProgress > 0f || FrameDamage > 0f)
                ? $", łom {PryProgress:P0}, framuga {FrameDamage:P0}" : "";
            return (IsOpen ? "otwarte, " : "") + state + extra;
        }
    }
}
