using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Akcje żołnierza. Kolejność = indeks w tablicach wyników.</summary>
    public enum SoldierAction
    {
        Guard = 0,
        Investigate = 1,
        TakeCover = 2,
        Shoot = 3,
        Reload = 4,
        /// <summary>Rozkaz ruchu od oddziału (szyk, oskrzydlenie, skok, sprawdzenie).</summary>
        FollowOrder = 5,
        /// <summary>Złamany: ucieka do punktu od oddziału, nie strzela.</summary>
        Flee = 6,
        /// <summary>Złamany: rzuca broń, ręce do góry, stoi.</summary>
        Surrender = 7,
    }

    /// <summary>Stan świata widziany przez mózg żołnierza (zbierany przez komponent co krok myślenia).</summary>
    public struct SoldierContext
    {
        public Alertness Alertness;
        public bool SeesPlayer;
        public bool HasContact;
        /// <summary>Odległość do zakładanej pozycji gracza (m).</summary>
        public float DistanceToAssumed;
        public bool InCover;
        public bool CoverAvailable;
        public int Rounds;
        public int Capacity;
        public int SpareMagazines;
        /// <summary>Ostrzał w pobliżu albo trafienie w ostatnich sekundach.</summary>
        public bool UnderFire;
        /// <summary>Rola od oddziału (<see cref="SquadRole.None"/>: sam albo bez oddziału).</summary>
        public SquadRole Role;
        /// <summary>Oddział każe iść w miejsce odległe o <see cref="DistanceToOrder"/> m.</summary>
        public bool HasOrder;
        public float DistanceToOrder;
        /// <summary>Morale (oddział): ostrożny woli osłonę i mniej się wystawia.</summary>
        public bool Shaken;
        /// <summary>Złamany: ucieczka albo poddanie (wtedy walka jest zamknięta bramkami).</summary>
        public BreakKind Break;
    }

    /// <summary>Mnożniki wyników akcji dla roli w oddziale (dane w profilu).</summary>
    [Serializable]
    public sealed class RoleBias
    {
        public SquadRole Role;
        public float Guard = 1f;
        public float Investigate = 1f;
        public float TakeCover = 1f;
        public float Shoot = 1f;
        public float FollowOrder = 1f;

        public float For(SoldierAction action) => action switch
        {
            SoldierAction.Guard => Guard,
            SoldierAction.Investigate => Investigate,
            SoldierAction.TakeCover => TakeCover,
            SoldierAction.Shoot => Shoot,
            SoldierAction.FollowOrder => FollowOrder,
            _ => 1f,
        };

        /// <summary>Domyślne przesunięcia: flankujący i idący idą, tłumiący strzela (także bez widzenia), osłaniający strzela zza osłony.</summary>
        public static List<RoleBias> Defaults() => new List<RoleBias>
        {
            new RoleBias { Role = SquadRole.Mover, Shoot = 0.8f, TakeCover = 0.8f, Investigate = 0.8f, FollowOrder = 1.4f },
            new RoleBias { Role = SquadRole.Overwatch, Shoot = 1.1f, TakeCover = 1.1f, Investigate = 0.5f, FollowOrder = 0.8f },
            new RoleBias { Role = SquadRole.Suppressor, Shoot = 1.3f, TakeCover = 0.9f, Investigate = 0.3f, FollowOrder = 0.6f },
            new RoleBias { Role = SquadRole.Flanker, Shoot = 0.5f, TakeCover = 0.5f, Investigate = 0.5f, FollowOrder = 1.6f },
            new RoleBias { Role = SquadRole.Rescuer, Shoot = 0.3f, TakeCover = 0.3f, Investigate = 0.2f, FollowOrder = 2.2f },
        };
    }

    /// <summary>Wagi i bramki mózgu żołnierza (część profilu = przyszła doktryna frakcji).</summary>
    [Serializable]
    public sealed class SoldierWeights
    {
        [Header("Wagi")]
        public float Guard = 0.2f;
        public float Investigate = 0.6f;
        public float TakeCover = 0.7f;
        [Tooltip("Dodatek do osłony pod ostrzałem.")]
        public float CoverUnderFire = 0.4f;
        public float Shoot = 0.8f;
        [Tooltip("Dodatek do strzału zza osłony.")]
        public float ShootFromCover = 0.15f;
        [Tooltip("Kara za strzał na otwartym pod ostrzałem.")]
        public float ShootExposedUnderFire = 0.25f;
        public float Reload = 0.9f;
        [Tooltip("Rozkaz ruchu od oddziału.")]
        public float FollowOrder = 0.65f;
        [Tooltip("Rozkaz wykonany bliżej niż tyle od celu (m).")]
        public float OrderArriveDistance = 1.0f;

        [Header("Morale")]
        [Tooltip("Ostrożny: dodatek do osłony.")]
        public float ShakenCover = 0.3f;
        [Tooltip("Ostrożny: kara za strzał spoza osłony.")]
        public float ShakenExposedShoot = 0.3f;
        [Tooltip("Ostrożny: mnożnik sprawdzania (nie idzie sam w stronę wroga).")]
        [Range(0f, 1f)] public float ShakenInvestigate = 0.4f;
        [Tooltip("Złamany: ucieczka (wygrywa ze wszystkim).")]
        public float Flee = 3f;
        [Tooltip("Złamany: poddanie (wygrywa ze wszystkim).")]
        public float Surrender = 5f;
        [Tooltip("Mnożniki wyników akcji według roli w oddziale.")]
        public List<RoleBias> Roles = RoleBias.Defaults();

        [Header("Przełączanie")]
        [Tooltip("Histereza: bieżąca akcja dostaje tyle do wyniku.")]
        public float Hysteresis = 0.15f;
        [Tooltip("Najkrótszy czas akcji przed zmianą na lepszą (s); akcja, której bramka się zamknęła, kończy się od razu.")]
        [Min(0f)] public float MinActionSeconds = 0.8f;
        [Tooltip("Śledztwo kończy się bliżej niż tyle od zakładanej pozycji (m).")]
        public float ArriveDistance = 1.5f;

        [Header("Bramki: odstęp po zakończeniu akcji (s)")]
        public float InvestigateCooldown = 3f;
        public float TakeCoverCooldown = 3f;
        public float ShootCooldown = 1.2f;
        public float ReloadCooldown = 0.5f;
        public float FollowOrderCooldown = 0.5f;

        /// <summary>Mnożnik wyniku akcji dla roli (1 bez wpisu).</summary>
        public float Bias(SquadRole role, SoldierAction action)
        {
            if (role == SquadRole.None || Roles == null) return 1f;
            foreach (var r in Roles) if (r != null && r.Role == role) return r.For(action);
            return 1f;
        }

        public float Cooldown(SoldierAction action) => action switch
        {
            SoldierAction.Investigate => InvestigateCooldown,
            SoldierAction.TakeCover => TakeCoverCooldown,
            SoldierAction.Shoot => ShootCooldown,
            SoldierAction.Reload => ReloadCooldown,
            SoldierAction.FollowOrder => FollowOrderCooldown,
            _ => 0f,
        };
    }

    /// <summary>
    /// Mózg żołnierza (utility AI, czysty C#): bramki (warunki i odstępy) przed oceną, potem wynik każdej akcji z wag profilu;
    /// zmiana akcji tylko, gdy nowa bije bieżącą z histerezą i bieżąca trwa co najmniej <see cref="SoldierWeights.MinActionSeconds"/>.
    /// </summary>
    public sealed class SoldierBrain
    {
        public const int ActionCount = 8;
        public readonly SoldierWeights Weights;
        private readonly float[] _scores = new float[ActionCount];
        private readonly float[] _cooldownUntil = new float[ActionCount];

        public SoldierBrain(SoldierWeights weights) => Weights = weights ?? new SoldierWeights();

        public SoldierAction Current { get; private set; } = SoldierAction.Guard;
        /// <summary>Od kiedy trwa bieżąca akcja (na starcie: od zawsze, więc pierwsza decyzja może od razu zmienić wartę).</summary>
        public float Since { get; private set; } = float.NegativeInfinity;
        /// <summary>Wyniki z ostatniej decyzji (ujemne: bramka zamknięta).</summary>
        public IReadOnlyList<float> Scores => _scores;

        public bool OnCooldown(SoldierAction action, float now) => now < _cooldownUntil[(int)action];

        /// <summary>Bramka: czy akcja w ogóle wchodzi w grę.</summary>
        public bool Gate(SoldierAction action, in SoldierContext c, float now)
        {
            if (OnCooldown(action, now)) return false;
            // Złamany nie walczy: zostaje ucieczka albo poddanie (warta, gdy uciekający dobiegł).
            if (c.Break != BreakKind.None)
                return action == SoldierAction.Guard
                    || (action == SoldierAction.Surrender && c.Break == BreakKind.Surrender)
                    || (action == SoldierAction.Flee && c.Break == BreakKind.Flee && c.HasOrder && c.DistanceToOrder > Weights.OrderArriveDistance);
            switch (action)
            {
                case SoldierAction.Flee:
                case SoldierAction.Surrender:
                    return false;
                case SoldierAction.Investigate:
                    return c.HasContact && !c.SeesPlayer && c.Alertness != Alertness.Calm && c.DistanceToAssumed > Weights.ArriveDistance;
                case SoldierAction.TakeCover:
                    return c.Alertness == Alertness.Combat && c.CoverAvailable && !c.InCover;
                case SoldierAction.Shoot:
                    // Tłumiący strzela też w zakładaną pozycję, gdy wroga nie widzi.
                    return c.Alertness == Alertness.Combat && c.Rounds > 0 && (c.SeesPlayer || (c.Role == SquadRole.Suppressor && c.HasContact));
                case SoldierAction.Reload:
                    return c.Rounds < c.Capacity && c.SpareMagazines > 0;
                case SoldierAction.FollowOrder:
                    return c.HasOrder && c.DistanceToOrder > Weights.OrderArriveDistance;
                default:
                    return true;
            }
        }

        /// <summary>Wynik akcji (bez bramki i histerezy), z mnożnikiem roli w oddziale.</summary>
        public float Score(SoldierAction action, in SoldierContext c) => BaseScore(action, c) * Weights.Bias(c.Role, action);

        private float BaseScore(SoldierAction action, in SoldierContext c)
        {
            var w = Weights;
            switch (action)
            {
                case SoldierAction.Investigate:
                    return w.Investigate * (c.Alertness == Alertness.Combat ? 0.8f : 1f) * (c.Shaken ? w.ShakenInvestigate : 1f);
                case SoldierAction.TakeCover:
                    return w.TakeCover + (c.UnderFire ? w.CoverUnderFire : 0f) + (c.Rounds == 0 ? 0.2f : 0f) + (c.Shaken ? w.ShakenCover : 0f);
                case SoldierAction.Shoot:
                    return w.Shoot + (c.InCover ? w.ShootFromCover : 0f) - (c.UnderFire && !c.InCover ? w.ShootExposedUnderFire : 0f)
                        - (c.Shaken && !c.InCover ? w.ShakenExposedShoot : 0f);
                case SoldierAction.Flee:
                    return w.Flee;
                case SoldierAction.Surrender:
                    return w.Surrender;
                case SoldierAction.Reload:
                    if (c.Rounds <= 0) return w.Reload * 1.2f;
                    float missing = 1f - c.Rounds / (float)Mathf.Max(1, c.Capacity);
                    return w.Reload * missing * missing * (c.SeesPlayer ? 0.3f : 1f);
                case SoldierAction.FollowOrder:
                    return w.FollowOrder;
                default:
                    return c.Alertness == Alertness.Calm ? w.Guard : w.Guard * 0.25f;
            }
        }

        /// <summary>Wybiera akcję na ten krok. Zwraca bieżącą akcję (może być ta sama).</summary>
        public SoldierAction Decide(in SoldierContext c, float now)
        {
            int best = (int)SoldierAction.Guard;
            for (int i = 0; i < ActionCount; i++)
            {
                var a = (SoldierAction)i;
                _scores[i] = Gate(a, c, now) ? Score(a, c) : -1f;
                if (_scores[i] > _scores[best]) best = i;
            }
            int current = (int)Current;
            if (best == current) return Current;
            bool currentValid = _scores[current] >= 0f;
            if (!currentValid) { Switch((SoldierAction)best, now); return Current; }
            if (now - Since < Weights.MinActionSeconds) return Current;
            if (_scores[best] > _scores[current] + Weights.Hysteresis) Switch((SoldierAction)best, now);
            return Current;
        }

        /// <summary>Wykonawca kończy bieżącą akcję (np. seria zza osłony): odstęp bramki i nowa decyzja w następnym kroku.</summary>
        public void Interrupt(float now) => _cooldownUntil[(int)Current] = now + Weights.Cooldown(Current);

        private void Switch(SoldierAction next, float now)
        {
            float until = now + Weights.Cooldown(Current);
            if (until > _cooldownUntil[(int)Current]) _cooldownUntil[(int)Current] = until;
            Current = next;
            Since = now;
        }

        public static string DisplayName(SoldierAction action) => action switch
        {
            SoldierAction.Investigate => "sprawdza",
            SoldierAction.TakeCover => "osłona",
            SoldierAction.Shoot => "strzał",
            SoldierAction.Reload => "przeładowanie",
            SoldierAction.FollowOrder => "rozkaz",
            SoldierAction.Flee => "ucieczka",
            SoldierAction.Surrender => "poddanie",
            _ => "warta",
        };

        /// <summary>Wyniki do nakładki F3: bieżąca z gwiazdką, zamknięte bramki jako „–”.</summary>
        public string DescribeScores()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < ActionCount; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(DisplayName((SoldierAction)i));
                if (i == (int)Current) sb.Append('*');
                sb.Append(' ');
                sb.Append(_scores[i] < 0f ? "–" : _scores[i].ToString("0.00"));
            }
            return sb.ToString();
        }
    }

    /// <summary>Amunicja przeciwnika w uproszczeniu: naboje w broni i liczba zapasowych magazynków (z ekwipunku).</summary>
    public sealed class EnemyAmmo
    {
        public readonly int Capacity;
        public int Rounds { get; private set; }
        public int Spare { get; private set; }

        public EnemyAmmo(int capacity, int rounds, int spare)
        {
            Capacity = Mathf.Max(1, capacity);
            Rounds = Mathf.Clamp(rounds, 0, Capacity);
            Spare = Mathf.Max(0, spare);
        }

        public bool CanReload => Spare > 0 && Rounds < Capacity;

        /// <summary>Jeden nabój; false przy pustej broni.</summary>
        public bool Fire()
        {
            if (Rounds <= 0) return false;
            Rounds--;
            return true;
        }

        /// <summary>Wymiana na pełny zapasowy magazynek. Zwraca naboje w wyjętym magazynku albo -1, gdy nie było czym.</summary>
        public int Reload()
        {
            if (!CanReload) return -1;
            int old = Rounds;
            Spare--;
            Rounds = Capacity;
            return old;
        }
    }
}
