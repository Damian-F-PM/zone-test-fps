using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Stałe starć poza bańką (tabela zamiast symulacji): rundy, szanse trafienia, pancerz, rany, amunicja, spotkania.</summary>
    [Serializable]
    public sealed class OfflineCombatSettings
    {
        [Header("Rundy")]
        [Tooltip("Czas gry jednej rundy (s).")]
        [Min(1f)] public float RoundSeconds = 5f;
        [Min(1)] public int MaxRounds = 12;

        [Header("Ogień")]
        [Tooltip("Szansa trafienia na strzelca i rundę (× celność doktryny, rany, koordynacja).")]
        [Range(0f, 1f)] public float HitChance = 0.16f;
        [Tooltip("Jak mocno celność doktryny (dyscyplina ognia) przesuwa szansę: 0 wcale, 1 w pełni.")]
        [Range(0f, 1f)] public float AccuracyWeight = 0.5f;
        [Tooltip("Koordynacja 0 → mnożnik szansy, koordynacja 1 → drugi.")]
        public float CoordinationLow = 0.85f, CoordinationHigh = 1.15f;
        [Tooltip("Ostrożny (morale) strzela rzadziej i mniej celnie.")]
        [Range(0f, 1f)] public float ShakenFire = 0.75f;
        [Tooltip("Zużycie amunicji na rundę (część pełnego zapasu) × długość serii doktryny.")]
        [Range(0f, 1f)] public float AmmoPerRound = 0.04f;
        [Tooltip("Pancerz oddziału × tyle = szansa, że płyta zatrzyma kulę.")]
        [Range(0f, 1f)] public float ArmorStop = 0.4f;

        [Header("Rany")]
        [Tooltip("Część trafień, które zabijają od razu (głowa, serce).")]
        [Range(0f, 1f)] public float KillShare = 0.3f;
        public float WoundMin = 0.3f, WoundMax = 0.7f;
        [Tooltip("Stłuczenie przez płytę: tyle ran.")]
        public float BruiseWound = 0.05f;
        [Tooltip("Rany od tylu wzwyż: wypada z walki (jak ranny na ziemi).")]
        [Range(0f, 1f)] public float OutOfFight = 0.85f;
        [Tooltip("Wypadły z walki po starciu umiera z tą szansą (bez opatrzenia), inaczej koledzy go niosą.")]
        [Range(0f, 1f)] public float DownedDies = 0.6f;

        [Header("Po starciu")]
        [Tooltip("Część zdolnych chcących się wycofać, przy której oddział się cofa.")]
        [Range(0f, 1f)] public float RetreatShare = 0.5f;
        [Tooltip("Odpoczynek po odwrocie (s).")]
        [Min(0f)] public float RestSeconds = 90f;
        [Tooltip("Ciała leżą w promieniu tylu metrów od węzła starcia.")]
        [Min(0f)] public float CorpseSpread = 5f;

        [Tooltip("Uciekinier wraca do oddziału po starciu z tą szansą (z morale tuż nad progiem odwrotu); reszta znika.")]
        [Range(0f, 1f)] public float FledReturn = 0.5f;

        [Header("Spotkania")]
        [Tooltip("Starcie, gdy wrogie żetony są w tym samym albo sąsiednim węźle i bliżej niż tyle (m).")]
        [Min(1f)] public float EncounterDistance = 40f;
        [Tooltip("Oddział z mniejszą średnią amunicją nie szuka walki i od razu się cofa.")]
        [Range(0f, 1f)] public float NoAmmo = 0.03f;
        [Tooltip("Ta sama para walczy znowu najwcześniej po tylu sekundach.")]
        [Min(0f)] public float PairCooldown = 180f;
    }

    /// <summary>Wynik starcia poza bańką (do logu, nakładki F3 i scenariusza).</summary>
    public sealed class OfflineFightResult
    {
        public float Time;
        public int Node;
        public Vector3 Position;
        public int Rounds;
        public readonly string[] Names = new string[2];
        public readonly int[] TokenIds = new int[2];
        public readonly int[] Start = new int[2];
        public readonly int[] Killed = new int[2];
        public readonly int[] Wounded = new int[2];
        public readonly int[] Fled = new int[2];
        public readonly int[] Surrendered = new int[2];
        public readonly int[] Hits = new int[2];
        public readonly int[] Stopped = new int[2];
        public readonly float[] AmmoUsed = new float[2];
        public readonly float[] MoraleBefore = new float[2];
        public readonly float[] MoraleAfter = new float[2];
        public readonly bool[] Retreated = new bool[2];
        /// <summary>Uciekinierzy, którzy po starciu wrócili do oddziału.</summary>
        public readonly int[] Returned = new int[2];
        /// <summary>0 albo 1 (indeks strony), -1: nierozstrzygnięte.</summary>
        public int Winner = -1;

        public string WinnerName => Winner >= 0 ? Names[Winner] : "nikt";
        /// <summary>Straty w starciu (zabici, uciekli, poddani; bez tych, którzy wrócili).</summary>
        public int Losses(int side) => Killed[side] + Fled[side] + Surrendered[side];

        public string Describe()
        {
            string Side(int s) => string.Format(CultureInfo.InvariantCulture, "{0} −{1} (zabici {2}, uciekli {3}, wrócili {4}, poddani {5}, ranni {6}){7}",
                Names[s], Losses(s) - Returned[s], Killed[s], Fled[s], Returned[s], Surrendered[s], Wounded[s], Retreated[s] ? ", odwrót" : "");
            return string.Format(CultureInfo.InvariantCulture, "{0:0} s, węzeł {1}: {2} vs {3}, {4} rund, wygrywa {5}",
                Time, Node, Side(0), Side(1), Rounds, WinnerName);
        }
    }

    /// <summary>
    /// Starcie dwóch żetonów poza bańką (czysty C#, deterministyczne dla ziarna): rundy po kilka sekund gry, każdy zdolny strzelec
    /// ma szansę trafienia z celności doktryny, ran, koordynacji (dowódca) i morale; płyta zatrzymuje część kul; trafienie zabija
    /// albo rani. Morale tymi samymi zdarzeniami i progami co online (<see cref="MoraleModel"/>, <see cref="MoraleRules"/>):
    /// kolega padł, dowódca padł, rana, ostrzał, wróg padł; złamany ucieka albo się poddaje. Koniec: jedna strona bez zdolnych,
    /// odwrót (część chcących się wycofać) albo limit rund (słabszy się cofa).
    /// </summary>
    public static class OfflineCombat
    {
        public static OfflineFightResult Resolve(SquadToken a, SquadToken b, WaypointGraph graph, OfflineCombatSettings s, System.Random rng, float now)
        {
            s ??= new OfflineCombatSettings();
            var sides = new[] { a, b };
            var result = new OfflineFightResult { Time = now };
            result.Node = graph != null && graph.Count > 0 ? a.Node(graph) : 0;
            result.Position = graph != null && graph.Count > 0 ? graph.Nodes[result.Node] : Vector3.zero;
            var morale = new List<MoraleModel>[2];
            for (int side = 0; side < 2; side++)
            {
                var t = sides[side];
                result.Names[side] = t.Name;
                result.TokenIds[side] = t.Id;
                result.Start[side] = t.ActiveCount;
                result.MoraleBefore[side] = MeanMorale(t);
                morale[side] = new List<MoraleModel>();
                foreach (var m in t.Members)
                {
                    var model = new MoraleModel(t.Doctrine.Morale);
                    model.Restore(m.Morale, now);
                    morale[side].Add(model);
                }
                t.Fights++;
            }

            var hits = new List<(int side, int member)>();
            var fledNow = new List<(int side, int member)>();
            int round = 0;
            bool ended = false;
            while (!ended && round < s.MaxRounds)
            {
                float t0 = now + round * s.RoundSeconds;
                round++;
                hits.Clear();
                var incoming = new int[2];
                for (int side = 0; side < 2; side++)
                {
                    var t = sides[side];
                    var enemy = sides[1 - side];
                    float coordination = Mathf.Lerp(s.CoordinationLow, s.CoordinationHigh, t.Coordination);
                    foreach (var m in t.Members)
                    {
                        if (!Able(m, morale[side][m.Index], s) || m.Ammo <= 0f) continue;
                        bool shaken = morale[side][m.Index].State >= MoraleState.Shaken;
                        float use = Mathf.Min(m.Ammo, s.AmmoPerRound * t.Doctrine.BurstScale * (shaken ? s.ShakenFire : 1f));
                        m.Ammo -= use;
                        result.AmmoUsed[side] += use;
                        incoming[1 - side]++;
                        float p = s.HitChance * Accuracy(t, s) * (1f - 0.5f * m.Wounded) * coordination * (shaken ? s.ShakenFire : 1f);
                        if (rng.NextDouble() >= p) continue;
                        int target = PickTarget(enemy, morale[1 - side], s, rng);
                        if (target >= 0) hits.Add((1 - side, target));
                    }
                }

                // Trafienia naraz (kolejność stron nie daje przewagi).
                foreach (var (side, index) in hits)
                {
                    var t = sides[side];
                    var m = t.Members[index];
                    if (m.Status != TokenMemberStatus.Active) continue;
                    var model = morale[side][index];
                    var ms = t.Doctrine.Morale;
                    result.Hits[1 - side]++;
                    if (rng.NextDouble() < t.Armor * s.ArmorStop)
                    {
                        result.Stopped[side]++;
                        m.Wounded = Mathf.Min(1f, m.Wounded + s.BruiseWound);
                        model.Shift(-s.BruiseWound * ms.WoundScale, t0);
                        continue;
                    }
                    float before = m.Wounded;
                    if (rng.NextDouble() < s.KillShare) m.Wounded = 1f;
                    else m.Wounded = Mathf.Min(1f, m.Wounded + Mathf.Lerp(s.WoundMin, s.WoundMax, (float)rng.NextDouble()));
                    if (m.Wounded >= 1f) Kill(sides, morale, side, index, result, s, rng, t0);
                    else
                    {
                        result.Wounded[side]++;
                        model.Shift(-(m.Wounded - before) * ms.WoundScale, t0);
                        if (m.Wounded >= s.OutOfFight) LoseMember(sides, morale, side, index, t0, false);
                    }
                }

                // Ostrzał i bilans strat (te same stałe co online, sekundy rundy).
                for (int side = 0; side < 2; side++)
                {
                    var t = sides[side];
                    int able = AbleCount(t, morale[side], s);
                    bool underFire = able > 0 && incoming[side] * 2 >= able;
                    float balance = result.Losses(1 - side) - result.Losses(side);
                    foreach (var m in t.Members)
                        if (Able(m, morale[side][m.Index], s)) morale[side][m.Index].Tick(s.RoundSeconds, t0 + s.RoundSeconds, underFire, balance);
                }

                // Złamani: ucieczka albo poddanie (jak online), zła wiadomość dla reszty.
                for (int side = 0; side < 2; side++)
                {
                    var t = sides[side];
                    var ms = t.Doctrine.Morale;
                    foreach (var m in t.Members)
                    {
                        var model = morale[side][m.Index];
                        if (m.Status != TokenMemberStatus.Active || !model.Broken) continue;
                        bool alone = AbleCount(t, morale[side], s) <= 1;
                        // Poza bańką nie ma odległości do wroga: „przyparty” tylko, gdy sam i ranny.
                        bool wounded = m.Wounded >= ms.WoundedFrom;
                        var kind = MoraleRules.ChooseBreak(ms, wounded, alone, alone && wounded, (float)rng.NextDouble());
                        model.SetBreak(kind);
                        m.Status = TokenMemberStatus.Gone;
                        m.Gone = kind == BreakKind.Surrender ? GoneReason.Surrendered : GoneReason.Fled;
                        if (kind == BreakKind.Surrender) result.Surrendered[side]++; else { result.Fled[side]++; fledNow.Add((side, m.Index)); }
                        bool wasLeader = m.Leader;
                        m.Leader = false;
                        foreach (var o in t.Members)
                            if (o != m && o.Active) morale[side][o.Index].Shift(-ms.SquadmateBroke - (wasLeader ? ms.CommanderDown : 0f), t0);
                        if (wasLeader) t.EnsureLeader();
                    }
                }

                // Koniec starcia.
                int ableA = AbleCount(a, morale[0], s), ableB = AbleCount(b, morale[1], s);
                if (ableA == 0 || ableB == 0)
                {
                    result.Winner = ableA > 0 ? 0 : ableB > 0 ? 1 : -1;
                    ended = true;
                    break;
                }
                bool retreatA = WantsRetreat(a, morale[0], s), retreatB = WantsRetreat(b, morale[1], s);
                if (retreatA || retreatB)
                {
                    result.Retreated[0] = retreatA;
                    result.Retreated[1] = retreatB;
                    result.Winner = retreatA && !retreatB ? 1 : retreatB && !retreatA ? 0 : -1;
                    ended = true;
                }
            }
            if (!ended)
            {
                // Limit rund: słabszy się cofa.
                int weaker = Strength(a, morale[0], s) <= Strength(b, morale[1], s) ? 0 : 1;
                result.Retreated[weaker] = true;
                result.Winner = 1 - weaker;
            }
            result.Rounds = round;
            float end = now + round * s.RoundSeconds;

            // Po starciu: część uciekinierów wraca, wypadli z walki umierają albo są niesieni; morale wraca do żetonu.
            for (int side = 0; side < 2; side++)
            {
                var t = sides[side];
                var ms = t.Doctrine.Morale;
                foreach (var m in t.Members)
                {
                    if (m.Status != TokenMemberStatus.Gone || !fledNow.Contains((side, m.Index)) || rng.NextDouble() >= s.FledReturn) continue;
                    m.Status = TokenMemberStatus.Active;
                    m.Gone = GoneReason.None;
                    m.Morale = Mathf.Max(m.Morale, ms.RetreatBelow + ms.Hysteresis);
                    morale[side][m.Index] = new MoraleModel(ms);
                    morale[side][m.Index].Restore(m.Morale, end);
                    result.Returned[side]++;
                }
                foreach (var m in t.Members)
                {
                    if (m.Status != TokenMemberStatus.Active) continue;
                    if (m.Wounded >= s.OutOfFight && rng.NextDouble() < s.DownedDies) { Kill(sides, morale, side, m.Index, result, s, rng, end, quiet: true); continue; }
                    m.Morale = morale[side][m.Index].Value;
                }
                t.EnsureLeader();
                t.LastShock = end;
                result.MoraleAfter[side] = MeanMorale(t);
                if (result.Retreated[side] && graph != null && graph.Count > 0) t.RetreatFrom(graph, sides[1 - side].Position(graph), s.RestSeconds);
            }
            return result;
        }

        private static void Kill(SquadToken[] sides, List<MoraleModel>[] morale, int side, int index, OfflineFightResult result,
            OfflineCombatSettings s, System.Random rng, float now, bool quiet = false)
        {
            var m = sides[side].Members[index];
            m.Status = TokenMemberStatus.Dead;
            m.Wounded = 1f;
            m.CorpseInScene = false;
            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
            float radius = (float)Math.Sqrt(rng.NextDouble()) * s.CorpseSpread;
            m.DiedAt = result.Position + new Vector3((float)Math.Cos(angle) * radius, 0f, (float)Math.Sin(angle) * radius);
            result.Killed[side]++;
            if (quiet) { if (m.Leader) { m.Leader = false; sides[side].EnsureLeader(); } return; }
            LoseMember(sides, morale, side, index, now, true);
        }

        /// <summary>Kolega padł (zabity albo wypadł z walki): spadek morale (z bliska, starcie jest blisko), dowódca: chaos i następca; wróg dostaje otuchy.</summary>
        private static void LoseMember(SquadToken[] sides, List<MoraleModel>[] morale, int side, int index, float now, bool killed)
        {
            var t = sides[side];
            var m = t.Members[index];
            var ms = t.Doctrine.Morale;
            bool leader = m.Leader;
            if (leader) m.Leader = false;
            foreach (var o in t.Members)
                if (o != m && o.Active) morale[side][o.Index].Shift(-ms.SquadmateDownNear - (leader ? ms.CommanderDown : 0f), now);
            if (leader) t.EnsureLeader();
            var enemy = sides[1 - side];
            foreach (var o in enemy.Members)
                if (o.Active) morale[1 - side][o.Index].Shift(enemy.Doctrine.Morale.EnemyDown, now);
        }

        private static float Accuracy(SquadToken t, OfflineCombatSettings s) => Mathf.Lerp(1f, t.Doctrine.AccuracyScale, s.AccuracyWeight);

        private static bool Able(TokenMember m, MoraleModel model, OfflineCombatSettings s) =>
            m.Status == TokenMemberStatus.Active && m.Wounded < s.OutOfFight && !model.Broken;

        private static int AbleCount(SquadToken t, List<MoraleModel> morale, OfflineCombatSettings s)
        {
            int n = 0;
            foreach (var m in t.Members) if (Able(m, morale[m.Index], s)) n++;
            return n;
        }

        private static int PickTarget(SquadToken t, List<MoraleModel> morale, OfflineCombatSettings s, System.Random rng)
        {
            int count = AbleCount(t, morale, s);
            if (count == 0) return -1;
            int pick = rng.Next(count);
            foreach (var m in t.Members)
                if (Able(m, morale[m.Index], s) && pick-- == 0) return m.Index;
            return -1;
        }

        /// <summary>Część zdolnych chce się wycofać (morale) albo oddziałowi skończyła się amunicja.</summary>
        private static bool WantsRetreat(SquadToken t, List<MoraleModel> morale, OfflineCombatSettings s)
        {
            int able = 0, want = 0;
            float ammo = 0f;
            foreach (var m in t.Members)
            {
                if (!Able(m, morale[m.Index], s)) continue;
                able++;
                ammo += m.Ammo;
                if (morale[m.Index].State >= MoraleState.Retreat) want++;
            }
            return able > 0 && (want >= able * s.RetreatShare || ammo / able < s.NoAmmo);
        }

        /// <summary>Średnia amunicja członków w oddziale.</summary>
        public static float MeanAmmo(SquadToken t)
        {
            float sum = 0f;
            int n = 0;
            foreach (var m in t.Members) if (m.Active) { sum += m.Ammo; n++; }
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>Siła strony: zdolni × (1 − pół ran) × amunicja (choć trochę) × koordynacja.</summary>
        public static float Strength(SquadToken t, OfflineCombatSettings s)
        {
            float sum = 0f;
            foreach (var m in t.Members)
                if (m.Active && m.Wounded < s.OutOfFight) sum += (1f - 0.5f * m.Wounded) * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(m.Ammo * 4f));
            return sum * Mathf.Lerp(s.CoordinationLow, s.CoordinationHigh, t.Coordination) * Accuracy(t, s);
        }

        private static float Strength(SquadToken t, List<MoraleModel> morale, OfflineCombatSettings s)
        {
            float sum = 0f;
            foreach (var m in t.Members)
                if (Able(m, morale[m.Index], s)) sum += (1f - 0.5f * m.Wounded) * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(m.Ammo * 4f)) * morale[m.Index].Value;
            return sum * Mathf.Lerp(s.CoordinationLow, s.CoordinationHigh, t.Coordination);
        }

        private static float MeanMorale(SquadToken t)
        {
            float sum = 0f;
            int n = 0;
            foreach (var m in t.Members) if (m.Active) { sum += m.Morale; n++; }
            return n > 0 ? sum / n : 0f;
        }
    }
}
