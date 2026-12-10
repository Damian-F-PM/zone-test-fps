using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Członek oddziału w modelu: wejście (pozycja, życie, to, co sam wie) wpisuje świat (komponent albo symulacja) przed krokiem
    /// oddziału; wyjście (rola, rozkaz ruchu, wspólna wiedza) czyta żołnierz przy swoim myśleniu.
    /// </summary>
    public sealed class SquadMember
    {
        public readonly int Index;
        public SquadMember(int index) => Index = index;

        // ---------- wejście ----------
        public Vector3 Position;
        public bool Alive = true;
        public bool SeesEnemy;
        public bool InCombat;
        public bool UnderFire;
        public bool HasContact;
        public Vector3 ContactPosition;
        public float ContactUncertainty;
        public float ContactTime = float.NegativeInfinity;

        // ---------- wyjście ----------
        public bool IsLeader { get; internal set; }
        public SquadRole Role { get; internal set; }
        public bool HasMove { get; internal set; }
        public Vector3 MoveTo { get; internal set; }
        public bool Run { get; internal set; }
        /// <summary>Broń wysoko także w spokoju (szpica).</summary>
        public bool HighReady { get; internal set; }
        /// <summary>Wspólna wiedza oddziału dotarła do tego członka (po opóźnieniu zależnym od koordynacji).</summary>
        public bool Informed { get; internal set; }
        public Vector3 InformedPosition { get; internal set; }
        /// <summary>Niepewność w chwili kontaktu (dalej rośnie z czasem u odbiorcy).</summary>
        public float InformedUncertainty { get; internal set; }
        /// <summary>Kiedy widziano wroga w <see cref="InformedPosition"/>.</summary>
        public float InformedTime { get; internal set; }

        internal float LastBark = float.NegativeInfinity;

        internal void ClearOrder()
        {
            Role = SquadRole.None;
            HasMove = false;
            Run = false;
            HighReady = false;
        }
    }

    /// <summary>Okrzyk: kto, co i kiedy (po decyzji, jak w F.E.A.R.).</summary>
    public readonly struct SquadBark
    {
        public readonly int Member;
        public readonly BarkKind Kind;
        public readonly string Text;
        public readonly float Time;

        public SquadBark(int member, BarkKind kind, string text, float time)
        {
            Member = member; Kind = kind; Text = text; Time = time;
        }
    }

    /// <summary>Miejsca w szyku (czysty C#): miejsce 0 to szpica w <c>anchor</c>, reszta za nią / obok według kształtu.</summary>
    public static class SquadFormation
    {
        public static void Slots(FormationShape shape, int count, float spacing, Vector3 anchor, Vector3 heading, float jitter, int seed, List<Vector3> output)
        {
            output.Clear();
            heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-6f ? heading.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, heading).normalized;
            for (int i = 0; i < count; i++)
            {
                if (i == 0) { output.Add(anchor); continue; }
                int k = (i + 1) / 2;
                float side = i % 2 == 1 ? -1f : 1f; // nieparzyste z lewej
                Vector3 offset;
                switch (shape)
                {
                    case FormationShape.Column:
                        offset = -heading * spacing * i;
                        break;
                    case FormationShape.Wedge:
                        offset = (-heading + right * side) * (spacing * 0.7f * k);
                        break;
                    default:
                        // Luźny łuk: szeroko na boki, skrzydła lekko z tyłu.
                        offset = right * side * spacing * k - heading * (spacing * 0.25f * k * k);
                        break;
                }
                if (jitter > 0f) offset += right * (Jitter(seed, i, 0) * jitter) + heading * (Jitter(seed, i, 1) * jitter);
                output.Add(anchor + offset);
            }
        }

        /// <summary>Stały pseudolosowy rozrzut −1..1 dla miejsca (bez drgania między krokami).</summary>
        public static float Jitter(int seed, int slot, int axis)
        {
            float h = Mathf.Sin((seed * 31 + slot * 7 + axis * 13 + 1) * 12.9898f) * 43758.5453f;
            return (h - Mathf.Floor(h)) * 2f - 1f;
        }
    }

    /// <summary>Wybór punktów taktycznych oddziału (czysty C#, na punktach osłon <see cref="CoverPoint"/>).</summary>
    public static class SquadTactics
    {
        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        private static Vector3 FlatV(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// Punkt oskrzydlenia: osłona z boku zagrożenia (kąt względem osi zagrożenie–oddział w zakresie), nie za blisko i nie za daleko
        /// od zagrożenia, chroniąca od niego. Zwraca indeks albo -1; <paramref name="side"/>: -1 z lewej, +1 z prawej (patrząc na zagrożenie).
        /// </summary>
        public static int FindFlank(IReadOnlyList<CoverPoint> points, Vector3 squadCenter, Vector3 threat, Vector3 flanker, ICoverProbe probe,
            CoverSettings s, float minAngle, float maxAngle, float maxDistance, out int side)
        {
            side = 0;
            if (points == null) return -1;
            Vector3 axis = FlatV(squadCenter - threat);
            if (axis.sqrMagnitude < 1e-4f) return -1;
            Vector3 facing = -axis;
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                Vector3 v = FlatV(p.Position - threat);
                float distance = v.magnitude;
                if (distance < s.MinThreatDistance * 0.6f || distance > maxDistance) continue;
                float angle = Vector3.Angle(axis, v);
                if (angle < minAngle || angle > maxAngle) continue;
                if (!CoverScorer.Protects(p, threat, probe, s)) continue;
                float travel = Flat(p.Position - flanker);
                float score = 1f - Mathf.Abs(angle - 80f) / 90f + 0.5f * (1f - Mathf.Clamp01(travel / (maxDistance * 2f)));
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0)
            {
                Vector3 rel = FlatV(points[best].Position - squadCenter);
                side = Vector3.Cross(facing, rel).y > 0f ? 1 : -1;
            }
            return best;
        }

        /// <summary>Skok: osłona bliżej zagrożenia (o co najmniej 1,5 m), najdalej <paramref name="step"/> od żołnierza. -1: brak.</summary>
        public static int BoundCover(IReadOnlyList<CoverPoint> points, Vector3 me, Vector3 threat, ICoverProbe probe, CoverSettings s, float step, ICollection<int> taken)
        {
            if (points == null) return -1;
            float myDistance = Flat(threat - me);
            int best = -1;
            float bestScore = -1f;
            for (int i = 0; i < points.Count; i++)
            {
                if (taken != null && taken.Contains(i)) continue;
                var p = points[i];
                if (Flat(p.Position - me) > step) continue;
                if (Flat(threat - p.Position) > myDistance - 1.5f) continue;
                float score = CoverScorer.Score(p, me, threat, probe, s);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }

    /// <summary>
    /// Mózg oddziału (czysty C#, 2–4 Hz): wspólna wiedza (zakładana pozycja wroga z promieniem; kontakt jednego dociera do reszty
    /// z opóźnieniem zależnym od koordynacji), dowódca jako źródło koordynacji (po jego śmierci chaos, potem następca ze słabszą
    /// koordynacją), wybór planu z tabeli wierszy doktryny (utility) i rozdanie ról oraz rozkazów ruchu. Okrzyki po decyzjach.
    /// </summary>
    public sealed class SquadBrain
    {
        public const int PlanCount = 7;
        private const float ForgetSeconds = 60f;

        public readonly SquadDoctrine Doctrine;
        public readonly IReadOnlyList<SquadMember> Members;
        private readonly List<SquadMember> _members = new List<SquadMember>();
        private readonly List<Vector3> _route;
        private readonly IReadOnlyList<CoverPoint> _cover;
        private readonly ICoverProbe _probe;
        private readonly CoverSettings _coverSettings;
        private readonly int _seed;
        private readonly float[] _planScores = new float[PlanCount];
        private readonly List<SquadMember> _alive = new List<SquadMember>();
        private readonly List<Vector3> _slots = new List<Vector3>();
        private readonly SquadRole[] _previousRoles;
        private readonly int[] _boundCover;
        private readonly HashSet<int> _taken = new HashSet<int>();

        private int _leader;
        private float _baseCoordination;
        private float _chaosUntil = float.NegativeInfinity;
        private float _shareAt;
        private float _uncertaintyAtContact;
        private int _waypoint = -1;
        private Vector3 _heading = Vector3.forward;
        private int _flanker = -1, _flankPoint = -1, _flankSide;
        private bool _flankDone;
        private int _boundTeam;
        private float _flankFactTime = float.NaN;
        private bool _flankFact;
        private float _boundSince;

        public SquadBrain(SquadDoctrine doctrine, int memberCount, int leader = 0, IReadOnlyList<Vector3> route = null,
            IReadOnlyList<CoverPoint> cover = null, ICoverProbe probe = null, CoverSettings coverSettings = null, int seed = 0)
        {
            Doctrine = doctrine != null ? doctrine : ScriptableObject.CreateInstance<SquadDoctrine>();
            for (int i = 0; i < memberCount; i++) _members.Add(new SquadMember(i));
            Members = _members;
            _route = route != null ? new List<Vector3>(route) : new List<Vector3>();
            _cover = cover;
            _probe = probe;
            _coverSettings = coverSettings ?? (Doctrine.Profile != null ? Doctrine.Profile.Cover : null) ?? new CoverSettings();
            _seed = seed;
            _previousRoles = new SquadRole[memberCount];
            _boundCover = new int[memberCount];
            _leader = leader >= 0 && leader < memberCount ? leader : -1;
            if (_leader >= 0) _members[_leader].IsLeader = true;
            _baseCoordination = Doctrine.Coordination;
            Coordination = _leader >= 0 ? _baseCoordination : 0f;
        }

        // ---------- stan ----------
        public SquadPlan Plan { get; private set; } = SquadPlan.Patrol;
        public float PlanSince { get; private set; } = float.NegativeInfinity;
        public IReadOnlyList<float> PlanScores => _planScores;
        public float Coordination { get; private set; }
        public int Leader => _leader;
        public bool InChaos => !float.IsNegativeInfinity(_chaosUntil);
        public int AliveCount { get; private set; }

        // Wspólna wiedza.
        public bool HasContact { get; private set; }
        public Vector3 AssumedPosition { get; private set; }
        public float ContactTime { get; private set; } = float.NegativeInfinity;
        public int ContactSource { get; private set; } = -1;
        /// <summary>Od kiedy reszta oddziału zna kontakt (opóźnienie zależne od koordynacji).</summary>
        public float SharedFrom => _shareAt;

        public float Uncertainty(float now) => HasContact
            ? Mathf.Min(Doctrine.UncertaintyMax, _uncertaintyAtContact + Doctrine.UncertaintyGrowth * Mathf.Max(0f, now - ContactTime))
            : 0f;

        // Liczniki do logu scenariuszy.
        public int FlanksCompleted { get; private set; }
        public float LastFlankTime { get; private set; } = -1f;
        public float CommanderDeathTime { get; private set; } = -1f;
        public float CoordinationBeforeLoss { get; private set; } = -1f;
        public int Successions { get; private set; }
        public int FlankerIndex => Plan == SquadPlan.SuppressAndFlank && !_flankDone ? _flanker : -1;
        public int FlankPointIndex => _flankPoint;

        public readonly List<SquadBark> Barks = new List<SquadBark>();
        public event Action<SquadBark> Barked;

        // ---------- krok ----------

        public void Tick(float now)
        {
            _alive.Clear();
            foreach (var m in _members) if (m.Alive) _alive.Add(m);
            AliveCount = _alive.Count;
            UpdateCommand(now);
            UpdateKnowledge(now);
            var previous = Plan;
            ChoosePlan(now);
            Assign(now, Plan != previous);
        }

        private void UpdateCommand(float now)
        {
            if (_leader >= 0 && !_members[_leader].Alive)
            {
                var dead = _members[_leader];
                dead.IsLeader = false;
                _leader = -1;
                if (CommanderDeathTime < 0f) { CommanderDeathTime = now; CoordinationBeforeLoss = Coordination; }
                _chaosUntil = now + Doctrine.LossChaosSeconds;
                var witness = Nearest(dead.Position, null);
                if (witness != null) Bark(witness, BarkKind.CommanderDown, now, force: true);
            }
            if (InChaos && now >= _chaosUntil)
            {
                _chaosUntil = float.NegativeInfinity;
                if (_alive.Count > 0)
                {
                    var next = _alive[0];
                    _leader = next.Index;
                    next.IsLeader = true;
                    _baseCoordination *= Doctrine.SuccessorCoordination;
                    Successions++;
                    Bark(next, BarkKind.TakingCommand, now, force: true);
                }
            }
            Coordination = _leader >= 0 && _members[_leader].Alive ? _baseCoordination : 0f;
        }

        private void UpdateKnowledge(float now)
        {
            SquadMember reporter = null;
            foreach (var m in _alive)
            {
                if (!m.HasContact) continue;
                bool newer = !HasContact || m.ContactTime > ContactTime + 1e-4f
                    || (Mathf.Abs(m.ContactTime - ContactTime) <= 1e-4f && m.ContactUncertainty < _uncertaintyAtContact);
                if (!newer) continue;
                bool fresh = !HasContact || m.ContactTime - ContactTime > Doctrine.StaleContactSeconds;
                if (fresh) { _shareAt = now + Doctrine.ShareDelay(Coordination); reporter = m; }
                HasContact = true;
                AssumedPosition = m.ContactPosition;
                ContactTime = m.ContactTime;
                _uncertaintyAtContact = m.ContactUncertainty;
                ContactSource = m.Index;
            }
            if (HasContact && now - ContactTime > ForgetSeconds) { HasContact = false; ContactSource = -1; }
            if (reporter != null && (reporter.InCombat || reporter.SeesEnemy)) Bark(reporter, BarkKind.Contact, now);

            foreach (var m in _members)
            {
                bool knows = HasContact && m.Alive && (m.Index == ContactSource || now >= _shareAt);
                m.Informed = knows;
                if (!knows) continue;
                m.InformedPosition = AssumedPosition;
                m.InformedUncertainty = _uncertaintyAtContact;
                m.InformedTime = ContactTime;
            }
        }

        // ---------- plan ----------

        /// <summary>Fakt oddziału 0–1 dla wierszy planów.</summary>
        public float Fact(SquadFact fact, float now)
        {
            switch (fact)
            {
                case SquadFact.Contact: return HasContact ? 1f : 0f;
                case SquadFact.Combat:
                    foreach (var m in _alive) if (m.InCombat) return 1f;
                    return 0f;
                case SquadFact.Certainty: return HasContact ? 1f - Mathf.Clamp01(Uncertainty(now) / Mathf.Max(0.1f, Doctrine.UncertaintyMax)) : 0f;
                case SquadFact.Strength: return _members.Count > 0 ? _alive.Count / (float)_members.Count : 0f;
                case SquadFact.Coordination: return Coordination;
                case SquadFact.FlankAvailable:
                    // Liczone raz na krok (punkty osłon i promienie).
                    if (_flankFactTime != now) { _flankFactTime = now; _flankFact = PickFlank(out _, out _, out _); }
                    return _flankFact ? 1f : 0f;
                case SquadFact.Distance: return HasContact ? Mathf.Clamp01(Flat(AssumedPosition - Center()) / 50f) : 1f;
                case SquadFact.UnderFire:
                    foreach (var m in _alive) if (m.UnderFire) return 1f;
                    return 0f;
                case SquadFact.HasRoute: return _route.Count >= 2 ? 1f : 0f;
                case SquadFact.MembersSeeing:
                    if (_alive.Count == 0) return 0f;
                    int seeing = 0;
                    foreach (var m in _alive) if (m.SeesEnemy) seeing++;
                    return seeing / (float)_alive.Count;
                default: return 1f;
            }
        }

        /// <summary>Wynik planu: najlepszy wiersz tego planu (waga × iloczyn kryteriów); 0 bez wiersza.</summary>
        public float ScorePlan(SquadPlan plan, float now)
        {
            float best = 0f;
            foreach (var row in Doctrine.Plans)
            {
                if (row == null || row.Plan != plan) continue;
                float score = row.Weight;
                if (row.Considerations != null)
                    foreach (var c in row.Considerations)
                    {
                        if (score <= 0f) break;
                        if (c != null) score *= c.Evaluate(Fact(c.Fact, now));
                    }
                if (score > best) best = score;
            }
            return best;
        }

        private void ChoosePlan(float now)
        {
            for (int i = 0; i < PlanCount; i++) _planScores[i] = 0f;
            SquadPlan next;
            if (_alive.Count == 0 || Coordination < Doctrine.IndividualBelow) next = SquadPlan.Individual;
            else
            {
                int best = -1;
                float bestValue = 0f;
                for (int i = 0; i < (int)SquadPlan.Individual; i++)
                {
                    float score = ScorePlan((SquadPlan)i, now);
                    _planScores[i] = score;
                    if (score <= 0f) continue;
                    float value = score + (i == (int)Plan ? Doctrine.PlanHysteresis : 0f);
                    if (best < 0 || value > bestValue) { best = i; bestValue = value; }
                }
                next = best >= 0 ? (SquadPlan)best : (HasContact ? SquadPlan.Hold : SquadPlan.Patrol);
                // Bieżący plan trzyma się najkrótszy czas, chyba że przestał wchodzić w grę.
                bool currentValid = Plan != SquadPlan.Individual && _planScores[(int)Plan] > 0f;
                if (next != Plan && currentValid && now - PlanSince < Doctrine.MinPlanSeconds) next = Plan;
            }
            if (next != Plan)
            {
                Plan = next;
                PlanSince = now;
                _flanker = -1; _flankPoint = -1; _flankDone = false;
                _boundTeam = 0; _boundSince = now;
                for (int i = 0; i < _boundCover.Length; i++) _boundCover[i] = -1;
            }
        }

        // ---------- role i rozkazy ----------

        private void Assign(float now, bool planChanged)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                _previousRoles[i] = _members[i].Role;
                _members[i].ClearOrder();
            }
            switch (Plan)
            {
                case SquadPlan.Patrol: AssignPatrol(); break;
                case SquadPlan.Investigate: AssignInvestigate(now); break;
                case SquadPlan.SuppressAndFlank: AssignSuppressAndFlank(now); break;
                case SquadPlan.Bound: AssignBound(now, planChanged); break;
                case SquadPlan.Hold:
                    foreach (var m in _alive) m.Role = SquadRole.Overwatch;
                    break;
                case SquadPlan.Retreat:
                    foreach (var m in _alive)
                    {
                        m.Role = SquadRole.Mover;
                        Vector3 away = FlatDir(m.Position - AssumedPosition);
                        Order(m, m.Position + away * 10f, run: true);
                    }
                    break;
            }

            // Okrzyki po decyzji: nowa rola = zapowiedź zamiaru.
            if (Plan == SquadPlan.Patrol || Plan == SquadPlan.Individual) return;
            if (planChanged && Plan == SquadPlan.Hold && _leader >= 0) Bark(_members[_leader], BarkKind.Holding, now);
            foreach (var m in _alive)
            {
                if (m.Role == _previousRoles[m.Index] && !(planChanged && Plan == SquadPlan.Bound)) continue;
                switch (m.Role)
                {
                    case SquadRole.Flanker: Bark(m, _flankSide < 0 ? BarkKind.FlankLeft : BarkKind.FlankRight, now); break;
                    case SquadRole.Suppressor: Bark(m, BarkKind.Suppressing, now); break;
                    case SquadRole.Mover:
                        Bark(m, Plan == SquadPlan.Investigate ? BarkKind.Investigating : Plan == SquadPlan.Retreat ? BarkKind.Retreating : BarkKind.Moving, now);
                        break;
                    case SquadRole.Overwatch:
                        if (Plan == SquadPlan.Bound) Bark(m, BarkKind.Covering, now);
                        break;
                }
            }
        }

        private void AssignPatrol()
        {
            if (_alive.Count == 0) return;
            // Szyk: szpica nie jest dowódcą (dowódca drugi), reszta wg indeksu.
            var order = new List<SquadMember>(_alive);
            if (order.Count > 1 && order[0].IsLeader) { var t = order[0]; order[0] = order[1]; order[1] = t; }
            var point = order[0];
            Vector3 target = point.Position;
            if (_route.Count > 0)
            {
                if (_waypoint < 0 || _waypoint >= _route.Count) _waypoint = NearestWaypoint(point.Position);
                if (Flat(_route[_waypoint] - point.Position) < Doctrine.WaypointRadius) _waypoint = (_waypoint + 1) % _route.Count;
                target = _route[_waypoint];
                Order(point, target, run: false);
                Vector3 dir = FlatV(target - point.Position);
                if (dir.sqrMagnitude > 0.01f) _heading = dir.normalized;
            }
            point.Role = SquadRole.Mover;
            point.HighReady = Doctrine.PointManHighReady;
            SquadFormation.Slots(Doctrine.Formation, order.Count, Doctrine.Spacing, point.Position, _heading, Doctrine.FormationJitter, _seed, _slots);
            for (int k = 1; k < order.Count; k++)
            {
                order[k].Role = SquadRole.Mover;
                if (_route.Count > 0) Order(order[k], _slots[k], run: false);
            }
        }

        private void AssignInvestigate(float now)
        {
            bool combat = Fact(SquadFact.Combat, now) > 0.5f;
            var byDistance = new List<SquadMember>(_alive);
            byDistance.Sort((a, b) => Flat(a.Position - AssumedPosition).CompareTo(Flat(b.Position - AssumedPosition)));
            Vector3 toward = byDistance.Count > 0 ? FlatDir(AssumedPosition - byDistance[0].Position) : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, toward).normalized;
            for (int k = 0; k < byDistance.Count; k++)
            {
                var m = byDistance[k];
                if (k < 2)
                {
                    m.Role = SquadRole.Mover;
                    Order(m, AssumedPosition + right * (k == 0 ? -1.5f : 1.5f), run: combat);
                }
                else m.Role = SquadRole.Overwatch;
            }
        }

        private bool PickFlank(out int flanker, out int point, out int side)
        {
            flanker = -1; point = -1; side = 0;
            if (!HasContact || _alive.Count < 2 || _cover == null) return false;
            Vector3 center = Center();
            // Flankuje najbliższy punktowi ktoś, kto nie jest dowódcą (gdy się da).
            int index = SquadTactics.FindFlank(_cover, center, AssumedPosition, center, _probe, _coverSettings,
                Doctrine.FlankMinAngle, Doctrine.FlankMaxAngle, Doctrine.FlankMaxDistance, out side);
            if (index < 0) return false;
            float best = float.MaxValue;
            foreach (var m in _alive)
            {
                float d = Flat(_cover[index].Position - m.Position) + (m.IsLeader ? 100f : 0f);
                if (d < best) { best = d; flanker = m.Index; }
            }
            point = index;
            return flanker >= 0;
        }

        private void AssignSuppressAndFlank(float now)
        {
            if (_flanker < 0 || !_members[_flanker].Alive)
            {
                _flankDone = false;
                if (!PickFlank(out _flanker, out _flankPoint, out _flankSide))
                {
                    _flanker = -1;
                    foreach (var m in _alive) m.Role = SquadRole.Overwatch;
                    return;
                }
            }
            var flanker = _members[_flanker];
            if (!_flankDone)
            {
                Vector3 point = _cover[_flankPoint].Position;
                if (Flat(point - flanker.Position) <= Doctrine.FlankArriveDistance)
                {
                    _flankDone = true;
                    FlanksCompleted++;
                    LastFlankTime = now;
                    Bark(flanker, BarkKind.Flanked, now, force: true);
                }
                else
                {
                    flanker.Role = SquadRole.Flanker;
                    Order(flanker, point, run: true);
                }
            }
            if (_flankDone) flanker.Role = SquadRole.Overwatch;

            // Tłumią najpierw ci, którzy widzą, potem najbliżsi zagrożenia.
            var others = new List<SquadMember>();
            foreach (var m in _alive) if (m != flanker) others.Add(m);
            others.Sort((a, b) =>
            {
                int seen = b.SeesEnemy.CompareTo(a.SeesEnemy);
                return seen != 0 ? seen : Flat(a.Position - AssumedPosition).CompareTo(Flat(b.Position - AssumedPosition));
            });
            for (int k = 0; k < others.Count; k++) others[k].Role = k < Doctrine.Suppressors ? SquadRole.Suppressor : SquadRole.Overwatch;
        }

        private void AssignBound(float now, bool planChanged)
        {
            bool swap = planChanged || now - _boundSince >= Doctrine.BoundSeconds;
            if (!swap)
            {
                bool allArrived = true;
                for (int k = 0; k < _alive.Count; k++)
                {
                    var m = _alive[k];
                    if (k % 2 != _boundTeam || _boundCover[m.Index] < 0) continue;
                    if (Flat(_cover[_boundCover[m.Index]].Position - m.Position) > 1f) { allArrived = false; break; }
                }
                swap = allArrived;
            }
            if (swap)
            {
                if (!planChanged) _boundTeam ^= 1;
                _boundSince = now;
                _taken.Clear();
                for (int k = 0; k < _alive.Count; k++)
                {
                    var m = _alive[k];
                    _boundCover[m.Index] = -1;
                    if (k % 2 != _boundTeam) continue;
                    int index = SquadTactics.BoundCover(_cover, m.Position, AssumedPosition, _probe, _coverSettings, Doctrine.BoundStep, _taken);
                    if (index >= 0) { _boundCover[m.Index] = index; _taken.Add(index); }
                }
            }
            for (int k = 0; k < _alive.Count; k++)
            {
                var m = _alive[k];
                int index = _boundCover[m.Index];
                if (k % 2 == _boundTeam && index >= 0)
                {
                    m.Role = SquadRole.Mover;
                    Order(m, _cover[index].Position, run: true);
                }
                else m.Role = SquadRole.Overwatch;
            }
        }

        // ---------- pomocnicze ----------

        private static void Order(SquadMember m, Vector3 to, bool run)
        {
            m.HasMove = true;
            m.MoveTo = to;
            m.Run = run;
        }

        private void Bark(SquadMember m, BarkKind kind, float now, bool force = false)
        {
            if (m == null) return;
            if (!force && now - m.LastBark < Doctrine.BarkCooldown) return;
            m.LastBark = now;
            var bark = new SquadBark(m.Index, kind, Doctrine.Bark(kind), now);
            Barks.Add(bark);
            if (Barks.Count > 16) Barks.RemoveAt(0);
            Barked?.Invoke(bark);
        }

        private SquadMember Nearest(Vector3 to, SquadMember except)
        {
            SquadMember best = null;
            float bestDistance = float.MaxValue;
            foreach (var m in _alive)
            {
                if (m == except) continue;
                float d = Flat(m.Position - to);
                if (d < bestDistance) { bestDistance = d; best = m; }
            }
            return best;
        }

        private int NearestWaypoint(Vector3 from)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _route.Count; i++)
            {
                float d = Flat(_route[i] - from);
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        public Vector3 Center()
        {
            if (_alive.Count == 0) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            foreach (var m in _alive) sum += m.Position;
            return sum / _alive.Count;
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        private static Vector3 FlatV(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static Vector3 FlatDir(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        public static string DisplayName(SquadPlan plan) => plan switch
        {
            SquadPlan.Patrol => "patrol",
            SquadPlan.Investigate => "sprawdzenie",
            SquadPlan.SuppressAndFlank => "ogień i oskrzydlenie",
            SquadPlan.Bound => "skoki",
            SquadPlan.Hold => "trzymać pozycje",
            SquadPlan.Retreat => "odwrót",
            _ => "każdy sam",
        };

        public static string DisplayName(SquadRole role) => role switch
        {
            SquadRole.Mover => "idzie",
            SquadRole.Overwatch => "osłania",
            SquadRole.Suppressor => "tłumi",
            SquadRole.Flanker => "flankuje",
            _ => "sam",
        };

        /// <summary>Linia do nakładki F3.</summary>
        public string Describe(float now)
        {
            var sb = new StringBuilder();
            sb.Append(DisplayName(Plan)).Append(", koordynacja ").Append(Coordination.ToString("0.00"));
            sb.Append(InChaos ? ", CHAOS" : _leader >= 0 ? $", dowódca #{_leader}" : ", bez dowódcy");
            sb.Append(", żywi ").Append(AliveCount).Append('/').Append(_members.Count);
            sb.Append(" | wiedza: ").Append(HasContact ? $"±{Uncertainty(now):0.0} m" : "brak");
            sb.Append(" | role: ");
            for (int i = 0; i < _members.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var m = _members[i];
                sb.Append('#').Append(i).Append(' ').Append(m.Alive ? DisplayName(m.Role) : "†");
            }
            return sb.ToString();
        }
    }
}
