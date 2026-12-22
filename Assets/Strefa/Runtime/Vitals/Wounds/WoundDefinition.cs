using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Część ciała, w którą trafia rana.</summary>
    public enum BodyPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>Obszar, do którego stosuje się efekt rany (Any = gdziekolwiek jest rana).</summary>
    public enum BodyRegion { Any, Head, Torso, Arm, Leg }

    /// <summary>Na co wpływa efekt rany. Każdy rodzaj trafia do jednego kanału (<see cref="WoundChannels.For"/>).</summary>
    public enum WoundEffectKind
    {
        /// <summary>Drżenie rąk (°, suma): broń, wytrych.</summary>
        Tremor,
        /// <summary>Mnożnik prędkości ruchu (iloczyn).</summary>
        MoveSpeedScale,
        /// <summary>Mnożnik zasięgu hałasu kroków (iloczyn).</summary>
        FootstepNoiseScale,
        /// <summary>Mnożnik siły kopniaka (iloczyn).</summary>
        KickPowerScale,
        /// <summary>Mnożnik utraty sił rąk na linie (iloczyn).</summary>
        RopeGripDrainScale,
        /// <summary>Mnożnik szybkości celowania (iloczyn).</summary>
        AdsSpeedScale,
        /// <summary>Przesunięcie tętna (BPM, suma).</summary>
        HeartRateOffset,
    }

    /// <summary>Jeden efekt rany: w danym obszarze ciała dokłada wartość do kanału.</summary>
    [Serializable]
    public sealed class WoundEffect
    {
        public BodyRegion Region = BodyRegion.Any;
        public WoundEffectKind Kind;
        public float Value;

        public WoundEffect() { }
        public WoundEffect(BodyRegion region, WoundEffectKind kind, float value) { Region = region; Kind = kind; Value = value; }

        public bool AppliesTo(BodyPart part) => Region == BodyRegion.Any || Region == WoundDefinition.RegionOf(part);
    }

    /// <summary>
    /// Rodzaj rany jako dane (asset): krwawienie, ból i efekty zależne od części ciała. Nowa rana = nowy asset,
    /// bez zmian w kodzie. Rany nakładają się: efekty iloczynowe mnożą się, sumy dodają.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Rany/Rodzaj rany", fileName = "Wound")]
    public sealed class WoundDefinition : ScriptableObject
    {
        public string Id = "wound";
        public string DisplayName = "Rana";
        [TextArea] public string Description;

        [Header("Krwawienie")]
        [Tooltip("Utrata krwi na minutę (część całej krwi, 0,05 = 5%/min).")]
        [Min(0f)] public float BleedPerMinute;
        [Tooltip("Czas, w którym krwawienie samo ustaje (s); 0 = nie ustaje bez opatrunku.")]
        [Min(0f)] public float ClotSeconds;

        [Header("Ból (0..1)")]
        [Range(0f, 1f)] public float Pain;
        [Tooltip("Część bólu, która zostaje na stałe (do wyleczenia).")]
        [Range(0f, 1f)] public float PainResidual = 0.3f;
        [Tooltip("Czas, po którym ból ponad stały spada o połowę (s).")]
        [Min(0.1f)] public float PainHalfLife = 60f;

        [Header("Leczenie")]
        [Tooltip("Szyna pomaga (złamanie, skręcenie).")]
        public bool Splintable;
        [Tooltip("Czas gojenia (godziny gry); 0 = nie goi się samo.")]
        [Min(0f)] public float HealHours;
        [Tooltip("Goi się dopiero po opatrzeniu (rana cięta).")]
        public bool HealsOnlyDressed;
        [Tooltip("Ciężka: w terenie się nie goi. Leczenie w obozie osłabia jej skutki, do końca goi się w bazie.")]
        public bool Severe;
        [Tooltip("Zabiegi w obozie albo bazie, po kolei; pusta lista = nie wymaga leczenia.")]
        public List<ProcedureKind> Procedures = new List<ProcedureKind>();
        [Tooltip("To nie rana, tylko opaska uciskowa: zatrzymuje krwawienie wszystkich ran na tej części ciała.")]
        public bool StopsBleedingOnPart;

        [Header("Gdzie może trafić (puste = wszędzie)")]
        public List<BodyRegion> AllowedRegions = new List<BodyRegion>();

        [Header("Efekty")]
        public List<WoundEffect> Effects = new List<WoundEffect>();

        public static BodyRegion RegionOf(BodyPart part) => part switch
        {
            BodyPart.Head => BodyRegion.Head,
            BodyPart.Torso => BodyRegion.Torso,
            BodyPart.LeftArm or BodyPart.RightArm => BodyRegion.Arm,
            _ => BodyRegion.Leg,
        };

        public bool CanHit(BodyPart part) =>
            AllowedRegions == null || AllowedRegions.Count == 0 || AllowedRegions.Contains(RegionOf(part)) || AllowedRegions.Contains(BodyRegion.Any);

        public static bool IsLimb(BodyPart part) => part != BodyPart.Head && part != BodyPart.Torso;

        public static string PartName(BodyPart part) => part switch
        {
            BodyPart.Head => "głowa",
            BodyPart.Torso => "tułów",
            BodyPart.LeftArm => "lewa ręka",
            BodyPart.RightArm => "prawa ręka",
            BodyPart.LeftLeg => "lewa noga",
            _ => "prawa noga",
        };
    }
}
