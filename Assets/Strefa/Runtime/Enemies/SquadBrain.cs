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
        /// <summary>Ranny na ziemi: żyje, nie walczy, woła o pomoc, wykrwawia się.</summary>
        public bool Downed;
        /// <summary>Ciężkość ran 0–1 (ból, utrata krwi); przyrost obniża morale.</summary>
        public float Wounded;

        // ---------- morale (stan w mózgu oddziału) ----------
        /// <summary>Jedna ukryta liczba morale (tworzy ją mózg oddziału z doktryny).</summary>
        public MoraleModel Morale { get; internal set; }
        public MoraleState MoraleState => Morale != null ? Morale.State : MoraleState.Steady;
        public BreakKind Break => Morale != null ? Morale.Break : BreakKind.None;
        /// <summary>Żyje, nie leży i nie jest złamany: bierze udział w planie oddziału.</summary>
        public bool Able => Alive && !Downed && (Morale == null || !Morale.Broken);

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
        /// <summary>Ranny: indeks ciągnącego go ratownika (-1: nikt). Świat przesuwa ciało za ratownikiem.</summary>
        public int DraggedBy { get; internal set; } = -1;
        /// <summary>Ratownik: indeks ciągniętego rannego (-1: nikogo).</summary>
        public int Dragging { get; internal set; } = -1;
        /// <summary>Ranny już odciągnięty do osłony.</summary>
        public bool Rescued { get; internal set; }

        internal float LastBark = float.NegativeInfinity;
        internal float LastHelp = float.NegativeInfinity;
        internal Vector3 FleePoint;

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

        /// <summary>
        /// Punkt z dala od zagrożenia: osłona najdalej od <paramref name="threat"/>, najdalej <paramref name="maxDistance"/> od
        /// <paramref name="from"/> i dalej od zagrożenia niż <paramref name="from"/> (chroniąca od zagrożenia ma 3 m przewagi). -1: brak.
        /// </summary>
        public static int FallbackPoint(IReadOnlyList<CoverPoint> points, Vector3 from, Vector3 threat, float maxDistance, ICoverProbe probe, CoverSettings s)
        {
            if (points == null) return -1;
            float myDistance = Flat(threat - from);
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (Flat(p.Position - from) > maxDistance) continue;
                float distance = Flat(threat - p.Position);
                if (distance < myDistance + 2f) continue;
                float score = distance + (CoverScorer.Protects(p, threat, probe, s) ? 3f : 0f);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Skok w odwrocie: osłona dalej od zagrożenia (o co najmniej 1,5 m) i bliżej punktu odwrotu niż żołnierz, najdalej
        /// <paramref name="step"/> od niego. -1: brak.
        /// </summary>
        public static int RetreatCover(IReadOnlyList<CoverPoint> points, Vector3 me, Vector3 threat, Vector3 goal, ICoverProbe probe, CoverSettings s,
            float step, ICollection<int> taken)
        {
            if (points == null) return -1;
            float myThreat = Flat(threat - me), myGoal = Flat(goal - me);
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                if (taken != null && taken.Contains(i)) continue;
                var p = points[i];
                if (Flat(p.Position - me) > step) continue;
                if (Flat(threat - p.Position) < myThreat + 1.5f) continue;
                float toGoal = Flat(goal - p.Position);
                if (toGoal >= myGoal) continue;
                float score = CoverScorer.Score(p, me, threat, probe, s) + (1f - toGoal / Mathf.Max(1f, myGoal));
                if (score > bestScore) { bestScore = score; best = i; }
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
    /// Etap 5: morale członków (<see cref="MoraleModel"/>: straty, dowódca, rany, ostrzał, bilans strat, spokój), złamani uciekają
    /// albo się poddają, plan odwrotu z wiersza doktryny, ranni na ziemi wołają o pomoc, a zadanie ratunku (wiersze
    /// <see cref="SquadPlan.Rescue"/>) wysyła ratownika, który ciągnie rannego do osłony.
    /// </summary>
    public sealed class SquadBrain
    {
        public const int PlanCount = 8;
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

        // Morale, odwrót, ratunek.
        private readonly System.Random _random;
        private readonly bool[] _lost, _rescueRolled;
        private readonly float[] _wound;
        private readonly int[] _retreatCover;
        private readonly Vector3[] _retreatStep;
        private readonly bool[] _retreatHasStep;
        private float _lastTick = float.NaN;
        private Vector3 _retreatPoint, _safePoint;
        private int _retreatTeam;
        private float _retreatSince;
        private int _rescuer = -1, _rescued = -1;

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
            _random = new System.Random(seed * 7919 + 13);
            _lost = new bool[memberCount];
            _rescueRolled = new bool[memberCount];
            _wound = new float[memberCount];
            _retreatCover = new int[memberCount];
            _retreatStep = new Vector3[memberCount];
            _retreatHasStep = new bool[memberCount];
            foreach (var m in _members) m.Morale = new MoraleModel(Doctrine.Morale);
        }

        // ---------- stan ----------
        public SquadPlan Plan { get; private set; } = SquadPlan.Patrol;
        public float PlanSince { get; private set; } = float.NegativeInfinity;
        public IReadOnlyList<float> PlanScores => _planScores;
        public float Coordination { get; private set; }
        public int Leader => _leader;
        public bool InChaos => !float.IsNegativeInfinity(_chaosUntil);
        public int AliveCount { get; private set; }
        /// <summary>Żywi, nie leżą i nie są złamani.</summary>
        public int AbleCount => _alive.Count;
        public Vector3 RetreatPoint => _retreatPoint;
        public int RescuerIndex => _rescuer;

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
        public int Retreats { get; private set; }
        public float FirstRetreatTime { get; private set; } = -1f;
        public int Surrenders { get; private set; }
        public int Flights { get; private set; }
        public float FirstBreakTime { get; private set; } = -1f;
        public int DownedCount { get; private set; }
        public int RescuesStarted { get; private set; }
        public int RescuesCompleted { get; private set; }
        /// <summary>Straty własne (zabici i ranni na ziemi) i wroga (<see cref="NoteEnemyDown"/>) do bilansu morale.</summary>
        public int OwnLosses { get; private set; }
        public int EnemyLosses { get; private set; }
        public int FlankerIndex => Plan == SquadPlan.SuppressAndFlank && !_flankDone ? _flanker : -1;
        public int FlankPointIndex => _flankPoint;

        public readonly List<SquadBark> Barks = new List<SquadBark>();
        public event Action<SquadBark> Barked;

        // ---------- krok ----------

        public void Tick(float now)
        {
            float dt = float.IsNaN(_lastTick) ? 0f : Mathf.Clamp(now - _lastTick, 0f, 1f);
            _lastTick = now;
            RebuildAble();
            UpdateMorale(now, dt);
            UpdateCommand(now);
            UpdateKnowledge(now);
            var previous = Plan;
            ChoosePlan(now);
            Assign(now, Plan != previous);
        }

        /// <summary>Koordynacja dowódcy bez chaosu (doktryna × kolejni następcy); do żetonu poza bańką.</summary>
        public float BaseCoordination => _baseCoordination;

        /// <summary>
        /// Stan z żetonu poza bańką przy wejściu oddziału w bańkę: nieobecni (zabici, uciekli, zostali poza oddziałem) wypadają po cichu
        /// (bez złej wiadomości, już policzonej offline), obecni dostają morale i rany bez szoku, dowódca z żetonu bez chaosu,
        /// koordynacja = <paramref name="baseCoordination"/>.
        /// </summary>
        public void ApplyOffline(IReadOnlyList<bool> present, IReadOnlyList<float> morale, IReadOnlyList<float> wounded, int leader,
            float baseCoordination, float now)
        {
            for (int i = 0; i < _members.Count && i < present.Count; i++)
            {
                var m = _members[i];
                if (!present[i])
                {
                    m.Alive = false;
                    m.HasContact = false;
                    m.ClearOrder();
                    _lost[i] = true;
                    continue;
                }
                m.Morale.Restore(morale[i], now);
                m.Wounded = wounded[i];
                _wound[i] = wounded[i];
            }
            if (_leader >= 0) _members[_leader].IsLeader = false;
            _leader = leader >= 0 && leader < _members.Count && present[leader] ? leader : -1;
            if (_leader < 0)
                for (int i = 0; i < _members.Count && i < present.Count; i++)
                    if (present[i]) { _leader = i; break; }
            if (_leader >= 0) _members[_leader].IsLeader = true;
            _chaosUntil = float.NegativeInfinity;
            _baseCoordination = baseCoordination;
            RebuildAble();
            Coordination = _leader >= 0 && _members[_leader].Able ? _baseCoordination : 0f;
        }

        /// <summary>Wróg padł (zabity albo ranny na ziemi): otucha dla zdolnych do walki i bilans strat.</summary>
        public void NoteEnemyDown(float now)
        {
            EnemyLosses++;
            foreach (var m in _members) if (m.Able) m.Morale.Shift(Doctrine.Morale.EnemyDown, now);
        }

        private void RebuildAble()
        {
            _alive.Clear();
            int alive = 0;
            foreach (var m in _members)
            {
                if (m.Alive) alive++;
                if (m.Able) _alive.Add(m);
            }
            AliveCount = alive;
        }

        // ---------- morale ----------

        private void UpdateMorale(float now, float dt)
        {
            var s = Doctrine.Morale;
            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (m.Alive && m.Wounded > _wound[i] + 0.01f)
                {
                    m.Morale.Shift(-(m.Wounded - _wound[i]) * s.WoundScale, now);
                    _wound[i] = m.Wounded;
                }
                bool lost = !m.Alive || m.Downed;
                if (!lost || _lost[i]) continue;
                _lost[i] = true;
                OwnLosses++;
                if (m.Alive) DownedCount++;
                foreach (var o in _alive)
                    if (o != m) o.Morale.Shift(-(Flat(o.Position - m.Position) <= s.NearDistance ? s.SquadmateDownNear : s.SquadmateDownFar), now);
            }
            RebuildAble();

            float balance = Fact(SquadFact.Combat, now) > 0.5f ? EnemyLosses - OwnLosses : 0f;
            foreach (var m in _alive) m.Morale.Tick(dt, now, m.UnderFire, balance);

            // Złamani: ucieczka albo poddanie (raz), okrzyk i zła wiadomość dla reszty.
            foreach (var m in _members)
            {
                if (!m.Alive || m.Downed || !m.Morale.Broken || m.Break != BreakKind.None) continue;
                bool wounded = m.Wounded >= s.WoundedFrom;
                bool alone = true;
                foreach (var o in _alive)
                    if (o != m && !o.Morale.Broken && Flat(o.Position - m.Position) <= s.AloneDistance) { alone = false; break; }
                bool cornered = HasContact && Flat(AssumedPosition - m.Position) <= s.CorneredDistance;
                var kind = MoraleRules.ChooseBreak(s, wounded, alone, cornered, (float)_random.NextDouble());
                m.Morale.SetBreak(kind);
                if (FirstBreakTime < 0f) FirstBreakTime = now;
                if (kind == BreakKind.Surrender) { Surrenders++; Bark(m, BarkKind.Surrender, now, force: true); }
                else
                {
                    Flights++;
                    m.FleePoint = FleePoint(m);
                    Bark(m, BarkKind.Fleeing, now, force: true);
                }
                foreach (var o in _alive) if (o != m) o.Morale.Shift(-s.SquadmateBroke, now);
            }
            RebuildAble();
        }

        private Vector3 FleePoint(SquadMember m)
        {
            Vector3 threat = HasContact ? AssumedPosition : m.Position - _heading * 10f;
            int index = SquadTactics.FallbackPoint(_cover, m.Position, threat, Doctrine.FleeDistance, _probe, _coverSettings);
            return index >= 0 ? _cover[index].Position : m.Position + FlatDir(m.Position - threat) * Doctrine.FleeDistance;
        }

        private void UpdateCommand(float now)
        {
            if (_leader >= 0 && !_members[_leader].Able)
            {
                var dead = _members[_leader];
                foreach (var m in _alive) m.Morale.Shift(-Doctrine.Morale.CommanderDown, now);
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
            Coordination = _leader >= 0 && _members[_leader].Able ? _baseCoordination : 0f;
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
                case SquadFact.Morale:
                    if (_alive.Count == 0) return 0f;
                    float sum = 0f;
                    foreach (var m in _alive) sum += m.Morale.Value;
                    return sum / _alive.Count;
                case SquadFact.WantsRetreat:
                    if (_alive.Count == 0) return 0f;
                    int wants = 0;
                    foreach (var m in _alive) if (m.MoraleState >= MoraleState.Retreat) wants++;
                    return wants / (float)_alive.Count;
                case SquadFact.Downed:
                    foreach (var m in _members) if (m.Alive && m.Downed && !m.Rescued) return 1f;
                    return 0f;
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
                if (next == SquadPlan.Retreat)
                {
                    Retreats++;
                    if (FirstRetreatTime < 0f) FirstRetreatTime = now;
                    PickRetreatPoint();
                    _retreatTeam = 0; _retreatSince = float.NegativeInfinity;
                }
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
                case SquadPlan.Retreat: AssignRetreat(now, planChanged); break;
                case SquadPlan.Individual:
                    // Bez planu: kto chce się wycofać, cofa się sam.
                    foreach (var m in _alive)
                    {
                        if (m.MoraleState < MoraleState.Retreat || !HasContact) continue;
                        m.Role = SquadRole.Mover;
                        Order(m, m.Position + FlatDir(m.Position - AssumedPosition) * 10f, run: true);
                    }
                    break;
            }
            AssignBroken(now);
            AssignRescue(now);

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
            if (_flanker < 0 || !_members[_flanker].Able)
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

        // ---------- odwrót ----------

        /// <summary>Punkt odwrotu: najdalsza od zagrożenia osłona w zasięgu <see cref="SquadDoctrine.RetreatDistance"/> (bez osłon: prosto w tył).</summary>
        private void PickRetreatPoint()
        {
            Vector3 center = Center();
            Vector3 threat = HasContact ? AssumedPosition : center + _heading * 10f;
            int index = SquadTactics.FallbackPoint(_cover, center, threat, Doctrine.RetreatDistance, _probe, _coverSettings);
            _retreatPoint = index >= 0 ? _cover[index].Position : center + FlatDir(center - threat) * Doctrine.RetreatDistance;
            for (int i = 0; i < _retreatHasStep.Length; i++) _retreatHasStep[i] = false;
        }

        /// <summary>
        /// Odwrót: skokami (dwie grupy na zmianę, jedna osłania, druga cofa się do osłony bliżej punktu odwrotu) albo
        /// biegiem wszyscy naraz (<see cref="SquadDoctrine.RetreatByBounds"/>). Na miejscu: osłaniają.
        /// </summary>
        private void AssignRetreat(float now, bool planChanged)
        {
            Vector3 right = Vector3.Cross(Vector3.up, FlatDir(_retreatPoint - AssumedPosition)).normalized;
            if (!Doctrine.RetreatByBounds)
            {
                for (int k = 0; k < _alive.Count; k++)
                {
                    var m = _alive[k];
                    Vector3 spot = _retreatPoint + right * ((k - (_alive.Count - 1) * 0.5f) * 1.5f);
                    if (Flat(spot - m.Position) <= 2f) { m.Role = SquadRole.Overwatch; continue; }
                    m.Role = SquadRole.Mover;
                    Order(m, spot, run: true);
                }
                return;
            }
            bool swap = planChanged || now - _retreatSince >= Doctrine.BoundSeconds;
            if (!swap)
            {
                bool allArrived = true;
                for (int k = 0; k < _alive.Count; k++)
                {
                    var m = _alive[k];
                    if (k % 2 != _retreatTeam || !_retreatHasStep[m.Index]) continue;
                    if (Flat(_retreatStep[m.Index] - m.Position) > 1f) { allArrived = false; break; }
                }
                swap = allArrived;
            }
            if (swap)
            {
                if (!planChanged) _retreatTeam ^= 1;
                _retreatSince = now;
                _taken.Clear();
                for (int k = 0; k < _alive.Count; k++)
                {
                    var m = _alive[k];
                    _retreatHasStep[m.Index] = false;
                    if (k % 2 != _retreatTeam) continue;
                    float toGoal = Flat(_retreatPoint - m.Position);
                    if (toGoal <= 2f) continue;
                    int index = SquadTactics.RetreatCover(_cover, m.Position, AssumedPosition, _retreatPoint, _probe, _coverSettings, Doctrine.BoundStep, _taken);
                    if (index >= 0) { _taken.Add(index); _retreatStep[m.Index] = _cover[index].Position; }
                    else
                    {
                        Vector3 side = right * ((k - (_alive.Count - 1) * 0.5f) * 1.5f);
                        _retreatStep[m.Index] = toGoal <= Doctrine.BoundStep ? _retreatPoint + side
                            : m.Position + FlatDir(_retreatPoint - m.Position) * Doctrine.BoundStep;
                    }
                    _retreatHasStep[m.Index] = true;
                }
            }
            for (int k = 0; k < _alive.Count; k++)
            {
                var m = _alive[k];
                if (k % 2 == _retreatTeam && _retreatHasStep[m.Index])
                {
                    m.Role = SquadRole.Mover;
                    Order(m, _retreatStep[m.Index], run: true);
                }
                else m.Role = SquadRole.Overwatch;
            }
        }

        // ---------- złamani, ranni, ratunek ----------

        /// <summary>Złamani: uciekający biegnie do swojego punktu, poddany stoi. Ranni na ziemi wołają o pomoc.</summary>
        private void AssignBroken(float now)
        {
            foreach (var m in _members)
            {
                if (!m.Alive) continue;
                if (m.Downed)
                {
                    m.Role = SquadRole.Downed;
                    if (!m.Rescued && m.DraggedBy < 0 && now - m.LastHelp >= Doctrine.HelpBarkSeconds)
                    {
                        m.LastHelp = now;
                        Bark(m, BarkKind.Help, now, force: true);
                    }
                    continue;
                }
                if (m.Break == BreakKind.Surrender) m.Role = SquadRole.Surrendered;
                else if (m.Break == BreakKind.Flee)
                {
                    m.Role = SquadRole.Fleeing;
                    Order(m, m.FleePoint, run: true);
                }
            }
        }

        /// <summary>
        /// Ratunek: raz dla każdego rannego los z wierszy <see cref="SquadPlan.Rescue"/> (wojsko często, bandyci rzadko). Ratownik
        /// (najbliższy zdolny, raczej nie dowódca) biegnie do rannego, łapie go i idzie z nim do osłony z dala od zagrożenia
        /// (w odwrocie: do punktu odwrotu). Świat przesuwa ciało rannego za ratownikiem (<see cref="SquadMember.DraggedBy"/>).
        /// </summary>
        private void AssignRescue(float now)
        {
            if (_rescuer >= 0)
            {
                var r = _members[_rescuer];
                var d = _members[_rescued];
                if (!r.Able || !d.Alive || !d.Downed) EndRescue(false);
            }
            if (_rescuer < 0)
            {
                foreach (var d in _members)
                {
                    if (!d.Alive || !d.Downed || d.Rescued || _rescueRolled[d.Index] || _alive.Count == 0) continue;
                    _rescueRolled[d.Index] = true;
                    float chance = ScorePlan(SquadPlan.Rescue, now);
                    _planScores[(int)SquadPlan.Rescue] = chance;
                    if ((float)_random.NextDouble() >= chance) continue;
                    SquadMember best = null;
                    float bestDistance = float.MaxValue;
                    foreach (var m in _alive)
                    {
                        float distance = Flat(m.Position - d.Position) + (m.IsLeader && _alive.Count > 1 ? 100f : 0f);
                        if (distance < bestDistance) { bestDistance = distance; best = m; }
                    }
                    if (best == null) continue;
                    _rescuer = best.Index;
                    _rescued = d.Index;
                    RescuesStarted++;
                    break;
                }
            }
            if (_rescuer < 0) return;

            var rescuer = _members[_rescuer];
            var downed = _members[_rescued];
            rescuer.ClearOrder();
            rescuer.Role = SquadRole.Rescuer;
            if (downed.DraggedBy != rescuer.Index)
            {
                if (Flat(downed.Position - rescuer.Position) > Doctrine.RescueReach) { Order(rescuer, downed.Position, run: true); return; }
                downed.DraggedBy = rescuer.Index;
                rescuer.Dragging = downed.Index;
                _safePoint = SafePoint(downed.Position);
                Bark(rescuer, BarkKind.Dragging, now, force: true);
            }
            if (Flat(_safePoint - rescuer.Position) <= 1.2f) { EndRescue(true); return; }
            Order(rescuer, _safePoint, run: false);
        }

        private void EndRescue(bool done)
        {
            var r = _members[_rescuer];
            var d = _members[_rescued];
            r.Dragging = -1;
            d.DraggedBy = -1;
            if (done)
            {
                d.Rescued = true;
                RescuesCompleted++;
            }
            else _rescueRolled[d.Index] = false; // ktoś inny może jeszcze spróbować
            _rescuer = -1;
            _rescued = -1;
        }

        private Vector3 SafePoint(Vector3 from)
        {
            if (Plan == SquadPlan.Retreat) return _retreatPoint;
            if (!HasContact) return from;
            int index = SquadTactics.FallbackPoint(_cover, from, AssumedPosition, 12f, _probe, _coverSettings);
            return index >= 0 ? _cover[index].Position : from + FlatDir(from - AssumedPosition) * 6f;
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
            SquadPlan.Rescue => "ratunek",
            _ => "każdy sam",
        };

        public static string DisplayName(SquadRole role) => role switch
        {
            SquadRole.Mover => "idzie",
            SquadRole.Overwatch => "osłania",
            SquadRole.Suppressor => "tłumi",
            SquadRole.Flanker => "flankuje",
            SquadRole.Rescuer => "ratuje",
            SquadRole.Fleeing => "ucieka",
            SquadRole.Surrendered => "poddał się",
            SquadRole.Downed => "ranny",
            _ => "sam",
        };

        /// <summary>Linia do nakładki F3.</summary>
        public string Describe(float now)
        {
            var sb = new StringBuilder();
            sb.Append(DisplayName(Plan)).Append(", koordynacja ").Append(Coordination.ToString("0.00"));
            sb.Append(InChaos ? ", CHAOS" : _leader >= 0 ? $", dowódca #{_leader}" : ", bez dowódcy");
            sb.Append(", żywi ").Append(AliveCount).Append('/').Append(_members.Count).Append(", zdolni ").Append(_alive.Count);
            sb.Append(" | wiedza: ").Append(HasContact ? $"±{Uncertainty(now):0.0} m" : "brak");
            sb.Append(" | role: ");
            for (int i = 0; i < _members.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var m = _members[i];
                sb.Append('#').Append(i).Append(' ').Append(m.Alive ? DisplayName(m.Role) : "†");
                if (m.Alive && !m.Downed) sb.Append(" (").Append(m.Morale.Value.ToString("0.00")).Append(')');
            }
            return sb.ToString();
        }
    }
}
