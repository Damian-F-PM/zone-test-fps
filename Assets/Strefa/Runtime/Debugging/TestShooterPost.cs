using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Stanowisko strzelca testowego (placeholder przeciwnika): gdy widzi gracza (barki albo środek postaci), strzela co
    /// <see cref="Interval"/> s. Pierwszy strzał po wypatrzeniu zawsze pudłuje (ostrzeżenie), kolejne trafiają z szansą
    /// <see cref="HitChance"/>; o miejscu i skutku trafienia decyduje <see cref="PlayerHitModel"/> w <see cref="PlayerHitReceiver"/>.
    /// Błysk wylotu i ślady na ścianach jak w <c>WeaponShooter</c> (kopia, bo tamten trzyma je prywatnie). Bez dźwięków.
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
        [Tooltip("Szansa trafienia po pierwszym (zawsze chybionym) strzale.")]
        [Range(0f, 1f)] public float HitChance = 0.6f;
        [Tooltip("Energia kuli u wylotu (J); 7,62×39 ok. 2000 J. Po scaleniu z gałęzią przeciwników: z kalibru (AmmoRecoilTable.TryMuzzleEnergy).")]
        [Min(0f)] public float MuzzleEnergy = 2000f;
        [Tooltip("Rozrzut chybionego strzału wokół gracza (m).")]
        public float MissSpread = 0.8f;
        public LayerMask Mask = ~0;
        public int MaxMarks = 24;

        private PlayerHitReceiver _player;
        private CharacterController _body;
        private float _seen, _nextShot;
        private bool _warned;
        private Light _flash;
        private float _flashUntil;
        private GameObject[] _marks;
        private int _nextMark;
        private MaterialPropertyBlock _markBlock;

        private Vector3 Origin => (Muzzle != null ? Muzzle : transform).position;

        private void Update()
        {
            if (_flash != null && _flash.enabled && Time.time >= _flashUntil) _flash.enabled = false;
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerHitReceiver>();
                _body = _player != null ? _player.GetComponent<CharacterController>() : null;
                if (_player == null) return;
            }
            if (!TryAim(out var aim)) { _seen = 0f; _warned = false; return; }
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
            Flash();
            bool hits = _warned && Random.value < HitChance;
            _warned = true;
            if (hits)
            {
                Vector3 dir = (aim - origin).normalized;
                Debug.DrawLine(origin, aim, Color.red, 1f);
                _player.TakeBullet(dir, MuzzleEnergy);
                DebugOverlay.SetLine("Strzelec", "trafienie");
                return;
            }
            // Pudło: obok gracza, ślad tam, gdzie kula trafi (ściana, osłona, podłoga).
            Vector3 miss = aim + Random.insideUnitSphere * MissSpread;
            Vector3 missDir = (miss - origin).normalized;
            if (Vector3.Distance(miss, aim) < 0.35f) missDir = (aim + Vector3.up * 0.5f - origin).normalized;
            if (Physics.Raycast(origin, missDir, out var hit, Range * 2f, Mask, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(_player.transform))
            {
                PlaceMark(hit.point, hit.normal);
                Debug.DrawLine(origin, hit.point, Color.yellow, 1f);
            }
            DebugOverlay.SetLine("Strzelec", "pudło");
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Strzelec");

        private void Flash()
        {
            if (_flash == null)
            {
                var go = new GameObject("MuzzleFlash");
                go.transform.SetParent(Muzzle != null ? Muzzle : transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                _flash = go.AddComponent<Light>();
                _flash.type = LightType.Point;
                _flash.range = 4f;
                _flash.intensity = 3f;
                _flash.color = new Color(1f, 0.8f, 0.45f);
                _flash.shadows = LightShadows.None;
            }
            _flash.enabled = true;
            _flashUntil = Time.time + 0.05f;
        }

        private void PlaceMark(Vector3 point, Vector3 normal)
        {
            _marks ??= new GameObject[Mathf.Max(1, MaxMarks)];
            var mark = _marks[_nextMark];
            if (mark == null)
            {
                mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mark.name = "ImpactMark";
                Destroy(mark.GetComponent<Collider>());
                var r = mark.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _markBlock ??= new MaterialPropertyBlock();
                _markBlock.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
                _markBlock.SetColor("_Color", new Color(0.05f, 0.05f, 0.05f));
                r.SetPropertyBlock(_markBlock);
                mark.transform.localScale = Vector3.one * 0.05f;
                _marks[_nextMark] = mark;
            }
            mark.transform.SetPositionAndRotation(point + normal * 0.002f, Quaternion.LookRotation(-normal));
            _nextMark = (_nextMark + 1) % _marks.Length;
        }
    }
}
