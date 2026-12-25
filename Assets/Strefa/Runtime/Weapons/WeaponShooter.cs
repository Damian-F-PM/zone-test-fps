using Strefa.Debugging;
using Strefa.Player;
using Strefa.World;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Strzał LPM według trybu ognia (X przełącza: pojedynczy, seria, ciągły; tryby i szybkostrzelność z konfiguracji broni): promień z wylotu lufy (lufa przystrzelana na WeaponDefinition.ZeroDistance), ślad trafienia,
    /// zapis trafienia w tarczy, trafienie przeciwnika (<see cref="IBulletReceiver"/>), odrzut i błysk. Działa po FirstPersonBodySolver, więc lufa jest już na miejscu.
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
        [Tooltip("Strzał słychać do tylu metrów (NoiseBus; słyszą go przeciwnicy).")]
        [SerializeField] private float shotNoiseRadius = 60f;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private GameObject[] _marks;
        private int _nextMark;
        private float _nextShotTime;
        private Light _flash;
        private float _flashUntil;
        private readonly TriggerLogic _trigger = new TriggerLogic();
        private bool _pressed, _held, _switchMode;
        private MaterialPropertyBlock _markBlock;

        private readonly WeaponShotAudio _audio = new WeaponShotAudio();
        private readonly ShotEvent _shot = new ShotEvent();

        /// <summary>Źródło hałasu strzału gracza w <see cref="NoiseBus"/>.</summary>
        public const string ShotNoiseSource = "strzał";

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
            if (input == null) return;
            if (input.FirePressedThisFrame) _pressed = true;
            _held = input.FireHeld;
            if (input.FireModePressedThisFrame) _switchMode = true;
        }

        /// <summary>Spust bieżącej broni (do testów i HUD).</summary>
        public TriggerLogic Trigger => _trigger;

        private void LateUpdate()
        {
            if (_flash != null && _flash.enabled && Time.time >= _flashUntil) _flash.enabled = false;
            bool pressed = _pressed, held = _held, switchMode = _switchMode;
            _pressed = false; _switchMode = false;

            var rig = handler != null ? handler.Weapon : null;
            if (rig == null || rig.Definition == null || rig.Muzzle == null) { _trigger.Interrupt(); return; }
            var selector = rig.Selector;
            if (switchMode)
            {
                if (selector.Cycle()) _trigger.Interrupt();
                DebugOverlay.SetLine("Tryb ognia", selector.CanSwitch ? selector.CurrentName : $"{selector.CurrentName} (broń ma jeden tryb)");
            }
            _trigger.Tick(selector.Current, selector.BurstLength, pressed, held);
            if (!_trigger.Wants) return;

            if (!handler.CanFire) { _trigger.Interrupt(); DebugOverlay.SetLine("Strzał", "zablokowany (broń nie jest przed siebie)"); return; }
            var modular = rig.GetComponent<ModularWeapon>();
            if (modular != null && !modular.IsComplete)
            {
                _trigger.Interrupt();
                DebugOverlay.SetLine("Strzał", $"broń niekompletna (brak: {string.Join(", ", modular.Assembly.MissingRequired())})");
                return;
            }
            if (Time.time < _nextShotTime) return;
            _nextShotTime = Time.time + rig.EffectiveFireInterval;
            var ammo = handler.Ammo;

            if (ActiveMalfunction != MalfunctionType.None)
            {
                _trigger.Interrupt();
                DebugOverlay.SetLine("Strzał", $"zacięcie: {MalfunctionCatalog.DisplayName(ActiveMalfunction)}");
                return;
            }
            if (!ammo.Chambered)
            {
                _trigger.Interrupt();
                Dry?.Invoke();
                DebugOverlay.SetLine("Strzał", "klik: pusta komora, przeładuj (R)");
                return;
            }
            _trigger.OnShot();

            _shot.ShotNumber = ShotsFired + 1;
            _shot.Ammo = ammo;
            _shot.Reset(MalfunctionStage.BeforeFire);
            BeforeFire?.Invoke(_shot);
            if (_shot.Blocked) { _trigger.Interrupt(); SetMalfunction(_shot); return; }

            ammo.FireChambered();
            Fire(rig);

            _shot.Reset(MalfunctionStage.AfterFire);
            Fired?.Invoke(_shot);
            if (_shot.Blocked) { _trigger.Interrupt(); SetMalfunction(_shot); }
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
                // Przeciwnik (i w przyszłości każdy inny cel z ranami): trafienie z kalibrem broni.
                var receiver = hit.collider.GetComponentInParent<IBulletReceiver>();
                receiver?.ReceiveBullet(new BulletHit(hit.point, dir.normalized, hit.collider, hit.rigidbody, rig.Caliber));
                Debug.DrawLine(origin, hit.point, Color.yellow, 1f);
                DebugOverlay.SetLine("Strzał", $"#{ShotsFired}: {hit.collider.name}, {hit.distance:0.0} m");
                Strefa.World.ShotTraces.Emit(origin, hit.point, ShotNoiseSource);
            }
            else
            {
                Strefa.World.ShotTraces.Emit(origin, origin + dir.normalized * def.MaxRange, ShotNoiseSource);
                Debug.DrawRay(origin, dir * def.MaxRange, Color.gray, 1f);
                DebugOverlay.SetLine("Strzał", $"#{ShotsFired}: pudło");
            }

            float momentum = handler.ShotMomentum;
            handler.AddRecoil(momentum);
            _audio.Play(gameObject, rig, momentum, ShotsFired);
            Flash(rig.Muzzle);
            NoiseBus.Emit(origin, shotNoiseRadius, ShotNoiseSource);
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
