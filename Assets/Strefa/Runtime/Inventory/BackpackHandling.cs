using System.Collections;
using Strefa.Debugging;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Inventory
{
    public enum BackpackState { None, Moving, InHands, OnGround }
    /// <summary>Z której strony postać ogląda ciężki plecak na ziemi.</summary>
    public enum GroundView { Front, Left, Right, Top }
    /// <summary>Symbol przy oglądanym plecaku, wybierany spojrzeniem i klawiszem interakcji.</summary>
    public enum ViewControl { TurnLeft, TurnRight, Up, Down, LayOnBack, StandUp }

    /// <summary>
    /// Plecak pod B, z animacją. Zdejmowanie: broń przewieszona na prawe ramię (umowny pas dwupunktowy), dłonie do szelek, plecak przechodzi z pleców lewym bokiem
    /// do przodu. Do progu masy zostaje w ręce: lewa trzyma go za górę szelek na wysokości klatki, przed oczami (około 2/3 kadru).
    /// Wzrok jest wtedy przypięty do plecaka: mysz rozgląda się po nim; strzałka obrotu przy boku (spojrzenie + E) obraca go skokowo
    /// (lewy bok, przód, prawy bok). Kieszeń wybiera się spojrzeniem, potwierdza klawiszem interakcji (PocketInteraction); prawa ręka sięga do komór.
    /// Powyżej progu postać klęka i stawia plecak przed sobą; zamiast obracać plecak, sama obchodzi go na kolanach (lewa, front, prawa strona)
    /// albo wychyla się nad niego (góra). Plecak można położyć na plecach, żeby dostać się do spodu.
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
        [SerializeField] private Vector3 gripPosition = new Vector3(-0.03f, 1.55f, 0.55f);
        [Tooltip("Obrót plecaka o jedną ścianę (stopnie) i czas obrotu (s).")]
        [SerializeField] private float faceStepDegrees = 90f;
        [SerializeField] private float faceTurnTime = 0.15f;
        [SerializeField] private Vector3 groundPosition = new Vector3(0f, 0.05f, 0.65f);
        [SerializeField] private Vector3 leftStrap = new Vector3(-0.11f, 1.42f, 0.10f);
        [SerializeField] private Vector3 rightStrap = new Vector3(0.11f, 1.42f, 0.10f);
        [Tooltip("Wychylenie kamery nad plecak w widoku z góry (układ ciała: x w prawo, y w górę, z do przodu).")]
        [SerializeField] private Vector3 topLean = new Vector3(0f, 0.12f, 0.25f);
        [Tooltip("Czas obejścia plecaka na ziemi i wychylenia (s).")]
        [SerializeField] private float viewMoveTime = 0.35f;
        [SerializeField] private float tipTime = 0.4f;
        [Tooltip("Odstęp strzałek od krawędzi plecaka (m).")]
        [SerializeField] private float controlMargin = 0.06f;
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
        private GroundView _view;
        private bool _laid, _tipping;
        private float _orbitAngle, _orbitVelocity, _baseYaw, _groundYaw;
        private Vector3 _orbitCenter, _orbitOffset, _leanVelocity;
        private CharacterController _controller;
        private readonly System.Collections.Generic.List<ViewControl> _controls = new System.Collections.Generic.List<ViewControl>();
        private readonly System.Collections.Generic.List<Vector3> _controlPoints = new System.Collections.Generic.List<Vector3>();

        public BackpackState State => _state;
        /// <summary>Plecak w rękach (lewa trzyma, prawa sięga do komór).</summary>
        public bool InHands => _state == BackpackState.InHands;
        public bool Busy => _state == BackpackState.Moving;
        /// <summary>Ściana plecaka w ręce zwrócona do gracza: -1 lewy bok, 0 przód, +1 prawy bok.</summary>
        public int Face => _face;
        /// <summary>Strona, z której postać ogląda plecak na ziemi.</summary>
        public GroundView View => _view;
        /// <summary>Plecak leży na plecach (spód zwrócony do gracza).</summary>
        public bool Laid => _laid;
        /// <summary>Oglądany plecak (w ręce albo na ziemi przed postacią), inaczej null.</summary>
        public WorldItem Current => _state == BackpackState.InHands || _state == BackpackState.OnGround ? _world : null;
        /// <summary>Symbole przy oglądanym plecaku i ich punkty w świecie (te same indeksy).</summary>
        public System.Collections.Generic.IReadOnlyList<ViewControl> Controls => _controls;
        public System.Collections.Generic.IReadOnlyList<Vector3> ControlPoints => _controlPoints;
        /// <summary>Wychylenie kamery (układ ciała), dodawane przez PocketInteraction do przesunięcia widoku.</summary>
        public Vector3 ViewLean { get; private set; }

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
            UpdateGround();
            UpdateControls();

            string where = _state switch
            {
                BackpackState.InHands => $"w ręce, {(_face < 0 ? "lewy bok" : _face > 0 ? "prawy bok" : "przód")} (strzałka + E: obrót, E: kieszeń, B: załóż, G: odłóż)",
                BackpackState.OnGround => $"na ziemi{(_laid ? ", na plecach" : "")}, widok: {ViewName(_view)} (strzałka + E: obejdź, B albo ruch: załóż)",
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
                _status = "plecak ciężki: stoi przed tobą, spójrz na kieszeń albo strzałkę i E";
                BeginGround();
                End(BackpackState.OnGround);
            }
            else
            {
                if (motor != null) motor.SpeedScale = carrySpeedScale;
                _status = "plecak w ręce: spójrz na kieszeń albo strzałkę obrotu i E";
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

        /// <summary>Co klatkę w ręce: płynny obrót do wybranej ściany wokół pionu przez chwyt, cel wzroku na środek plecaka.</summary>
        private void UpdateHeld()
        {
            if (_state != BackpackState.InHands || _world == null) return;
            if (look != null && !look.Inspecting) look.BeginInspect(_world.Center);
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

        // --- Ciężki plecak na ziemi: postać obchodzi go na kolanach ---

        private void BeginGround()
        {
            _view = GroundView.Front;
            _laid = false;
            _orbitAngle = 0f; _orbitVelocity = 0f;
            _orbitCenter = _world.Center; _orbitCenter.y = transform.position.y;
            _orbitOffset = transform.position - _orbitCenter; _orbitOffset.y = 0f;
            _baseYaw = look != null ? look.State.BodyYaw : transform.eulerAngles.y;
            _groundYaw = _world.transform.eulerAngles.y;
            if (_controller == null) _controller = GetComponent<CharacterController>();
            if (look != null) look.BeginInspect(_world.Center);
        }

        private void UpdateGround()
        {
            var lean = _state == BackpackState.OnGround && _view == GroundView.Top ? topLean : Vector3.zero;
            ViewLean = Vector3.SmoothDamp(ViewLean, lean, ref _leanVelocity, viewMoveTime * 0.5f);
            if (_state != BackpackState.OnGround || _world == null) return;
            _orbitAngle = Mathf.SmoothDamp(_orbitAngle, ViewAngle(_view), ref _orbitVelocity, viewMoveTime * 0.5f);
            var target = OrbitPosition(_orbitCenter, _orbitOffset, _orbitAngle);
            var delta = target - transform.position; delta.y = 0f;
            if (delta.sqrMagnitude > 1e-8f)
            {
                if (_controller != null && _controller.enabled) _controller.Move(delta);
                else transform.position += delta;
            }
            if (look != null)
            {
                look.SetBodyYaw(_baseYaw + _orbitAngle);
                look.SetInspectTarget(_world.Center);
            }
        }

        /// <summary>Kąt obejścia plecaka (stopnie wokół pionu): lewa strona +90 (postać idzie w lewo), prawa −90.</summary>
        public static float ViewAngle(GroundView view) => view == GroundView.Left ? 90f : view == GroundView.Right ? -90f : 0f;

        /// <summary>Miejsce postaci przy obejściu: odsunięcie od środka plecaka obrócone o kąt wokół pionu.</summary>
        public static Vector3 OrbitPosition(Vector3 center, Vector3 offset, float angle) => center + Quaternion.Euler(0f, angle, 0f) * offset;

        public static GroundView NextView(GroundView view, ViewControl control)
        {
            switch (control)
            {
                case ViewControl.TurnLeft: return view == GroundView.Right ? GroundView.Front : view == GroundView.Front ? GroundView.Left : view;
                case ViewControl.TurnRight: return view == GroundView.Left ? GroundView.Front : view == GroundView.Front ? GroundView.Right : view;
                case ViewControl.Up: return GroundView.Top;
                case ViewControl.Down: return GroundView.Front;
                default: return view;
            }
        }

        /// <summary>Symbole dla stanu: w ręce strzałki obrotu (bez tej, która wyszłaby poza lewy/prawy bok); na ziemi obejście, góra i położenie.</summary>
        public static void ControlsFor(bool held, int face, GroundView view, bool laid, System.Collections.Generic.List<ViewControl> into)
        {
            into.Clear();
            if (held)
            {
                if (face > -1) into.Add(ViewControl.TurnLeft);
                if (face < 1) into.Add(ViewControl.TurnRight);
                return;
            }
            if (view == GroundView.Top) into.Add(ViewControl.Down);
            else
            {
                if (view != GroundView.Left) into.Add(ViewControl.TurnLeft);
                if (view != GroundView.Right) into.Add(ViewControl.TurnRight);
                into.Add(ViewControl.Up);
            }
            into.Add(laid ? ViewControl.StandUp : ViewControl.LayOnBack);
        }

        public static string ViewName(GroundView view) => view switch
        {
            GroundView.Left => "lewa strona", GroundView.Right => "prawa strona", GroundView.Top => "góra", _ => "front",
        };

        public static string ControlLabel(ViewControl control, bool held) => control switch
        {
            ViewControl.TurnLeft => held ? "obróć w lewo" : "obejdź w lewo",
            ViewControl.TurnRight => held ? "obróć w prawo" : "obejdź w prawo",
            ViewControl.Up => "wychyl się nad plecak (góra)",
            ViewControl.Down => "wróć przed plecak",
            ViewControl.LayOnBack => "połóż na plecach (spód)",
            _ => "postaw plecak",
        };

        /// <summary>Symbol wybrany spojrzeniem i klawiszem interakcji.</summary>
        public void UseControl(int index)
        {
            if (index < 0 || index >= _controls.Count || _world == null || _tipping) return;
            var control = _controls[index];
            if (_state == BackpackState.InHands)
            {
                int next = Mathf.Clamp(_face + (control == ViewControl.TurnLeft ? -1 : control == ViewControl.TurnRight ? 1 : 0), -1, 1);
                if (next != _face) { _face = next; if (look != null) look.RecenterInspect(); }
                return;
            }
            if (_state != BackpackState.OnGround) return;
            if (control == ViewControl.LayOnBack || control == ViewControl.StandUp) { StartCoroutine(Tip(control == ViewControl.LayOnBack)); return; }
            var view = NextView(_view, control);
            if (view != _view) { _view = view; if (look != null) look.RecenterInspect(); }
        }

        /// <summary>Indeks symbolu najbliżej kierunku patrzenia (nie dalej niż maxAngle) albo -1.</summary>
        public int PickControl(Vector3 eye, Vector3 forward, float maxAngle)
        {
            int best = -1;
            float bestAngle = maxAngle;
            for (int i = 0; i < _controlPoints.Count; i++)
            {
                float a = Vector3.Angle(forward, _controlPoints[i] - eye);
                if (a <= bestAngle) { bestAngle = a; best = i; }
            }
            return best;
        }

        /// <summary>Punkty symboli przy krawędziach plecaka, tak jak widzi go oko (strzałki po bokach, góra nad, położenie w rogu pod spodem).</summary>
        private void UpdateControls()
        {
            _controlPoints.Clear();
            var current = _tipping ? null : Current;
            if (current == null) { _controls.Clear(); return; }
            ControlsFor(_state == BackpackState.InHands, _face, _view, _laid, _controls);
            var cam = look != null ? look.CameraTransform : null;
            Vector3 eye = cam != null ? cam.position : transform.position + Vector3.up * 1.5f;
            Vector3 center = current.Center;
            Vector3 fwd = center - eye;
            if (fwd.sqrMagnitude < 1e-6f) fwd = transform.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            right = right.sqrMagnitude > 1e-6f ? right.normalized : transform.right;
            Vector3 up = Vector3.Cross(fwd, right);
            // Zasięg bryły w płaszczyźnie widoku.
            var b = current.LocalBounds;
            float w = 0f, h = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var d = current.transform.TransformPoint(corner) - center;
                w = Mathf.Max(w, Mathf.Abs(Vector3.Dot(d, right)));
                h = Mathf.Max(h, Mathf.Abs(Vector3.Dot(d, up)));
            }
            w += controlMargin; h += controlMargin;
            foreach (var c in _controls)
            {
                _controlPoints.Add(c switch
                {
                    ViewControl.TurnLeft => center - right * w,
                    ViewControl.TurnRight => center + right * w,
                    ViewControl.Up => center + up * h,
                    ViewControl.Down => center - up * h,
                    _ => center - up * h + right * (w - controlMargin),
                });
            }
        }

        /// <summary>Położenie plecaka na plecach (spód do gracza) albo postawienie z powrotem, obrót wokół środka.</summary>
        private IEnumerator Tip(bool lay)
        {
            if (_world == null || lay == _laid) yield break;
            _tipping = true;
            var body = _world.GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = true; }
            float ground = LowestPoint(_world.transform.rotation, _world.transform.position);
            Vector3 center = _world.Center;
            Quaternion from = _world.transform.rotation;
            // Przód plecaka (+z) patrzy na gracza; −90° wokół x kładzie go tyłem na ziemi, a spód zwraca do gracza.
            Quaternion to = Quaternion.Euler(0f, _groundYaw, 0f) * (lay ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity);
            Vector3 localCenter = _world.transform.InverseTransformPoint(center);
            for (float t = 0f; t <= tipTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / tipTime));
                PlaceAround(Quaternion.Slerp(from, to, k), center, localCenter, ground);
                yield return null;
            }
            PlaceAround(to, center, localCenter, ground);
            _laid = lay;
            if (body != null) { body.isKinematic = false; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            if (look != null) look.RecenterInspect();
            _tipping = false;
        }

        /// <summary>Ustawia plecak z obrotem rot nad tym samym punktem, najniższym rogiem na ziemi (bez wchodzenia w podłogę w trakcie obrotu).</summary>
        private void PlaceAround(Quaternion rot, Vector3 center, Vector3 localCenter, float ground)
        {
            Vector3 pos = center - rot * localCenter;
            float low = LowestPoint(rot, pos);
            pos.y += ground - low + 0.003f;
            _world.transform.SetPositionAndRotation(pos, rot);
        }

        private float LowestPoint(Quaternion rot, Vector3 pos)
        {
            var b = _world.LocalBounds;
            float low = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                low = Mathf.Min(low, (pos + rot * corner).y);
            }
            return low;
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
            if (look != null) look.EndInspect();
            _view = GroundView.Front;
            _laid = false;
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
