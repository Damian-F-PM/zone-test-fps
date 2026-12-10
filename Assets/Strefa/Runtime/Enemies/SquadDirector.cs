using System;
using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Vitals;
using UnityEngine;
using UnityEngine.AI;

namespace Strefa.Enemies
{
    /// <summary>Oddział pod opieką dyrektora: komponent w scenie i dane żetonu (trasa po grafie, start, pancerz).</summary>
    [Serializable]
    public sealed class ManagedSquad
    {
        public string Name = "Oddział";
        public EnemySquad Squad;
        [Tooltip("Trasa patrolu poza bańką: węzły grafu (pętla).")]
        public List<int> Route = new List<int>();
        [Tooltip("Punkt trasy na start.")]
        public int StartIndex;
        [Tooltip("Pancerz oddziału 0–1 (część trafień w płytę) do starć poza bańką.")]
        [Range(0f, 1f)] public float Armor;
    }

    /// <summary>
    /// Lokacja poza bańką (etap 6, jak A-Life online/offline): zarządza oddziałami w scenie. Oddział bliżej gracza niż
    /// <see cref="BubbleRadius"/> jest online (pełna symulacja: NavMesh, percepcja, ragdoll), dalej niż promień + histereza
    /// zwija się do żetonu (<see cref="SquadToken"/>), chyba że walczy. Żetony chodzą po grafie (<see cref="WaypointGraph"/>) i ścierają
    /// się z tabeli (<see cref="OfflineCombat"/>), tick <see cref="TickRate"/> Hz. Ciała zabitych poza bańką stają w scenie
    /// (martwe, z ekwipunkiem), gdy miejsce starcia wejdzie w bańkę. Ustawia też relacje frakcji z assetu.
    /// F3: „Poza bańką: …”; gizmo grafu i żetonów.
    /// </summary>
    public sealed class SquadDirector : MonoBehaviour
    {
        [SerializeField] private FactionRelations relations;
        [SerializeField] private WaypointGraph graph = new WaypointGraph();
        [SerializeField] private List<ManagedSquad> squads = new List<ManagedSquad>();

        [Header("Bańka")]
        [Min(5f)] public float BubbleRadius = 80f;
        [Min(0f)] public float Hysteresis = 10f;
        [Tooltip("Oddział jest jeszcze w walce tyle sekund po ostatnim kontakcie (nie zwija się).")]
        [Min(0f)] public float DisengageSeconds = 20f;

        [Header("Poza bańką")]
        [Tooltip("Ile razy na sekundę liczy się świat poza bańką (0,5–1).")]
        [Range(0.2f, 2f)] public float TickRate = 1f;
        public int Seed = 1;
        public OfflineCombatSettings Combat = new OfflineCombatSettings();
        [Tooltip("Odstęp żołnierzy przy rozwinięciu oddziału (m).")]
        [Min(0.5f)] public float SpawnSpacing = 2.5f;
        [Tooltip("Szukanie NavMeshu wokół miejsca rozwinięcia (m).")]
        [Min(0.5f)] public float NavMeshSearch = 6f;

        private const string OverlayKey = "Poza bańką";
        private OfflineWorld _world;
        private Transform _player;
        private float _nextTick;

        public OfflineWorld World => _world;
        public WaypointGraph Graph => graph;

        public void Configure(FactionRelations factionRelations, WaypointGraph waypoints, List<ManagedSquad> managed, int seed)
        {
            relations = factionRelations;
            graph = waypoints;
            squads = managed;
            Seed = seed;
        }

        private void Awake()
        {
            if (relations != null) Factions.Use(relations.ToTable());
        }

        private void Start()
        {
            _world = new OfflineWorld(graph, Combat, Factions.Relations, Seed);
            foreach (var m in squads)
            {
                int count = m.Squad != null ? m.Squad.Members.Count : 0;
                int leader = m.Squad != null ? m.Squad.LeaderIndex : 0;
                var doctrine = m.Squad != null ? m.Squad.Doctrine : null;
                _world.Add(m.Name, doctrine, count, leader, m.Route, m.StartIndex, m.Armor);
            }
            _nextTick = Time.time;
        }

        private void OnDestroy()
        {
            DebugOverlay.RemoveLine(OverlayKey);
            if (relations != null) Factions.Use(null);
        }

