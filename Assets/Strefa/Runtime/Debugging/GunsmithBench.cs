using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using Strefa.Mounting;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Debugging
{
    /// <summary>
    /// Gracz przy stole rusznikarza (<see cref="GunsmithStation"/>), w stylu stołu z wymianą komponentów:
    /// broń leży na podstawce, przy niej podpisane punkty montażu. Wybór punktu przybliża wzrok do niego, a na dole pokazuje
    /// pasek wariantów: każdy pasujący zakłada się od razu na broni (podgląd), słupki pokazują zmianę parametrów.
    /// F / Enter / LPM zostawia wariant, Esc wraca do tego, co było. Na szynie W / S przesuwa część po ząbkach.
    /// Logika w <see cref="GunsmithSession"/> i <see cref="PartBench"/>.
    /// </summary>
    public sealed class GunsmithBench : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Zasięg wzroku do stołu (m).")]
        public float Reach = 2.5f;
        [Tooltip("Wysokość osi broni nad blatem (magazynek musi się zmieścić).")]
        public float StandHeight = 0.27f;
        [Tooltip("Obrót broni klawiszami Q / E (°/s).")]
        public float TurnSpeed = 140f;

        private static readonly Color MarkFilled = new Color(0.75f, 0.85f, 0.75f);
        private static readonly Color MarkEmpty = new Color(0.55f, 0.55f, 0.55f);
        private static readonly Color MarkMissing = new Color(0.95f, 0.25f, 0.2f);
        private static readonly Color MarkHover = Color.white;
        private static readonly Color MarkSelected = new Color(1f, 0.8f, 0.15f);
        private const float MarkSize = 0.014f, SeatTime = 0.45f;

        private GunsmithStation _focus, _station;
        private GunsmithSession _session;
        private LookController _look;
        private PlayerMotor _motor;
        private WeaponHandler _handler;
        private Camera _camera;
        private Transform _root, _turn, _display;
        private readonly Dictionary<Collider, string> _partPaths = new Dictionary<Collider, string>();
        private readonly Dictionary<string, Collider> _partByPath = new Dictionary<string, Collider>();
        private readonly List<Mark> _marks = new List<Mark>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private Material _material;
        private float _yaw, _seatT;
        private bool _slung, _wasCrouched;
        private Vector3 _seatFrom, _seatTo, _gazeFrom, _gaze;
        private float _yawFrom, _yawTo;
        private string _hover;
        private int _highlight;
        private Vector3 _center;
        private GUIStyle _title, _text, _small, _hint, _label, _card, _cardOn, _cardOff;
        private Texture2D _white;
        private bool _dirty;
        private float _rebuildTimer;
        [Tooltip("Przesuw szyny wzdłuż odcinka klawiszami W / S (m/s).")]
        public float SlideSpeed = 0.06f;

        private sealed class Mark
        {
            public BenchPoint Point;
            public Transform Sphere;
            public Collider Collider;
            public Vector3 Local;
        }

        public bool IsOpen => _session != null;
        public GunsmithSession Session => _session;
        public GunsmithStation Focus => _focus;
        public Transform Display => _display;
        public int MarkCount => _marks.Count;
        /// <summary>Wynik po wstaniu od stołu (komunikat na ekranie).</summary>
        public string LastResult { get; private set; } = "";

        public void Configure(PlayerInputReader reader, Transform eyePoint, PocketInteraction pocketInteraction, Equipment playerEquipment, ModularWeapon modularWeapon)
        {
            input = reader; eye = eyePoint; pockets = pocketInteraction; equipment = playerEquipment; weapon = modularWeapon;
        }

        private void Start()
        {
            _look = GetComponent<LookController>();
            _motor = GetComponent<PlayerMotor>();
            _handler = GetComponent<WeaponHandler>();
            if (weapon == null) weapon = GetComponentInChildren<ModularWeapon>(true);
        }

        private void OnDisable() => Close();

        // ---------- Wejście i wyjście ----------

        /// <summary>Siada przy stole i kładzie broń z rąk na blacie. False: brak broni z podzespołów.</summary>
        public bool Begin(GunsmithStation station)
        {
            if (station == null || weapon == null || weapon.Assembly == null) { LastResult = "Brak broni z podzespołów"; return false; }
            Close();
            if (_look == null) Start();
            _station = station;
            _session = new GunsmithSession(new PartBench(weapon.Assembly, station.Stash));
            _material = equipment != null ? equipment.GreyboxMaterial : weapon.BodyMaterial;
            if (_material == null) _material = weapon.BodyMaterial;
            _camera = _look != null && _look.CameraTransform != null ? _look.CameraTransform.GetComponent<Camera>() : Camera.main;
            _hover = null; _highlight = 0; _yaw = 0f; _center = Vector3.zero;

            if (input != null) { input.UiCursor = true; input.HandsBusy = true; }
            if (_look != null) _look.MouseCaptured = true;
            if (pockets != null) pockets.ExternalBusy = true;
            HideWeapon(true);
            if (_handler != null && _handler.SlingWeight < 0.5f) { _handler.SetSlingTarget(1f); _slung = true; }

            BuildDisplay();
            Sit();
            return true;
        }

        public void Close()
        {
            if (_session == null) return;
            if (_session.Path != null) _session.Confirm();
            var missing = _session.Bench.MissingLabels();
            bool changed = _session.Changed;
            _session = null;
            if (_root != null) Destroy(_root.gameObject);
            _root = _turn = _display = null;
            _partPaths.Clear(); _partByPath.Clear(); _marks.Clear();
            HideWeapon(false);
            if (weapon != null)
            {
                if (changed) weapon.MarkCustom();
                weapon.Rebuild();
            }
            LastResult = missing.Count > 0 ? $"Broń niekompletna (brak: {string.Join(", ", missing)}): nie strzeli"
                : changed ? "Broń złożona po swojemu" : "Broń bez zmian";
            if (_slung && _handler != null) _handler.SetSlingTarget(0f);
            _slung = false;
            if (_motor != null) { _motor.ExternalControl = false; if (!_wasCrouched) _motor.SetCrouched(false); }
            if (_look != null) { _look.EndInspect(); _look.MouseCaptured = false; }
            if (input != null) { input.UiCursor = false; input.HandsBusy = false; }
            if (pockets != null) { pockets.ExternalBusy = false; pockets.RefreshHotkeys(); }
            _station = null;
        }

        private void HideWeapon(bool hide)
        {
            if (hide)
            {
                _hidden.Clear();
                if (weapon == null) return;
                foreach (var r in weapon.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; _hidden.Add(r); }
            }
            else
            {
                foreach (var r in _hidden) if (r != null) r.enabled = true;
                _hidden.Clear();
            }
        }

        private Transform SeatPoint => _station.Seat != null ? _station.Seat : _station.transform;

        private void Sit()
        {
            var seat = SeatPoint;
            _seatT = 0f;
            _seatFrom = transform.position;
            _seatTo = new Vector3(seat.position.x, transform.position.y, seat.position.z);
            _yawFrom = _look != null ? _look.State.BodyYaw : transform.eulerAngles.y;
            _yawTo = seat.eulerAngles.y;
            var cam = _look != null && _look.CameraTransform != null ? _look.CameraTransform : transform;
            _gazeFrom = cam.position + cam.forward;
            _gaze = _gazeFrom;
            if (_motor != null) { _wasCrouched = _motor.Crouched; _motor.ExternalControl = true; _motor.SetCrouched(true); }
            if (_look != null) _look.BeginInspect(_gazeFrom);
        }

        /// <summary>Punkt, w który patrzy gracz: środek broni, a przy wybranym punkcie montażu ten punkt.</summary>
        private Vector3 GazeTarget()
        {
            var mark = SelectedMark();
            if (mark != null) return Vector3.Lerp(_turn.position, mark.Sphere.position, 0.75f) + Vector3.down * 0.03f;
            return _turn.position + Vector3.down * 0.06f;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        // ---------- Broń na blacie ----------

        private void BuildDisplay()
        {
            Vector3 top = _station.Top != null ? _station.Top.position : _station.transform.position + Vector3.up;
            _root = new GameObject("GunsmithDisplay").transform;
            _root.position = top;
            var wood = new Color(0.25f, 0.22f, 0.18f);
            Primitive(PrimitiveType.Cylinder, "Stand", new Vector3(0f, 0.01f, 0f), new Vector3(0.25f, 0.01f, 0.25f), wood);
            float postHeight = Mathf.Max(0.02f, StandHeight - 0.08f);
            Primitive(PrimitiveType.Cylinder, "Post", new Vector3(0f, postHeight * 0.5f, 0f), new Vector3(0.03f, postHeight * 0.5f, 0.03f), wood);

            _turn = new GameObject("Turntable").transform;
            _turn.SetParent(_root, false);
            _turn.position = top + Vector3.up * StandHeight;
            _turn.rotation = TurnRotation();
            RebuildDisplay();
        }

        private void Primitive(PrimitiveType type, string name, Vector3 local, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(_root, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (_material != null) r.sharedMaterial = _material;
            Tint(r, color);
        }

        private void RebuildDisplay()
        {
            if (_turn == null) return;
            if (_display != null) { _display.SetParent(null, false); Destroy(_display.gameObject); }
            _partPaths.Clear(); _partByPath.Clear();
            foreach (var m in _marks) if (m.Sphere != null) Destroy(m.Sphere.gameObject);
            _marks.Clear();
            _display = new GameObject("Weapon").transform;
            _display.SetParent(_turn, false);

            var layout = _session.Assembly.Layout();
            var offset = ModularWeapon.ButtOffset(layout);
            var built = WeaponVisuals.Build(_display, layout, offset, _material, weapon != null ? weapon.AccentMaterial : _material);
            WeaponStrapMounts.Build(_display, _display.Find(WeaponVisuals.PartsRootName), layout, offset, _material);
            WeaponOpticsBuilder.Build(_display, layout, offset);
            var bounds = new Bounds();
            bool any = false;
            foreach (var kv in built)
            {
                var box = LocalBounds(kv.Value.transform);
                if (box.size == Vector3.zero) continue;
                var col = kv.Value.AddComponent<BoxCollider>();
                col.center = box.center;
                col.size = box.size + Vector3.one * 0.004f;
                if (kv.Key.Length > 0) { _partPaths[col] = kv.Key; _partByPath[kv.Key] = col; }
                foreach (var c in Corners(box))
                {
                    var p = _display.InverseTransformPoint(kv.Value.transform.TransformPoint(c));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            }
            // Środek broni nad podstawką (obrót wokół środka); środek liczony raz, żeby broń nie skakała przy wymianie.
            if (_center == Vector3.zero || _session.Path == null) _center = bounds.center;
            _display.localPosition = -_center;

            foreach (var point in _session.Bench.Points())
            {
                var parent = layout.Find(l => l.Item == point.Parent);
                var slot = point.Slot;
                Vector3 local = parent.TransformPoint(slot.Position + slot.Rotation * slot.NotchOffset(DeviceAssembly.Notch(point.Parent, slot.Id))) + offset;
                var zone = DeviceAssembly.ZoneOf(point.Parent, slot.Id);
                if (zone != null)
                {
                    // Wolne miejsce na odcinku: kółko pod środkiem odcinka.
                    zone.Place(zone.Length * 0.5f, 6, 0f, out var zp, out _);
                    local = parent.TransformPoint(zp) + offset;
                }
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = "Mount_" + point.Path;
                sphere.transform.SetParent(_display, false);
                sphere.transform.localScale = Vector3.one * MarkSize;
                var r = sphere.GetComponent<Renderer>();
                if (_material != null) r.sharedMaterial = _material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _marks.Add(new Mark { Point = point, Sphere = sphere.transform, Collider = sphere.GetComponent<Collider>(), Local = local });
            }
            _highlight = Mathf.Clamp(_highlight, 0, Mathf.Max(0, _marks.Count - 1));
            UpdateMarks();
            Physics.SyncTransforms();
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        private static Bounds LocalBounds(Transform part)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                foreach (var c in Corners(mf.sharedMesh.bounds))
                {
                    var p = part.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        private Mark SelectedMark()
        {
            if (_session?.Path == null) return null;
            foreach (var m in _marks) if (m.Point.Path == _session.Path) return m;
            return null;
        }

        /// <summary>Kółka: zajęty punkt na wierzchu swojej części (od strony kamery), pusty w miejscu slotu.</summary>
        private void UpdateMarks()
        {
            if (_display == null) return;
            Vector3 cam = _camera != null ? _camera.transform.position : transform.position + Vector3.up * 1.2f;
            var missing = new HashSet<string>(_session.Assembly.MissingRequired());
            string highlighted = _marks.Count > 0 ? _marks[_highlight].Point.Path : null;
            for (int i = 0; i < _marks.Count; i++)
            {
                var m = _marks[i];
                Vector3 pos = _display.TransformPoint(m.Local);
                if (!m.Point.Empty && _partByPath.TryGetValue(m.Point.Path, out var col))
                {
                    var b = col.bounds;
                    Vector3 toCam = (cam - b.center).normalized;
                    float reach = Mathf.Abs(toCam.x) * b.extents.x + Mathf.Abs(toCam.y) * b.extents.y + Mathf.Abs(toCam.z) * b.extents.z;
                    pos = b.center + toCam * Mathf.Min(reach, 0.05f);
                }
                m.Sphere.position = pos;
                bool selected = m.Point.Path == _session.Path;
                bool hot = m.Point.Path == _hover || (_session.Path == null && m.Point.Path == highlighted);
                Color c = selected ? MarkSelected : hot ? MarkHover
                    : missing.Contains(m.Point.Path) ? MarkMissing : m.Point.Empty ? MarkEmpty : MarkFilled;
                m.Sphere.localScale = Vector3.one * (selected || hot ? MarkSize * 1.5f : MarkSize);
                m.Sphere.gameObject.SetActive(_session.Path == null || selected);
                Tint(m.Sphere.GetComponent<Renderer>(), c);
            }
        }

        private void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor("_BaseColor", c);
            _block.SetColor("_Color", c);
            r.SetPropertyBlock(_block);
        }

        // ---------- Działania (także dla testów) ----------

        /// <summary>Otwiera punkt montażu: pasek wariantów i podgląd na żywo.</summary>
        public bool Open(string path)
        {
            if (_session == null || !_session.Open(path)) return false;
            for (int i = 0; i < _marks.Count; i++) if (_marks[i].Point.Path == path) _highlight = i;
            UpdateMarks();
            return true;
        }

        /// <summary>Następny / poprzedni wariant w otwartym punkcie (pasujący od razu na broni).</summary>
        public bool Cycle(int direction)
        {
            if (_session == null || _session.Path == null) return false;
            bool ok = _session.Cycle(direction);
            if (ok) RebuildDisplay();
            return ok;
        }

        public bool Choose(int index)
        {
            if (_session == null || _session.Path == null) return false;
            bool ok = _session.Select(index);
            if (ok) RebuildDisplay();
            return ok;
        }

        public bool MoveOnRail(int delta)
        {
            if (_session == null) return false;
            bool ok = _session.MoveOnRail(delta);
            if (ok) RebuildDisplay();
            return ok;
        }

        /// <summary>Szyna na odcinku: następna wolna godzina (zegar).</summary>
        public bool TurnClock(int direction)
        {
            if (_session == null) return false;
            bool ok = _session.TurnClock(direction);
            if (ok) RebuildDisplay();
            return ok;
        }

        public bool SetClock(int clock)
        {
            if (_session == null) return false;
            bool ok = _session.SetClock(clock);
            if (ok) RebuildDisplay();
            return ok;
        }

        public bool CycleFastener(int direction)
        {
            if (_session == null) return false;
            bool ok = _session.CycleFastener(direction);
            if (ok) RebuildDisplay();
            return ok;
        }

        public bool SetFastener(FastenerKind kind)
        {
            if (_session == null) return false;
            bool ok = _session.SetFastener(kind);
            if (ok) RebuildDisplay();
            return ok;
        }

        /// <summary>Przesuwa szynę wzdłuż odcinka o <paramref name="meters"/>.</summary>
        public bool MoveAlong(float meters)
        {
            if (_session == null) return false;
            bool ok = _session.MoveAlong(meters);
            if (ok) RebuildDisplay();
            return ok;
        }

        public void Confirm()
        {
            if (_session == null) return;
            _session.Confirm();
            RebuildDisplay();
        }

        public void Cancel()
        {
            if (_session == null) return;
            _session.Cancel();
            RebuildDisplay();
        }

        public void Turn(float degrees) => _yaw = Mathf.Repeat(_yaw + degrees + 180f, 360f) - 180f;

        // ---------- Klatka ----------

        private void Update()
        {
            if (_session == null)
            {
                bool busy = input == null || eye == null || (pockets != null && (pockets.ModeActive || pockets.Busy || pockets.ExternalBusy));
                _focus = busy ? null : FindStation();
                if (_focus != null && pockets != null) pockets.ClaimInteract();
                if (_focus != null && input.InteractPressedThisFrame) Begin(_focus);
                return;
            }
            if (pockets != null) pockets.ExternalBusy = true;
            float dt = Time.deltaTime;
            bool firstFrames = _seatT < 0.2f;
            TickSeat(dt);
            var k = Keyboard.current;
            var mouse = Mouse.current;

            if (!firstFrames) HandleKeys(k, mouse);
            if (_session == null) return;

            if (k != null)
            {
                float axis = (k.eKey.isPressed ? 1f : 0f) - (k.qKey.isPressed ? 1f : 0f);
                if (axis != 0f) Turn(axis * TurnSpeed * dt);
            }
            _hover = null;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) Turn(mouse.delta.ReadValue().x * 0.4f);
                Vector2 pos = mouse.position.ReadValue();
                if (_session.Path == null && !OverPanel(pos))
                {
                    _hover = Pick(pos);
                    if (_hover != null && mouse.leftButton.wasPressedThisFrame && !firstFrames) Open(_hover);
                }
            }
            _turn.localRotation = Quaternion.Slerp(_turn.localRotation, TurnRotation(), 1f - Mathf.Exp(-14f * dt));
            // Przesuwanie szyny trzymanym klawiszem: przebudowa wyglądu najwyżej ~25 razy na sekundę.
            _rebuildTimer -= dt;
            if (_dirty && _rebuildTimer <= 0f) { _dirty = false; _rebuildTimer = 0.04f; RebuildDisplay(); }
            UpdateMarks();
        }

        private void HandleKeys(Keyboard k, Mouse mouse)
        {
            if (k == null) return;
            bool cancel = input != null && input.CancelPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            bool accept = (input != null && input.InteractPressedThisFrame) || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
            if (_session.Path == null)
            {
                if (cancel) { Close(); return; }
                if (_marks.Count > 0)
                {
                    if (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) _highlight = (_highlight + 1) % _marks.Count;
                    if (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) _highlight = (_highlight - 1 + _marks.Count) % _marks.Count;
                    if (accept) Open(_marks[_highlight].Point.Path);
                }
                return;
            }
            if (cancel) { Cancel(); return; }
            if (accept) { Confirm(); return; }
            if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) Cycle(1);
            if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) Cycle(-1);
            if (_session.HasPlacement)
            {
                // Odcinek: W / S płynnie wzdłuż, Z / X godzina, C mocowanie.
                float along = ((k.wKey.isPressed || k.upArrowKey.isPressed) ? 1f : 0f) - ((k.sKey.isPressed || k.downArrowKey.isPressed) ? 1f : 0f);
                if (along != 0f && _session.MoveAlong(along * SlideSpeed * Time.deltaTime)) _dirty = true;
                if (k.zKey.wasPressedThisFrame) TurnClock(-1);
                if (k.xKey.wasPressedThisFrame) TurnClock(1);
                if (k.cKey.wasPressedThisFrame) CycleFastener(1);
            }
            else
            {
                if (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame) MoveOnRail(1);
                if (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame) MoveOnRail(-1);
            }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.1f) Cycle(-1);
                else if (wheel < -0.1f) Cycle(1);
            }
        }

        private Quaternion TurnRotation()
        {
            Vector3 right = Vector3.Cross(Vector3.up, Flat(SeatPoint.forward));
            // Lufa w prawo od gracza: do gracza zwrócony prawy bok broni (okno wyrzutowe).
            return Quaternion.AngleAxis(_yaw, Vector3.up) * Quaternion.LookRotation(right, Vector3.up);
        }

        private void TickSeat(float dt)
        {
            _seatT = Mathf.Min(1f, _seatT + dt / SeatTime);
            float k = Mathf.SmoothStep(0f, 1f, _seatT);
            if (_motor != null) _motor.Teleport(Vector3.Lerp(_seatFrom, _seatTo, k));
            _gaze = Vector3.Lerp(_gaze, GazeTarget(), 1f - Mathf.Exp(-8f * dt));
            if (_look != null)
            {
                _look.SetBodyYaw(Mathf.LerpAngle(_yawFrom, _yawTo, k));
                _look.SetInspectTarget(Vector3.Lerp(_gazeFrom, _gaze, k));
            }
        }

        private string Pick(Vector2 screen)
        {
            if (_camera == null) return null;
            var ray = _camera.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 3f, ~0, QueryTriggerInteraction.Collide);
            string mark = null, part = null;
            float bestMark = float.MaxValue, bestPart = float.MaxValue;
            foreach (var h in hits)
            {
                foreach (var m in _marks)
                    if (m.Collider == h.collider && h.distance < bestMark) { bestMark = h.distance; mark = m.Point.Path; }
                if (_partPaths.TryGetValue(h.collider, out var path) && h.distance < bestPart) { bestPart = h.distance; part = path; }
            }
            return mark ?? part;
        }

        private GunsmithStation FindStation()
        {
            var hits = Physics.RaycastAll(eye.position, eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore);
            GunsmithStation best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h.collider.GetComponentInParent<GunsmithStation>();
            }
            return best;
        }

        // ---------- Ekran ----------

        private const float StatsWidth = 300f, CardWidth = 190f, CardHeight = 64f;

        private bool OverPanel(Vector2 mouse)
        {
            float y = Screen.height - mouse.y; // GUI liczy od góry
            return (mouse.x < StatsWidth + 20f && y > Screen.height - 220f) || y > Screen.height - CardHeight - 70f
                || (_clockRect.width > 0f && _clockRect.Contains(new Vector2(mouse.x, y)))
                || (_rulerRect.width > 0f && _rulerRect.Contains(new Vector2(mouse.x, y)));
        }

        private void Styles()
        {
            if (_title != null) return;
            _white = Texture2D.whiteTexture;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true, normal = { textColor = new Color(0.92f, 0.92f, 0.86f) } };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, richText = true, normal = { textColor = new Color(0.72f, 0.72f, 0.66f) } };
            _hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            _label = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleLeft, richText = true, padding = new RectOffset(6, 6, 3, 3) };
            _card = new GUIStyle(GUI.skin.button) { fontSize = 13, wordWrap = true, richText = true, alignment = TextAnchor.MiddleCenter };
            _cardOn = new GUIStyle(_card) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.3f) } };
            _cardOff = new GUIStyle(_card) { normal = { textColor = new Color(0.55f, 0.55f, 0.55f) } };
        }

        private void OnGUI()
        {
            Styles();
            if (_session == null)
            {
                if (_focus != null) GUI.Label(new Rect(0, Screen.height * 0.5f + 24f, Screen.width, 24), $"{_focus.Label}: F – usiądź", _hint);
                return;
            }
            GUI.Label(new Rect(20f, 14f, Screen.width - 40f, 30f), $"{_station.Label}: {(weapon != null ? weapon.PresetName : "")}" +
                (_session.Changed ? " (zmieniona)" : ""), _title);
            var missing = _session.Bench.MissingLabels();
            if (missing.Count > 0)
                GUI.Label(new Rect(20f, 44f, Screen.width - 40f, 22f), $"<color=#ff7060>Brak: {string.Join(", ", missing)}. Bez tego broń nie strzeli.</color>", _text);

            _clockRect = default;
            _rulerRect = default;
            if (_session.Path == null) DrawLabels();
            else { DrawChoices(); DrawClock(); DrawRuler(); }
            DrawStats();
            if (!string.IsNullOrEmpty(_session.Message))
                GUI.Label(new Rect(20f, 68f, Screen.width - 40f, 22f), _session.Message, _small);
            string hint = _session.Path == null
                ? "LPM albo W / S + F: wybierz punkt   Q / E, PPM: obróć broń   Esc: wstań"
                : "A / D, kółko: wariant (od razu na broni)   " + (RailPoint() ? "W / S: przesuń po szynie   " : "") +
                  (_session.HasPlacement ? "W / S: przesuń wzdłuż   Z / X, zegar: godzina   C: mocowanie   " : "") +
                  "F / Enter: zostaw   Esc: wróć do poprzedniej";
            GUI.Label(new Rect(0f, Screen.height - 26f, Screen.width, 22f), hint, _small);
        }

        private bool RailPoint()
        {
            var p = _session.Point;
            return p.Valid && p.Slot.IsRail && p.Current != null;
        }

        /// <summary>Podpisy punktów montażu w dwóch kolumnach po bokach broni, z linią do kółka.</summary>
        private void DrawLabels()
        {
            if (_camera == null) return;
            var items = new List<(Vector2 at, Mark mark, int index)>();
            for (int i = 0; i < _marks.Count; i++)
            {
                var sp = _camera.WorldToScreenPoint(_marks[i].Sphere.position);
                if (sp.z <= 0f) continue;
                items.Add((new Vector2(sp.x, Screen.height - sp.y), _marks[i], i));
            }
            if (items.Count == 0) return;
            float mid = 0f;
            foreach (var it in items) mid += it.at.x;
            mid /= items.Count;
            const float w = 230f, h = 24f, gap = 3f;
            foreach (bool left in new[] { true, false })
            {
                var side = items.FindAll(it => (it.at.x < mid) == left);
                side.Sort((a, b) => a.at.y.CompareTo(b.at.y));
                float minX = float.MaxValue, maxX = float.MinValue;
                foreach (var it in items) { minX = Mathf.Min(minX, it.at.x); maxX = Mathf.Max(maxX, it.at.x); }
                float x = left ? Mathf.Max(10f, minX - w - 60f) : Mathf.Min(Screen.width - w - 10f, maxX + 60f);
                float lastY = -999f;
                foreach (var it in side)
                {
                    float y = Mathf.Max(it.at.y - h * 0.5f, lastY + h + gap);
                    lastY = y;
                    var rect = new Rect(x, y, w, h);
                    var p = it.mark.Point;
                    bool hot = it.index == _highlight || p.Path == _hover;
                    string state = p.Empty ? (p.Slot.Required ? "<color=#ff7060>brak</color>" : p.Slot.IsZone ? "<color=#9a9a9a>+ dodaj szynę</color>" : "<color=#9a9a9a>pusto</color>")
                        : DeviceAssembly.PartOf(p.Current).DisplayName;
                    if (!p.Empty && p.Slot.IsZone)
                    {
                        var pl = DeviceAssembly.Placement(p.Parent, p.Slot.Id);
                        state += $" <color=#b0b0a0>(godz. {RailZone.ClockLabel(pl.Clock)}, {FastenerSpec.For(pl.Fastener).DisplayName})</color>";
                    }
                    Line(new Vector2(left ? rect.xMax : rect.x, rect.center.y), it.at, hot ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, 0.45f));
                    var old = GUI.color;
                    if (hot) GUI.color = new Color(1f, 0.9f, 0.5f);
                    if (GUI.Button(rect, $"<b>{p.Label}</b>: {state}", _label)) Open(p.Path);
                    GUI.color = old;
                }
            }
        }

        /// <summary>Pasek wariantów na dole (jak na stole z wymianą komponentów): wybrany na środku.</summary>
        private void DrawChoices()
        {
            var choices = _session.Choices;
            var point = _session.Point;
            float y = Screen.height - CardHeight - 40f;
            GUI.Label(new Rect(0f, y - 54f, Screen.width, 28f), point.Label, new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter });
            var chosen = _session.Choice;
            string desc = chosen.IsEmpty ? (point.Slot.Required ? "Bez tej części broń nie strzeli." : "Puste miejsce.")
                : chosen.Fits ? chosen.Definition?.Description : $"<color=#ff9080>{chosen.Reason}</color>";
            if (RailPoint())
                desc += $"  (ząbek {DeviceAssembly.Notch(point.Parent, point.Slot.Id) + 1} z {DeviceAssembly.MaxNotch(point.Parent, point.Slot.Id) + 1})";
            GUI.Label(new Rect(Screen.width * 0.2f, y - 26f, Screen.width * 0.6f, 24f), desc ?? "", new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter });

            int visible = Mathf.Max(1, Mathf.Min(choices.Count, Mathf.FloorToInt((Screen.width - 40f) / (CardWidth + 8f))));
            int first = Mathf.Clamp(_session.Index - visible / 2, 0, Mathf.Max(0, choices.Count - visible));
            float total = visible * (CardWidth + 8f) - 8f;
            float x = (Screen.width - total) * 0.5f;
            for (int i = first; i < Mathf.Min(choices.Count, first + visible); i++)
            {
                var c = choices[i];
                var style = i == _session.Index ? _cardOn : c.Fits ? _card : _cardOff;
                string sub = !c.Fits ? "nie pasuje" : c.IsEmpty ? "zdejmij" : i == 0 ? "założone" : DeltaText(c);
                if (GUI.Button(new Rect(x, y, CardWidth, CardHeight), $"{c.Name}\n<size=11>{sub}</size>", style)) Choose(i);
                x += CardWidth + 8f;
            }
        }

        private Rect _clockRect;
        private static readonly Color ClockFree = new Color(0.9f, 0.9f, 0.85f);
        private static readonly Color ClockBlocked = new Color(0.45f, 0.45f, 0.45f);
        private static readonly Color ClockTaken = new Color(0.95f, 0.35f, 0.3f);
        private static readonly Color ClockNow = new Color(1f, 0.8f, 0.15f);

        /// <summary>
        /// Zegar obok wybranej szyny na odcinku (widok od kolby wzdłuż lufy): przekrój łoża / lufy, godziny do kliknięcia
        /// (szare: niedozwolone, czerwone: zderzenie z inną szyną), suwak położenia wzdłuż i przyciski mocowania.
        /// </summary>
        private void DrawClock()
        {
            if (!_session.HasPlacement || _camera == null) return;
            var zone = _session.Zone;
            var placement = _session.Placement;
            var mark = SelectedMark();
            Vector2 anchor = new Vector2(Screen.width * 0.7f, Screen.height * 0.4f);
            if (mark != null)
            {
                var sp = _camera.WorldToScreenPoint(mark.Sphere.position);
                if (sp.z > 0f) anchor = new Vector2(sp.x + 200f, Screen.height - sp.y);
            }
            const float radius = 74f, w = 250f, h = 300f;
            anchor.x = Mathf.Clamp(anchor.x, w * 0.5f + 10f, Screen.width - w * 0.5f - 10f);
            anchor.y = Mathf.Clamp(anchor.y, radius + 52f + 90f, Mathf.Max(radius + 142f, Screen.height - CardHeight - 110f - (h - radius - 52f)));
            _clockRect = new Rect(anchor.x - w * 0.5f, anchor.y - radius - 52f, w, h);
            GUI.Box(_clockRect, GUIContent.none);
            GUI.Label(new Rect(_clockRect.x, _clockRect.y + 4f, w, 20f), $"<b>{zone.DisplayName}</b>: widok od kolby", new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
            Vector2 c = new Vector2(anchor.x, anchor.y);

            // Przekrój (z tablicy odległości powierzchni) w skali tarczy.
            float maxR = 0.0001f;
            for (int i = 0; i < RailZone.Clocks; i++)
                maxR = Mathf.Max(maxR, zone.SupportOver(placement.Along, placement.Along + 0.001f, i));
            float scale = radius * 0.45f / maxR;
            Vector2 P(int clock, float r) { var d = SectionFrame.AngleDirection(RailZone.ClockAngle(clock)); return c + new Vector2(d.x, -d.y) * r; }
            for (int i = 0; i < RailZone.Clocks; i++)
                Line(P(i, zone.SupportOver(placement.Along, placement.Along + 0.001f, i) * scale),
                    P(i + 1, zone.SupportOver(placement.Along, placement.Along + 0.001f, i + 1) * scale), new Color(0.8f, 0.8f, 0.75f, 0.8f));
            // Wskazówka do szyny.
            float rr = zone.SupportOver(placement.Along, placement.Along + 0.001f, placement.Clock) * scale;
            Line(c, P(placement.Clock, radius - 16f), new Color(1f, 0.8f, 0.15f, 0.7f));
            var railAt = P(placement.Clock, rr + 4f);
            Fill(new Rect(railAt.x - 5f, railAt.y - 5f, 10f, 10f), ClockNow);

            for (int i = 0; i < RailZone.Clocks; i++)
            {
                var at = P(i, radius);
                bool now = i == placement.Clock;
                bool free = now || _session.ClockFree(i, out _);
                Color col = now ? ClockNow : !zone.AllowsClock(i) ? ClockBlocked : free ? ClockFree : ClockTaken;
                var old = GUI.color;
                GUI.color = col;
                if (GUI.Button(new Rect(at.x - 14f, at.y - 12f, 28f, 24f), RailZone.ClockLabel(i), _card) && !now && free) SetClock(i);
                GUI.color = old;
            }

            // Wzdłuż: suwak (cm od początku odcinka).
            float y = anchor.y + radius + 18f;
            float max = zone.MaxAlong(DeviceAssembly.PartOf(_session.Point.Current).RailFootprint);
            GUI.Label(new Rect(_clockRect.x + 10f, y, w - 20f, 18f), $"Wzdłuż: {placement.Along * 100f:0.0} / {max * 100f:0.0} cm (W / S)", _small);
            float slid = GUI.HorizontalSlider(new Rect(_clockRect.x + 10f, y + 20f, w - 20f, 14f), placement.Along, 0f, Mathf.Max(0.0001f, max));
            if (Mathf.Abs(slid - placement.Along) > 0.0005f) MoveAlong(slid - placement.Along);

            // Mocowanie.
            y += 40f;
            float x = _clockRect.x + 6f;
            foreach (var kind in zone.AllowedFasteners())
            {
                var spec = FastenerSpec.For(kind);
                var style = kind == placement.Fastener ? _cardOn : _card;
                if (GUI.Button(new Rect(x, y, 78f, 22f), $"<size=10>{spec.DisplayName}</size>", style) && kind != placement.Fastener) SetFastener(kind);
                x += 80f;
                if (x + 78f > _clockRect.xMax) { x = _clockRect.x + 6f; y += 24f; }
            }
        }

        private Rect _rulerRect;

        /// <summary>
        /// Linijka ząbków przy dodatku na szynie: pola co ząbek (10 mm), zajęte przez dodatek na żółto, klik albo W / S
        /// przestawia o skok. Przy chwycie przednim napis, czy dłoń go trzyma (godz. 6–9 i w zasięgu), czy zostaje na łożu.
        /// </summary>
        private void DrawRuler()
        {
            if (!RailPoint() || _camera == null) return;
            var point = _session.Point;
            var slot = point.Slot;
            var part = DeviceAssembly.PartOf(point.Current);
            int cells = Mathf.Max(1, Mathf.RoundToInt(slot.RailLength / slot.RailPitch));
            int span = Mathf.Clamp(Mathf.CeilToInt(part.RailFootprint / slot.RailPitch - 0.001f), 1, cells);
            int notch = DeviceAssembly.Notch(point.Parent, slot.Id);
            int max = DeviceAssembly.MaxNotch(point.Parent, slot.Id);
            float cell = Mathf.Clamp(300f / cells, 10f, 22f);
            float w = Mathf.Max(260f, cells * cell + 80f), h = 74f;
            Vector2 anchor = new Vector2(Screen.width * 0.7f, Screen.height * 0.35f);
            var mark = SelectedMark();
            if (mark != null)
            {
                var sp = _camera.WorldToScreenPoint(mark.Sphere.position);
                if (sp.z > 0f) anchor = new Vector2(sp.x + 60f, Screen.height - sp.y - 110f);
            }
            anchor.x = Mathf.Clamp(anchor.x, 10f, Screen.width - w - 10f);
            anchor.y = Mathf.Clamp(anchor.y, 90f, Screen.height - CardHeight - 120f - h);
            _rulerRect = new Rect(anchor.x, anchor.y, w, h);
            GUI.Box(_rulerRect, GUIContent.none);
            GUI.Label(new Rect(anchor.x + 8f, anchor.y + 4f, w - 16f, 18f),
                $"<b>Na szynie</b>: ząbek {notch + 1} z {max + 1} (W / S, klik)", _small);

            float x0 = anchor.x + 40f, y = anchor.y + 26f;
            if (GUI.Button(new Rect(anchor.x + 8f, y, 26f, 20f), "◀", _card)) MoveOnRail(-1);
            for (int i = 0; i < cells; i++)
            {
                bool taken = i >= notch && i < notch + span;
                bool reachable = i <= max + span - 1;
                Fill(new Rect(x0 + i * cell + 1f, y, cell - 2f, 20f),
                    taken ? new Color(1f, 0.8f, 0.15f, 0.9f) : reachable ? new Color(1f, 1f, 1f, 0.25f) : new Color(1f, 1f, 1f, 0.08f));
                if (GUI.Button(new Rect(x0 + i * cell, y, cell, 20f), GUIContent.none, GUIStyle.none) && !taken)
                    MoveOnRail(Mathf.Clamp(i < notch ? i : i - span + 1, 0, max) - notch);
            }
            if (GUI.Button(new Rect(x0 + cells * cell + 6f, y, 26f, 20f), "▶", _card)) MoveOnRail(1);

            if (part.TryGetAnchor(WeaponAnchors.LeftGrip, out _))
            {
                bool held = WeaponGrips.HoldsForegrip(_session.Assembly.Layout());
                GUI.Label(new Rect(anchor.x + 8f, y + 24f, w - 16f, 18f), held
                    ? "<color=#80e080>Lewa dłoń trzyma chwyt</color>"
                    : "<color=#ff9080>Dłoń zostaje na łożu (chwyt poza godz. 6–9 albo za daleko)</color>", _small);
            }
        }

        private static string DeltaText(GunsmithChoice c)
        {
            float m = GunsmithSession.MassOf(c.Definition);
            return m > 0f ? $"{m:0.00} kg" : "";
        }

        private void DrawStats()
        {
            var now = _session.Now;
            var before = _session.Before;
            float x = 20f, y = Screen.height - 220f;
            GUI.Box(new Rect(x - 8f, y - 8f, StatsWidth + 16f, 176f), GUIContent.none);
            Stat(ref y, x, "Masa", now.Mass, before.Mass, 2f, 5f, "0.00", " kg", lowerBetter: true);
            Stat(ref y, x, "Długość", now.Length * 100f, before.Length * 100f, 60f, 110f, "0", " cm", lowerBetter: true);
            Stat(ref y, x, "Ergonomia", now.Ergonomics, before.Ergonomics, 0f, 100f, "0", "", lowerBetter: false);
            Stat(ref y, x, "Odrzut", now.Recoil * 100f, before.Recoil * 100f, 50f, 130f, "0", "%", lowerBetter: true);
            Stat(ref y, x, "Niezawodność", now.Reliability * 100f, before.Reliability * 100f, 50f, 150f, "0", "%", lowerBetter: false);
        }

        private void Stat(ref float y, float x, string name, float now, float before, float min, float max, string format, string unit, bool lowerBetter)
        {
            float d = now - before;
            bool same = Mathf.Abs(d) < (format == "0.00" ? 0.005f : 0.5f);
            string delta = same ? "" : $" <color={((d < 0f) == lowerBetter ? "#80e080" : "#ff8070")}>{(d > 0f ? "+" : "−")}{Mathf.Abs(d).ToString(format)}</color>";
            GUI.Label(new Rect(x, y, StatsWidth, 18f), $"{name}: {now.ToString(format)}{unit}{delta}", _text);
            y += 18f;
            float t = Mathf.InverseLerp(min, max, now), tb = Mathf.InverseLerp(min, max, before);
            var bar = new Rect(x, y, StatsWidth, 6f);
            Fill(bar, new Color(1f, 1f, 1f, 0.15f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Min(t, tb), bar.height), new Color(0.85f, 0.85f, 0.8f));
            if (!same)
            {
                bool better = (d < 0f) == lowerBetter;
                float a = Mathf.Min(t, tb), b = Mathf.Max(t, tb);
                Fill(new Rect(bar.x + bar.width * a, bar.y, bar.width * (b - a), bar.height), better ? new Color(0.4f, 0.85f, 0.4f) : new Color(0.95f, 0.4f, 0.3f));
            }
            y += 14f;
        }

        private void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        private void Line(Vector2 a, Vector2 b, Color c)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1f) return;
            var matrix = GUI.matrix;
            var old = GUI.color;
            GUI.color = c;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - 1f, len, 2f), _white);
            GUI.matrix = matrix;
            GUI.color = old;
        }
    }
}
