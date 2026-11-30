using System.Collections;
using Strefa.Debugging;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Inventory
{
    public enum BackpackState { None, Moving, InHands, OnGround }

    /// <summary>
    /// Plecak pod B, z animacją. Zdejmowanie: broń przewieszona na prawe ramię (umowny pas dwupunktowy), dłonie do szelek, plecak przechodzi z pleców lewym bokiem
    /// do przodu. Do progu masy zostaje w ręce: lewa trzyma go za górę szelek na wysokości klatki, przed oczami (około 2/3 kadru).
    /// Wzrok jest wtedy przypięty do plecaka: mysz rozgląda się po nim, a pchnięcie w bok obraca go skokowo (lewy bok, przód, prawy bok).
    /// Kieszeń wybiera się spojrzeniem, potwierdza klawiszem interakcji (PocketInteraction); prawa ręka sięga do komór, chodzenie wolniej;
    /// powyżej progu postać kuca, kładzie go przed sobą i stoi w miejscu, przeglądając zawartość.
    /// B zakłada z powrotem (z rąk albo z ziemi); przy ciężkim plecaku także ruch. G odkłada plecak z rąk na ziemię.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public sealed class BackpackHandling : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Equipment equipment;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private ReloadController reload;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private LookController look;

        [Header("Masa")]
        [Tooltip("Do tej masy (kg, z zawartością) plecak zostaje w rękach; cięższy postać kładzie na ziemi.")]
        [SerializeField] private float heavyMass = 8f;
        [Tooltip("Mnożnik prędkości z plecakiem w rękach.")]
        [SerializeField] private float carrySpeedScale = 0.6f;

        [Header("Położenia (układ gracza)")]
        [SerializeField] private Vector3 backPosition = new Vector3(0f, 1.22f, -0.27f);
        [SerializeField] private Vector3 sidePosition = new Vector3(-0.40f, 1.12f, 0.05f);
        [Tooltip("Punkt chwytu (lewa dłoń na górze szelek) w układzie gracza: wysokość klatki, przed oczami.")]
        [SerializeField] private Vector3 gripPosition = new Vector3(-0.03f, 1.42f, 0.42f);
        [Tooltip("Obrót plecaka o jedną ścianę (stopnie) i czas obrotu (s).")]
        [SerializeField] private float faceStepDegrees = 90f;
        [SerializeField] private float faceTurnTime = 0.15f;
        [SerializeField] private Vector3 groundPosition = new Vector3(0f, 0.05f, 0.65f);
        [SerializeField] private Vector3 leftStrap = new Vector3(-0.11f, 1.42f, 0.10f);
        [SerializeField] private Vector3 rightStrap = new Vector3(0.11f, 1.42f, 0.10f);
        [Tooltip("Połowa szerokości plecaka (dłonie po bokach).")]
        [SerializeField] private float halfWidth = 0.18f;

        [Header("Czasy (s)")]
        [SerializeField] private float slingTime = 0.4f;
        [SerializeField] private float strapTime = 0.35f;
        [SerializeField] private float swingTime = 0.9f;
        [SerializeField] private float lowerTime = 0.6f;
        [Tooltip("Zasięg, z którego da się podnieść leżący plecak (m, w poziomie).")]
        [SerializeField] private float pickUpReach = 1.5f;

        private BackpackState _state;
        private WorldItem _world;
        private bool _handsOnPack;
        private bool _handsOnStraps;
        private bool _restoreStand;
        private string _status = "";
        private int _face;          // -1 lewy bok, 0 przód, +1 prawy bok (zwrócony do gracza)
        private float _faceYaw, _faceYawVelocity;

        public BackpackState State => _state;
        /// <summary>Plecak w rękach (lewa trzyma, prawa sięga do komór).</summary>
        public bool InHands => _state == BackpackState.InHands;
        public bool Busy => _state == BackpackState.Moving;
        /// <summary>Ściana plecaka w ręce zwrócona do gracza: -1 lewy bok, 0 przód, +1 prawy bok.</summary>
        public int Face => _face;

        public void SetLook(LookController lookController) => look = lookController;

        public void Configure(PlayerInputReader reader, Equipment playerEquipment, PocketInteraction pocketInteraction, ReloadController reloadController,
            WeaponHandler weaponHandler, PlayerMotor playerMotor)
        {
            input = reader; equipment = playerEquipment; pockets = pocketInteraction; reload = reloadController;
            handler = weaponHandler; motor = playerMotor;
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Plecak");

        /// <summary>Plecak cięższy niż próg trafia na ziemię zamiast do rąk.</summary>
        public static bool IsHeavy(float mass, float threshold) => mass > threshold;

        /// <summary>Pierwszy założony plecak.</summary>
        public ItemInstance WornBackpack()
        {
            if (equipment == null) return null;
            foreach (var item in equipment.Items)
                if (item.Definition is BackpackDefinition) return item;
            return null;
        }

        /// <summary>Najbliższy leżący plecak w zasięgu ręki.</summary>
        public WorldItem NearestBackpack()
        {
            WorldItem best = null;
            float bestDistance = pickUpReach;
            foreach (var w in WorldItem.All)
            {
                if (w.IsHeld || !(w.Item?.Definition is BackpackDefinition)) continue;
                var flat = w.transform.position - transform.position; flat.y = 0f;
                if (flat.magnitude > bestDistance) continue;
                bestDistance = flat.magnitude; best = w;
            }
            return best;
        }

        /// <summary>Cel dłoni trzymającej plecak (szelki przy zdejmowaniu, boki plecaka w rękach). False = dłoń wolna.</summary>
        public bool TryGetHoldPose(Hand hand, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (_handsOnStraps)
            {
                position = transform.TransformPoint(hand == Hand.Left ? leftStrap : rightStrap);
                rotation = transform.rotation * HandPoses.Palm(hand) * Quaternion.Euler(180f, 0f, 0f);
                return true;
            }
            if (!_handsOnPack || _world == null) return false;
            if (_state == BackpackState.InHands)
            {
                // W ręce: tylko lewa, za górę szelek (dłoń z góry); prawa zostaje wolna do komór.
                if (hand != Hand.Left) return false;
                var grip = _world.transform.TransformPoint(_world.LocalGrip);
                var pose = HandPoses.OnGround(grip, transform.forward, Hand.Left);
                position = pose.position; rotation = pose.rotation;
                return true;
            }
            var side = _world.Center + transform.rotation * new Vector3(hand == Hand.Left ? -halfWidth : halfWidth, 0f, 0f);
            position = side;
            rotation = transform.rotation * Quaternion.Euler(0f, 0f, hand == Hand.Left ? 90f : -90f);
            return true;
        }

        private void Update()
        {
            if (input == null || equipment == null) return;
            bool handsFree = pockets == null || (!pockets.Busy && pockets.Held == null);
            bool idle = _state != BackpackState.Moving && handsFree && (reload == null || !reload.IsReloading);

            if (idle)
            {
                if (input.BackpackPressedThisFrame)
                {
                    if (_state == BackpackState.InHands) StartCoroutine(PutOnFromHands());
                    else if (_state == BackpackState.OnGround && _world != null) StartCoroutine(PutOnFromGround(_world));
                    else if (WornBackpack() is ItemInstance worn) StartCoroutine(TakeOff(worn));
                    else if (NearestBackpack() is WorldItem lying) StartCoroutine(PutOnFromGround(lying));
                    else _status = "brak plecaka w zasięgu";
                }
                else if (_state == BackpackState.InHands && input.DropPressedThisFrame) StartCoroutine(PutDown());
                else if (_state == BackpackState.OnGround && input.Move.sqrMagnitude > 0.25f && _world != null) StartCoroutine(PutOnFromGround(_world));
            }
            else if (input.BackpackPressedThisFrame) _status = "ręce zajęte";

            if (_state == BackpackState.OnGround && _world == null) { EndGround(); StartCoroutine(SlingWeapon(false)); } // np. podniesiony klawiszem testowym
            if (_state == BackpackState.InHands && _world == null) { StopInspect(); End(BackpackState.None); }
            UpdateHeld();

            string where = _state switch
            {
                BackpackState.InHands => $"w ręce, {(_face < 0 ? "lewy bok" : _face > 0 ? "prawy bok" : "przód")} (mysz w bok: obrót, E: kieszeń, B: załóż, G: odłóż)",
                BackpackState.OnGround => "na ziemi, przeglądasz (B albo ruch: załóż)",
                BackpackState.Moving => "w ruchu",
                _ => WornBackpack() != null ? "na plecach (B: zdejmij)" : NearestBackpack() != null ? "leży obok (B: załóż)" : "brak",
            };
            float mass = _world != null ? equipment.MassOf(_world.Item) : equipment.MassOf(WornBackpack());
            DebugOverlay.SetLine("Plecak", $"{where}{(mass > 0f ? $", {mass:0.0} kg (próg {heavyMass:0.#})" : "")}{(_status.Length > 0 ? $" | {_status}" : "")}");
        }

        // --- Sekwencje ---

        private IEnumerator TakeOff(ItemInstance backpack)
        {
            Begin("zdejmuję plecak");
            yield return SlingWeapon(true);

            _handsOnStraps = true;
            yield return new WaitForSeconds(strapTime);

            if (!equipment.TakeOff(backpack)) { _handsOnStraps = false; yield return SlingWeapon(false); End(BackpackState.None); yield break; }
            _world = WorldItem.Spawn(backpack, transform.TransformPoint(backPosition), transform.rotation * Quaternion.Euler(0f, 180f, 0f), equipment.GreyboxMaterial);
            _world.SetHeld(transform);
            PlaceLocal(backPosition);
            _handsOnStraps = false;
            _handsOnPack = true;

            // Z pleców lewym bokiem do przodu.
            yield return Swing(backPosition, sidePosition, HoldCenter(), swingTime);

            if (IsHeavy(equipment.MassOf(backpack), heavyMass))
            {
                _restoreStand = motor != null && !motor.Crouched;
                if (motor != null) { motor.SetCrouched(true); motor.MovementLocked = true; }
                yield return Swing(HoldCenter(), Vector3.Lerp(HoldCenter(), groundPosition, 0.5f), groundPosition, lowerTime);
                _world.SetFree();
                _handsOnPack = false;
                _status = "plecak ciężki: leży przed tobą, spójrz na niego, cyfry otwierają komory";
                End(BackpackState.OnGround);
            }
            else
            {
                if (motor != null) motor.SpeedScale = carrySpeedScale;
                _status = "plecak w ręce: mysz w bok obraca, spójrz na kieszeń i E";
                _face = 0; _faceYaw = 0f; _faceYawVelocity = 0f;
                End(BackpackState.InHands);
            }
        }

        private IEnumerator PutOnFromHands()
        {
            Begin("zakładam plecak");
            StopInspect();
            if (!CanWear()) yield break;
            yield return Swing(HoldCenter(), sidePosition, backPosition, swingTime);
            Wear();
            yield return SlingWeapon(false);
            End(BackpackState.None);
        }

        private IEnumerator PutOnFromGround(WorldItem lying)
        {
            Begin("podnoszę plecak");
            _world = lying;
            if (!CanWear()) yield break;
            if (handler != null && handler.SlingWeight < 0.95f) yield return SlingWeapon(true);

            // Dłonie do plecaka na ziemi, potem w ręce i na plecy.
            _world.SetHeld(transform);
            Vector3 from = transform.InverseTransformPoint(_world.transform.position);
            _handsOnPack = true;
            yield return Swing(from, Vector3.Lerp(from, HoldCenter(), 0.5f) + Vector3.up * 0.1f, HoldCenter(), lowerTime);
            EndGround();
            yield return Swing(HoldCenter(), sidePosition, backPosition, swingTime);
            Wear();
            yield return SlingWeapon(false);
            End(BackpackState.None);
        }

        private IEnumerator PutDown()
        {
            Begin("odkładam plecak");
            StopInspect();
            yield return Swing(HoldCenter(), Vector3.Lerp(HoldCenter(), groundPosition, 0.5f), groundPosition, lowerTime);
            _world.SetFree();
            _handsOnPack = false;
            _world = null;
            if (motor != null) motor.SpeedScale = 1f;
            yield return SlingWeapon(false);
            End(BackpackState.None);
        }

        // --- Plecak w ręce ---

        /// <summary>Środek plecaka (układ gracza), gdy wisi przodem do gracza z chwytem w <see cref="gripPosition"/>.</summary>
        private Vector3 HoldCenter()
        {
            if (_world == null) return gripPosition + Vector3.down * 0.22f;
            var rot = Quaternion.Euler(0f, 180f, 0f);
            return gripPosition + rot * (_world.LocalBounds.center - _world.LocalGrip);
        }

        /// <summary>Co klatkę w ręce: krok obrotu z myszy, płynny obrót wokół pionu przez chwyt, cel wzroku na środek plecaka.</summary>
        private void UpdateHeld()
        {
            if (_state != BackpackState.InHands || _world == null) return;
            if (look != null)
            {
                if (!look.Inspecting) look.BeginInspect(_world.Center);
                int step = look.ConsumeInspectStep();
                if (step != 0)
                {
                    int next = Mathf.Clamp(_face + step, -1, 1);
                    if (next != _face) { _face = next; look.RecenterInspect(); }
                }
            }
            _faceYaw = Mathf.SmoothDamp(_faceYaw, _face * faceStepDegrees, ref _faceYawVelocity, faceTurnTime);
            // Korzeń przedmiotu ma przód (kieszenie) na +z: obrót 180° zwraca go do gracza; +90° pokazuje prawy bok plecaka.
            var rot = Quaternion.Euler(0f, 180f + _faceYaw, 0f);
            _world.transform.localRotation = rot;
            _world.transform.localPosition = gripPosition - rot * _world.LocalGrip;
            if (look != null) look.SetInspectTarget(_world.Center);
        }

        private void StopInspect()
        {
            if (look != null) look.EndInspect();
            _face = 0;
        }

        // --- Pomocnicze ---

        private void Begin(string status)
        {
            _status = status;
            _state = BackpackState.Moving;
            if (pockets != null) pockets.ExternalBusy = true;
        }

        private void End(BackpackState state)
        {
            _state = state;
            if (pockets != null) pockets.ExternalBusy = false;
            if (state == BackpackState.None) _status = "";
        }

        private bool CanWear()
        {
            if (equipment.CanWear(_world.Item, out var conflicts)) return true;
            _status = $"nie da się założyć: koliduje z {(conflicts.Count > 0 ? conflicts[0].Definition.DisplayName : "?")}";
            End(_world.IsHeld ? BackpackState.InHands : (_state == BackpackState.Moving && motor != null && motor.MovementLocked ? BackpackState.OnGround : BackpackState.None));
            return false;
        }

        private void Wear()
        {
            var item = _world.Release();
            _world = null;
            _handsOnPack = false;
            equipment.TryWear(item);
            if (motor != null) motor.SpeedScale = 1f;
        }

        /// <summary>Koniec przeglądania ciężkiego plecaka: postać może iść, wstaje, jeśli stała.</summary>
        private void EndGround()
        {
            if (motor != null)
            {
                motor.MovementLocked = false;
                if (_restoreStand) motor.SetCrouched(false);
            }
            _restoreStand = false;
            if (_state == BackpackState.OnGround) _state = BackpackState.None;
        }

        /// <summary>Broń na prawe ramię (obie ręce wolne) albo z powrotem w ręce.</summary>
        private IEnumerator SlingWeapon(bool slung)
        {
            if (handler == null) yield break;
            handler.SetSlingTarget(slung ? 1f : 0f);
            handler.SetRightHandTarget(slung ? 0f : 1f);
            handler.SetAnchorTargets(slung ? 0f : 1f, slung ? 0f : 1f);
            yield return new WaitForSeconds(slingTime);
        }

        private void PlaceLocal(Vector3 local)
        {
            if (_world == null) return;
            _world.transform.localPosition = local - _world.transform.localRotation * LocalCenter();
        }

        /// <summary>Środek bryły plecaka względem jego korzenia (żeby to środek szedł po torze, a nie spód).</summary>
        private Vector3 LocalCenter() => _world.transform.InverseTransformPoint(_world.Center);

        /// <summary>Środek plecaka po łuku (krzywa Béziera przez punkt pośredni), w układzie gracza.</summary>
        private IEnumerator Swing(Vector3 a, Vector3 mid, Vector3 b, float duration)
        {
            if (_world != null) _world.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                PlaceLocal(Bezier(a, mid, b, k));
                yield return null;
            }
            PlaceLocal(b);
        }

        public static Vector3 Bezier(Vector3 a, Vector3 mid, Vector3 b, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * mid + t * t * b;
        }
    }
}
