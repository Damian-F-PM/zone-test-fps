using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Przeszukanie ciała jak ciężkiego plecaka na ziemi. Kucnij przy martwym przeciwniku, spójrz na niego i naciśnij F: mrugnięcie
    /// (ekran gaśnie na <see cref="BlinkTime"/>), w nim ciało układa się na plecach (<see cref="EnemyBody.LayOut"/>, poza 0), plecak
    /// ląduje obok jako zwykły plecak, a gracz klęka przy ciele w jednym ze stałych miejsc (<see cref="CorpsePoses.LeanPoints"/>)
    /// i nachyla się nad nim. Wzrok jest przypięty do ciała (mysz rozgląda się w granicach, jak przy plecaku). Każda kieszeń
    /// i ładownica to osobny cel: spojrzenie na nią i F otwiera jej pierścień (ten sam co w kieszeniach gracza, 1 s na krok).
    /// Kieszeń po stronie leżącej na ziemi jest zasłonięta: E / Q obraca ciało (mrugnięcie, następna / poprzednia poza:
    /// plecy, lewy bok, brzuch, prawy bok). A / D obchodzi ciało (sąsiednie miejsce). Wzięta rzecz idzie do prawej ręki.
    /// R, Esc, PPM, S albo C kończy (C wstaje).
    /// </summary>
    [DefaultExecutionOrder(31)]
    public sealed class BodySearch : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;

        [Tooltip("Zasięg od gracza do bioder ciała (m, w poziomie).")]
        public float Reach = 1.6f;
        [Tooltip("Największy kąt od kierunku patrzenia do ciała (°).")]
        public float LookAngle = 40f;
        [Tooltip("Czas zgaszenia i rozjaśnienia ekranu przy mrugnięciu (s, każdy).")]
        public float BlinkTime = 0.15f;
        [Tooltip("Krok pierścienia w kieszeni ciała (s), jak w kieszeniach gracza.")]
        public float PocketStepTime = 1f;
        [Tooltip("Kąt od kierunku patrzenia do kieszeni na ciele, żeby była wskazana (°), i kąt, przy którym gaśnie (histereza).")]
        public float GazeAngle = 8f;
        public float GazeRelease = 14f;
        [Tooltip("Miejsca przy ciele: odległość od osi przy boku, od bioder przy głowie i przy nogach (m).")]
        public float SideDistance = 0.75f;
        public float HeadDistance = 1.2f;
        public float LegsDistance = 1.25f;
        [Tooltip("Wysokość punktu, na który patrzy gracz, nad ziemią (m).")]
        public float LookHeight = 0.15f;
        [Tooltip("Wychylenie kamery nad ciałem (układ ciała: x w prawo, y w górę, z do przodu), jak nad plecakiem na ziemi.")]
        public Vector3 Lean = new Vector3(0f, -0.06f, 0.1f);
        [Tooltip("Czas przejścia do sąsiedniego miejsca przy ciele (s).")]
        public float MoveTime = 0.35f;

        private readonly RingSession _ring = new RingSession();
        private readonly List<SearchSpot> _spots = new List<SearchSpot>();
        private readonly List<float> _lateral = new List<float>();
        private List<CorpseLeanPoint> _points = new List<CorpseLeanPoint>();
        private readonly Collider[] _overlap = new Collider[16];
        private EnemyBody _focus, _open;
        private CorpsePose _targetPose;
        private float _blink = -1f;
        private bool _blinkApplied, _setBusy, _setHandsBusy, _lockedMotor, _moveHeld, _leanApplied;
        private Stance _restoreStance;
        private int _point = -1, _gaze = -1;
        private float[] _angles = new float[0];
        private float _orbitAngle, _orbitRadius, _angleVelocity, _radiusVelocity;
        private Vector3 _lean, _leanVelocity;
        private CharacterController _controller;
        private BackpackHandling _backpack;
        private Camera _camera;
        private string _message;
        private float _messageTimer;
        private GUIStyle _style, _boxStyle;

        /// <summary>Oś ciała, wokół której gracz obchodzi ciało (m od bioder w stronę głowy).</summary>
        private const float CenterAlong = 0.15f;

        public EnemyBody Focus => _focus;
        public RingSession Ring => _ring;
        public bool Blinking => _blink >= 0f;
        /// <summary>Przeszukiwane ciało (gracz klęczy przy nim), inaczej null.</summary>
        public EnemyBody Open => _open;
        public bool Searching => _open != null;
        public IReadOnlyList<SearchSpot> Spots => _spots;
        public IReadOnlyList<CorpseLeanPoint> LeanPoints => _points;
        /// <summary>Miejsce przy ciele, w którym klęczy gracz (indeks w <see cref="LeanPoints"/>).</summary>
        public int LeanIndex => _point;
        /// <summary>Kieszeń wskazana wzrokiem (indeks w <see cref="Spots"/>; −1 brak).</summary>
        public int Gaze => _gaze;

        public void Configure(PlayerInputReader reader, LookController lookController, PlayerMotor playerMotor, Transform eyePoint,
            PocketInteraction pocketInteraction, Equipment playerEquipment)
        {
            input = reader; look = lookController; motor = playerMotor; eye = eyePoint; pockets = pocketInteraction; equipment = playerEquipment;
        }

        private void OnDisable() => Exit();

        private void Update()
        {
            _messageTimer -= Time.deltaTime;
            UpdateLean();
            if (input == null || eye == null) return;

            if (_blink >= 0f) { TickBlink(); return; }
            if (_open != null) { TickSearch(); return; }

            _focus = FindBody();
            if (pockets != null) pockets.ExternalInteractTarget = _focus != null && _focus.Searchable;
            if (_focus == null || !input.InteractPressedThisFrame) return;
            if (pockets != null && (pockets.Busy || pockets.ExternalBusy || pockets.RadialOpen || pockets.Focus != null)) return;
            if (motor != null && !motor.Low) { Show("Kucnij (C) albo połóż się, żeby przeszukać ciało."); return; }
            Begin(_focus);
        }

        /// <summary>Martwe ciało w zasięgu, na które patrzy gracz (najbliżej kierunku patrzenia).</summary>
        private EnemyBody FindBody()
        {
            EnemyBody best = null;
            float bestAngle = LookAngle;
            foreach (var body in EnemyBody.All)
            {
                if (body == null || !body.Searchable || body.Hips == null) continue;
                var flat = body.Hips.position - transform.position;
                flat.y = 0f;
                if (flat.magnitude > Reach) continue;
                float angle = Vector3.Angle(eye.forward, body.Hips.position - eye.position);
                if (angle <= bestAngle) { bestAngle = angle; best = body; }
            }
            return best;
        }

        /// <summary>Początek przeszukania: blokady (kieszenie, klawisze jak w menu, ruch), kucnięcie, mrugnięcie z ułożeniem ciała.</summary>
        private void Begin(EnemyBody body)
        {
            _open = body;
            _gaze = -1;
            _point = -1;
            if (pockets != null)
            {
                if (!pockets.ExternalBusy) { pockets.ExternalBusy = true; _setBusy = true; }
                pockets.ExternalGroundView = true;
            }
            if (input != null)
            {
                // Klawisze jak przy otwartym menu: F zatwierdza, E / Q obracają, R cofa; nic nie trafia do świata (drzwi, wychylenie).
                input.SetMenu(this, true);
                if (!input.HandsBusy) { input.HandsBusy = true; _setHandsBusy = true; }
            }
            if (motor != null)
            {
                _restoreStance = motor.Stance;
                _lockedMotor = true;
                motor.MovementLocked = true;
                motor.StanceLocked = true;
                if (!motor.Crouched) motor.SetCrouched(true);
            }
            // B (plecak gracza) nie działa przy ciele.
            if (_backpack == null) _backpack = GetComponent<BackpackHandling>();
            if (_backpack != null) _backpack.Suspend(this, true);
            _targetPose = body.LaidOut ? body.SearchPose : CorpsePose.Back;
            StartBlink();
        }

        private void StartBlink()
        {
            _blink = 0f;
            _blinkApplied = false;
        }

        /// <summary>Mrugnięcie: ekran gaśnie, w ciemności ciało się układa albo obraca, gracz klęka w swoim miejscu, ekran wraca.</summary>
        private void TickBlink()
        {
            _blink += Time.deltaTime;
            if (!_blinkApplied && _blink >= BlinkTime)
            {
                _blinkApplied = true;
                ApplyPose();
                if (_open == null) { _blink = -1f; return; }
            }
            if (_blink < BlinkTime * 2f) return;
            _blink = -1f;
        }

        private void ApplyPose()
        {
            if (_open == null) return;
            if (!_open.LaidOut) _open.LayOut();
            else if (_open.SearchPose != _targetPose) _open.SetSearchPose(_targetPose);
            if (!_open.LaidOut || _open.Equipment == null) { Show("Tego ciała nie da się przeszukać."); Exit(); return; }
            RefreshSpots();
            _points = CorpsePoses.LeanPoints(_open.SearchPose, SideDistance, HeadDistance, LegsDistance);
            if (_point < 0 || _point >= _points.Count)
            {
                var local = BodyLocal(transform.position);
                _point = CorpsePoses.Nearest(_points, local.x, local.y);
            }
            if (!HasRoom(_point))
                for (int k = 1; k < _points.Count; k++)
                {
                    int i = CorpsePoses.Step(_point, _points.Count, k);
                    if (HasRoom(i)) { _point = i; break; }
                }
            Place(true);
            if (look != null) look.BeginInspect(LookTarget());
            FaceBody();
            if (_spots.Count == 0) Show($"{_open.DisplayName}: nie ma kieszeni.");
        }

        /// <summary>Kieszenie ciała i ich odsunięcie w bok od osi (w pozie spoczynkowej, więc niezależne od pozy).</summary>
        private void RefreshSpots()
        {
            _spots.Clear();
            _lateral.Clear();
            _spots.AddRange(CorpseSearch.Spots(_open.Equipment.Worn));
            foreach (var s in _spots)
            {
                var anchor = AnchorOf(s);
                _lateral.Add(anchor != null ? _open.transform.InverseTransformPoint(anchor.position).x : 0f);
            }
            _angles = new float[_spots.Count];
        }

        private Transform AnchorOf(SearchSpot spot)
        {
            var anchor = _open != null && _open.Equipment != null ? _open.Equipment.AnchorOf(spot.Pocket) : null;
            return anchor != null ? anchor : _open != null ? _open.Hips : null;
        }

        /// <summary>Kieszeń pod ręką w obecnej pozie ciała (<see cref="CorpsePoses.Accessible"/>).</summary>
        public bool IsAccessible(int spot) =>
            _open != null && spot >= 0 && spot < _spots.Count && CorpsePoses.Accessible(_spots[spot].Zone, _lateral[spot], _open.SearchPose);

        private void TickSearch()
        {
            if (_open == null || !_open.Searchable || !_open.LaidOut) { Exit(); return; }
            Place(false);
            FaceBody();
            if (_ring.IsOpen) { _gaze = -1; _ring.Tick(); return; }
            UpdateGaze();

            if (input.CancelPressedThisFrame || input.MenuBackPressedThisFrame || input.RightClickPressedThisFrame || input.Move.y < -0.5f) { Exit(); return; }
            if (input.CrouchToggledThisFrame) { Exit(true); return; }
            if (input.MenuNextPressedThisFrame) { Rotate(1); return; }
            if (input.RingPrevPressedThisFrame) { Rotate(-1); return; }
            bool side = Mathf.Abs(input.Move.x) > 0.5f;
            if (side && !_moveHeld) StepAround(input.Move.x > 0f ? 1 : -1);
            _moveHeld = side;
            if (input.MenuConfirmPressedThisFrame || input.LeftClickPressedThisFrame) OnConfirm();
        }

        private void UpdateGaze()
        {
            var cam = eye;
            for (int i = 0; i < _spots.Count; i++)
            {
                var anchor = AnchorOf(_spots[i]);
                _angles[i] = anchor != null ? Vector3.Angle(cam.forward, anchor.position - cam.position) : float.MaxValue;
            }
            _gaze = GazePick.Choose(_angles, _gaze, GazeAngle, GazeRelease);
        }

        /// <summary>Obrót ciała do następnej (+1) albo poprzedniej (−1) pozy, pod mrugnięciem; gracz zostaje w swoim miejscu.</summary>
        public void Rotate(int direction)
        {
            if (_open == null || _blink >= 0f || _ring.IsOpen) return;
            _targetPose = CorpsePoses.Next(_open.SearchPose, direction >= 0 ? 1 : -1);
            _gaze = -1;
            StartBlink();
        }

        /// <summary>Obejście ciała: sąsiednie miejsce w prawo (+1) albo w lewo (−1); zajęte (ściana, skrzynia) pomija.</summary>
        public void StepAround(int direction)
        {
            if (_open == null || _points.Count == 0) return;
            for (int k = 1; k < _points.Count; k++)
            {
                int i = CorpsePoses.Step(_point, _points.Count, direction * k);
                if (!HasRoom(i)) continue;
                _point = i;
                if (look != null) look.RecenterInspect();
                return;
            }
            Show("Za mało miejsca, żeby obejść ciało.");
        }

        private void OnConfirm()
        {
            if (_gaze < 0 || _gaze >= _spots.Count) { Show("Spójrz na kieszeń albo ładownicę."); return; }
            var spot = _spots[_gaze];
            if (!IsAccessible(_gaze)) { Show($"{spot.Label}: zasłonięta – obróć ciało (E / Q)."); return; }
            if (spot.Pocket.IsEmpty) { Show($"{spot.Label}: pusta."); return; }
            OpenPocket(spot);
        }

        /// <summary>Pierścień kieszeni ciała: ten sam układ co kieszenie gracza (warstwy od góry, łuki wg kratek, wolne miejsce).</summary>
        private void OpenPocket(SearchSpot spot)
        {
            var pocket = spot.Pocket;
            var items = PocketLayers.Order(pocket, EntrySide.Top);
            var entries = new List<RadialEntry>();
            foreach (var item in items)
                entries.Add(new RadialEntry(item.ToString(), RadialIcons.For(item.Definition), true, CombinedPockets.CellsOf(item), item));
            _ring.StepTime = PocketStepTime;
            _ring.Wheel = false;
            _ring.Width = RingSizing.WidthFor(pocket.Spec.Grid.x * pocket.Spec.Grid.y);
            _ring.ModelMaterial = equipment != null ? equipment.GreyboxMaterial : null;
            _ring.Open(input, look, spot.Label, entries, index =>
            {
                if (index < 0 || index >= items.Count || !pocket.Contains(items[index])) return;
                Take(pocket, items[index]);
            }, pocket.FreeCells);
        }

        /// <summary>Przedmiot z kieszeni ciała do prawej ręki; bez wolnej ręki zostaje w kieszeni. Przeszukanie trwa dalej.</summary>
        private void Take(Pocket pocket, ItemInstance item)
        {
            if (pockets == null) return;
            if (pockets.Held != null) { Show("Ręka zajęta: wstań (R), potem V chowa, G upuszcza."); return; }
            if (!pocket.Remove(item)) return;
            if (pockets.TryGiveToHand(item)) { Show($"Wzięto: {item.Definition.DisplayName} (po wstaniu V: schowaj)"); return; }
            pocket.TryAdd(item);
            Show("Nie da się teraz wziąć (ręce zajęte).");
        }

        /// <summary>Koniec przeszukania: zdjęte blokady, wzrok wolny; <paramref name="stand"/> wstaje, inaczej postawa sprzed przeszukania.</summary>
        public void Exit(bool stand = false)
        {
            _ring.Close();
            bool wasOpen = _open != null;
            _open = null;
            _blink = -1f;
            _gaze = -1;
            _point = -1;
            _points.Clear();
            _spots.Clear();
            _lateral.Clear();
            if (wasOpen && look != null) look.EndInspect();
            if (pockets != null)
            {
                if (_setBusy) pockets.ExternalBusy = false;
                pockets.ExternalGroundView = false;
            }
            _setBusy = false;
            if (input != null)
            {
                input.SetMenu(this, false);
                if (_setHandsBusy) input.HandsBusy = false;
            }
            _setHandsBusy = false;
            if (_lockedMotor && motor != null)
            {
                motor.MovementLocked = false;
                motor.StanceLocked = false;
                if (stand) motor.SetCrouched(false);
                else motor.SetStance(_restoreStance);
            }
            _lockedMotor = false;
            if (_backpack != null) _backpack.Suspend(this, false);
        }

        // --- Miejsca przy ciele ---

        private Vector3 AlongAxis => _open != null ? _open.LaidAlong : Vector3.forward;
        private Vector3 SideAxis => Vector3.Cross(Vector3.up, AlongAxis);

        /// <summary>Punkt świata w układzie ciała: x w poprzek (w prawo od osi), y wzdłuż (do głowy), od bioder.</summary>
        private Vector2 BodyLocal(Vector3 world)
        {
            var d = world - (_open != null ? _open.LaidAt : world);
            return new Vector2(Vector3.Dot(d, SideAxis), Vector3.Dot(d, AlongAxis));
        }

        private Vector3 BodyWorld(float side, float along)
        {
            var p = _open.LaidAt + SideAxis * side + AlongAxis * along;
            p.y = transform.position.y;
            return p;
        }

        private Vector3 LookTarget()
        {
            if (_open == null) return transform.position;
            float along = _point >= 0 && _point < _points.Count ? _points[_point].LookAlong : 0f;
            return _open.LaidAt + AlongAxis * along + Vector3.up * LookHeight;
        }

        /// <summary>Postać zwrócona do punktu na ciele, wzrok na nim (mysz rozgląda się wokół).</summary>
        private void FaceBody()
        {
            if (look == null) return;
            var target = LookTarget();
            var to = target - transform.position;
            if (new Vector2(to.x, to.z).sqrMagnitude > 1e-4f) look.SetBodyYaw(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            look.SetInspectTarget(target);
        }

        /// <summary>Gracz po łuku wokół osi ciała do wybranego miejsca (jak obchodzenie plecaka na ziemi); od razu pod mrugnięciem.</summary>
        private void Place(bool instant)
        {
            if (_open == null || _point < 0 || _point >= _points.Count) return;
            var p = _points[_point];
            float targetAngle = Mathf.Atan2(p.Along - CenterAlong, p.Side) * Mathf.Rad2Deg;
            float targetRadius = new Vector2(p.Side, p.Along - CenterAlong).magnitude;
            if (instant)
            {
                _orbitAngle = targetAngle; _orbitRadius = targetRadius;
                _angleVelocity = 0f; _radiusVelocity = 0f;
            }
            else
            {
                _orbitAngle = Mathf.SmoothDampAngle(_orbitAngle, targetAngle, ref _angleVelocity, MoveTime * 0.5f);
                _orbitRadius = Mathf.SmoothDamp(_orbitRadius, targetRadius, ref _radiusVelocity, MoveTime * 0.5f);
            }
            float rad = _orbitAngle * Mathf.Deg2Rad;
            var at = BodyWorld(Mathf.Cos(rad) * _orbitRadius, CenterAlong + Mathf.Sin(rad) * _orbitRadius);
            var delta = at - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 1e-8f) return;
            if (motor != null) motor.Teleport(transform.position + delta);
            else transform.position += delta;
        }

        /// <summary>Czy postać zmieści się w miejscu przy ciele (bez ścian i innych brył; ciało i sama postać się nie liczą).</summary>
        private bool HasRoom(int index)
        {
            if (_open == null || index < 0 || index >= _points.Count) return false;
            if (_controller == null) _controller = GetComponent<CharacterController>();
            if (_controller == null) return true;
            var pos = BodyWorld(_points[index].Side, _points[index].Along);
            float r = _controller.radius * 0.95f;
            var bottom = pos + Vector3.up * (r + 0.08f);
            var top = pos + Vector3.up * Mathf.Max(r + 0.09f, _controller.height - r);
            int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, _overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = _overlap[i].transform;
                if (t.IsChildOf(transform) || t.IsChildOf(_open.transform)) continue;
                return false;
            }
            return true;
        }

        /// <summary>Wychylenie kamery nad ciałem (płynnie, także przy wstawaniu).</summary>
        private void UpdateLean()
        {
            _lean = Vector3.SmoothDamp(_lean, _open != null ? Lean : Vector3.zero, ref _leanVelocity, MoveTime * 0.5f);
            if (pockets == null) return;
            if (_open == null && _lean.sqrMagnitude < 1e-6f)
            {
                _lean = Vector3.zero;
                if (_leanApplied) { pockets.ExternalViewLean = Vector3.zero; _leanApplied = false; }
                return;
            }
            pockets.ExternalViewLean = _lean;
            _leanApplied = true;
        }

        private void Show(string text, float seconds = 3f) { _message = text; _messageTimer = seconds; }

        // --- Wygląd (IMGUI, placeholder) ---

        private bool TryGuiPoint(Vector3 world, out Vector2 gui)
        {
            gui = default;
            if (_camera == null && eye != null) _camera = eye.GetComponent<Camera>();
            if (_camera == null) return false;
            Vector3 v = _camera.WorldToViewportPoint(world);
            if (v.z < 0.05f) return false;
            gui = new Vector2(v.x * Screen.width, (1f - v.y) * Screen.height);
            return true;
        }

        private static void DrawDot(Vector2 center, float size, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), GazeIcons.Dot);
            GUI.color = old;
        }

        private void OnGUI()
        {
            if (_blink >= 0f)
            {
                float a = _blink < BlinkTime ? _blink / BlinkTime : 1f - (_blink - BlinkTime) / BlinkTime;
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
                return;
            }
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            _boxStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(12, 12, 8, 8) };
            string message = _messageTimer > 0f ? _message : null;
            float y = Screen.height * 0.66f;

            if (_open != null)
            {
                if (_ring.IsOpen) { if (message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), message, _style); return; }
                string where = _point >= 0 && _point < _points.Count ? _points[_point].Name : "";
                var title = new GUIContent($"{_open.DisplayName} – {CorpsePoses.Name(_open.SearchPose)}, {where}");
                Vector2 ts = _boxStyle.CalcSize(title);
                GUI.Box(new Rect((Screen.width - ts.x) * 0.5f, 16, ts.x, ts.y), title, _boxStyle);

                // Kieszenie: pod ręką szara kropka, zasłonięta ciemna; wskazana świeci.
                for (int i = 0; i < _spots.Count; i++)
                {
                    var anchor = AnchorOf(_spots[i]);
                    if (anchor == null || !TryGuiPoint(anchor.position, out var gp)) continue;
                    bool open = IsAccessible(i), lit = i == _gaze;
                    var color = lit ? (open ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(0.95f, 0.55f, 0.35f, 0.9f))
                        : open ? new Color(0.62f, 0.62f, 0.6f, 0.55f) : new Color(0.25f, 0.25f, 0.25f, 0.45f);
                    DrawDot(gp, lit ? 16f : 10f, color);
                }
                GUI.Box(new Rect(Screen.width * 0.5f - 3f, Screen.height * 0.5f - 3f, 6f, 6f), GUIContent.none);

                if (_gaze >= 0 && _gaze < _spots.Count)
                {
                    var spot = _spots[_gaze];
                    var label = new GUIContent(IsAccessible(_gaze) ? $"{spot.Label}\n[F] przeszukaj" : $"{spot.Label}\nzasłonięta – obróć (E / Q)");
                    Vector2 ls = _boxStyle.CalcSize(label);
                    GUI.Box(new Rect((Screen.width - ls.x) * 0.5f, Screen.height * 0.5f + 24f, ls.x, ls.y), label, _boxStyle);
                }
                GUI.Label(new Rect(0, Screen.height - 64, Screen.width, 24),
                    "spójrz na kieszeń + F: przeszukaj   E / Q: obróć ciało   A / D: obejdź   R / S: wstań od ciała   C: wstań", _style);
                if (message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), message, _style);
                return;
            }

            string state = _focus != null && _focus.Dead ? "martwy" : "ranny, nie walczy";
            string hint = _focus != null && _focus.Searchable
                ? (motor != null && !motor.Low ? $"{_focus.DisplayName} ({state}): C kucnij, F przeszukaj" : $"{_focus.DisplayName} ({state}): F przeszukaj")
                : null;
            if (hint == null && message == null) return;
            if (hint != null) GUI.Label(new Rect(0, y, Screen.width, 24), hint, _style);
            if (message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), message, _style);
        }
    }
}
