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

        public SquadBrain Brain => _brain;
        public SquadDoctrine Doctrine => doctrine;
        public IReadOnlyList<EnemySoldier> Members => members;
        private string OverlayKey => $"Oddział: {(doctrine != null ? doctrine.DisplayName : name)}";

        public void Configure(SquadDoctrine squadDoctrine, List<EnemySoldier> soldiers, int leaderIndex, List<Vector3> patrolRoute, CoverSet covers)
        {
            doctrine = squadDoctrine;
            members = soldiers;
            leader = leaderIndex;
            route = patrolRoute;
            cover = covers;
        }

        private void Start()
        {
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
            EnemySoldier.WentDown += OnSoldierDown;
        }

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
                m.Alive = soldier != null && soldier.IsAlive;
                if (!m.Alive) continue;
                m.Position = soldier.IsDowned && soldier.Body.Hips != null ? soldier.Body.Hips.position : soldier.transform.position;
                m.Downed = soldier.IsDowned;
                m.Wounded = soldier.Body.Vitals.Severity;
            }
            _brain.Tick(now);
            DebugOverlay.SetLine(OverlayKey, _brain.Describe(now));
        }

        private void OnDestroy()
        {
            EnemySoldier.WentDown -= OnSoldierDown;
            DebugOverlay.RemoveLine(OverlayKey);
        }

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
