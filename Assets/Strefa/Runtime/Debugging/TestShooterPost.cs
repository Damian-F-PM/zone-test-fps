using Strefa.Enemies;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Stanowisko strzelca testowego (placeholder przeciwnika): gdy widzi gracza (barki albo środek postaci), strzela co
    /// <see cref="Interval"/> s. Czy kula trafia, rozstrzyga dyrektor walki (<see cref="CombatDirector"/>: pierwszy strzał po
    /// wypatrzeniu chybia, oddech po trafieniu, celność rośnie z czasem odsłonięcia, żetony ataku); o miejscu i skutku trafienia
    /// decyduje <see cref="PlayerHitModel"/> w <see cref="PlayerHitReceiver"/>. Błysk i ślady: <see cref="MuzzleFlash"/>,
    /// <see cref="ImpactMarks"/> (wspólne z żołnierzem). Bez dźwięków.
    /// </summary>
    public sealed class TestShooterPost : MonoBehaviour
    {
        [Tooltip("Wylot lufy (pozycja i kierunek patrzenia na start). Puste: ten obiekt.")]
        public Transform Muzzle;
        [Tooltip("Odstęp między strzałami (s).")]
        [Min(0.2f)] public float Interval = 2.5f;
        [Tooltip("Czas od wypatrzenia gracza do pierwszego strzału (s).")]
        [Min(0f)] public float AimDelay = 0.8f;
        [Min(1f)] public float Range = 30f;
        [Tooltip("Kaliber (tag amunicji); energia kuli z AmmoRecoilTable (7,62×39 ok. 2000 J).")]
        public string Caliber = "Ammo.762x39";
        [Tooltip("Rozrzut chybionego strzału wokół gracza (m).")]
        public float MissSpread = 0.8f;
        public LayerMask Mask = ~0;
        public int MaxMarks = 24;

        private PlayerHitReceiver _player;
        private CharacterController _body;
        private float _seen, _nextShot;
        private int _id;
        private readonly MuzzleFlash _flash = new MuzzleFlash();
        private ImpactMarks _marks;

        private Vector3 Origin => (Muzzle != null ? Muzzle : transform).position;

        private void Update()
        {
            _flash.Tick(Time.time);
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerHitReceiver>();
                _body = _player != null ? _player.GetComponent<CharacterController>() : null;
                if (_player == null) return;
            }
            if (_id == 0) _id = CombatDirector.Shared.Register();
            if (!TryAim(out var aim))
            {
                if (_seen > 0f) CombatDirector.Shared.Release(_id);
                _seen = 0f;
                return;
            }
            if (_seen <= 0f) CombatDirector.Shared.Spotted(_id);
            CombatDirector.Shared.NoteSeen(Time.time);
            _seen += Time.deltaTime;
            if (_seen < AimDelay || Time.time < _nextShot) return;
            _nextShot = Time.time + Interval;
            Fire(aim);
        }

        /// <summary>Punkt na graczu w zasięgu i bez przeszkody na linii: barki, a gdy zasłonięte, środek postaci.</summary>
        private bool TryAim(out Vector3 aim)
        {
            Vector3 origin = Origin;
            Vector3 center = _body != null ? _body.bounds.center : _player.transform.position + Vector3.up * 0.9f;
            float top = _body != null ? _body.bounds.max.y - 0.25f : center.y + 0.6f;
            aim = new Vector3(center.x, top, center.z);
            if ((aim - origin).sqrMagnitude > Range * Range) return false;
            if (Visible(origin, aim)) return true;
            aim = center;
            return Visible(origin, aim);
        }

        private bool Visible(Vector3 from, Vector3 to)
        {
            if (!Physics.Linecast(from, to, out var hit, Mask, QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.transform.IsChildOf(_player.transform);
        }

        private void Fire(Vector3 aim)
        {
            Vector3 origin = Origin;
            _flash.Fire(Muzzle != null ? Muzzle : transform, Time.time);
            var director = CombatDirector.Shared;
            var decision = director.Decide(_id, Time.time, Vector3.Distance(origin, aim));
            if (decision.IsHit)
            {
                Vector3 dir = (aim - origin).normalized;
                Debug.DrawLine(origin, aim, Color.red, 1f);
                _player.ReceiveBullet(new BulletHit(aim, dir, null, null, Caliber));
                director.ReportHit(Time.time);
                DebugOverlay.SetLine("Strzelec", "trafienie");
                return;
            }
            // Pudło: obok gracza, ślad tam, gdzie kula trafi (ściana, osłona, podłoga).
            Vector3 miss = NearMiss.Point(aim, Random.insideUnitSphere * MissSpread, 0.35f);
            Vector3 missDir = (miss - origin).normalized;
            if (Physics.Raycast(origin, missDir, out var hit, Range * 2f, Mask, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(_player.transform))
            {
                (_marks ??= new ImpactMarks(MaxMarks, 0.05f)).Place(hit.point, hit.normal);
                Debug.DrawLine(origin, hit.point, Color.yellow, 1f);
            }
            DebugOverlay.SetLine("Strzelec", CombatDirector.DisplayName(decision.Outcome));
        }

        private void OnDisable()
        {
            if (_id != 0) CombatDirector.Shared.Release(_id);
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Strzelec");
    }
}
