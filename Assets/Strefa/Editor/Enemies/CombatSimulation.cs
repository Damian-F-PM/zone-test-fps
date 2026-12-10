using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Strefa.Enemies;
using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Świat symulacji bez Unity Play Mode: siatka zajętości (wysokość przeszkody w komórce), linia wzroku i zasłona przez próbkowanie
    /// odcinka nad siatką, ścieżki A* po wolnych komórkach, osłony z krawędzi przeszkód (jak wypiekacz w scenie).
    /// </summary>
    public sealed class GridWorld : ISightProbe, ICoverProbe
    {
        public readonly float Cell;
        public readonly Vector3 Min;
        public readonly int Width, Depth;
        private readonly float[] _height;

        public GridWorld(Vector3 min, Vector3 max, float cell = 0.5f)
        {
            Cell = cell;
            Min = min;
            Width = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / cell));
            Depth = Mathf.Max(1, Mathf.CeilToInt((max.z - min.z) / cell));
            _height = new float[Width * Depth];
        }

        /// <summary>Przeszkoda (prostopadłościan bez obrotu); komórka zajęta, gdy jej środek leży w prostokącie poszerzonym o pół komórki.</summary>
        public void AddBox(Vector3 center, Vector3 size)
        {
            float top = center.y + size.y / 2f, pad = Cell * 0.5f;
            float x0 = center.x - size.x / 2f - pad, x1 = center.x + size.x / 2f + pad;
            float z0 = center.z - size.z / 2f - pad, z1 = center.z + size.z / 2f + pad;
            for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
            {
                Vector3 c = CellCenter(x, z);
                if (c.x < x0 || c.x > x1 || c.z < z0 || c.z > z1) continue;
                int i = x + z * Width;
                if (top > _height[i]) _height[i] = top;
            }
        }

        public Vector3 CellCenter(int x, int z) => new Vector3(Min.x + (x + 0.5f) * Cell, 0f, Min.z + (z + 0.5f) * Cell);
        public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;
        public int CellX(float x) => Mathf.FloorToInt((x - Min.x) / Cell);
        public int CellZ(float z) => Mathf.FloorToInt((z - Min.z) / Cell);
        public float Height(int x, int z) => InBounds(x, z) ? _height[x + z * Width] : 100f;
        public float HeightAt(Vector3 p) => Height(CellX(p.x), CellZ(p.z));
        public bool Walkable(int x, int z) => InBounds(x, z) && _height[x + z * Width] <= 0.05f;

        /// <summary>Czy coś zasłania odcinek (końce pomijane o 0,3 m: to stojący i cel).</summary>
        public bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.6f) return false;
            int steps = Mathf.CeilToInt(length / (Cell * 0.4f));
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                float along = t * length;
                if (along < 0.3f || along > length - 0.3f) continue;
                Vector3 p = from + d * t;
                if (HeightAt(p) > p.y) return true;
            }
            return false;
        }

        public bool Clear(Vector3 from, Vector3 to) => !Blocked(from, to);

        /// <summary>Osłony: wolna komórka przy przeszkodzie ≥ 1 m (wysoka ≥ 1,5 m), kierunek do przeszkody; punkty co najmniej 1 m od siebie.</summary>
        public List<CoverPoint> BakeCover()
        {
            var points = new List<CoverPoint>();
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
            {
                if (!Walkable(x, z)) continue;
                foreach (var d in dirs)
                {
                    int nx = x + d.x, nz = z + d.y;
                    if (!InBounds(nx, nz)) continue;
                    float h = Height(nx, nz);
                    if (h < 1.0f) continue;
                    Vector3 p = CellCenter(x, z);
                    bool near = false;
                    foreach (var q in points) if ((q.Position - p).sqrMagnitude < 1f) { near = true; break; }
                    if (!near) points.Add(new CoverPoint(p, new Vector3(d.x, 0f, d.y), h >= 1.5f));
                    break;
                }
            }
            return points;
        }

        /// <summary>Ścieżka A* (8 kierunków, bez ścinania narożników) od komórki do komórki; pusta, gdy nie ma drogi.</summary>
        public List<Vector3> Path(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3>();
            if (!NearestWalkable(from, out int sx, out int sz) || !NearestWalkable(to, out int tx, out int tz)) return path;
            int n = Width * Depth, start = sx + sz * Width, goal = tx + tz * Width;
            var g = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; came[i] = -1; }
            var open = new List<int> { start };
            g[start] = 0f;
            while (open.Count > 0)
            {
                int bestK = 0;
                float bestF = float.MaxValue;
                for (int k = 0; k < open.Count; k++)
                {
                    int c = open[k];
                    float f = g[c] + Heuristic(c, goal);
                    if (f < bestF) { bestF = f; bestK = k; }
                }
                int cur = open[bestK];
                open.RemoveAt(bestK);
                if (cur == goal) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                int cx = cur % Width, cz = cur / Width;
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = cx + dx, nz = cz + dz;
                    if (!Walkable(nx, nz)) continue;
                    if (dx != 0 && dz != 0 && (!Walkable(cx + dx, cz) || !Walkable(cx, cz + dz))) continue;
                    int ni = nx + nz * Width;
                    if (closed[ni]) continue;
                    float cost = g[cur] + (dx != 0 && dz != 0 ? 1.4142f : 1f);
                    if (cost < g[ni]) { g[ni] = cost; came[ni] = cur; open.Add(ni); }
                }
            }
            if (start != goal && came[goal] < 0) return path;
            for (int c = goal; c >= 0 && c != start; c = came[c]) path.Add(CellCenter(c % Width, c / Width));
            path.Reverse();
            if (path.Count > 0) path[path.Count - 1] = Walkable(CellX(to.x), CellZ(to.z)) ? new Vector3(to.x, 0f, to.z) : path[path.Count - 1];
            return path;
        }

        private float Heuristic(int a, int b)
        {
            int ax = a % Width, az = a / Width, bx = b % Width, bz = b / Width;
            return Mathf.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        }

        public bool NearestWalkable(Vector3 p, out int x, out int z)
        {
            int px = CellX(p.x), pz = CellZ(p.z);
            for (int r = 0; r < 8; r++)
            for (int dx = -r; dx <= r; dx++)
            for (int dz = -r; dz <= r; dz++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                if (Walkable(px + dx, pz + dz)) { x = px + dx; z = pz + dz; return true; }
            }
            x = z = -1;
            return false;
        }
    }

    /// <summary>Żołnierz w symulacji: te same modele co w scenie (percepcja, mózg, amunicja), uproszczony ruch, ogień i obrażenia.</summary>
    public sealed class SimSoldier
    {
        public string Name;
        public int Side;
        public SquadMember Member;
        public SquadDoctrine Doctrine;
        public SoldierProfile Profile;
        public PerceptionModel Perception;
        public SoldierBrain Brain;
        public EnemyAmmo Ammo;
        public StaggeredTimer Timer;
        public Vector3 Position, Forward = Vector3.forward, Post;
        public float Hp = 100f;
        public bool Alive => Hp > 0f;
        /// <summary>Ranny na ziemi: nie myśli, wykrwawia się, może go odciągnąć kolega.</summary>
        public bool Downed;
        public bool Surrendered;
        /// <summary>Walczy albo ucieka (cel dla wroga); ranny i poddany nie są celem.</summary>
        public bool Threat => Alive && !Downed && !Surrendered;
        /// <summary>Zdolny do walki (oddział: plan, zwycięstwo).</summary>
        public bool Able => Alive && !Downed && Member.Break == BreakKind.None;
        public bool OutReported;
        public bool Crouched, InCover, SawLast;
        public SimSoldier Target;
        public float LastUnderFire = float.NegativeInfinity, AimReadyAt, NextShot, ReloadDoneAt = -1f, LastShot = float.NegativeInfinity;
        public float DeathTime = -1f;
        public int BurstLeft, CoverIndex = -1, BestCover = -1;
        public List<Vector3> Path = new List<Vector3>();
        public int PathIndex;
        public Vector3 Destination;
        public bool HasDestination;
        public float Speed, CurrentSpeed;
        public int Shots, Hits;

        public Vector3 Eye => Position + Vector3.up * 1.62f + Forward * 0.1f;
        public Vector3 Head => Position + Vector3.up * (Crouched ? 1.0f : 1.55f);
        public Vector3 Center => Position + Vector3.up * (Crouched ? 0.7f : 1.1f);
        public bool Moving => HasDestination && PathIndex < Path.Count;
    }

    /// <summary>Wyniki jednej strony scenariusza.</summary>
    public sealed class SideMetrics
    {
        public string Name;
        public int Start;
        public int Losses;
        public int MaxShooters;
        public float ShooterSum;
        public int ShooterSamples;
        public int Shots, Hits;
        public int Flanks;
        public float FirstFlankTime = -1f;
        public float CommanderDeathTime = -1f;
        public float CoordinationBefore = -1f;
        public float SuccessionTime = -1f;
        public float CoordinationAfterSuccession = -1f;
        public float CoordinationEnd;
        public int Barks;
        public int Retreats;
        public float FirstRetreatTime = -1f;
        public int Surrenders, Flights;
        public float FirstBreakTime = -1f;
        public int Downed;
        public int RescuesStarted, Rescues;
        public float MoraleEnd;
        public readonly float[] PlanSeconds = new float[SquadBrain.PlanCount];
        public float MeanShooters => ShooterSamples > 0 ? ShooterSum / ShooterSamples : 0f;
    }

    public sealed class CombatMetrics
    {
        public int Seed;
        public float Duration;
        public float FirstContact = -1f;
        public string Winner = "";
        public SideMetrics[] Sides;
        public readonly List<string> Timeline = new List<string>();
        public readonly List<string> BarkLog = new List<string>();
    }

    /// <summary>
    /// Symulacja starcia dwóch oddziałów bez gracza i bez Play Mode (czysty C# na modelach z <c>Strefa.Enemies</c>):
    /// <see cref="SquadBrain"/> i <see cref="SoldierBrain"/> jak w scenie, świat z <see cref="GridWorld"/>. Ogień między przeciwnikami
    /// z szansy profilu i doktryny (zasłona przez siatkę), trafienie = 34 punkty z 100 (trzy zabijają). Krok 0,1 s.
    /// Etap 5: trafiony do <see cref="DownHp"/> pada ranny z szansą <see cref="DownChance"/> (leży, wykrwawia się, kolega może go
    /// odciągnąć), morale z <see cref="SquadBrain"/> (ucieczka, poddanie, odwrót). Zasadzka (<see cref="Ambush"/>): oddział na trasie,
    /// „gracz” (jeden twardy strzelec) zabija dwóch szybko, potem walczy zwyczajnie.
    /// </summary>
    public sealed class CombatSimulation
    {
        public const float Step = 0.1f;
        public const float Damage = 34f;
        public const float NoiseRadius = 60f;
        public const float DownHp = 40f;
        public const float DownChance = 0.6f;
        /// <summary>Wykrwawianie rannego na ziemi (punkty na sekundę): ok. 2 min.</summary>
        public const float DownedBleed = 0.25f;
        public const float DragOffset = 0.9f;
        /// <summary>Zasadzka: miejsce „gracza” (za niską skrzynią przy wschodnim płocie, na trasie bandytów).</summary>
        public static readonly Vector3 AmbushPosition = new Vector3(10f, 0f, 12f);

        public readonly GridWorld World;
        public readonly List<CoverPoint> Cover;
        public readonly List<SimSoldier> Soldiers = new List<SimSoldier>();
        public readonly List<SquadBrain> Squads = new List<SquadBrain>();
        private readonly List<List<SimSoldier>> _squadMembers = new List<List<SimSoldier>>();
        private readonly List<StaggeredTimer> _squadTimers = new List<StaggeredTimer>();
        private readonly System.Random _random;
        private float _lastTimeline = -1f;
        private SimSoldier _ambusher;
        private int _ambushKills;
        private float _nextAmbushKill = -1f;

        public float Time { get; private set; }
        public readonly CombatMetrics Metrics = new CombatMetrics();

        public CombatSimulation(GridWorld world, int seed)
        {
            World = world;
            Cover = world.BakeCover();
            _random = new System.Random(seed);
            Metrics.Seed = seed;
        }

        /// <summary>Pole starcia z <see cref="SkirmishLayout"/>: wojsko (4, dowódca) przeciw bandytom (4, herszt).</summary>
        public static CombatSimulation Skirmish(int seed, SquadDoctrine army = null, SquadDoctrine bandits = null)
        {
            float hw = SkirmishLayout.Width / 2f;
            var world = new GridWorld(new Vector3(-hw - 0.5f, 0f, -0.5f), new Vector3(hw + 0.5f, 0f, SkirmishLayout.Depth + 0.5f));
            foreach (var b in SkirmishLayout.Fence()) world.AddBox(b.Center, b.Size);
            foreach (var b in SkirmishLayout.Cover()) world.AddBox(b.Center, b.Size);
            var sim = new CombatSimulation(world, seed);
            // Rozrzut z ziarna (osobny generator, żeby nie zmieniać losowań walki): bez niego każdy przebieg miał to samo podejście
            // i pierwszy kontakt zawsze w tej samej chwili.
            var jitter = new System.Random(unchecked(seed * 7919 + 17));
            sim.AddSquad(army ?? SquadDoctrineBuilder.BuildArmy(), sim.JitterSpawn(SkirmishLayout.ArmySpawn, jitter), SkirmishLayout.ArmyYaw + Range(jitter, -YawJitter, YawJitter),
                SkirmishLayout.ArmyLeader, sim.JitterRoute(SkirmishLayout.ArmyRoute, jitter), Range(jitter, 0f, StartDelayJitter));
            sim.AddSquad(bandits ?? SquadDoctrineBuilder.BuildBandits(), sim.JitterSpawn(SkirmishLayout.BanditSpawn, jitter), SkirmishLayout.BanditYaw + Range(jitter, -YawJitter, YawJitter),
                SkirmishLayout.BanditLeader, sim.JitterRoute(SkirmishLayout.BanditRoute, jitter), Range(jitter, 0f, StartDelayJitter));
            return sim;
        }

        /// <summary>Rozrzut startu w <see cref="Skirmish"/>: przesunięcie całego oddziału (m), każdego z osobna (m), kierunek (°), punkty trasy (m), opóźnienie wymarszu (s).</summary>
        public const float SquadShiftJitter = 1.5f, MemberJitter = 0.4f, YawJitter = 20f, RouteJitter = 1.2f, StartDelayJitter = 4f;

        private static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        /// <summary>Punkt przesunięty o <paramref name="offset"/>, jeśli wolny i w granicach pola (z zapasem 0,8 m); inaczej bez zmian.</summary>
        private Vector3 Nudge(Vector3 p, Vector3 offset)
        {
            float hw = SkirmishLayout.Width / 2f - 0.8f;
            Vector3 q = p + offset;
            q.x = Mathf.Clamp(q.x, -hw, hw);
            q.z = Mathf.Clamp(q.z, 0.8f, SkirmishLayout.Depth - 0.8f);
            return World.Walkable(World.CellX(q.x), World.CellZ(q.z)) ? q : p;
        }

        private Vector3[] JitterSpawn(IReadOnlyList<Vector3> spawn, System.Random r)
        {
            var shift = new Vector3(Range(r, -SquadShiftJitter, SquadShiftJitter), 0f, Range(r, -SquadShiftJitter, SquadShiftJitter));
            var result = new Vector3[spawn.Count];
            for (int i = 0; i < spawn.Count; i++)
                result[i] = Nudge(spawn[i], shift + new Vector3(Range(r, -MemberJitter, MemberJitter), 0f, Range(r, -MemberJitter, MemberJitter)));
            return result;
        }

        private Vector3[] JitterRoute(IReadOnlyList<Vector3> route, System.Random r)
        {
            var result = new Vector3[route.Count];
            for (int i = 0; i < route.Count; i++)
                result[i] = Nudge(route[i], new Vector3(Range(r, -RouteJitter, RouteJitter), 0f, Range(r, -RouteJitter, RouteJitter)));
            return result;
        }

        /// <summary>
        /// Zasadzka (pokój testowy morale): oddział <paramref name="squad"/> (4, dowódca) idzie trasą bandytów; „gracz” stoi przy
        /// <see cref="AmbushPosition"/> (twardy, bez morale), po wypatrzeniu zabija dwóch w ok. 2 s, potem strzela zwyczajnie.
        /// Sprawdza, czy oddział się łamie (bandyci) albo wycofuje w porządku (wojsko).
        /// </summary>
        public static CombatSimulation Ambush(int seed, SquadDoctrine squad, int kills = 2)
        {
            float hw = SkirmishLayout.Width / 2f;
            var world = new GridWorld(new Vector3(-hw - 0.5f, 0f, -0.5f), new Vector3(hw + 0.5f, 0f, SkirmishLayout.Depth + 0.5f));
            foreach (var b in SkirmishLayout.Fence()) world.AddBox(b.Center, b.Size);
            foreach (var b in SkirmishLayout.Cover()) world.AddBox(b.Center, b.Size);
            var sim = new CombatSimulation(world, seed);
            sim.AddSquad(squad, SkirmishLayout.BanditSpawn, SkirmishLayout.BanditYaw, SkirmishLayout.BanditLeader, SkirmishLayout.BanditRoute);
            var player = SquadDoctrineBuilder.BuildArmy();
            player.DisplayName = "Gracz";
            player.Faction = FactionId.Player;
            player.Morale.ShakenBelow = player.Morale.RetreatBelow = player.Morale.BreakBelow = 0f;
            sim.AddSquad(player, new[] { AmbushPosition }, 0f, 0, null);
            sim._ambusher = sim.Soldiers[sim.Soldiers.Count - 1];
            sim._ambusher.Hp = 1000f;
            sim._ambushKills = kills;
            return sim;
        }

        /// <param name="startDelay">Opóźnienie pierwszej decyzji oddziału (s): do tej chwili stoi na miejscu startu.</param>
        public SquadBrain AddSquad(SquadDoctrine doctrine, IReadOnlyList<Vector3> spawn, float yaw, int leader, IReadOnlyList<Vector3> route, float startDelay = 0f)
        {
            int side = Squads.Count;
            var profile = doctrine.Profile != null ? doctrine.Profile : ScriptableObject.CreateInstance<SoldierProfile>();
            var brain = new SquadBrain(doctrine, spawn.Count, leader, route, Cover, World, profile.Cover, side + 1);
            brain.Barked += b => Metrics.BarkLog.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.0};{1};{2};{3}", b.Time, doctrine.DisplayName, b.Member, b.Text));
            var members = new List<SimSoldier>();
            float interval = 1f / Mathf.Max(0.5f, profile.ThinkRate);
            for (int i = 0; i < spawn.Count; i++)
            {
                var s = new SimSoldier
                {
                    Name = $"{doctrine.DisplayName} {i}{(i == leader ? " (dowódca)" : "")}",
                    Side = side,
                    Member = brain.Members[i],
                    Doctrine = doctrine,
                    Profile = profile,
                    Perception = new PerceptionModel(profile.Perception) { NoticeScale = doctrine.NoticeScale },
                    Brain = new SoldierBrain(profile.Weights),
                    Ammo = new EnemyAmmo(30, 30, 3),
                    Timer = new StaggeredTimer(interval, StaggeredTimer.Offset(Soldiers.Count, 5, interval)),
                    Position = spawn[i],
                    Post = spawn[i],
                    Forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward,
                };
                s.Member.Position = s.Position;
                members.Add(s);
                Soldiers.Add(s);
            }
            Squads.Add(brain);
            _squadMembers.Add(members);
            _squadTimers.Add(new StaggeredTimer(1f / Mathf.Max(0.5f, doctrine.ThinkRate), interval * 0.5f + Mathf.Max(0f, startDelay)));
            var list = new List<SideMetrics>(Metrics.Sides ?? new SideMetrics[0]) { new SideMetrics { Name = doctrine.DisplayName, Start = spawn.Count } };
            Metrics.Sides = list.ToArray();
            return brain;
        }

        public bool Finished
        {
            get
            {
                int sidesAlive = 0;
                foreach (var members in _squadMembers)
                    foreach (var s in members) if (s.Able) { sidesAlive++; break; }
                return sidesAlive < 2;
            }
        }

        /// <summary>Do <paramref name="seconds"/> s albo do wybicia jednej strony.</summary>
        public CombatMetrics Run(float seconds)
        {
            while (Time < seconds - 1e-4f && !Finished) StepOnce();
            Finish();
            return Metrics;
        }

        public void StepOnce()
        {
            Time += Step;
            for (int q = 0; q < Squads.Count; q++)
            {
                if (!_squadTimers[q].Due(Time)) continue;
                foreach (var s in _squadMembers[q])
                {
                    s.Member.Alive = s.Alive;
                    if (!s.Alive) continue;
                    s.Member.Position = s.Position;
                    s.Member.Downed = s.Downed;
                    s.Member.Wounded = Mathf.Clamp01(1f - s.Hp / 100f);
                }
                Squads[q].Tick(Time);
            }
            foreach (var s in Soldiers)
            {
                if (!s.Alive) continue;
                if (s.Downed)
                {
                    s.Hp -= DownedBleed * Step;
                    if (!s.Alive) { s.DeathTime = Time; s.Member.Alive = false; }
                    continue;
                }
                if (s.Timer.Due(Time)) Think(s, s.Timer.Elapsed);
                Act(s, Step);
            }
            Drag();
            AmbushTick();
            Sample();
        }

        /// <summary>Ciągnięty ranny idzie za ratownikiem.</summary>
        private void Drag()
        {
            for (int q = 0; q < _squadMembers.Count; q++)
                foreach (var s in _squadMembers[q])
                {
                    if (!s.Alive || !s.Downed || s.Member.DraggedBy < 0) continue;
                    var r = _squadMembers[q][s.Member.DraggedBy];
                    s.Position = r.Position - r.Forward * DragOffset;
                }
        }

        /// <summary>Zasadzka: „gracz” po wypatrzeniu zabija kolejnych widocznych co 1,5 s (najpierw po 0,5 s).</summary>
        private void AmbushTick()
        {
            if (_ambusher == null || _ambushKills <= 0) return;
            if (!_ambusher.SawLast || _ambusher.Target == null || !_ambusher.Target.Threat) return;
            if (_nextAmbushKill < 0f) { _nextAmbushKill = Time + 0.5f; return; }
            if (Time < _nextAmbushKill) return;
            var t = _ambusher.Target;
            _ambusher.Shots++;
            _ambusher.Hits++;
            Metrics.Sides[_ambusher.Side].Shots++;
            Metrics.Sides[_ambusher.Side].Hits++;
            t.LastUnderFire = Time;
            t.Hp = 0f;
            Out(t);
            _ambushKills--;
            _nextAmbushKill = Time + 1.5f;
        }

        /// <summary>Wypadł z walki (zabity albo ranny na ziemi): strata strony, otucha dla wrogich oddziałów (raz).</summary>
        private void Out(SimSoldier t)
        {
            if (!t.Alive) { t.DeathTime = Time; t.Member.Alive = false; }
            if (t.OutReported) return;
            t.OutReported = true;
            Metrics.Sides[t.Side].Losses++;
            for (int q = 0; q < Squads.Count; q++) if (q != t.Side) Squads[q].NoteEnemyDown(Time);
        }

        // ---------- myślenie ----------

        private SightInput Sight(SimSoldier s, SimSoldier t) => new SightInput
        {
            Eye = s.Eye,
            Forward = s.Forward,
            PlayerHead = t.Head,
            PlayerCenter = t.Center,
            PlayerFeet = t.Position,
            PlayerLow = t.Crouched,
            PlayerSpeed = t.CurrentSpeed,
        };

        private void SelectTarget(SimSoldier s)
        {
            SimSoldier best = null;
            float bestScore = float.MaxValue;
            foreach (var t in Soldiers)
            {
                if (!t.Threat || t.Side == s.Side) continue;
                bool visible = s.Perception.CanSee(Sight(s, t), World);
                float score = Flat(t.Position - s.Position) - (visible ? 1000f : 0f) - (t == s.Target ? 5f : 0f);
                if (score < bestScore) { bestScore = score; best = t; }
            }
            s.Target = best;
        }

        private void Think(SimSoldier s, float dt)
        {
            var p = s.Perception;
            SelectTarget(s);
            if (s.Target != null) p.Tick(Sight(s, s.Target), World, Time, dt);
            bool sees = s.Target != null && p.SeesPlayer && p.Alertness == Alertness.Combat;
            if (sees && !s.SawLast) s.AimReadyAt = Time + s.Profile.Fire.AimDelay * s.Doctrine.AimDelayScale;
            if (sees && Metrics.FirstContact < 0f) Metrics.FirstContact = Time;
            s.SawLast = sees;

            bool underFire = Time - s.LastUnderFire < s.Profile.Fire.UnderFireSeconds;
            var m = s.Member;
            m.Position = s.Position;
            m.Alive = true;
            m.SeesEnemy = sees;
            m.InCombat = p.Alertness == Alertness.Combat;
            m.UnderFire = underFire;
            m.HasContact = p.HasContact;
            m.ContactPosition = p.AssumedPosition;
            m.ContactUncertainty = p.ContactUncertainty;
            m.ContactTime = p.LastContactTime;
            if (m.Informed) p.Inform(m.InformedPosition, m.InformedUncertainty, m.InformedTime, Time - m.InformedTime < s.Profile.Perception.CombatMemorySeconds);
            if (m.HasMove) s.Post = m.MoveTo;

            UpdateCover(s);
            var context = new SoldierContext
            {
                Alertness = p.Alertness,
                SeesPlayer = sees,
                HasContact = p.HasContact,
                DistanceToAssumed = Flat(p.AssumedPosition - s.Position),
                InCover = s.InCover,
                CoverAvailable = s.BestCover >= 0,
                Rounds = s.Ammo.Rounds,
                Capacity = s.Ammo.Capacity,
                SpareMagazines = s.Ammo.Spare,
                UnderFire = underFire,
                Role = m.Role,
                HasOrder = m.HasMove,
                DistanceToOrder = m.HasMove ? Flat(m.MoveTo - s.Position) : 0f,
                Shaken = m.MoraleState >= MoraleState.Shaken && m.MoraleState < MoraleState.Broken,
                Break = m.Break,
            };
            var previous = s.Brain.Current;
            var action = s.Brain.Decide(context, Time);
            if (action != previous) Enter(s, previous, action);
        }

        private void UpdateCover(SimSoldier s)
        {
            s.BestCover = -1;
            s.InCover = false;
            var p = s.Perception;
            if (!p.HasContact) return;
            var settings = s.Profile.Cover;
            if (s.CoverIndex >= 0 && s.CoverIndex < Cover.Count)
            {
                var point = Cover[s.CoverIndex];
                s.InCover = Flat(point.Position - s.Position) < settings.ArriveDistance && CoverScorer.Protects(point, p.AssumedPosition, World, settings);
            }
            if (p.Alertness == Alertness.Combat && !s.InCover)
                s.BestCover = CoverScorer.Best(Cover, s.Position, p.AssumedPosition, World, settings, out _);
        }

        private void Enter(SimSoldier s, SoldierAction from, SoldierAction to)
        {
            var profile = s.Profile;
            if (from == SoldierAction.Reload) s.ReloadDoneAt = -1f;
            switch (to)
            {
                case SoldierAction.TakeCover:
                    s.CoverIndex = s.BestCover;
                    if (s.CoverIndex >= 0) GoTo(s, Cover[s.CoverIndex].Position, profile.RunSpeed);
                    break;
                case SoldierAction.Investigate:
                    GoTo(s, s.Perception.AssumedPosition, s.Perception.Alertness == Alertness.Combat ? profile.RunSpeed : profile.WalkSpeed);
                    break;
                case SoldierAction.Shoot:
                    s.BurstLeft = 0;
                    s.NextShot = Mathf.Max(s.NextShot, s.AimReadyAt);
                    Stop(s);
                    break;
                case SoldierAction.Reload:
                    s.ReloadDoneAt = Time + profile.Fire.ReloadSeconds;
                    Stop(s);
                    break;
                case SoldierAction.FollowOrder:
                case SoldierAction.Flee:
                    if (s.Member.HasMove) GoTo(s, s.Member.MoveTo, s.Member.Run ? profile.RunSpeed : profile.WalkSpeed);
                    break;
                case SoldierAction.Surrender:
                    s.Surrendered = true;
                    Stop(s);
                    break;
                default:
                    if (s.Perception.Alertness == Alertness.Combat) Stop(s);
                    else GoTo(s, s.Post, profile.WalkSpeed);
                    break;
            }
            if (to != SoldierAction.TakeCover && !s.InCover && from == SoldierAction.TakeCover) s.CoverIndex = -1;
        }

        // ---------- wykonanie ----------

        private void Act(SimSoldier s, float dt)
        {
            var profile = s.Profile;
            var p = s.Perception;
            bool crouch = false;
            Vector3? face = p.HasContact && p.Alertness != Alertness.Calm ? p.AssumedPosition : (Vector3?)null;
            switch (s.Brain.Current)
            {
                case SoldierAction.Guard:
                    if (p.Alertness == Alertness.Combat) { crouch = s.InCover; Stop(s); break; }
                    if (Flat(s.Position - s.Post) > 0.6f) { if (!s.Moving || Flat(s.Destination - s.Post) > 0.1f) GoTo(s, s.Post, profile.WalkSpeed); }
                    else Stop(s);
                    break;
                case SoldierAction.Investigate:
                    if (s.HasDestination && Flat(s.Destination - p.AssumedPosition) > 1f)
                        GoTo(s, p.AssumedPosition, p.Alertness == Alertness.Combat ? profile.RunSpeed : profile.WalkSpeed);
                    break;
                case SoldierAction.TakeCover:
                    if (!s.Moving) { Stop(s); crouch = true; }
                    break;
                case SoldierAction.Shoot:
                    face = s.SawLast && s.Target != null ? s.Target.Position : p.AssumedPosition;
                    if (Time >= s.AimReadyAt) ShootTick(s);
                    break;
                case SoldierAction.Reload:
                    crouch = s.InCover;
                    if (s.ReloadDoneAt > 0f && Time >= s.ReloadDoneAt) { s.ReloadDoneAt = -1f; s.Ammo.Reload(); }
                    break;
                case SoldierAction.FollowOrder:
                case SoldierAction.Flee:
                    if (s.Member.HasMove && (!s.HasDestination || Flat(s.Destination - s.Member.MoveTo) > 0.75f))
                        GoTo(s, s.Member.MoveTo, s.Member.Run ? profile.RunSpeed : profile.WalkSpeed);
                    break;
                case SoldierAction.Surrender:
                    Stop(s);
                    crouch = true;
                    face = null;
                    break;
            }
            Move(s, dt);
            if (face.HasValue && !s.Moving)
            {
                Vector3 to = face.Value - s.Position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) s.Forward = to.normalized;
            }
            s.Crouched = crouch;
        }

        private void GoTo(SimSoldier s, Vector3 destination, float speed)
        {
            s.Path = World.Path(s.Position, destination);
            s.PathIndex = 0;
            s.Destination = destination;
            s.HasDestination = s.Path.Count > 0;
            s.Speed = speed;
        }

        private static void Stop(SimSoldier s)
        {
            s.Path.Clear();
            s.PathIndex = 0;
            s.HasDestination = false;
        }

        private static void Move(SimSoldier s, float dt)
        {
            s.CurrentSpeed = 0f;
            if (!s.Moving) return;
            float budget = s.Speed * dt;
            while (budget > 1e-4f && s.PathIndex < s.Path.Count)
            {
                Vector3 to = s.Path[s.PathIndex] - s.Position;
                to.y = 0f;
                float d = to.magnitude;
                if (d <= budget) { s.Position = new Vector3(s.Path[s.PathIndex].x, 0f, s.Path[s.PathIndex].z); s.PathIndex++; budget -= d; }
                else { s.Position += to / d * budget; budget = 0f; }
                if (d > 1e-3f) s.Forward = to / d;
            }
            s.CurrentSpeed = s.Speed;
        }

        private void ShootTick(SimSoldier s)
        {
            if (Time < s.NextShot) return;
            var fire = s.Profile.Fire;
            if (s.BurstLeft <= 0)
                s.BurstLeft = Mathf.Max(1, Mathf.RoundToInt(_random.Next(fire.BurstMin, Mathf.Max(fire.BurstMin, fire.BurstMax) + 1) * s.Doctrine.BurstScale));
            if (!s.Ammo.Fire()) { s.BurstLeft = 0; return; }
            FireRound(s);
            s.BurstLeft--;
            s.NextShot = Time + (s.BurstLeft > 0 ? fire.RoundInterval : Mathf.Lerp(fire.BurstPauseMin, fire.BurstPauseMax, (float)_random.NextDouble()));
            if (s.BurstLeft == 0 && (s.InCover || s.Ammo.Rounds == 0)) s.Brain.Interrupt(Time);
        }

        private void FireRound(SimSoldier s)
        {
            s.Shots++;
            s.LastShot = Time;
            Metrics.Sides[s.Side].Shots++;
            // Hałas strzału: wrogowie słyszą, bliscy są pod ostrzałem.
            foreach (var o in Soldiers)
            {
                if (!o.Alive || o.Side == s.Side) continue;
                if (!o.Perception.Hear(o.Eye, s.Position, NoiseRadius, Time, 2.5f)) continue;
                if (Flat(o.Position - s.Position) < o.Profile.Fire.UnderFireRadius && o.Perception.Alertness == Alertness.Combat) o.LastUnderFire = Time;
            }
            var t = s.Target;
            if (!s.SawLast || t == null || !t.Threat)
            {
                // Tłumienie: kto stoi przy zakładanej pozycji, jest pod ostrzałem.
                foreach (var o in Soldiers)
                    if (o.Alive && o.Side != s.Side && Flat(o.Position - s.Perception.AssumedPosition) < 3f) o.LastUnderFire = Time;
                return;
            }
            t.LastUnderFire = Time;
            bool line = World.Clear(s.Eye, t.Center) || World.Clear(s.Eye, t.Head);
            float distance = Vector3.Distance(s.Eye, t.Center);
            float chance = s.Profile.Fire.NpcHitChance * s.Doctrine.AccuracyScale * Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(10f, 50f, distance))
                * (t.Crouched ? 0.6f : 1f);
            if (!line || _random.NextDouble() >= chance) return;
            s.Hits++;
            Metrics.Sides[s.Side].Hits++;
            t.Hp -= Damage;
            t.Perception.Alert(s.Position, t.Profile.Perception.HeardUncertainty, Time);
            if (!t.Alive) Out(t);
            else if (!t.Downed && t.Hp <= DownHp && _random.NextDouble() < DownChance)
            {
                t.Downed = true;
                t.Member.Downed = true;
                Stop(t);
                Out(t);
            }
        }

        // ---------- pomiary ----------

        private void Sample()
        {
            bool timeline = Time - _lastTimeline >= 1f - 1e-4f;
            if (timeline) _lastTimeline = Time;
            for (int q = 0; q < Squads.Count; q++)
            {
                var brain = Squads[q];
                var side = Metrics.Sides[q];
                int shooters = 0, alive = 0;
                foreach (var s in _squadMembers[q])
                {
                    if (!s.Alive) continue;
                    alive++;
                    if (Time - s.LastShot < 1f) shooters++;
                }
                if (shooters > 0) { side.ShooterSum += shooters; side.ShooterSamples++; }
                side.MaxShooters = Mathf.Max(side.MaxShooters, shooters);
                side.PlanSeconds[(int)brain.Plan] += Step;
                side.Flanks = brain.FlanksCompleted;
                if (side.FirstFlankTime < 0f && brain.FlanksCompleted > 0) side.FirstFlankTime = brain.LastFlankTime;
                side.CommanderDeathTime = brain.CommanderDeathTime;
                side.CoordinationBefore = brain.CoordinationBeforeLoss;
                if (side.SuccessionTime < 0f && brain.Successions > 0) { side.SuccessionTime = Time; side.CoordinationAfterSuccession = brain.Coordination; }
                side.CoordinationEnd = brain.Coordination;
                side.Retreats = brain.Retreats;
                side.FirstRetreatTime = brain.FirstRetreatTime;
                side.Surrenders = brain.Surrenders;
                side.Flights = brain.Flights;
                side.FirstBreakTime = brain.FirstBreakTime;
                side.Downed = brain.DownedCount;
                side.RescuesStarted = brain.RescuesStarted;
                side.Rescues = brain.RescuesCompleted;
                side.MoraleEnd = brain.Fact(SquadFact.Morale, Time);
                if (timeline)
                    Metrics.Timeline.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.0};{1};{2};{3};{4:0.00};{5};{6};{7};{8:0.0};{9};{10:0.00}",
                        Time, side.Name, alive, SquadBrain.DisplayName(brain.Plan), brain.Coordination, brain.InChaos ? "chaos" : brain.Leader.ToString(),
                        shooters, brain.HasContact ? 1 : 0, brain.Uncertainty(Time), brain.AbleCount, brain.Fact(SquadFact.Morale, Time)));
            }
        }

        private void Finish()
        {
            Metrics.Duration = Time;
            var alive = new int[Squads.Count];
            for (int q = 0; q < Squads.Count; q++)
                foreach (var s in _squadMembers[q]) if (s.Able) alive[q]++;
            int winners = 0, winner = -1;
            for (int q = 0; q < alive.Length; q++) if (alive[q] > 0) { winners++; winner = q; }
            Metrics.Winner = winners == 1 ? Metrics.Sides[winner].Name : "remis";
            foreach (var line in Metrics.BarkLog)
                for (int q = 0; q < Metrics.Sides.Length; q++)
                    if (line.Contains(";" + Metrics.Sides[q].Name + ";")) Metrics.Sides[q].Barks++;
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---------- zapis ----------

        public static string TimelineHeader => "czas;strona;zywi;plan;koordynacja;dowodca;strzelajacy;kontakt;niepewnosc;zdolni;morale";

        /// <summary>Podsumowanie przebiegów jako JSON (ręcznie, z kropką dziesiętną).</summary>
        public static string ToJson(IReadOnlyList<CombatMetrics> runs)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"przebiegi\": [\n");
            for (int r = 0; r < runs.Count; r++)
            {
                var m = runs[r];
                sb.Append("    {");
                sb.Append(F("\"ziarno\": {0}, \"czas\": {1:0.0}, \"pierwszy_kontakt\": {2:0.0}, \"zwyciezca\": \"{3}\", \"strony\": [", m.Seed, m.Duration, m.FirstContact, m.Winner));
                for (int i = 0; i < m.Sides.Length; i++)
                {
                    var s = m.Sides[i];
                    if (i > 0) sb.Append(", ");
                    sb.Append(F("{{\"nazwa\": \"{0}\", \"stan\": {1}, \"straty\": {2}, \"strzelajacy_max\": {3}, \"strzelajacy_srednio\": {4:0.00}, ",
                        s.Name, s.Start, s.Losses, s.MaxShooters, s.MeanShooters));
                    sb.Append(F("\"strzaly\": {0}, \"trafienia\": {1}, \"oskrzydlenia\": {2}, \"pierwsze_oskrzydlenie\": {3:0.0}, ",
                        s.Shots, s.Hits, s.Flanks, s.FirstFlankTime));
                    sb.Append(F("\"smierc_dowodcy\": {0:0.0}, \"koordynacja_przed\": {1:0.00}, \"nastepca_o\": {2:0.0}, \"koordynacja_nastepcy\": {3:0.00}, \"koordynacja_koniec\": {4:0.00}, \"okrzyki\": {5}, ",
                        s.CommanderDeathTime, s.CoordinationBefore, s.SuccessionTime, s.CoordinationAfterSuccession, s.CoordinationEnd, s.Barks));
                    sb.Append(F("\"odwroty\": {0}, \"pierwszy_odwrot\": {1:0.0}, \"poddania\": {2}, \"ucieczki\": {3}, \"zlamanie\": {4:0.0}, \"ranni_na_ziemi\": {5}, \"ratunki_proby\": {6}, \"ratunki\": {7}, \"morale_koniec\": {8:0.00}, ",
                        s.Retreats, s.FirstRetreatTime, s.Surrenders, s.Flights, s.FirstBreakTime, s.Downed, s.RescuesStarted, s.Rescues, s.MoraleEnd));
                    sb.Append("\"plany_s\": {");
                    for (int p = 0; p < s.PlanSeconds.Length; p++)
                    {
                        if (p > 0) sb.Append(", ");
                        sb.Append(F("\"{0}\": {1:0.0}", ((SquadPlan)p).ToString(), s.PlanSeconds[p]));
                    }
                    sb.Append("}}");
                }
                sb.Append("]}");
                sb.Append(r < runs.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);
    }
}
