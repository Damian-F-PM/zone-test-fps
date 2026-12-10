using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Członek oddziału w żetonie.</summary>
    public enum TokenMemberStatus
    {
        /// <summary>Jest w oddziale (żyje, idzie z nim).</summary>
        Active = 0,
        Dead = 1,
        /// <summary>Nie ma go w oddziale (uciekł, poddał się albo został na miejscu jako ranny / jeniec).</summary>
        Gone = 2,
    }

    public enum GoneReason
    {
        None = 0,
        Fled = 1,
        Surrendered = 2,
        /// <summary>Ranny na ziemi albo poddany zostawiony w scenie przy przejściu oddziału w tryb offline.</summary>
        LeftBehind = 3,
    }

    /// <summary>Stan członka w żetonie: streszczenie zamiast ciała (rany jako jedna liczba, amunicja jako część zapasu, morale).</summary>
    [Serializable]
    public sealed class TokenMember
    {
        public int Index;
        public TokenMemberStatus Status;
        public GoneReason Gone;
        [Tooltip("Ciężkość ran 0–1 (jak EnemyVitals.Severity).")]
        public float Wounded;
        [Tooltip("Amunicja: część pełnego zapasu (0–1).")]
        public float Ammo = 1f;
        public float Morale = 0.7f;
        public bool Leader;
        [Tooltip("Gdzie zginął (poza bańką: przy węźle starcia).")]
        public Vector3 DiedAt;
        [Tooltip("Ciało jest już w scenie (zginął online albo zostało postawione przy wejściu w bańkę).")]
        public bool CorpseInScene;

        public bool Active => Status == TokenMemberStatus.Active;

        public TokenMember Clone() => (TokenMember)MemberwiseClone();
    }

    /// <summary>Jak żołnierz wyglądał w scenie w chwili zwinięcia oddziału do żetonu.</summary>
    public enum OnlineMemberKind
    {
        /// <summary>Nie było go w scenie (już wcześniej poza oddziałem).</summary>
        Absent = 0,
        /// <summary>Martwy (ciało zostaje w scenie).</summary>
        Dead = 1,
        /// <summary>Żyje, ale nie idzie z oddziałem (ranny na ziemi, poddany: zostaje w scenie; uciekający znika).</summary>
        Left = 2,
        /// <summary>Zdolny: zwija się do żetonu.</summary>
        Able = 3,
    }

    /// <summary>Raport żołnierza przy zwijaniu oddziału (komponent czyta go ze sceny, testy podstawiają ręcznie).</summary>
    public struct OnlineMemberState
    {
        public OnlineMemberKind Kind;
        public GoneReason Reason;
        public float Wounded;
        public float Ammo;
        public float Morale;
        public bool Leader;
        public Vector3 Position;
    }

    /// <summary>Gdzie i z czym postawić żołnierza przy wejściu oddziału w bańkę.</summary>
    public struct MemberSpawn
    {
        public int Index;
        public Vector3 Position;
        public float Wounded;
        public float Ammo;
        public float Morale;
        public bool Leader;
    }

    /// <summary>
    /// Oddział poza bańką (czysty C#, jak A-Life offline): pozycja na grafie lokacji (<see cref="WaypointGraph"/>), członkowie
    /// jako streszczenie (<see cref="TokenMember"/>), doktryna. Idzie trasą po grafie z prędkością marszu, bez fizyki i animacji.
    /// Zwijanie z bańki (<see cref="Collapse"/>) i rozwijanie (<see cref="Materialize"/>) zachowują stan członków.
    /// </summary>
    public sealed class SquadToken
    {
        public readonly int Id;
        public readonly string Name;
        public readonly SquadDoctrine Doctrine;
        /// <summary>Pancerz oddziału (0–1): jaka część trafień trafia w płytę (wojsko w płytach ok. 0,6, bandyci 0).</summary>
        public float Armor;
        public readonly List<TokenMember> Members = new List<TokenMember>();
        /// <summary>Trasa patrolu: węzły grafu (pętla).</summary>
        public readonly List<int> Route = new List<int>();
        public int RouteIndex;
        /// <summary>Krawędź, którą idzie (From == To: stoi w węźle) i przebyta część drogi (m).</summary>
        public int From, To;
        public float Travelled;
        /// <summary>Koordynacja względem doktryny (następcy dowodzą słabiej).</summary>
        public float CoordinationScale = 1f;
        public bool Online;
        public float RestUntil = float.NegativeInfinity;
        /// <summary>Ostatnia zła wiadomość (spokój odbudowuje morale dopiero po <see cref="MoraleSettings.CalmSeconds"/>).</summary>
        public float LastShock = float.NegativeInfinity;
        public int Fights;

        private readonly Queue<int> _path = new Queue<int>();
        private bool _restOnArrival;
        private float _restSeconds;

        public SquadToken(int id, string name, SquadDoctrine doctrine, int members, int leader, float armor = 0f)
        {
            Id = id;
            Name = name;
            Doctrine = doctrine != null ? doctrine : ScriptableObject.CreateInstance<SquadDoctrine>();
            Armor = Mathf.Clamp01(armor);
            for (int i = 0; i < members; i++)
                Members.Add(new TokenMember { Index = i, Morale = Doctrine.Morale.Start, Leader = i == leader });
        }

        public FactionId Faction => Doctrine.Faction;
        public int ActiveCount { get { int n = 0; foreach (var m in Members) if (m.Active) n++; return n; } }
        /// <summary>Nikt już nie idzie z oddziałem.</summary>
        public bool Destroyed => ActiveCount == 0;
        public bool Moving => From != To;

        public int Leader
        {
            get { foreach (var m in Members) if (m.Leader && m.Active) return m.Index; return -1; }
        }

        /// <summary>Koordynacja: doktryna × następcy, bez dowódcy (żaden żywy) zero.</summary>
        public float Coordination => Leader >= 0 ? Doctrine.Coordination * CoordinationScale : 0f;

        public float Speed => Doctrine.Profile != null ? Doctrine.Profile.WalkSpeed : 1.4f;

        public Vector3 Position(WaypointGraph graph)
        {
            if (graph == null || graph.Count == 0) return Vector3.zero;
            var a = graph.Nodes[Mathf.Clamp(From, 0, graph.Count - 1)];
            if (!Moving) return a;
            var b = graph.Nodes[Mathf.Clamp(To, 0, graph.Count - 1)];
            float length = WaypointGraph.Flat(b - a);
            return length < 1e-3f ? b : Vector3.Lerp(a, b, Travelled / length);
        }

        /// <summary>Węzeł, przy którym jest (bliższy koniec krawędzi).</summary>
        public int Node(WaypointGraph graph)
        {
            if (!Moving) return From;
            float length = WaypointGraph.Flat(graph.Nodes[To] - graph.Nodes[From]);
            return Travelled < length * 0.5f ? From : To;
        }

        /// <summary>Kierunek marszu (w poziomie); w miejscu: do następnego punktu trasy.</summary>
        public Vector3 Heading(WaypointGraph graph)
        {
            int next = Moving ? To : Route.Count > 0 ? Route[(RouteIndex + 1) % Route.Count] : From;
            Vector3 d = graph.Nodes[next] - graph.Nodes[From];
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        /// <summary>Stawia żeton w węźle trasy <paramref name="routeIndex"/>.</summary>
        public void PlaceAtRoute(int routeIndex)
        {
            RouteIndex = Route.Count > 0 ? ((routeIndex % Route.Count) + Route.Count) % Route.Count : 0;
            From = To = Route.Count > 0 ? Route[RouteIndex] : 0;
            Travelled = 0f;
            _path.Clear();
        }

        /// <summary>Marsz po grafie: krawędź po krawędzi do kolejnego punktu trasy (najkrótszą drogą), potem następny.</summary>
        public void Advance(WaypointGraph graph, float dt, float now)
        {
            if (Destroyed || graph == null || graph.Count == 0 || now < RestUntil) return;
            float step = Speed * dt;
            for (int guard = 0; guard < 8 && step > 0f; guard++)
            {
                if (!Moving)
                {
                    if (_restOnArrival) { _restOnArrival = false; RestUntil = now + _restSeconds; return; }
                    if (_path.Count == 0)
                    {
                        if (Route.Count < 2) return;
                        if (Route[RouteIndex] == From) RouteIndex = (RouteIndex + 1) % Route.Count;
                        foreach (int n in graph.Path(From, Route[RouteIndex])) _path.Enqueue(n);
                        if (_path.Count == 0) return;
                    }
                    To = _path.Dequeue();
                    Travelled = 0f;
                }
                float length = WaypointGraph.Flat(graph.Nodes[To] - graph.Nodes[From]);
                float left = length - Travelled;
                if (step < left) { Travelled += step; return; }
                step -= left;
                From = To;
                Travelled = 0f;
            }
        }

        /// <summary>Odwrót: do sąsiedniego węzła najdalej od zagrożenia, tam odpoczynek; potem znów trasa.</summary>
        public void RetreatFrom(WaypointGraph graph, Vector3 threat, float restSeconds)
        {
            int node = Node(graph);
            int best = node;
            float bestDistance = WaypointGraph.Flat(graph.Nodes[node] - threat);
            foreach (int n in graph.Neighbors(node))
            {
                float d = WaypointGraph.Flat(graph.Nodes[n] - threat);
                if (d > bestDistance) { bestDistance = d; best = n; }
            }
            From = node;
            To = best;
            Travelled = 0f;
            _path.Clear();
            _restOnArrival = true;
            _restSeconds = restSeconds;
        }

        /// <summary>Spokój poza walką: morale wraca do startu doktryny (te same stałe co online).</summary>
        public void Recover(float now, float dt)
        {
            var s = Doctrine.Morale;
            if (now - LastShock < s.CalmSeconds) return;
            foreach (var m in Members)
                if (m.Active && m.Morale < s.Start) m.Morale = Mathf.Min(s.Start, m.Morale + s.RecoveryPerSecond * dt);
        }

        /// <summary>Nowy dowódca po stracie (pierwszy w oddziale), koordynacja następcy słabsza.</summary>
        public void EnsureLeader()
        {
            if (Leader >= 0) return;
            foreach (var m in Members) m.Leader = false;
            foreach (var m in Members)
                if (m.Active) { m.Leader = true; CoordinationScale *= Doctrine.SuccessorCoordination; return; }
        }

        // ---------- przejścia online ↔ offline ----------

        /// <summary>
        /// Zwija oddział ze sceny do żetonu: zdolni idą z nim (rany, amunicja, morale), martwi zostają ciałami w scenie,
        /// ranni na ziemi i poddani zostają w scenie (poza oddziałem). Żeton staje w najbliższym węźle, trasa od najbliższego punktu.
        /// </summary>
        public void Collapse(IReadOnlyList<OnlineMemberState> states, WaypointGraph graph, float coordinationScale)
        {
            Vector3 sum = Vector3.zero;
            int able = 0;
            for (int i = 0; i < Members.Count && i < states.Count; i++)
            {
                var m = Members[i];
                var s = states[i];
                switch (s.Kind)
                {
                    case OnlineMemberKind.Absent:
                        break;
                    case OnlineMemberKind.Dead:
                        if (m.Status != TokenMemberStatus.Dead) { m.Status = TokenMemberStatus.Dead; m.DiedAt = s.Position; }
                        m.CorpseInScene = true;
                        m.Leader = false;
                        break;
                    case OnlineMemberKind.Left:
                        m.Status = TokenMemberStatus.Gone;
                        m.Gone = s.Reason != GoneReason.None ? s.Reason : GoneReason.LeftBehind;
                        m.Leader = false;
                        break;
                    default:
                        m.Status = TokenMemberStatus.Active;
                        m.Wounded = Mathf.Clamp01(s.Wounded);
                        m.Ammo = Mathf.Clamp01(s.Ammo);
                        m.Morale = Mathf.Clamp01(s.Morale);
                        m.Leader = s.Leader;
                        sum += s.Position;
                        able++;
                        break;
                }
            }
            CoordinationScale = coordinationScale;
            EnsureLeader();
            Online = false;
            if (graph == null || graph.Count == 0 || able == 0) return;
            int node = graph.Nearest(sum / able);
            From = To = node;
            Travelled = 0f;
            _path.Clear();
            _restOnArrival = false;
            if (Route.Count > 0)
            {
                int best = 0;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < Route.Count; i++)
                {
                    float d = WaypointGraph.Flat(graph.Nodes[Route[i]] - graph.Nodes[node]);
                    if (d < bestDistance) { bestDistance = d; best = i; }
                }
                RouteIndex = best;
            }
        }

        /// <summary>
        /// Rozwija żeton w scenie: pozycje zdolnych członków wokół pozycji żetonu (szyk na boki i do tyłu względem marszu,
        /// odstęp <paramref name="spacing"/>), z ranami, amunicją i morale. Komponent rzuca je na NavMesh.
        /// </summary>
        public List<MemberSpawn> Materialize(WaypointGraph graph, float spacing = 2.5f)
        {
            var spawns = new List<MemberSpawn>();
            Vector3 at = Position(graph);
            Vector3 forward = Heading(graph);
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            int k = 0;
            foreach (var m in Members)
            {
                if (!m.Active) continue;
                spawns.Add(new MemberSpawn
                {
                    Index = m.Index,
                    Position = at + SpawnOffset(k++, forward, right, spacing),
                    Wounded = m.Wounded,
                    Ammo = m.Ammo,
                    Morale = m.Morale,
                    Leader = m.Leader,
                });
            }
            Online = true;
            return spawns;
        }

        /// <summary>Miejsce k-tego: pierwszy w środku, dalej na zmianę w lewo i w prawo, co drugi rząd do tyłu.</summary>
        public static Vector3 SpawnOffset(int k, Vector3 forward, Vector3 right, float spacing)
        {
            if (k == 0) return Vector3.zero;
            int side = (k + 1) / 2;
            float sign = k % 2 == 1 ? -1f : 1f;
            return right * (sign * side * spacing) - forward * (side * spacing * 0.6f);
        }

        /// <summary>Zabici poza bańką, których ciała nie stoją jeszcze w scenie.</summary>
        public IEnumerable<TokenMember> PendingCorpses()
        {
            foreach (var m in Members)
                if (m.Status == TokenMemberStatus.Dead && !m.CorpseInScene) yield return m;
        }

        public string Describe(WaypointGraph graph)
        {
            int dead = 0, gone = 0, wounded = 0;
            float ammo = 0f, morale = 0f;
            foreach (var m in Members)
            {
                if (m.Status == TokenMemberStatus.Dead) dead++;
                else if (m.Status == TokenMemberStatus.Gone) gone++;
                else { if (m.Wounded > 0.1f) wounded++; ammo += m.Ammo; morale += m.Morale; }
            }
            int active = ActiveCount;
            string where = graph != null && graph.Count > 0 ? $"węzeł {Node(graph)}" : "?";
            return $"{Name}: {active}/{Members.Count} ({(active > 0 ? $"ranni {wounded}, amunicja {ammo / active:0.00}, morale {morale / active:0.00}" : "rozbity")}" +
                   $"{(dead > 0 ? $", zabici {dead}" : "")}{(gone > 0 ? $", poza oddziałem {gone}" : "")}), {where}";
        }
    }
}
