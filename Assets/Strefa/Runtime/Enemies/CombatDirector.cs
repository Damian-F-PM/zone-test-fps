using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Ustawienia ukrytego wyrównywania szans (wspólne dla wszystkich strzelających do gracza).</summary>
    [Serializable]
    public sealed class DirectorSettings
    {
        [Tooltip("Po każdym trafieniu gracza przez tyle sekund wszystkie kule chybiają (s).")]
        public float HitCooldown = 8f;
        [Tooltip("Szansa trafienia tuż po odsłonięciu się gracza.")]
        [Range(0f, 1f)] public float MinHitChance = 0.12f;
        [Tooltip("Szansa trafienia po RampSeconds ciągłego odsłonięcia.")]
        [Range(0f, 1f)] public float MaxHitChance = 0.6f;
        [Min(0.1f)] public float RampSeconds = 8f;
        [Tooltip("Przerwa w widzeniu gracza dłuższa niż tyle (s) zeruje czas odsłonięcia.")]
        public float ExposureGap = 0.75f;
        [Tooltip("Najwyżej tylu strzelców naraz strzela, żeby trafić; reszta tłumi (chybia celowo).")]
        [Min(0)] public int MaxAttackers = 2;
        [Tooltip("Żeton ataku wygasa po tylu sekundach bez strzału.")]
        public float TokenLease = 3f;
        [Tooltip("Szansa maleje z odległością: od FalloffStart (m) do FalloffEnd (m) aż do MinFalloff.")]
        public float FalloffStart = 15f;
        public float FalloffEnd = 60f;
        [Range(0f, 1f)] public float MinFalloff = 0.35f;
    }

    /// <summary>Dlaczego strzał trafia albo chybia (tylko w nakładce F3; gracz tego nie widzi).</summary>
    public enum ShotOutcome
    {
        Hit,
        /// <summary>Pierwszy strzał po wypatrzeniu: ostrzeżenie.</summary>
        Warning,
        /// <summary>Oddech po trafieniu gracza.</summary>
        Breather,
        /// <summary>Bez żetonu ataku: tłumienie, celowe chybienie obok.</summary>
        Suppress,
        /// <summary>Losowanie nie wyszło.</summary>
        Missed,
    }

    public readonly struct ShotDecision
    {
        public readonly ShotOutcome Outcome;
        public readonly float Chance;
        public ShotDecision(ShotOutcome outcome, float chance) { Outcome = outcome; Chance = chance; }
        public bool IsHit => Outcome == ShotOutcome.Hit;
    }

    /// <summary>
    /// Ukryty dyrektor walki (czysty C#, jeden na grę: <see cref="Shared"/>): pierwszy strzał strzelca po wypatrzeniu gracza
    /// zawsze chybia, po trafieniu gracza przez <see cref="DirectorSettings.HitCooldown"/> s wszystko chybia, szansa trafienia
    /// rośnie z czasem ciągłego odsłonięcia gracza, a trafiać naraz próbuje najwyżej <see cref="DirectorSettings.MaxAttackers"/>
    /// strzelców (żetony ataku); reszta tłumi. O miejscu i skutku trafienia decyduje dalej <c>PlayerHitModel</c>.
    /// </summary>
    public sealed class CombatDirector
    {
        public static CombatDirector Shared { get; private set; } = new CombatDirector();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShared() => Shared = new CombatDirector();

        public readonly DirectorSettings Settings;
        private readonly System.Random _random;
        private readonly Dictionary<int, float> _tokens = new Dictionary<int, float>();
        private readonly HashSet<int> _warned = new HashSet<int>();
        private readonly List<int> _expired = new List<int>();
        private int _nextId;
        private float _lastHit = float.NegativeInfinity;
        private float _lastSeen = float.NegativeInfinity;
        private float _exposureStart;

        public CombatDirector(DirectorSettings settings = null, System.Random random = null)
        {
            Settings = settings ?? new DirectorSettings();
            _random = random ?? new System.Random();
        }

        /// <summary>Nowy strzelec (identyfikator do żetonów i ostrzeżeń).</summary>
        public int Register() => ++_nextId;

        public ShotDecision LastDecision { get; private set; }

        /// <summary>Strzelec właśnie wypatrzył gracza: jego najbliższy strzał będzie ostrzeżeniem.</summary>
        public void Spotted(int shooter) => _warned.Remove(shooter);

        /// <summary>Strzelec przestał widzieć gracza albo zginął: oddaje żeton ataku.</summary>
        public void Release(int shooter) => _tokens.Remove(shooter);

        /// <summary>Ktoś widzi gracza w tej chwili (woła każdy widzący strzelec przy myśleniu).</summary>
        public void NoteSeen(float now)
        {
            if (now - _lastSeen > Settings.ExposureGap) _exposureStart = now;
            _lastSeen = now;
        }

        /// <summary>Czas ciągłego odsłonięcia gracza (s); 0, gdy nikt go nie widzi.</summary>
        public float Exposure(float now) => now - _lastSeen <= Settings.ExposureGap ? Mathf.Max(0f, now - _exposureStart) : 0f;

        public void ReportHit(float now) => _lastHit = now;

        public bool InBreather(float now) => now - _lastHit < Settings.HitCooldown;

        /// <summary>Szansa trafienia przy danym odsłonięciu i odległości.</summary>
        public float HitChance(float now, float distance)
        {
            float ramp = Mathf.Clamp01(Exposure(now) / Settings.RampSeconds);
            float chance = Mathf.Lerp(Settings.MinHitChance, Settings.MaxHitChance, ramp);
            float falloff = Mathf.Lerp(1f, Settings.MinFalloff,
                Mathf.InverseLerp(Settings.FalloffStart, Mathf.Max(Settings.FalloffStart + 0.01f, Settings.FalloffEnd), distance));
            return chance * falloff;
        }

        /// <summary>Żeton ataku: ma go albo dostaje, gdy jest wolne miejsce. Strzał odświeża dzierżawę.</summary>
        public bool TryHoldToken(int shooter, float now)
        {
            _expired.Clear();
            foreach (var pair in _tokens) if (pair.Value < now) _expired.Add(pair.Key);
            foreach (var id in _expired) _tokens.Remove(id);
            if (!_tokens.ContainsKey(shooter) && _tokens.Count >= Settings.MaxAttackers) return false;
            _tokens[shooter] = now + Settings.TokenLease;
            return true;
        }

        public int Attackers => _tokens.Count;

        /// <summary>Rozstrzyga jeden strzał strzelca do gracza: trafia czy chybia (i dlaczego).</summary>
        public ShotDecision Decide(int shooter, float now, float distance)
        {
            ShotDecision decision;
            if (_warned.Add(shooter)) decision = new ShotDecision(ShotOutcome.Warning, 0f);
            else if (InBreather(now)) decision = new ShotDecision(ShotOutcome.Breather, 0f);
            else if (!TryHoldToken(shooter, now)) decision = new ShotDecision(ShotOutcome.Suppress, 0f);
            else
            {
                float chance = HitChance(now, distance);
                decision = new ShotDecision(_random.NextDouble() < chance ? ShotOutcome.Hit : ShotOutcome.Missed, chance);
            }
            LastDecision = decision;
            return decision;
        }

        public static string DisplayName(ShotOutcome outcome) => outcome switch
        {
            ShotOutcome.Hit => "trafienie",
            ShotOutcome.Warning => "ostrzeżenie (pierwszy strzał)",
            ShotOutcome.Breather => "oddech po trafieniu",
            ShotOutcome.Suppress => "tłumienie (bez żetonu)",
            _ => "pudło",
        };

        public string Describe(float now) =>
            $"odsłonięcie {Exposure(now):0.0} s, żetony {Attackers}/{Settings.MaxAttackers}" +
            (InBreather(now) ? $", oddech {Settings.HitCooldown - (now - _lastHit):0.0} s" : "") +
            $", ostatni: {DisplayName(LastDecision.Outcome)}" + (LastDecision.Chance > 0f ? $" ({LastDecision.Chance:P0})" : "");
    }
}
