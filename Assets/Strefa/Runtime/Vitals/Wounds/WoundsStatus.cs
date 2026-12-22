using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Jedna rana na ciele: rodzaj (dane), miejsce, wiek. Krwawienie i ból liczone z wieku.</summary>
    [Serializable]
    public sealed class Wound
    {
        public WoundDefinition Definition;
        public BodyPart Part;
        [Tooltip("Czas od zranienia (s).")] public float Age;
        [Tooltip("Opatrzona (opatrunek, gaza). Krwawi już tylko w części ResidualBleed.")] public bool Bandaged;
        [Tooltip("Część krwawienia, która zostaje pod opatrunkiem (0 = opatrunek zatrzymał; krwotok pod zwykłym bandażem przesiąka).")]
        [Range(0f, 1f)] public float ResidualBleed;
        [Tooltip("W szynie: efekty rany i ból słabsze.")] public bool Splinted;
        [Tooltip("Siła efektów rany (1 = pełna; szyna zmniejsza).")]
        [Range(0f, 1f)] public float EffectScale = 1f;
        [Tooltip("Mnożnik bólu tej rany (szyna zmniejsza).")]
        [Range(0f, 1f)] public float PainScale = 1f;
        [Tooltip("Wszystkie zabiegi w obozie albo bazie zrobione.")] public bool Cleaned;
        [Tooltip("Postęp gojenia (0 = świeża, 1 = zagojona i znika). Skutki i ból słabną razem z nim.")]
        [Range(0f, 1f)] public float Healing;
        [Tooltip("Ile zabiegów z listy rany już zrobiono.")] public int ProceduresDone;
        [Tooltip("Suma jakości zrobionych zabiegów (każdy 0..1).")] public float QualitySum;
        [Tooltip("Tempo gojenia (1 = zwykłe); po zabiegach zależy od ich jakości.")] public float HealRate = 1f;
        [Tooltip("Świeże trafienie, jeszcze nieobejrzane: zwykły interfejs mówi tylko „coś cię trafiło”, prawdę pokazują oględziny.")]
        public bool Unchecked;
        [Tooltip("Adrenalina po trafieniu: pozostały czas, przez który ból tej rany jest stłumiony (s).")]
        [Min(0f)] public float PainMaskSeconds;
        [Tooltip("Siła stłumienia bólu przez adrenalinę (0..1).")]
        [Range(0f, 1f)] public float PainMask;

        /// <summary>Ostatnie sekundy adrenaliny: ból wraca stopniowo.</summary>
        public const float PainMaskFadeSeconds = 1.5f;

        public Wound() { }
        public Wound(WoundDefinition definition, BodyPart part) { Definition = definition; Part = part; }

        /// <summary>Bieżące krwawienie (część krwi na minutę).</summary>
        public float Bleed
        {
            get
            {
                if (Definition == null) return 0f;
                float clot = Definition.ClotSeconds > 0f ? Mathf.Clamp01(1f - Age / Definition.ClotSeconds) : 1f;
                return Definition.BleedPerMinute * clot * (Bandaged ? ResidualBleed : 1f);
            }
        }

        /// <summary>Bieżący ból 0..1: maleje z czasem do części stałej.</summary>
        public float Pain
        {
            get
            {
                if (Definition == null) return 0f;
                float r = Definition.PainResidual;
                float adrenaline = PainMaskSeconds > 0f ? 1f - PainMask * Mathf.Clamp01(PainMaskSeconds / PainMaskFadeSeconds) : 1f;
                return adrenaline * PainScale * (1f - Healing) * Definition.Pain * (r + (1f - r) * Mathf.Pow(0.5f, Age / Definition.PainHalfLife));
            }
        }

        /// <summary>Wartość efektu po szynie, gojeniu i stymulancie: iloczyn zbliża się do 1, suma do 0.</summary>
        public float Scaled(WoundEffect effect, StatChannel channel, float strength = 1f)
        {
            float scale = EffectScale * (1f - Healing) * strength;
            return channel.Aggregation == ChannelAggregation.Product ? Mathf.Lerp(1f, effect.Value, scale) : effect.Value * scale;
        }

        /// <summary>Czy rana teraz się goi: lekka sama (cięta po opatrzeniu), ciężka tylko wyleczona i w bazie.</summary>
        public bool CanHeal(bool inBase)
        {
            if (Definition == null || Definition.HealHours <= 0f) return false;
            if (Definition.Severe) return Cleaned && inBase;
            return !Definition.HealsOnlyDressed || Bandaged;
        }

        public string Describe() =>
            $"{(Definition != null ? Definition.DisplayName : "?")} ({WoundDefinition.PartName(Part)}{(Bleed > 0f ? $", krwawi {Bleed * 100f:0.#}%/min" : "")}{(Unchecked ? ", nieobejrzana" : "")})";
    }

    /// <summary>
    /// Rany i krew jako status gracza. Rany (dane z <see cref="WoundDefinition"/>) dokładają efekty do kanałów zależnie od
    /// części ciała; krwawienie obniża krew, ból i utrata krwi dają drżenie, tętno i wolniejszy ruch.
    /// Przy krwi poniżej progu postać umiera (<see cref="Dead"/>). Stoi pierwszy na liście statusów, żeby tętno widziało jego wkład.
    /// </summary>
    [Serializable]
    public sealed class WoundsStatus : PlayerStatus
    {
        [Tooltip("Powrót krwi na minutę, gdy nic nie krwawi.")]
        public float BloodRegenPerMinute = 0.01f;
        [Tooltip("Krew, przy której postać umiera (1 = pełna).")]
        [Range(0f, 1f)] public float DeathBlood = 0.55f;
        [Tooltip("Utrata krwi, od której zaczynają się objawy.")]
        [Range(0f, 1f)] public float SymptomsFromLoss = 0.1f;

        [Header("Objawy utraty krwi (przy progu śmierci)")]
        public float BloodLossTremor = 0.6f;
        public float BloodLossHeartRate = 40f;
        [Range(0f, 1f)] public float BloodLossMoveScale = 0.6f;

        [Header("Objawy bólu (przy bólu 1)")]
        public float PainTremor = 0.35f;
        public float PainHeartRate = 15f;

        [SerializeField, Range(0f, 1f)] private float blood = 1f;
        [SerializeField] private List<Wound> wounds = new List<Wound>();
        [Tooltip("Pozostały czas działania leków przeciwbólowych (s).")]
        [SerializeField] private float painkillerSeconds;
        [Tooltip("Siła leków: część bólu, którą znoszą (0..1).")]
        [SerializeField, Range(0f, 1f)] private float painkillerRelief;
        [Tooltip("Ostatnie sekundy działania leków: ich siła wygasa.")]
        public float PainkillerFadeSeconds = 60f;

        [Header("Stymulant")]
        [Tooltip("Jaka część skutków ran znika, gdy działa (0..1).")]
        [Range(0f, 1f)] public float StimulantWoundRelief = 0.6f;
        [Tooltip("Mnożnik narastania zmęczenia, gdy działa.")]
        [Range(0f, 1f)] public float StimulantFatigueRate = 0.3f;
        public float StimulantHeartRate = 20f;
        [Tooltip("Zjazd: tyle zmęczenia długiego dochodzi, gdy przestaje działać.")]
        [Range(0f, 1f)] public float StimulantCrash = 0.35f;
        [SerializeField] private float stimulantSeconds;

        [Tooltip("Wstrząs po trafieniu kulą (drżenie i tętno przez kilka sekund).")]
        [SerializeField] private HitShock shock = new HitShock();

        public override string DisplayName => "Krew";
        public override float Value { get => blood; set => blood = Mathf.Clamp01(value); }
        public IReadOnlyList<Wound> Wounds => wounds;
        public bool Dead => blood <= DeathBlood;
        public float BloodLoss => 1f - blood;
        /// <summary>Krwawienie ze wszystkich ran (część krwi na minutę).</summary>
        public float TotalBleed { get { float b = 0f; foreach (var w in wounds) b += BleedOf(w); return b; } }
        /// <summary>Krwawienie z części ciała (opaska uciskowa na niej zatrzymuje wszystko).</summary>
        public float BleedOf(BodyPart part) { float b = 0f; foreach (var w in wounds) if (w.Part == part) b += BleedOf(w); return b; }
        /// <summary>Krwawienie rany z uwzględnieniem opaski uciskowej na jej części ciała.</summary>
        public float BleedOf(Wound w) => w == null || HasTourniquet(w.Part) ? 0f : w.Bleed;
        /// <summary>Jest krwawienie, które samo nie ustanie (nieopatrzony postrzał, krwotok bez opaski, przesiąknięty opatrunek).</summary>
        public bool BleedsUntilDressed
        {
            get
            {
                foreach (var w in wounds) if (w.Definition != null && w.Definition.ClotSeconds <= 0f && BleedOf(w) > 0f) return true;
                return false;
            }
        }
        public bool HasTourniquet(BodyPart part)
        {
            foreach (var w in wounds) if (w.Part == part && w.Definition != null && w.Definition.StopsBleedingOnPart) return true;
            return false;
        }
        /// <summary>Ból ran bez leków 0..1: rany składają się jak niezależne prawdopodobieństwa.</summary>
        public float RawPain { get { float keep = 1f; foreach (var w in wounds) keep *= 1f - Mathf.Clamp01(w.Pain); return 1f - keep; } }
        /// <summary>Ból odczuwany (po lekach).</summary>
        public float TotalPain => RawPain * (1f - PainkillerStrength);
        /// <summary>Bieżąca siła leków przeciwbólowych 0..1 (wygasa w ostatnich sekundach).</summary>
        public float PainkillerStrength => painkillerSeconds <= 0f ? 0f
            : painkillerRelief * (PainkillerFadeSeconds > 0f ? Mathf.Clamp01(painkillerSeconds / PainkillerFadeSeconds) : 1f);
        public float PainkillerSeconds => painkillerSeconds;
        /// <summary>Leki zagłuszają ból tak, że oględziny go nie pokazują.</summary>
        public bool PainMasked => PainkillerStrength >= 0.5f;
        public bool StimulantActive => stimulantSeconds > 0f;
        /// <summary>Stymulant: słabsze skutki ran i wolniejsze męczenie na czas działania, potem zjazd (<see cref="StimulantCrash"/>).</summary>
        public void TakeStimulant(float seconds) => stimulantSeconds = Mathf.Max(stimulantSeconds, seconds);
        /// <summary>Wstrząs po trafieniu (null w starych zapisach sceny traktowany jak brak wstrząsu).</summary>
        public HitShock Shock => shock ??= new HitShock();

        /// <summary>Jest rana, której gracz jeszcze nie obejrzał.</summary>
        public bool HasUnchecked { get { foreach (var w in wounds) if (w.Unchecked) return true; return false; } }

        /// <summary>Oględziny: wszystkie świeże rany stają się znane. Zwraca, ile ich było.</summary>
        public int MarkChecked()
        {
            int n = 0;
            foreach (var w in wounds) if (w.Unchecked) { w.Unchecked = false; n++; }
            return n;
        }

        /// <summary>Krwawienie z ran, o których gracz wie (bez nieobejrzanych).</summary>
        public float KnownBleed { get { float b = 0f; foreach (var w in wounds) if (!w.Unchecked) b += BleedOf(w); return b; } }

        /// <summary>Leki przeciwbólowe: silniejsza dawka zastępuje słabszą, czas nie sumuje się ponad dłuższy.</summary>
        public void TakePainkiller(float relief, float seconds)
        {
            painkillerRelief = Mathf.Max(PainkillerStrength, Mathf.Clamp01(relief));
            painkillerSeconds = Mathf.Max(painkillerSeconds, seconds);
        }
        /// <summary>0 bez objawów, 1 na progu śmierci.</summary>
        public float BloodSymptoms => Mathf.InverseLerp(SymptomsFromLoss, 1f - DeathBlood, BloodLoss);

        /// <summary>Nowa rana; null, gdy rodzaj nie może trafić w tę część ciała.</summary>
        public Wound Inflict(WoundDefinition definition, BodyPart part)
        {
            if (definition == null || !definition.CanHit(part)) return null;
            var w = new Wound(definition, part);
            wounds.Add(w);
            return w;
        }

        /// <summary>Zdejmuje „ranę” (np. opaskę uciskową) z listy.</summary>
        public bool Remove(Wound wound) => wounds.Remove(wound);

        /// <summary>Dodaje gotową ranę (wczytanie zapisu).</summary>
        public void Add(Wound wound) { if (wound != null && wound.Definition != null) wounds.Add(wound); }

        public float PainkillerRelief => painkillerRelief;

        /// <summary>Ustawia leki wprost (wczytanie zapisu).</summary>
        public void SetPainkillers(float relief, float seconds)
        {
            painkillerRelief = Mathf.Clamp01(relief);
            painkillerSeconds = Mathf.Max(0f, seconds);
        }

        /// <summary>
        /// Gojenie w godzinach gry; zagojone rany znikają. Osobno od <see cref="Tick"/>, bo krew i ból w terenie liczą się
        /// w czasie rzeczywistym, a gojenie w czasie gry. Zwraca liczbę ran, które się zagoiły.
        /// </summary>
        public int Heal(float gameHours, bool inBase = false)
        {
            if (gameHours <= 0f) return 0;
            foreach (var w in wounds)
                if (w.CanHeal(inBase)) w.Healing = Mathf.Clamp01(w.Healing + gameHours * w.HealRate / w.Definition.HealHours);
            return wounds.RemoveAll(w => w.Healing >= 1f);
        }

        /// <summary>Pełne wyleczenie (test, później: powrót do stanu sprzed rajdu).</summary>
        public void Clear()
        {
            wounds.Clear();
            blood = 1f;
            painkillerSeconds = 0f;
            painkillerRelief = 0f;
            stimulantSeconds = 0f;
            Shock.Clear();
        }

        public override void Tick(VitalsModel model, in ExertionContext context, float dt)
        {
            if (dt <= 0f) return;
            float bleed = TotalBleed;
            foreach (var w in wounds) { w.Age += dt; w.PainMaskSeconds = Mathf.Max(0f, w.PainMaskSeconds - dt); }
            Shock.Tick(dt);
            painkillerSeconds = Mathf.Max(0f, painkillerSeconds - dt);
            if (StimulantActive)
            {
                stimulantSeconds = Mathf.Max(0f, stimulantSeconds - dt);
                var fatigue = model?.Get<LongFatigueStatus>();
                if (!StimulantActive && fatigue != null) fatigue.Value += StimulantCrash;
            }
            float change = bleed > 0f ? -bleed : BloodRegenPerMinute;
            Value = blood + change * dt / 60f;
        }

        public override void Contribute(StatTotals totals)
        {
            foreach (var w in wounds)
            {
                if (w.Definition == null) continue;
                foreach (var e in w.Definition.Effects)
                    if (e != null && e.AppliesTo(w.Part))
                    {
                        var channel = WoundChannels.For(e.Kind);
                        totals.Add(channel, w.Scaled(e, channel, StimulantActive ? 1f - StimulantWoundRelief : 1f));
                    }
            }
            if (StimulantActive)
            {
                totals.Add(VitalChannels.FatigueRateScale, StimulantFatigueRate);
                totals.Add(VitalChannels.HeartRateOffset, StimulantHeartRate);
            }

            float pain = TotalPain;
            if (pain > 0f)
            {
                totals.Add(WoundChannels.Pain, pain);
                totals.Add(VitalChannels.Tremor, PainTremor * pain);
                totals.Add(VitalChannels.HeartRateOffset, PainHeartRate * pain);
            }

            Shock.Contribute(totals);

            if (BloodLoss > 0.001f) totals.Add(WoundChannels.BloodLoss, BloodLoss);
            float s = BloodSymptoms;
            if (s > 0f)
            {
                totals.Add(VitalChannels.Tremor, BloodLossTremor * s);
                totals.Add(VitalChannels.HeartRateOffset, BloodLossHeartRate * s);
                totals.Add(WoundChannels.MoveSpeedScale, Mathf.Lerp(1f, BloodLossMoveScale, s));
            }
        }

        public override string Describe()
        {
            string list = wounds.Count == 0 ? "bez ran" : string.Join("; ", wounds.ConvertAll(w => w.Describe()));
            string pills = painkillerSeconds > 0f ? $", leki {PainkillerStrength:P0} ({painkillerSeconds:0} s)" : "";
            if (StimulantActive) pills += $", stymulant ({stimulantSeconds:0} s)";
            string shocked = Shock.Active ? $", wstrząs {Shock.Remaining:0.0} s" : "";
            return $"{blood:P0}, ból {TotalPain:P0}{pills}{shocked}, {list}";
        }
    }
}
