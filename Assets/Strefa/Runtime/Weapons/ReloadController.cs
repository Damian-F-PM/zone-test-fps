using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Przeładowanie pod R: wykonuje fazy z ReloadPlan. Ustawia cele wag kolby i lewej dłoni w WeaponHandler,
    /// prowadzi lewą dłoń między punktami (gniazdo magazynka, pod gniazdem, ładownica, zaczep zamka)
    /// i przenosi obiekt magazynka między bronią, dłonią i ładownicą. Pusty magazynek spada na ziemię.
    /// Ze źródłem magazynków (<see cref="Supply"/>, np. ekwipunek) każdy magazynek jest przedmiotem: R bierze
    /// najpełniejszy z ładownic, dłoń idzie do jego ładownicy, częściowy wraca do kieszeni, pusty spada jako przedmiot.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class ReloadController : MonoBehaviour, ILeftHandGoal
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform pouch;
        [SerializeField] private float droppedMagazineLifetime = 20f;

        private List<ReloadStep> _steps;
        private int _index = -1;
        private float _time;
        private Vector3 _magazineLocalPosition;
        private Quaternion _magazineLocalRotation;
        private Vector3 _magazineLocalScale;
        private bool _magazineRestCaptured;
        private int _carriedRounds;
        private IMagazine _old, _next;
        private string _status = "";

        public bool IsReloading => _index >= 0;
        /// <summary>Blokuje rozpoczęcie przeładowania (np. lewa dłoń sięga do kieszeni albo trzyma przedmiot).</summary>
        public bool InputBlocked { get; set; }
        public ReloadPhase? Phase => IsReloading ? _steps[_index].Phase : (ReloadPhase?)null;
        /// <summary>Źródło magazynków-przedmiotów; null = magazynki bez limitu.</summary>
        public IMagazineSupply Supply { get; set; }

        public void Configure(PlayerInputReader reader, WeaponHandler weaponHandler, Transform leftHandBone, Transform magazinePouch)
        {
            input = reader; handler = weaponHandler; leftHand = leftHandBone; pouch = magazinePouch;
        }

        private void Start()
        {
            if (handler != null) handler.LeftHandGoal = this;
            var rig = handler != null ? handler.Weapon : null;
            if (rig != null && rig.Definition != null) handler.Ammo.Configure(rig.Definition.MagazineCapacity);
            CaptureMagazineRest();
        }

        private void CaptureMagazineRest()
        {
            var mag = handler != null && handler.Weapon != null ? handler.Weapon.Magazine : null;
            if (mag == null || _magazineRestCaptured) return;
            _magazineLocalPosition = mag.localPosition;
            _magazineLocalRotation = mag.localRotation;
            _magazineLocalScale = mag.localScale;
            _magazineRestCaptured = true;
        }

        private void Update()
        {
            if (handler == null || handler.Weapon == null || handler.Weapon.Definition == null) return;
            var ammo = handler.Ammo;

            if (!IsReloading && !InputBlocked && input != null && input.ReloadPressedThisFrame && ammo.CanReload)
                TryBegin(ammo, handler.Weapon.Definition.ReloadTimeScale);

            if (IsReloading)
            {
                _time += Time.deltaTime;
                while (IsReloading && _time >= _steps[_index].Duration)
                {
                    _time -= _steps[_index].Duration;
                    Exit(_steps[_index].Phase);
                    _index++;
                    if (_index >= _steps.Count) { _index = -1; break; }
                    Enter(_steps[_index]);
                }
            }

            DebugOverlay.SetLine("Amunicja", ammo.ToString());
            DebugOverlay.SetLine("Przeładowanie", IsReloading ? $"{ReloadPlan.DisplayName(_steps[_index].Phase)} ({_index + 1}/{_steps.Count})" : (_status.Length > 0 ? _status : "—"));
        }

        private void TryBegin(WeaponAmmo ammo, float timeScale)
        {
            _next = null;
            if (Supply != null)
            {
                int current = ammo.MagazineInserted ? ammo.Magazine : -1;
                _next = Supply.PickReplacement(ammo.Capacity, current);
                if (_next == null) { _status = "brak pełniejszego magazynka pod ręką"; return; }
            }
            _status = "";
            Begin(ammo, timeScale);
        }

        private void Begin(WeaponAmmo ammo, float timeScale)
        {
            CaptureMagazineRest();
            _old = ammo.InsertedMagazine;
            _steps = ReloadPlan.Build(ammo.MagazineInserted && ammo.Magazine > 0, ammo.Chambered, timeScale);
            _index = 0;
            _time = 0f;
            Enter(_steps[0]);
        }

        private void Enter(ReloadStep step)
        {
            handler.SetAnchorTargets(step.Shoulder, step.LeftHand);
            var mag = handler.Weapon.Magazine;
            switch (step.Phase)
            {
                case ReloadPhase.Unshoulder when step.To == ReloadPoint.Pouch:
                    // Z pustego: magazynek wypada od razu, dłoń idzie do ładownicy.
                    bool hadMagazine = handler.Ammo.MagazineInserted;
                    handler.Ammo.RemoveMagazine();
                    if (hadMagazine) Drop(_old, mag);
                    if (mag != null) mag.gameObject.SetActive(false);
                    break;
                case ReloadPhase.PullMagazine:
                    _carriedRounds = handler.Ammo.RemoveMagazine();
                    AttachToHand(mag);
                    break;
                case ReloadPhase.TakeFromPouch:
                    if (_next != null) Supply.Take(_next);
                    if (mag != null) { mag.gameObject.SetActive(true); AttachToHand(mag); }
                    break;
            }
        }

        private void Exit(ReloadPhase phase)
        {
            var mag = handler.Weapon.Magazine;
            switch (phase)
            {
                case ReloadPhase.ToPouch:
                    if (mag != null) mag.gameObject.SetActive(false); // stary magazynek w ładownicy
                    break;
                case ReloadPhase.SwapInPouch:
                    // Nowy wychodzi z ładownicy, stary wchodzi na jego miejsce (albo do innej kieszeni; bez miejsca spada).
                    if (_next != null) Supply.Take(_next);
                    if (_old != null && Supply != null && !Supply.Store(_old)) Drop(_old, mag);
                    if (mag != null) mag.gameObject.SetActive(true); // nowy z ładownicy
                    break;
                case ReloadPhase.Insert:
                    AttachToWeapon(mag);
                    if (_next != null) handler.Ammo.InsertMagazine(_next);
                    else handler.Ammo.InsertMagazine(handler.Ammo.Capacity);
                    _old = _next = null;
                    break;
                case ReloadPhase.BoltRelease:
                    handler.Ammo.ReleaseBolt();
                    break;
            }
        }

        /// <summary>Magazynek w dłoni tak, jak trzyma go chwyt MagazineGrip (nadgarstek = punkt chwytu).</summary>
        private void AttachToHand(Transform mag)
        {
            var grip = handler.Weapon.MagazineGrip;
            if (mag == null || leftHand == null || grip == null) return;
            Quaternion inv = Quaternion.Inverse(grip.localRotation);
            mag.SetParent(leftHand, false);
            mag.localRotation = inv * _magazineLocalRotation;
            mag.localPosition = inv * (_magazineLocalPosition - grip.localPosition);
            mag.localScale = _magazineLocalScale;
        }

        private void AttachToWeapon(Transform mag)
        {
            if (mag == null) return;
            mag.SetParent(handler.Weapon.transform, false);
            mag.localPosition = _magazineLocalPosition;
            mag.localRotation = _magazineLocalRotation;
            mag.localScale = _magazineLocalScale;
            mag.gameObject.SetActive(true);
        }

        private void Drop(IMagazine item, Transform mag)
        {
            var velocity = handler.transform.forward * 0.3f + Vector3.down * 0.5f;
            if (item != null && Supply != null) { Supply.Drop(item, mag, velocity); return; }
            DropMagazineCopy(mag, velocity);
        }

        private void DropMagazineCopy(Transform mag, Vector3 velocity)
        {
            if (mag == null) return;
            var copy = Instantiate(mag.gameObject, mag.position, mag.rotation);
            copy.SetActive(true);
            copy.name = "DroppedMagazine";
            copy.transform.localScale = mag.lossyScale;
            copy.AddComponent<BoxCollider>();
            var body = copy.AddComponent<Rigidbody>();
            body.mass = 0.4f;
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 3f;
            Destroy(copy, droppedMagazineLifetime);
        }

        /// <summary>Cel lewej dłoni w bieżącej fazie (wywołuje solver po ustawieniu broni).</summary>
        public bool TryGetLeftHandGoal(out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (!IsReloading) return false;
            var step = _steps[_index];
            if (!Resolve(step.From, out var pa, out var ra) || !Resolve(step.To, out var pb, out var rb)) return false;
            float t = step.Duration > 0f ? Mathf.SmoothStep(0f, 1f, _time / step.Duration) : 1f;
            position = Vector3.Lerp(pa, pb, t);
            rotation = Quaternion.Slerp(ra, rb, t);
            return true;
        }

        private bool Resolve(ReloadPoint point, out Vector3 position, out Quaternion rotation)
        {
            if (point == ReloadPoint.Pouch && Supply != null && Supply.TryGetPouchPose(out position, out rotation)) return true;
            var rig = handler.Weapon;
            var t = point switch
            {
                ReloadPoint.MagazineGrip => rig.MagazineGrip,
                ReloadPoint.MagazineOut => rig.MagazineOut,
                ReloadPoint.BoltCatch => rig.BoltCatch,
                ReloadPoint.Pouch => pouch,
                _ => null,
            };
            position = t != null ? t.position : default;
            rotation = t != null ? t.rotation : Quaternion.identity;
            return t != null;
        }
    }
}
