using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Debugging
{
    /// <summary>
    /// Gracz przy stole do broni (<see cref="WeaponBenchStation"/>): spojrzenie na stół + F – siada, broń z rąk kładzie się
    /// na blacie (ta sama broń, te same egzemplarze części). Kółka na broni to punkty montażu: LPM na kółku albo na części
    /// wybiera punkt, panel po prawej pokazuje, co jest założone i co ze skrzyni pasuje (i co nie, z powodem).
    /// Klik w część z listy podmienia ją od razu na modelu. A / D albo PPM z ruchem myszy obraca broń, Esc albo F – wstaje,
    /// a broń wraca do rąk przebudowana. Logika w <see cref="PartBench"/>.
    /// </summary>
    public sealed class WeaponBench : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Zasięg wzroku do stołu (m).")]
        public float Reach = 2.5f;
        [Tooltip("Wysokość osi lufy nad blatem (magazynek musi się zmieścić).")]
        public float StandHeight = 0.27f;
        [Tooltip("Obrót broni klawiszami A / D (°/s).")]
        public float TurnSpeed = 140f;

        private static readonly Color MarkFilled = new Color(0.75f, 0.85f, 0.75f);
        private static readonly Color MarkEmpty = new Color(0.55f, 0.55f, 0.55f);
        private static readonly Color MarkMissing = new Color(0.95f, 0.25f, 0.2f);
        private static readonly Color MarkHover = Color.white;
        private static readonly Color MarkSelected = new Color(1f, 0.8f, 0.15f);
        private const float MarkSize = 0.018f, SeatTime = 0.45f;

        private WeaponBenchStation _focus, _station;
        private PartBench _bench;
        private LookController _look;
        private PlayerMotor _motor;
        private WeaponHandler _handler;
        private Camera _camera;
        private Transform _root, _turn, _display;
        private readonly Dictionary<Collider, string> _partPaths = new Dictionary<Collider, string>();
        private readonly Dictionary<string, Collider> _partByPath = new Dictionary<string, Collider>();
        private readonly List<(BenchPoint point, Transform mark, Collider col, Vector3 local)> _marks = new List<(BenchPoint, Transform, Collider, Vector3)>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private Material _material;
        private float _yaw, _seatT;
        private bool _slung, _wasCrouched, _changed;
        private Vector3 _seatFrom, _seatTo, _gazeFrom;
        private float _yawFrom, _yawTo;
        private string _selected, _hover, _hoverOption;
        private string _message = "";
        private float _mass, _length;
        private List<string> _missing = new List<string>();
        private Vector2 _scroll;
        private GUIStyle _title, _text, _small, _button, _hint;

        public bool IsOpen => _bench != null;
        public PartBench Bench => _bench;
        public WeaponBenchStation Focus => _focus;
        public string Selected => _selected;
        public string Message => _message;
        public Transform Display => _display;
        public float DisplayYaw => _yaw;
        public float Mass => _mass;
        public float Length => _length;
        public IReadOnlyList<string> Missing => _missing;
        /// <summary>Wynik po wstaniu od stołu (komunikat na ekranie).</summary>
        public string LastResult { get; private set; } = "";
        public int MarkCount => _marks.Count;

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
        public bool Begin(WeaponBenchStation station)
        {
            if (station == null || weapon == null || weapon.Assembly == null) { _message = "Brak broni z podzespołów"; return false; }
            Close();
            if (_look == null) Start();
            _station = station;
            _bench = new PartBench(weapon.Assembly, station.Stash);
            _material = equipment != null ? equipment.GreyboxMaterial : weapon.BodyMaterial;
            _camera = _look != null && _look.CameraTransform != null ? _look.CameraTransform.GetComponent<Camera>() : Camera.main;
            _selected = null; _hover = null; _changed = false; _yaw = 0f;
            _message = $"Na stole: {weapon.PresetName}. Kliknij kółko albo część.";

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
            if (_bench == null) return;
            var missing = _bench.MissingLabels();
            _bench = null;
            if (_root != null) Destroy(_root.gameObject);
            _root = _turn = _display = null;
            _partPaths.Clear(); _partByPath.Clear(); _marks.Clear();
            HideWeapon(false);
            if (weapon != null)
            {
                if (_changed) weapon.MarkCustom();
                weapon.Rebuild();
            }
            LastResult = missing.Count > 0 ? $"Broń niekompletna (brak: {string.Join(", ", missing)}): nie strzeli"
                : _changed ? "Broń złożona po swojemu" : "Broń bez zmian";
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

        private void Sit()
        {
            var seat = _station.Seat != null ? _station.Seat : _station.transform;
            _seatT = 0f;
            _seatFrom = transform.position;
            _seatTo = new Vector3(seat.position.x, transform.position.y, seat.position.z);
            _yawFrom = _look != null ? _look.State.BodyYaw : transform.eulerAngles.y;
            _yawTo = seat.eulerAngles.y;
            var cam = _look != null && _look.CameraTransform != null ? _look.CameraTransform : transform;
            _gazeFrom = cam.position + cam.forward;
            if (_motor != null) { _wasCrouched = _motor.Crouched; _motor.ExternalControl = true; _motor.SetCrouched(true); }
            if (_look != null) _look.BeginInspect(_gazeFrom);
        }

        /// <summary>Punkt, w który patrzy gracz: środek broni, przesunięty w prawo, żeby broń była po lewej od panelu.</summary>
        private Vector3 GazeTarget()
        {
            var seat = _station.Seat != null ? _station.Seat : _station.transform;
            Vector3 right = Vector3.Cross(Vector3.up, Flat(seat.forward));
            return _turn.position + right * 0.22f + Vector3.down * 0.05f;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        // ---------- Broń na blacie ----------

        private void BuildDisplay()
        {
            var seat = _station.Seat != null ? _station.Seat : _station.transform;
            Vector3 top = _station.Top != null ? _station.Top.position : _station.transform.position + Vector3.up;
            _root = new GameObject("WeaponBenchDisplay").transform;
            _root.position = top;
            // Podstawka pod bronią (żeby nie wisiała w powietrzu).
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(stand.GetComponent<Collider>());
            stand.name = "Stand";
            stand.transform.SetParent(_root, false);
            stand.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            stand.transform.localScale = new Vector3(0.25f, 0.01f, 0.25f);
            if (_material != null) stand.GetComponent<Renderer>().sharedMaterial = _material;
            Tint(stand.GetComponent<Renderer>(), new Color(0.25f, 0.22f, 0.18f));
            // Słupek podstawki do spodu broni (broń leży na podstawce, nie wisi nad blatem).
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(post.GetComponent<Collider>());
            post.name = "Post";
            post.transform.SetParent(_root, false);
            float postHeight = Mathf.Max(0.02f, StandHeight - 0.08f);
            post.transform.localPosition = new Vector3(0f, postHeight * 0.5f, 0f);
            post.transform.localScale = new Vector3(0.03f, postHeight * 0.5f, 0.03f);
            if (_material != null) post.GetComponent<Renderer>().sharedMaterial = _material;
            Tint(post.GetComponent<Renderer>(), new Color(0.25f, 0.22f, 0.18f));

            _turn = new GameObject("Turntable").transform;
            _turn.SetParent(_root, false);
            _turn.position = top + Vector3.up * StandHeight;
            Vector3 right = Vector3.Cross(Vector3.up, Flat(seat.forward));
            // Lufa w prawo od gracza: do gracza zwrócony prawy bok broni (okno wyrzutowe).
            _turn.rotation = Quaternion.LookRotation(right, Vector3.up);
            RebuildDisplay();
        }

        private void RebuildDisplay()
        {
            if (_turn == null) return;
            if (_display != null) Destroy(_display.gameObject);
            _partPaths.Clear(); _partByPath.Clear(); _marks.Clear();
            _display = new GameObject("Weapon").transform;
            _display.SetParent(_turn, false);

            var layout = _bench.Assembly.Layout();
            var offset = ModularWeapon.ButtOffset(layout);
            var built = DeviceVisuals.Build(layout, _display, offset, _material, weapon != null ? weapon.AccentMaterial : _material);
            var bounds = new Bounds();
            bool any = false;
            foreach (var (part, go) in built)
            {
                var box = LocalBounds(go.transform);
                if (box.size == Vector3.zero) continue;
                var col = go.AddComponent<BoxCollider>();
                col.center = box.center;
                col.size = box.size + Vector3.one * 0.004f;
                if (part.Path.Length > 0) { _partPaths[col] = part.Path; _partByPath[part.Path] = col; }
                foreach (var c in Corners(box))
                {
                    var p = _display.InverseTransformPoint(go.transform.TransformPoint(c));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            }
            // Środek broni nad środkiem blatu (obrót wokół środka).
            _display.localPosition = -bounds.center;

            foreach (var point in _bench.Points())
            {
                var parent = layout.Find(l => l.Item == point.Parent);
                Vector3 local = parent.TransformPoint(point.Slot.Position) + offset;
                var mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mark.name = "Mount_" + point.Path;
                mark.transform.SetParent(_display, false);
                mark.transform.localScale = Vector3.one * MarkSize;
                var r = mark.GetComponent<Renderer>();
                if (_material != null) r.sharedMaterial = _material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _marks.Add((point, mark.transform, mark.GetComponent<Collider>(), local));
            }
            UpdateSummary();
            UpdateMarks();
            Physics.SyncTransforms();
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        /// <summary>Obrys siatek części w jej układzie (model albo klocki).</summary>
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

        private void UpdateSummary()
        {
            var a = _bench.Assembly;
            var layout = a.Layout();
            _mass = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Mass, 0f);
            _length = ModularWeapon.LengthOf(layout);
            _missing = _bench.MissingLabels();
        }

        /// <summary>Kółka: zajęty punkt na wierzchu swojej części (od strony kamery), pusty w miejscu slotu.</summary>
        private void UpdateMarks()
        {
            Vector3 cam = _camera != null ? _camera.transform.position : transform.position + Vector3.up * 1.2f;
            var required = new HashSet<string>(_bench.Assembly.MissingRequired());
            foreach (var (point, mark, _, local) in _marks)
            {
                Vector3 pos = _display.TransformPoint(local);
                if (!point.Empty && _partByPath.TryGetValue(point.Path, out var col))
                {
                    var b = col.bounds;
                    Vector3 toCam = (cam - b.center).normalized;
                    float reach = Mathf.Abs(toCam.x) * b.extents.x + Mathf.Abs(toCam.y) * b.extents.y + Mathf.Abs(toCam.z) * b.extents.z;
                    pos = b.center + toCam * Mathf.Min(reach, 0.06f);
                }
                mark.position = pos;
                Color c = point.Path == _selected ? MarkSelected
                    : point.Path == _hover ? MarkHover
                    : required.Contains(point.Path) ? MarkMissing
                    : point.Empty ? MarkEmpty : MarkFilled;
                mark.localScale = Vector3.one * (point.Path == _selected || point.Path == _hover ? MarkSize * 1.5f : MarkSize);
                Tint(mark.GetComponent<Renderer>(), c);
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

        public bool Select(string path)
        {
            if (_bench == null || !_bench.Point(path).Valid) return false;
            _selected = path;
            _scroll = Vector2.zero;
            return true;
        }

        /// <summary>Zakłada część ze skrzyni w wybranym punkcie (podmiana od razu na modelu).</summary>
        public bool Install(ItemInstance part)
        {
            if (_bench == null || _selected == null) return false;
            bool ok = _bench.Install(_bench.Point(_selected), part, out _message);
            if (ok) { _changed = true; RebuildDisplay(); }
            return ok;
        }

        public bool RemoveSelected()
        {
            if (_bench == null || _selected == null) return false;
            bool ok = _bench.Remove(_bench.Point(_selected), out _message);
            if (ok) { _changed = true; RebuildDisplay(); }
            return ok;
        }

        /// <summary>Obraca broń na blacie (stopnie).</summary>
        public void Turn(float degrees) => _yaw = Mathf.Repeat(_yaw + degrees + 180f, 360f) - 180f;

        // ---------- Klatka ----------

        private void Update()
        {
            if (_bench == null)
            {
                bool busy = input == null || eye == null || (pockets != null && (pockets.ModeActive || pockets.Busy || pockets.ExternalBusy));
                _focus = busy ? null : FindStation();
                if (_focus != null && input.InteractPressedThisFrame && !Begin(_focus)) LastResult = _message;
                return;
            }
            if (pockets != null) pockets.ExternalBusy = true;
            float dt = Time.deltaTime;
            TickSeat(dt);
            if (input != null && (input.CancelPressedThisFrame || input.InteractPressedThisFrame)) { Close(); return; }

            var k = Keyboard.current;
            if (k != null)
            {
                float axis = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
                if (axis != 0f) Turn(axis * TurnSpeed * dt);
            }
            var mouse = Mouse.current;
            _hover = null;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) Turn(mouse.delta.ReadValue().x * 0.4f);
                Vector2 pos = mouse.position.ReadValue();
                if (pos.x < Screen.width - PanelWidth())
                {
                    _hover = Pick(pos);
                    if (_hover != null && mouse.leftButton.wasPressedThisFrame) Select(_hover);
                }
            }
            _turn.localRotation = Quaternion.Slerp(_turn.localRotation, TurnRotation(), 1f - Mathf.Exp(-14f * dt));
            UpdateMarks();
        }

        private Quaternion TurnRotation()
        {
            var seat = _station.Seat != null ? _station.Seat : _station.transform;
            Vector3 right = Vector3.Cross(Vector3.up, Flat(seat.forward));
            return Quaternion.AngleAxis(_yaw, Vector3.up) * Quaternion.LookRotation(right, Vector3.up);
        }

        private void TickSeat(float dt)
        {
            _seatT = Mathf.Min(1f, _seatT + dt / SeatTime);
            float k = Mathf.SmoothStep(0f, 1f, _seatT);
            if (_motor != null) _motor.Teleport(Vector3.Lerp(_seatFrom, _seatTo, k));
            if (_look != null)
            {
                _look.SetBodyYaw(Mathf.LerpAngle(_yawFrom, _yawTo, k));
                _look.SetInspectTarget(Vector3.Lerp(_gazeFrom, GazeTarget(), k));
            }
        }

        /// <summary>Punkt pod kursorem: kółko, a bez kółka część (ścieżka jej slotu). Null = nic.</summary>
        private string Pick(Vector2 screen)
        {
            if (_camera == null) return null;
            var ray = _camera.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 3f, ~0, QueryTriggerInteraction.Collide);
            string best = null;
            float bestMark = float.MaxValue, bestPart = float.MaxValue;
            string part = null;
            foreach (var h in hits)
            {
                foreach (var m in _marks)
                    if (m.col == h.collider && h.distance < bestMark) { bestMark = h.distance; best = m.point.Path; }
                if (_partPaths.TryGetValue(h.collider, out var path) && h.distance < bestPart) { bestPart = h.distance; part = path; }
            }
            return best ?? part;
        }

        private WeaponBenchStation FindStation()
        {
            var hits = Physics.RaycastAll(eye.position, eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore);
            WeaponBenchStation best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h.collider.GetComponentInParent<WeaponBenchStation>();
            }
            return best;
        }

        // ---------- Ekran ----------

        private static float PanelWidth() => Mathf.Clamp(Screen.width * 0.3f, 320f, 470f);

        private void Styles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = Color.white } };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.9f, 0.9f, 0.85f) } };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.7f, 0.7f, 0.65f) } };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            _hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
        }

        private void OnGUI()
        {
            Styles();
            if (_bench == null)
            {
                float y = Screen.height * 0.5f + 24f;
                if (_focus != null) GUI.Label(new Rect(0, y, Screen.width, 24), $"{_focus.Label}: F – usiądź", _hint);
                return;
            }
            float w = PanelWidth();
            var area = new Rect(Screen.width - w - 10f, 10f, w, Screen.height - 20f);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 8f, area.width - 20f, area.height - 16f));
            GUILayout.Label($"{_station.Label}: {weapon.PresetName}{(_changed ? " (zmieniona)" : "")}", _title);
            GUILayout.Label($"Masa {_mass:0.00} kg, długość {_length * 100f:0} cm", _text);
            if (_missing.Count > 0) GUILayout.Label($"<color=#ff7060>Brak: {string.Join(", ", _missing)}. Bez tego broń nie strzeli.</color>", Rich(_text));
            GUILayout.Space(6f);
            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label("Punkty montażu", _small);
            foreach (var point in _bench.Points())
            {
                string state = point.Empty ? (point.Slot.Required ? "<color=#ff7060>pusto (potrzebne)</color>" : "pusto") : DeviceAssembly.PartOf(point.Current).Label;
                string label = $"{(point.Path == _selected ? "▶ " : "")}{point.Label}: {state}";
                if (GUILayout.Button(label, Rich(_button))) Select(point.Path);
            }

            if (_selected != null)
            {
                var point = _bench.Point(_selected);
                GUILayout.Space(8f);
                GUILayout.Label(point.Label, _title);
                var current = DeviceAssembly.PartOf(point.Current);
                if (current != null)
                {
                    GUILayout.Label($"Teraz: {current.DisplayName} ({PartMass(current):0.00} kg)", _text);
                    if (!string.IsNullOrEmpty(current.Description)) GUILayout.Label(current.Description, _small);
                    if (GUILayout.Button("Zdejmij do skrzyni", _button)) RemoveSelected();
                }
                else GUILayout.Label("Teraz: pusto", _text);

                var options = _bench.Options(point);
                GUILayout.Space(4f);
                GUILayout.Label(options.Count > 0 ? "W skrzyni:" : "W skrzyni nie ma nic do tego miejsca.", _small);
                _hoverOption = null;
                foreach (var o in options)
                {
                    var def = o.Definition;
                    string delta = Delta(current, def);
                    GUI.enabled = o.Fits;
                    string text = o.Fits ? $"{def.DisplayName}  {delta}" : $"{def.DisplayName}\n<color=#a0a0a0>{o.Reason}</color>";
                    if (GUILayout.Button(text, Rich(_button))) Install(o.Item);
                    GUI.enabled = true;
                    if (Event.current.type == EventType.Repaint && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                        _hoverOption = def.Description;
                }
                if (!string.IsNullOrEmpty(_hoverOption)) GUILayout.Label(_hoverOption, _small);
            }
            GUILayout.EndScrollView();
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(_message)) GUILayout.Label(_message, _text);
            GUILayout.Label("LPM: kółko albo część   A / D, PPM: obróć   Esc / F: wstań", _small);
            GUILayout.EndArea();
        }

        private static GUIStyle Rich(GUIStyle s) { s.richText = true; return s; }

        public static float PartMass(PartDefinition def)
        {
            foreach (var v in def.Properties.Values)
                if (v.Property != null && v.Property.Id == WeaponStatIds.Mass) return v.Value;
            return 0f;
        }

        /// <summary>Co się zmieni względem obecnej części: masa i długość broni (lufa, kolba, urządzenie wylotowe).</summary>
        public static string Delta(PartDefinition current, PartDefinition candidate)
        {
            float dm = PartMass(candidate) - (current != null ? PartMass(current) : 0f);
            float dl = PartReach(candidate) - (current != null ? PartReach(current) : 0f);
            string s = $"{(dm >= 0f ? "+" : "−")}{Mathf.Abs(dm):0.00} kg";
            if (Mathf.Abs(dl) >= 0.005f) s += $", {(dl >= 0f ? "+" : "−")}{Mathf.Abs(dl) * 100f:0} cm";
            return s;
        }

        /// <summary>O ile część wydłuża broń: wylot (lufa, urządzenie wylotowe) albo stopka (kolba).</summary>
        public static float PartReach(PartDefinition def)
        {
            if (def == null) return 0f;
            if (def.TryGetAnchor(WeaponAnchors.Muzzle, out var m)) return m.Position.z;
            if (def.TryGetAnchor(WeaponAnchors.Butt, out var b)) return -b.Position.z;
            return 0f;
        }
    }
}
