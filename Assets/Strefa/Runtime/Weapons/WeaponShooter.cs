using Strefa.Debugging;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Strzał LPM: promień z wylotu lufy (lufa przystrzelana na WeaponDefinition.ZeroDistance), ślad trafienia,
    /// zapis trafienia w tarczy, odrzut i błysk. Działa po FirstPersonBodySolver, więc lufa jest już na miejscu.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class WeaponShooter : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField] private int maxImpactMarks = 64;
        [SerializeField] private float impactMarkSize = 0.02f;
        [SerializeField] private float flashDuration = 0.04f;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private GameObject[] _marks;
        private int _nextMark;
        private float _nextShotTime;
        private Light _flash;
        private float _flashUntil;
        private bool _pendingShot;
        private MaterialPropertyBlock _markBlock;

        private readonly ShotEvent _shot = new ShotEvent();

        public int ShotsFired { get; private set; }
        public WeaponHandler Handler => handler;

        /// <summary>Przed odpaleniem naboju z komory. Słuchacz może zablokować strzał (np. niewypał).</summary>
        public event System.Action<ShotEvent> BeforeFire;
        /// <summary>Po strzale, przed dosłaniem kolejnego naboju. Słuchacz może zablokować dosłanie (np. łuska w oknie).</summary>
        public event System.Action<ShotEvent> Fired;
        /// <summary>LPM przy pustej komorze.</summary>
        public event System.Action Dry;

        /// <summary>Bieżące zacięcie (blokuje strzał). Usuwanie zacięć: przyszły etap; na razie ClearMalfunction().</summary>
        public MalfunctionType ActiveMalfunction { get; private set; }
        public MalfunctionCause ActiveMalfunctionCause { get; private set; }

        public void ClearMalfunction()
        {
            ActiveMalfunction = MalfunctionType.None;
            ActiveMalfunctionCause = MalfunctionCause.None;
        }

        public void Configure(PlayerInputReader reader, WeaponHandler weaponHandler)
        {
            input = reader; handler = weaponHandler;
        }

        private void Update()
        {
            if (input != null && input.FirePressedThisFrame) _pendingShot = true;
        }

        private void LateUpdate()
        {
            if (_flash != null && _flash.enabled && Time.time >= _flashUntil) _flash.enabled = false;
            if (!_pendingShot) return;
            _pendingShot = false;

            var rig = handler != null ? handler.Weapon : null;
            if (rig == null || rig.Definition == null || rig.Muzzle == null) return;
            if (!handler.CanFire) { DebugOverlay.SetLine("Strzał", "zablokowany (broń nie jest przed siebie)"); return; }
            var modular = rig.GetComponent<ModularWeapon>();
            if (modular != null && !modular.IsComplete)
            {
                DebugOverlay.SetLine("Strzał", $"broń niekompletna (brak: {string.Join(", ", modular.Assembly.MissingRequired())})");
                return;
            }
            if (Time.time < _nextShotTime) return;
            _nextShotTime = Time.time + rig.Definition.FireInterval;
            var ammo = handler.Ammo;

            if (ActiveMalfunction != MalfunctionType.None)
            {
                DebugOverlay.SetLine("Strzał", $"zacięcie: {MalfunctionCatalog.DisplayName(ActiveMalfunction)}");
                return;
            }
            if (!ammo.Chambered)
            {
                Dry?.Invoke();
                DebugOverlay.SetLine("Strzał", "klik: pusta komora, przeładuj (R)");
                return;
            }

            _shot.ShotNumber = ShotsFired + 1;
            _shot.Ammo = ammo;
            _shot.Reset(MalfunctionStage.BeforeFire);
            BeforeFire?.Invoke(_shot);
            if (_shot.Blocked) { SetMalfunction(_shot); return; }

            ammo.FireChambered();
            Fire(rig);

            _shot.Reset(MalfunctionStage.AfterFire);
            Fired?.Invoke(_shot);
            if (_shot.Blocked) SetMalfunction(_shot);
            else ammo.Feed();
        }

        private void SetMalfunction(ShotEvent shot)
        {
            ActiveMalfunction = shot.Malfunction;
            ActiveMalfunctionCause = shot.Cause;
            DebugOverlay.SetLine("Strzał", $"zacięcie: {MalfunctionCatalog.DisplayName(shot.Malfunction)} ({MalfunctionCatalog.DisplayName(shot.Cause)})");
        }

        private void Fire(WeaponRig rig)
        {
            var def = rig.Definition;
            ShotsFired++;

            Vector3 origin = rig.Muzzle.position;
            Transform sight = rig.SightEye != null ? rig.SightEye : rig.Muzzle;
            Vector3 dir = AdsMath.ZeroedShotDirection(origin, sight.position, sight.forward, def.ZeroDistance);

            if (TryHit(origin, dir, def.MaxRange, out var hit))
            {
                PlaceMark(hit.point, hit.normal);
                var target = hit.collider.GetComponentInParent<RangeTarget>();
                if (target != null && target.Accepts(hit.collider)) target.RegisterHit(hit.point);
                Debug.DrawLine(origin, hit.point, Color.yellow, 1f);
                DebugOverlay.SetLine("Strzał", $"#{ShotsFired}: {hit.collider.name}, {hit.distance:0.0} m");
            }
            else
            {
                Debug.DrawRay(origin, dir * def.MaxRange, Color.gray, 1f);
                DebugOverlay.SetLine("Strzał", $"#{ShotsFired}: pudło");
            }

            handler.AddRecoil();
            Flash(rig.Muzzle);
        }

        /// <summary>Najbliższe trafienie, z pominięciem własnych colliderów gracza.</summary>
        private bool TryHit(Vector3 origin, Vector3 dir, float range, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(origin, dir, _hits, range, hitMask, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider.transform.IsChildOf(transform)) continue;
                if (_hits[i].distance < bestDistance) { bestDistance = _hits[i].distance; best = _hits[i]; }
            }
            return bestDistance < float.MaxValue;
        }

        private void PlaceMark(Vector3 point, Vector3 normal)
        {
            if (_marks == null) _marks = new GameObject[Mathf.Max(1, maxImpactMarks)];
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
                mark.transform.localScale = Vector3.one * impactMarkSize;
                _marks[_nextMark] = mark;
            }
            mark.transform.SetPositionAndRotation(point + normal * 0.002f, Quaternion.LookRotation(-normal));
            _nextMark = (_nextMark + 1) % _marks.Length;
        }

        private void Flash(Transform muzzle)
        {
            if (_flash == null)
            {
                var go = new GameObject("MuzzleFlash");
                _flash = go.AddComponent<Light>();
                _flash.type = LightType.Point;
                _flash.range = 4f;
                _flash.intensity = 3f;
                _flash.color = new Color(1f, 0.8f, 0.45f);
                _flash.shadows = LightShadows.None;
            }
            _flash.transform.SetParent(muzzle, false);
            _flash.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            _flash.enabled = true;
            _flashUntil = Time.time + flashDuration;
        }
    }
}
