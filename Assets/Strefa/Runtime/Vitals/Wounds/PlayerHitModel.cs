using System;
using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Ochrona balistyczna na strefach ciała (J): ile energii kuli zatrzymuje strefa.</summary>
    public interface IArmorQuery
    {
        float Protection(BodyZone zone);
    }

    /// <summary>
    /// Ochrona z założonego sprzętu gracza (<see cref="WornSet.ZoneTotals"/>). Z właściwością ochrony balistycznej
    /// (<c>prop_ballistic</c>, J, max; asset z gałęzi przeciwników) czyta ją wprost. Bez niej (null, do scalenia obu gałęzi):
    /// element na warstwie pancerza (<see cref="WearLayer.Armor"/>) na klatce albo plecach liczy się jako płyta o ochronie
    /// <see cref="FallbackPlate"/>, reszta ciała bez ochrony.
    /// </summary>
    public sealed class WornArmorQuery : IArmorQuery
    {
        private readonly WornSet _worn;
        private readonly PropertyDefinition _ballistic;
        public readonly float FallbackPlate;

        public WornArmorQuery(WornSet worn, PropertyDefinition ballistic, float fallbackPlate)
        {
            _worn = worn; _ballistic = ballistic; FallbackPlate = fallbackPlate;
        }

        public float Protection(BodyZone zone)
        {
            if (_worn == null) return 0f;
            if (_ballistic != null) return Mathf.Max(0f, _worn.ZoneTotals(zone).Get(_ballistic, 0f));
            if (zone != BodyZone.Chest && zone != BodyZone.Back) return 0f;
            return _worn.WornOn(zone, WearLayer.Armor) != null ? FallbackPlate : 0f;
        }
    }

    /// <summary>Miejsce trafienia gracza (drobniej niż <see cref="BodyPart"/>: klatka i brzuch osobno, bo płyta kryje tylko klatkę).</summary>
    public enum HitTarget { Head, Chest, Abdomen, LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>Waga miejsca trafienia i szansa, że kula tylko drasnęła (gdy pancerz jej nie zatrzymał).</summary>
    [Serializable]
    public sealed class HitTargetWeight
    {
        public HitTarget Target;
        [Min(0f)] public float Weight = 1f;
        [Range(0f, 1f)] public float GrazeChance;

        public HitTargetWeight() { }
        public HitTargetWeight(HitTarget target, float weight, float grazeChance) { Target = target; Weight = weight; GrazeChance = grazeChance; }
    }

    /// <summary>Ustawienia trafień gracza: ukryte wyrównywanie szans (wagi miejsc), rany, wstrząs i adrenalina.</summary>
    [Serializable]
    public sealed class PlayerHitSettings
    {
        [Tooltip("Wagi miejsc trafienia bez pancerza: kończyny częściej niż tułów (ukryte wyrównywanie szans). Głowa tylko draśnięcie.")]
        public List<HitTargetWeight> Targets = DefaultTargets();
        [Tooltip("Mnożnik wagi miejsca osłoniętego płytą: kule „szukają” płyty.")]
        [Min(0f)] public float ArmoredWeightScale = 5f;
        [Tooltip("Ochrona (J), od której strefa liczy się jako osłonięta płytą (przyciąga trafienia).")]
        [Min(0f)] public float ArmoredFrom = 1000f;

        [Header("Rany (id z katalogu)")]
        public string StoppedWound = "bruise";
        public string GrazeWound = "scratch";
        public string PenetratingWound = "gunshot";

        [Header("Wstrząs i adrenalina")]
        [Min(0f)] public float ShockMinSeconds = 3f;
        [Min(0f)] public float ShockMaxSeconds = 6f;
        [Tooltip("Drżenie rąk we wstrząsie (°).")] public float ShockTremor = 0.6f;
        [Tooltip("Przesunięcie tętna we wstrząsie (BPM).")] public float ShockHeartRate = 25f;
        [Tooltip("Adrenalina tłumi ból nowej rany o tyle (0..1) do końca wstrząsu.")]
        [Range(0f, 1f)] public float AdrenalinePainMask = 0.85f;

        public static List<HitTargetWeight> DefaultTargets() => new List<HitTargetWeight>
        {
            new HitTargetWeight(HitTarget.Head, 0.04f, 1f),
            new HitTargetWeight(HitTarget.Chest, 0.14f, 0.15f),
            new HitTargetWeight(HitTarget.Abdomen, 0.10f, 0.2f),
            new HitTargetWeight(HitTarget.LeftArm, 0.15f, 0.5f),
            new HitTargetWeight(HitTarget.RightArm, 0.15f, 0.5f),
            new HitTargetWeight(HitTarget.LeftLeg, 0.21f, 0.45f),
            new HitTargetWeight(HitTarget.RightLeg, 0.21f, 0.45f),
        };
    }

    /// <summary>Wynik trafienia: miejsce, strefa pancerza, czy płyta zatrzymała kulę, czy tylko drasnęła, rana i czas wstrząsu.</summary>
    public struct PlayerHit
    {
        public HitTarget Target;
        public BodyPart Part;
        public BodyZone Zone;
        public float Protection;
        public bool Stopped;
        public bool Graze;
        public string WoundId;
        public float ShockSeconds;
    }

    /// <summary>
    /// Trafienie gracza kulą (czysty C#): gdzie trafia zależy od sprzętu (z płytą kule idą częściej w płytę i kończą się stłuczeniem,
    /// bez pancerza częściej w kończyny niż w tułów), rana jest „nieobejrzana”, adrenalina tłumi jej ból, a przez kilka sekund trwa wstrząs.
    /// Losowanie przez <see cref="System.Random"/> (testy podają ziarno).
    /// </summary>
    public sealed class PlayerHitModel
    {
        public readonly PlayerHitSettings Settings;
        private readonly System.Random _random;

        public PlayerHitModel(PlayerHitSettings settings, System.Random random = null)
        {
            Settings = settings ?? new PlayerHitSettings();
            _random = random ?? new System.Random();
        }

        public static BodyPart PartOf(HitTarget target) => target switch
        {
            HitTarget.Head => BodyPart.Head,
            HitTarget.Chest or HitTarget.Abdomen => BodyPart.Torso,
            HitTarget.LeftArm => BodyPart.LeftArm,
            HitTarget.RightArm => BodyPart.RightArm,
            HitTarget.LeftLeg => BodyPart.LeftLeg,
            _ => BodyPart.RightLeg,
        };

        /// <summary>Strefa pancerza miejsca trafienia; od tyłu klatka i brzuch to plecy.</summary>
        public static BodyZone ZoneOf(HitTarget target, bool fromBehind) => target switch
        {
            HitTarget.Head => BodyZone.Head,
            HitTarget.Chest => fromBehind ? BodyZone.Back : BodyZone.Chest,
            HitTarget.Abdomen => fromBehind ? BodyZone.Back : BodyZone.Abdomen,
            HitTarget.LeftArm => BodyZone.LeftArm,
            HitTarget.RightArm => BodyZone.RightArm,
            HitTarget.LeftLeg => BodyZone.LeftThigh,
            _ => BodyZone.RightThigh,
        };

        /// <summary>Waga miejsca przy danym pancerzu (osłonięte płytą razy <see cref="PlayerHitSettings.ArmoredWeightScale"/>).</summary>
        public float WeightOf(HitTargetWeight t, IArmorQuery armor, bool fromBehind)
        {
            if (t == null) return 0f;
            float protection = armor != null ? armor.Protection(ZoneOf(t.Target, fromBehind)) : 0f;
            return t.Weight * (protection >= Settings.ArmoredFrom ? Settings.ArmoredWeightScale : 1f);
        }

        /// <summary>Losuje miejsce i skutek trafienia kulą o energii <paramref name="energy"/> (J).</summary>
        public PlayerHit Roll(IArmorQuery armor, float energy, bool fromBehind)
        {
            var targets = Settings.Targets;
            float total = 0f;
            foreach (var t in targets) total += WeightOf(t, armor, fromBehind);
            HitTargetWeight picked = null;
            if (total > 0f)
            {
                float r = (float)_random.NextDouble() * total;
                foreach (var t in targets)
                {
                    float w = WeightOf(t, armor, fromBehind);
                    if (w <= 0f) continue;
                    picked = t;
                    if (r < w) break;
                    r -= w;
                }
            }
            picked ??= new HitTargetWeight(HitTarget.Chest, 1f, 0f);

            var hit = new PlayerHit
            {
                Target = picked.Target,
                Part = PartOf(picked.Target),
                Zone = ZoneOf(picked.Target, fromBehind),
            };
            hit.Protection = armor != null ? armor.Protection(hit.Zone) : 0f;
            hit.Stopped = hit.Protection > 0f && energy <= hit.Protection;
            if (hit.Stopped) hit.WoundId = Settings.StoppedWound;
            else
            {
                hit.Graze = _random.NextDouble() < picked.GrazeChance;
                hit.WoundId = hit.Graze ? Settings.GrazeWound : Settings.PenetratingWound;
            }
            float min = Mathf.Min(Settings.ShockMinSeconds, Settings.ShockMaxSeconds);
            hit.ShockSeconds = Mathf.Lerp(min, Mathf.Max(Settings.ShockMinSeconds, Settings.ShockMaxSeconds), (float)_random.NextDouble());
            return hit;
        }

        /// <summary>
        /// Skutek trafienia w statusie ran: rana (nieobejrzana, ból stłumiony adrenaliną do końca wstrząsu) i wstrząs.
        /// Zwraca ranę albo null, gdy rodzaju nie ma w katalogu albo nie trafia w tę część ciała (wstrząs i tak jest).
        /// </summary>
        public Wound Apply(WoundsStatus status, WoundDefinition definition, in PlayerHit hit)
        {
            if (status == null) return null;
            status.Shock.Start(hit.ShockSeconds, Settings.ShockTremor, Settings.ShockHeartRate);
            var wound = status.Inflict(definition, hit.Part);
            if (wound == null) return null;
            wound.Unchecked = true;
            wound.PainMask = Settings.AdrenalinePainMask;
            wound.PainMaskSeconds = hit.ShockSeconds;
            return wound;
        }
    }
}