        private void Update()
        {
            if (_world == null || Time.time < _nextTick) return;
            float dt = 1f / Mathf.Max(0.2f, TickRate);
            _nextTick = Time.time + dt;
            float now = Time.time;
            if (_player == null)
            {
                var receiver = FindAnyObjectByType<PlayerHitReceiver>();
                if (receiver != null) _player = receiver.transform;
            }
            Vector3 player = _player != null ? _player.position : new Vector3(float.MaxValue / 4f, 0f, 0f);

            for (int i = 0; i < squads.Count; i++)
            {
                var managed = squads[i];
                var token = _world.Tokens[i];
                if (managed.Squad == null) continue;
                if (token.Online)
                {
                    bool any = managed.Squad.TryCenter(out var center);
                    if (any && graph.Count > 0) token.From = token.To = graph.Nearest(center);
                    float distance = any ? WaypointGraph.Flat(center - player) : float.MaxValue;
                    bool combat = any && managed.Squad.InCombat(now, DisengageSeconds);
                    if (!BubbleRules.ShouldBeOnline(true, distance, BubbleRadius, Hysteresis, combat)) Collapse(managed, token);
                }
                else if (!token.Destroyed)
                {
                    float distance = WaypointGraph.Flat(token.Position(graph) - player);
                    if (BubbleRules.ShouldBeOnline(false, distance, BubbleRadius, Hysteresis, false)) Materialize(managed, token);
                }
                foreach (var corpse in token.PendingCorpses())
                    if (WaypointGraph.Flat(corpse.DiedAt - player) < BubbleRadius) SpawnCorpse(managed, corpse);
            }
            _world.Tick(now, dt);
            DebugOverlay.SetLine(OverlayKey, Describe());
        }

        private void Collapse(ManagedSquad managed, SquadToken token)
        {
            var squad = managed.Squad;
            float scale = squad.Brain != null && token.Doctrine.Coordination > 1e-3f
                ? squad.Brain.BaseCoordination / token.Doctrine.Coordination
                : token.CoordinationScale;
            token.Collapse(squad.GoOffline(), graph, scale);
            Debug.Log($"[Strefa] Poza bańką: {token.Describe(graph)} zwinięty do żetonu.", this);
        }

        private void Materialize(ManagedSquad managed, SquadToken token)
        {
            var spawns = token.Materialize(graph, SpawnSpacing);
            for (int i = 0; i < spawns.Count; i++)
            {
                var s = spawns[i];
                s.Position = OnNavMesh(s.Position);
                spawns[i] = s;
            }
            managed.Squad.SetCoordination(token.Doctrine.Coordination * token.CoordinationScale);
            managed.Squad.GoOnline(token, spawns, token.Heading(graph));
            Debug.Log($"[Strefa] Poza bańką: {token.Describe(graph)} wchodzi w bańkę.", this);
        }

        /// <summary>Zabity poza bańką: ciało staje martwe w miejscu starcia (z ekwipunkiem do przeszukania).</summary>
        private void SpawnCorpse(ManagedSquad managed, TokenMember corpse)
        {
            corpse.CorpseInScene = true;
            var members = managed.Squad.Members;
            if (corpse.Index < 0 || corpse.Index >= members.Count || members[corpse.Index] == null) return;
            var soldier = members[corpse.Index];
            if (soldier.gameObject.activeSelf) return;
            soldier.transform.SetPositionAndRotation(OnNavMesh(corpse.DiedAt),
                Quaternion.Euler(0f, (corpse.Index * 97 + managed.Name.Length * 31) % 360, 0f));
            soldier.gameObject.SetActive(true);
            soldier.SpawnDead("zginął poza bańką");
        }

        private Vector3 OnNavMesh(Vector3 at) =>
            NavMesh.SamplePosition(at, out var hit, NavMeshSearch, NavMesh.AllAreas) ? hit.position : at;

        public string Describe()
        {
            int destroyed = 0;
            foreach (var t in _world.Tokens) if (t.Destroyed && !t.Online) destroyed++;
            var last = _world.LastFight;
            return $"online {_world.OnlineCount}, offline {_world.OfflineCount}, rozbite {destroyed}, starcia {_world.Fights.Count}" +
                   (last != null ? $" | ostatnie: {last.Describe()}" : "");
        }

        private void OnDrawGizmos()
        {
            if (graph == null || graph.Count == 0) return;
            Gizmos.color = new Color(0.9f, 0.85f, 0.4f, 0.8f);
            foreach (var e in graph.Edges)
                if (e.x >= 0 && e.y >= 0 && e.x < graph.Count && e.y < graph.Count)
                    Gizmos.DrawLine(graph.Nodes[e.x] + Vector3.up * 0.3f, graph.Nodes[e.y] + Vector3.up * 0.3f);
            foreach (var n in graph.Nodes) Gizmos.DrawWireSphere(n + Vector3.up * 0.3f, 1.5f);
            if (_world == null) return;
            foreach (var t in _world.Tokens)
            {
                Gizmos.color = t.Faction == FactionId.Army ? new Color(0.3f, 0.9f, 0.3f) : new Color(0.95f, 0.35f, 0.25f);
                Vector3 at = t.Position(graph) + Vector3.up * 2f;
                float size = 0.6f + 0.4f * t.ActiveCount;
                if (t.Destroyed) Gizmos.DrawWireCube(at, Vector3.one * 0.8f);
                else if (t.Online) Gizmos.DrawWireSphere(at, size);
                else Gizmos.DrawSphere(at, size);
                Gizmos.color = Color.black;
                foreach (var m in t.Members)
                    if (m.Status == TokenMemberStatus.Dead && !m.CorpseInScene) Gizmos.DrawCube(m.DiedAt + Vector3.up * 0.2f, new Vector3(0.6f, 0.3f, 0.6f));
            }
            if (_player != null)
            {
                Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.6f);
                Gizmos.DrawWireSphere(_player.position, BubbleRadius);
            }
        }
    }
}
