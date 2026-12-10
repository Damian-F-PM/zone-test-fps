using System.Collections.Generic;
using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Oddział w scenie: spina mózg oddziału (<see cref="SquadBrain"/>) z żołnierzami (<see cref="EnemySoldier"/>), trasą patrolu
    /// i osłonami. Myśli kilka razy na sekundę (doktryna), żołnierze sami wpisują raport do swoich <see cref="SquadMember"/>
    /// i czytają z nich rolę i rozkazy. Okrzyki: napisy nad mówiącym (IMGUI, bez dźwięku). Linia F3 „Oddział: …”.
    /// Etap 5: ranni na ziemi i ciężkość ran do morale, ciało ciągniętego rannego idzie za ratownikiem, padnięcie wrogiego
    /// żołnierza w pobliżu (<see cref="EnemySoldier.WentDown"/>) dodaje otuchy.
    /// Etap 6: oddział zarządzany przez <see cref="SquadDirector"/> zwija się do żetonu poza bańką (<see cref="GoOffline"/>) i rozwija
    /// przy wejściu w bańkę (<see cref="GoOnline"/>) ze stanem z żetonu; nieobecni (zabici, uciekli poza bańką) nie liczą się w mózgu.
    /// </summary>
    public sealed class EnemySquad : MonoBehaviour
    {
        [SerializeField] private SquadDoctrine doctrine;
        [SerializeField] private List<EnemySoldier> members = new List<EnemySoldier>();
        [Tooltip("Indeks dowódcy w liście członków.")]
        [SerializeField] private int leader;
        [Tooltip("Trasa patrolu (pozycje świata).")]
        [SerializeField] private List<Vector3> route = new List<Vector3>();
        [SerializeField] private CoverSet cover;
        [Tooltip("Jak długo widać napis okrzyku (s).")]
        public float BarkSeconds = 2.5f;
        public int BarkFontSize = 16;
        [Tooltip("Padnięcie wrogiego żołnierza bliżej niż tyle od oddziału (m) liczy się w morale.")]
        public float EnemyDownRadius = 60f;
        [Tooltip("Ciągnięty ranny: biodra tyle za ratownikiem (m).")]
        public float DragOffset = 0.9f;

        private SquadBrain _brain;
        private StaggeredTimer _timer;
        private GUIStyle _style, _shadow;
        private readonly CoverProbe _probe = new CoverProbe();

        private bool[] _absent = new bool[0];

        public SquadBrain Brain => _brain;
        public SquadDoctrine Doctrine => doctrine;
        public IReadOnlyList<EnemySoldier> Members => members;
        public int LeaderIndex => leader;
        public IReadOnlyList<Vector3> Route => route;
        public bool IsAbsent(int index) => index >= 0 && index < _absent.Length && _absent[index];
        private string OverlayKey => $"Oddział: {(doctrine != null ? doctrine.DisplayName : name)}";

        public void Configure(SquadDoctrine squadDoctrine, List<EnemySoldier> soldiers, int leaderIndex, List<Vector3> patrolRoute, CoverSet covers)
        {
            doctrine = squadDoctrine;
            members = soldiers;
            leader = leaderIndex;
            route = patrolRoute;
            cover = covers;
        }

        private void EnsureAbsent()
        {
            if (_absent.Length != members.Count) System.Array.Resize(ref _absent, members.Count);
        }

        private void Start()
        {
            EnsureAbsent();
            var profile = doctrine != null ? doctrine.Profile : null;
            _brain = new SquadBrain(doctrine, members.Count, leader, route, cover != null ? cover.Points : null, _probe,
                profile != null ? profile.Cover : null, GetEntityId().GetHashCode());
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] == null) { _brain.Members[i].Alive = false; continue; }
                _brain.Members[i].Position = members[i].transform.position;
                members[i].JoinSquad(_brain.Members[i], _brain.Doctrine);
            }
            float interval = 1f / Mathf.Max(0.5f, _brain.Doctrine.ThinkRate);
            _timer = new StaggeredTimer(interval, Time.time + interval * 0.5f);
            if (_pendingOffline != null) { ApplyToBrain(_pendingOffline); _pendingOffline = null; }
        }

        private void OnEnable() => EnemySoldier.WentDown += OnSoldierDown;

        private void OnDisable()
        {
            EnemySoldier.WentDown -= OnSoldierDown;
            DebugOverlay.RemoveLine(OverlayKey);
        }

        // ---------- poza bańką (etap 6) ----------

        private IReadOnlyList<TokenMember> _pendingOffline;

        /// <summary>Walka trwa: ktoś walczy albo kontakt świeższy niż <paramref name="disengageSeconds"/>.</summary>
        public bool InCombat(float now, float disengageSeconds)
        {
            if (_brain == null || !enabled) return false;
            bool fighting = false;
            for (int i = 0; i < members.Count; i++)
            {
                if (IsAbsent(i) || members[i] == null || !members[i].IsThreat) continue;
                var m = _brain.Members[i];
                if (m.InCombat || m.UnderFire) { fighting = true; break; }
            }
            return BubbleRules.InCombat(fighting, _brain.HasContact ? now - _brain.ContactTime : float.PositiveInfinity, disengageSeconds);
        }

        /// <summary>Środek żywych, obecnych żołnierzy w scenie (false: nikogo).</summary>
        public bool TryCenter(out Vector3 center)
        {
            center = Vector3.zero;
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                var s = members[i];
                if (IsAbsent(i) || s == null || !s.gameObject.activeInHierarchy || !s.IsThreat) continue;
                center += s.transform.position;
                n++;
            }
            if (n > 0) center /= n;
            return n > 0;
        }

        /// <summary>
        /// Zwija oddział do żetonu: zwraca stan członków; zdolni i uciekający znikają ze sceny, martwi, ranni na ziemi i poddani zostają
        /// (już poza oddziałem). Komponent przestaje myśleć.
        /// </summary>
        public List<OnlineMemberState> GoOffline()
        {
            EnsureAbsent();
            var states = new List<OnlineMemberState>();
            for (int i = 0; i < members.Count; i++)
            {
                var s = members[i];
                var state = new OnlineMemberState { Kind = OnlineMemberKind.Absent };
                if (s != null && !IsAbsent(i))
                {
                    state.Position = s.transform.position;
                    if (!s.IsAlive) state.Kind = OnlineMemberKind.Dead;
                    else if (s.IsDowned || s.IsPrisoner || s.IsBroken)
                    {
                        state.Kind = OnlineMemberKind.Left;
                        state.Reason = s.IsDowned ? GoneReason.LeftBehind : s.IsSurrendered || s.IsPrisoner ? GoneReason.Surrendered : GoneReason.Fled;
                        // Uciekający znika z mapy; ranny i poddany zostają, gdzie są.
                        if (state.Reason == GoneReason.Fled) s.gameObject.SetActive(false);
                    }
                    else
                    {
                        state.Kind = OnlineMemberKind.Able;
                        state.Wounded = s.Body.Vitals.Severity;
                        state.Ammo = s.AmmoFraction;
                        state.Morale = _brain != null ? _brain.Members[i].Morale.Value : (doctrine != null ? doctrine.Morale.Start : 0.7f);
                        state.Leader = _brain != null ? _brain.Leader == i : i == leader;
                        s.gameObject.SetActive(false);
                    }
                    if (state.Kind != OnlineMemberKind.Dead && state.Kind != OnlineMemberKind.Able) _absent[i] = true;
                }
                if (state.Kind == OnlineMemberKind.Able) _absent[i] = true;
                states.Add(state);
            }
            enabled = false;
            return states;
        }

        /// <summary>
        /// Rozwija oddział z żetonu: zdolni stają w <see cref="MemberSpawn.Position"/> (już na NavMeshu), z ranami, amunicją i morale;
        /// reszta jest nieobecna. Mózg (teraz albo w pierwszym <c>Start</c>) przejmuje dowódcę i koordynację z żetonu.
        /// </summary>
        public void GoOnline(SquadToken token, IReadOnlyList<MemberSpawn> spawns, Vector3 heading)
        {
            EnsureAbsent();
            for (int i = 0; i < _absent.Length; i++) _absent[i] = true;
            var look = heading.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(heading, Vector3.up) : Quaternion.identity;
            foreach (var spawn in spawns)
            {
                if (spawn.Index < 0 || spawn.Index >= members.Count || members[spawn.Index] == null) continue;
                var s = members[spawn.Index];
                _absent[spawn.Index] = false;
                if (!s.gameObject.activeSelf)
                {
                    s.transform.SetPositionAndRotation(spawn.Position, look);
                    s.gameObject.SetActive(true);
                }
                float before = s.Body.Vitals.Severity;
                if (spawn.Wounded > before + 0.1f) s.Body.InflictOfflineWounds(spawn.Wounded, token.Id * 7 + spawn.Index);
                s.SetAmmoFraction(spawn.Ammo);
            }
            _pendingOffline = token.Members;
            if (_brain != null) { ApplyToBrain(_pendingOffline); _pendingOffline = null; }
            enabled = true;
        }

        private void ApplyToBrain(IReadOnlyList<TokenMember> token)
        {
            int n = members.Count;
            var present = new bool[n];
            var morale = new float[n];
            var wounded = new float[n];
            int newLeader = -1;
            for (int i = 0; i < n && i < token.Count; i++)
            {
                present[i] = !IsAbsent(i) && token[i].Active;
                morale[i] = token[i].Morale;
                wounded[i] = members[i] != null ? members[i].Body.Vitals.Severity : 0f;
                if (present[i] && token[i].Leader) newLeader = i;
            }
            var t = doctrine != null ? doctrine.Coordination : _brain.Doctrine.Coordination;
            _brain.ApplyOffline(present, morale, wounded, newLeader, _coordinationFromToken >= 0f ? _coordinationFromToken : t, Time.time);
        }

        private float _coordinationFromToken = -1f;

        /// <summary>Koordynacja dowódcy z żetonu (doktryna × następcy) do przekazania mózgowi przy rozwinięciu.</summary>
        public void SetCoordination(float baseCoordination) => _coordinationFromToken = baseCoordination;

        private void OnSoldierDown(EnemySoldier soldier)
        {
            if (_brain == null || soldier == null || members.Contains(soldier)) return;
            if (!Factions.Hostile(_brain.Doctrine.Faction, soldier.Faction)) return;
            var center = _brain.Center();
            if (_brain.AbleCount > 0 && Vector3.Distance(center, soldier.transform.position) > EnemyDownRadius) return;
            _brain.NoteEnemyDown(Time.time);
        }

        /// <summary>Ciągnięty ranny idzie za ratownikiem (kinematycznie, co klatkę).</summary>
        private void LateUpdate()
        {
            if (_brain == null) return;
            for (int i = 0; i < members.Count; i++)
            {
                var m = _brain.Members[i];
                if (m.DraggedBy < 0 || members[i] == null || members[m.DraggedBy] == null || !members[i].IsDowned) continue;
                var rescuer = members[m.DraggedBy].transform;
                Vector3 back = -rescuer.forward;
                back.y = 0f;
                back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
                Vector3 hips = rescuer.position + back * DragOffset;
                var body = members[i].Body;
                body.DragTo(hips, rescuer.position);
                m.Position = body.Hips != null ? body.Hips.position : members[i].transform.position;
            }
        }

        private void Update()
        {
            if (_brain == null) return;
            float now = Time.time;
            if (!_timer.Due(now)) return;
            for (int i = 0; i < members.Count; i++)
            {
                var m = _brain.Members[i];
                var soldier = members[i];
                if (IsAbsent(i)) { m.Alive = false; continue; }
                m.Alive = soldier != null && soldier.IsAlive;
                if (!m.Alive) continue;
                m.Position = soldier.IsDowned && soldier.Body.Hips != null ? soldier.Body.Hips.position : soldier.transform.position;
                m.Downed = soldier.IsDowned;
                m.Wounded = soldier.Body.Vitals.Severity;
            }
            _brain.Tick(now);
            DebugOverlay.SetLine(OverlayKey, _brain.Describe(now));
        }

        private void OnDestroy() => DebugOverlay.RemoveLine(OverlayKey);

        private void OnGUI()
        {
            if (_brain == null || _brain.Barks.Count == 0) return;
            var camera = Camera.main;
            if (camera == null) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = BarkFontSize, fontStyle = FontStyle.Bold };
                _style.normal.textColor = new Color(1f, 0.95f, 0.75f);
                _shadow = new GUIStyle(_style);
                _shadow.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }
            float now = Time.time;
            foreach (var bark in _brain.Barks)
            {
                if (now - bark.Time > BarkSeconds || bark.Member < 0 || bark.Member >= members.Count || members[bark.Member] == null) continue;
                Vector3 screen = camera.WorldToScreenPoint(members[bark.Member].transform.position + Vector3.up * 2.15f);
                if (screen.z <= 0f) continue;
                var rect = new Rect(screen.x - 150f, Screen.height - screen.y - 14f, 300f, 28f);
                GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), bark.Text, _shadow);
                GUI.Label(rect, bark.Text, _style);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f);
            for (int i = 0; i < route.Count; i++)
            {
                Gizmos.DrawSphere(route[i] + Vector3.up * 0.1f, 0.2f);
                Gizmos.DrawLine(route[i] + Vector3.up * 0.1f, route[(i + 1) % route.Count] + Vector3.up * 0.1f);
            }
            if (_brain == null) return;
            foreach (var m in _brain.Members)
                if (m.Alive && m.HasMove) Gizmos.DrawLine(m.Position + Vector3.up * 0.2f, m.MoveTo + Vector3.up * 0.2f);
        }

        /// <summary>Promień osłony dla mózgu oddziału (pomija ciała przeciwników).</summary>
        private sealed class CoverProbe : ICoverProbe
        {
            private readonly RaycastHit[] _hits = new RaycastHit[16];

            public bool Blocked(Vector3 from, Vector3 to)
            {
                Vector3 d = to - from;
                float distance = d.magnitude;
                if (distance < 1e-3f) return false;
                int count = Physics.RaycastNonAlloc(from, d / distance, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (_hits[i].collider.GetComponentInParent<EnemyBody>() == null && _hits[i].collider.GetComponentInParent<CharacterController>() == null)
                        return true;
                return false;
            }
        }
    }
}
