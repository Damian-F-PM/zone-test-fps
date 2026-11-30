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

        public int ShotsFired { get; private set; }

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
            if (Time.time < _nextShotTime) return;
            if (!handler.Ammo.TryFire())
            {
                _nextShotTime = Time.time + rig.Definition.FireInterval;
                DebugOverlay.SetLine("Strzał", "klik: pusta komora, przeładuj (R)");
                return;
            }
            Fire(rig);
        }

        private void Fire(WeaponRig rig)
        {
            var def = rig.Definition;
            _nextShotTime = Time.time + def.FireInterval;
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
