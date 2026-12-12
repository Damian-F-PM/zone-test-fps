using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Granica bańki symulacji: kiedy oddział przechodzi online, a kiedy offline.</summary>
    public static class BubbleRules
    {
        /// <summary>
        /// Docelowy stan oddziału przy odległości <paramref name="distance"/> od gracza: wchodzi do bańki bliżej niż
        /// <paramref name="radius"/>, wychodzi dopiero dalej niż promień + <paramref name="hysteresis"/>. Oddział w walce zostaje online.
        /// </summary>
        public static bool ShouldBeOnline(bool online, float distance, float radius, float hysteresis, bool inCombat)
        {
            if (online) return inCombat || distance <= radius + hysteresis;
            return distance < radius;
        }

        /// <summary>Walka trwa: ktoś walczy albo kontakt świeższy niż <paramref name="disengageSeconds"/>.</summary>
        public static bool InCombat(bool anyFighting, float lastContactAge, float disengageSeconds) =>
            anyFighting || lastContactAge < disengageSeconds;
    }

    /// <summary>
    /// Świat poza bańką (czysty C#): graf lokacji, żetony oddziałów, relacje frakcji i ziarno losu. Tick (0,5–1 Hz) przesuwa żetony
    /// offline po grafie, odbudowuje morale w spokoju i rozstrzyga spotkania wrogich żetonów w tym samym albo sąsiednim węźle
    /// (<see cref="OfflineCombat"/>). Ten sam kod liczy komponent w scenie (<see cref="SquadDirector"/>) i scenariusz bez gracza.
    /// </summary>
    public sealed class OfflineWorld
    {
        public readonly WaypointGraph Graph;
        public readonly OfflineCombatSettings Settings;
        public readonly List<SquadToken> Tokens = new List<SquadToken>();
        public readonly List<OfflineFightResult> Fights = new List<OfflineFightResult>();
        public FactionRelationTable Relations;

        private readonly System.Random _random;
        private readonly Dictionary<long, float> _lastFight = new Dictionary<long, float>();

        public OfflineWorld(WaypointGraph graph, OfflineCombatSettings settings, FactionRelationTable relations, int seed)
        {
            Graph = graph ?? new WaypointGraph();
            Settings = settings ?? new OfflineCombatSettings();
            Relations = relations ?? FactionRelationTable.AllHostile();
            _random = new System.Random(seed);
        }

        public OfflineFightResult LastFight => Fights.Count > 0 ? Fights[Fights.Count - 1] : null;
        public event Action<OfflineFightResult> Fought;

        /// <summary>Nowy żeton na trasie <paramref name="route"/> (węzły), w punkcie trasy <paramref name="startIndex"/>.</summary>
        public SquadToken Add(string name, SquadDoctrine doctrine, int members, int leader, IEnumerable<int> route, int startIndex, float armor)
        {
            var token = new SquadToken(Tokens.Count, name, doctrine, members, leader, armor);
            if (route != null) token.Route.AddRange(route);
            token.PlaceAtRoute(startIndex);
            Tokens.Add(token);
            return token;
        }

        /// <summary>Krok świata offline (żetony online stoją; ich pozycję wpisuje komponent).</summary>
        public void Tick(float now, float dt)
        {
            foreach (var t in Tokens)
            {
                if (t.Online || t.Destroyed) continue;
                t.Recover(now, dt);
                t.Advance(Graph, dt, now);
            }
            for (int i = 0; i < Tokens.Count; i++)
            for (int j = i + 1; j < Tokens.Count; j++)
            {
                var a = Tokens[i];
                var b = Tokens[j];
                if (!CanFight(a, b, now)) continue;
                var result = OfflineCombat.Resolve(a, b, Graph, Settings, _random, now);
                _lastFight[Key(a, b)] = now;
                Fights.Add(result);
                Fought?.Invoke(result);
            }
        }

        /// <summary>Czy żetony się zetkną: oba offline, wrogie, w tym samym albo sąsiednim węźle, blisko, para po odstępie.</summary>
        public bool CanFight(SquadToken a, SquadToken b, float now)
        {
            if (a.Online || b.Online || a.Destroyed || b.Destroyed) return false;
            if (!Relations.Hostile(a.Faction, b.Faction)) return false;
            // Bez amunicji nikt nie szuka walki; jeśli jedna strona ma czym strzelać, dopada drugą.
            if (OfflineCombat.MeanAmmo(a) < Settings.NoAmmo && OfflineCombat.MeanAmmo(b) < Settings.NoAmmo) return false;
            if (_lastFight.TryGetValue(Key(a, b), out float last) && now - last < Settings.PairCooldown) return false;
            if (!Graph.Adjacent(a.Node(Graph), b.Node(Graph))) return false;
            return WaypointGraph.Flat(a.Position(Graph) - b.Position(Graph)) <= Settings.EncounterDistance;
        }

        private static long Key(SquadToken a, SquadToken b) => Math.Min(a.Id, b.Id) * 100000L + Math.Max(a.Id, b.Id);

        public int OnlineCount { get { int n = 0; foreach (var t in Tokens) if (t.Online) n++; return n; } }
        public int OfflineCount { get { int n = 0; foreach (var t in Tokens) if (!t.Online && !t.Destroyed) n++; return n; } }
    }
}
