using System.Collections.Generic;
using System.IO;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Debugging
{
    /// <summary>
    /// Stół MOLLE w zbrojowni testowej (ekran z kursorem). Gracz siada przed blatem (krótkie przejście, ruch zablokowany),
    /// na blacie stoi model 3D wybranej kamizelki albo plecaka (<see cref="MolleBench3D"/>): sloty MOLLE to półprzezroczyste prostokąty
    /// na taśmach paneli widocznych z tej strony, Q / E albo strzałki obracają model o 90°. Ładownicę przeciąga się z palety po prawej
    /// albo z kratownicy obok modelu wprost na model (podgląd zielony/czerwony), puść – przypina; przeciągnięcie ładownicy z modelu
    /// poza niego albo PPM ją zdejmuje. „Zapisz preset” (Z), „Weź” (Enter: element trafia na postać), Esc albo R wstaje.
    /// Bez blatu (stanowisko bez <see cref="ArmoryStation.Desk"/>) zostaje dawny ekran 2D z panelami.
    /// Logika w <see cref="MolleEditor"/> i <see cref="MolleSurface"/>, układ ekranu w <see cref="MolleBenchLayout"/>.
    /// </summary>
    public sealed class MolleBench : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;
        [SerializeField] private BackpackHandling backpack;

        /// <summary>Czy zapisywać presety do pliku (testy wyłączają, żeby nie zmieniać presetów gracza).</summary>
        public static bool PersistPresets = true;
        public static string PresetFile => Path.Combine(Application.persistentDataPath, "molle_presets.json");
        private static bool _loaded;

        /// <summary>Presety MOLLE gry (wczytane z pliku przy pierwszym użyciu).</summary>
        public static MollePresetLibrary Library
        {
            get
            {
                if (!_loaded)
                {
                    _loaded = true;
                    if (PersistPresets && Application.isPlaying) MollePresetLibrary.Session = MollePresetLibrary.Load(PresetFile);
                }
                return MollePresetLibrary.Session;
            }
        }

        private MolleEditor _editor;
        private ArmoryStation _station;
        private bool _worn, _taken;
        private LookController _look;
        private MolleBenchLayout _layout;
        private MolleHit _hover;
        private Vector2 _mouse;
        private string _message = "";
        private readonly List<MollePreset> _presets = new List<MollePreset>();
        private GUIStyle _label, _small, _title, _button;
        private Texture2D _white;

        // Widok 3D i siadanie.
        private MolleBench3D _bench;
        private MolleSurfaceHit _surface;
        private PlayerMotor _motor;
        private Animator _animator;
        private bool _seated, _slung;
        private Strefa.Weapons.WeaponHandler _weapon;
        private float _seatT;
        private Vector3 _seatFrom, _seatTo, _gazeFrom, _gazeTo;
        private float _yawFrom, _yawTo;
        private const float SeatTime = 0.5f;

        /// <summary>Widok 3D na blacie (null: dawny ekran 2D).</summary>
        public MolleBench3D Bench => _bench;
        public bool Seated => _seated;
        /// <summary>Postać doszła do miejsca przy stole (przejście skończone).</summary>
        public bool SeatReached => _seated && _seatT >= 1f;
        public MolleSurfaceHit SurfaceHover => _surface;
        /// <summary>Kursor ustawiony z kodu (testy w trybie wsadowym bez myszy); null = mysz.</summary>
        public Vector2? CursorOverride { get; set; }

        public bool IsOpen => _editor != null;
        public MolleEditor Editor => _editor;
        public MolleBenchLayout Layout => _layout;
        public MolleHit Hover => _hover;
        public string Message => _message;
        public bool EditingWorn => _worn;
        public IReadOnlyList<MollePreset> Presets => _presets;
        /// <summary>Wynik ostatniego „Weź” albo wyjścia (do komunikatu zbrojowni).</summary>
        public string LastResult { get; private set; } = "";

        public void Configure(PlayerInputReader reader, PocketInteraction pocketInteraction, Equipment playerEquipment, BackpackHandling backpackHandling)
        {
            input = reader; pockets = pocketInteraction; equipment = playerEquipment; backpack = backpackHandling;
        }

        private void Start()
        {
            _look = GetComponent<LookController>();
            _motor = GetComponent<PlayerMotor>();
            _animator = GetComponentInChildren<Animator>();
            if (backpack == null) backpack = GetComponent<BackpackHandling>();
        }

        private void OnDisable() => Close();

        /// <summary>Element ma coś do ułożenia na stole: panele MOLLE albo karabińczyki / troki.</summary>
        public static bool CanEdit(WearableDefinition def) => Molle.HasMolle(def) || Attachments.HasPoints(def);

        /// <summary>Otwiera stół dla egzemplarza: z blatu (<paramref name="worn"/> = false) albo założonego (zmiany od razu na postaci).</summary>
        public bool Begin(ItemInstance gear, bool worn, ArmoryStation station, IEnumerable<PouchDefinition> palette, IEnumerable<ItemDefinition> items = null)
        {
            if (gear == null || !CanEdit(gear.Definition as WearableDefinition)) return false;
            Close();
            _editor = new MolleEditor(gear, palette, items);
            _editor.Changed += OnEdited;
            _editor.Deposit = ArmoryStation.DepositFor(station);
            _station = station; _worn = worn; _taken = false;
            _message = worn ? $"Na sobie: {gear.Definition.DisplayName} (zmiany od razu)" : $"Na stole: {gear.Definition.DisplayName}";
            RefreshPresets();
            if (input != null) { input.UiCursor = true; input.HandsBusy = true; input.SetMenu(this, true); }
            if (_look != null) _look.MouseCaptured = true;
            if (pockets != null) pockets.ExternalBusy = true;
            if (station != null && station.Desk != null) Sit(station);
            return true;
        }

        public void Close()
        {
            if (_editor == null) return;
            var gear = _editor.Gear;
            _editor.Changed -= OnEdited;
            _editor = null;
            if (!_worn && !_taken && _station != null) _station.Return(gear); // zostaje na stole z ułożeniem
            if (!_taken) LastResult = _worn ? $"Ułożone na sobie: {gear.Definition.DisplayName}" : $"{gear.Definition.DisplayName} zostaje na stole";
            _station = null;
            Stand();
            if (input != null) { input.UiCursor = false; input.HandsBusy = false; input.SetMenu(this, false); }
            if (_look != null) _look.MouseCaptured = false;
            if (pockets != null) { pockets.ExternalBusy = false; pockets.RefreshHotkeys(); }
        }

        private void OnEdited()
        {
            if (_worn && equipment != null) equipment.RefreshItem(_editor.Gear);
            _bench?.RebuildPouches(_editor.DragPouch);
        }

        // --- Siadanie przy stole i model na blacie ---

        private void Sit(ArmoryStation station)
        {
            if (_look == null) _look = GetComponent<LookController>();
            if (_motor == null) _motor = GetComponent<PlayerMotor>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            var desk = station.Desk;
            var bounds = Bounds(desk);
            Vector3 top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            // Gracz siada po stronie przeciwnej do tablicy stanowiska (tablica stoi przy tylnej krawędzi blatu).
            Vector3 toward = top - station.transform.position; toward.y = 0f;
            if (toward.sqrMagnitude < 1e-4f) { toward = transform.position - top; toward.y = 0f; }
            toward.Normalize();
            Vector3 left = Vector3.Cross(Vector3.up, toward).normalized; // lewa ręka siedzącego
            float halfDepth = Mathf.Abs(toward.x) * bounds.extents.x + Mathf.Abs(toward.z) * bounds.extents.z;
            Vector3 modelTop = top - left * 0.08f;
            _bench = new MolleBench3D(_editor.Gear, equipment != null ? equipment.GreyboxMaterial : null, _animator, modelTop, toward, left, _editor.Palette);

            _seated = true; _seatT = 0f;
            _seatFrom = transform.position;
            _seatTo = new Vector3(top.x, transform.position.y, top.z) + toward * (halfDepth + 0.5f) - left * 0.06f;
            _yawFrom = _look != null ? _look.State.BodyYaw : transform.eulerAngles.y;
            _yawTo = Mathf.Atan2(-toward.x, -toward.z) * Mathf.Rad2Deg;
            var cam = _look != null && _look.CameraTransform != null ? _look.CameraTransform : transform;
            _gazeFrom = cam.position + cam.forward;
            // Wzrok między modelem a kratownicą, lekko w dół: widać model, taśmy i kratownicę na blacie.
            // Paleta zajmuje prawą część ekranu, więc wzrok idzie trochę w prawo od środka: model i kratownica w lewej, wolnej części.
            _gazeTo = Vector3.Lerp(_bench.ModelCenter, _bench.GrateCenter, 0.3f) - left * 0.24f + Vector3.down * 0.12f;
            if (_motor != null) { _motor.ExternalControl = true; _motor.SetCrouched(true); }
            // Broń na pas na czas pracy przy stole (obie ręce przy blacie, nie zasłania modelu).
            if (_weapon == null) _weapon = GetComponent<Strefa.Weapons.WeaponHandler>();
            if (_weapon != null && _weapon.SlingWeight < 0.5f)
            {
                _weapon.SetSlingTarget(1f); _weapon.SetRightHandTarget(0f); _weapon.SetAnchorTargets(0f, 0f);
                _slung = true;
            }
            if (_look != null) _look.BeginInspect(_gazeFrom);
        }

        private void Stand()
        {
            _bench?.Destroy();
            _bench = null;
            _surface = default;
            if (!_seated) return;
            _seated = false;
            if (_motor != null) { _motor.ExternalControl = false; _motor.SetCrouched(false); }
            if (_look != null) _look.EndInspect();
            if (_slung && _weapon != null) { _weapon.SetSlingTarget(0f); _weapon.SetRightHandTarget(1f); _weapon.SetAnchorTargets(1f, 1f); }
            _slung = false;
        }

        private void TickSeat(float dt)
        {
            if (!_seated) return;
            _seatT = Mathf.Min(1f, _seatT + dt / SeatTime);
            float k = Mathf.SmoothStep(0f, 1f, _seatT);
            if (_motor != null) _motor.Teleport(Vector3.Lerp(_seatFrom, _seatTo, k));
            if (_look != null)
            {
                _look.SetBodyYaw(Mathf.LerpAngle(_yawFrom, _yawTo, k));
                _look.SetInspectTarget(Vector3.Lerp(_gazeFrom, _gazeTo, k));
            }
        }

        private static Bounds Bounds(Transform t)
        {
            var c = t.GetComponentInChildren<Collider>();
            if (c != null) return c.bounds;
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds : new Bounds(t.position, Vector3.one);
        }

        /// <summary>Co jest pod kursorem na modelu albo kratownicy (gdy nie trafia w panel UI).</summary>
        private MolleHit Pick3D(Vector2 guiPoint)
        {
            _surface = default;
            var cam = _look != null && _look.CameraTransform != null ? _look.CameraTransform.GetComponent<Camera>() : Camera.main;
            if (_bench == null || cam == null) return new MolleHit(MolleHitKind.Background);
            var ray = cam.ScreenPointToRay(new Vector3(guiPoint.x, Screen.height - guiPoint.y, 0f));
            if (!_bench.Pick(ray, _editor.DragPouch, out var pouch, out int grate, out var cell)) return new MolleHit(MolleHitKind.Background);
            _surface = cell;
            if (grate >= 0) return new MolleHit(MolleHitKind.Palette, index: grate);
            if (pouch != null && Molle.TryFind(_editor.Gear, pouch, out var a))
            {
                // Klik w ładownicę: komórka pod kursorem, jeśli leży w jej obrysie, inaczej jej lewy górny róg.
                var size = Molle.Footprint(pouch.Definition as PouchDefinition);
                bool inside = cell.Valid && cell.Panel == a.Point && cell.Cell.x >= a.Column && cell.Cell.y >= a.Row
                              && cell.Cell.x < a.Column + size.x && cell.Cell.y < a.Row + size.y;
                if (_editor.Dragging && cell.Valid) return new MolleHit(MolleHitKind.Cell, cell.Panel, cell.Cell);
                return new MolleHit(MolleHitKind.Cell, a.Point, inside ? cell.Cell : a.Cell);
            }
            return cell.Valid ? new MolleHit(MolleHitKind.Cell, cell.Panel, cell.Cell) : new MolleHit(MolleHitKind.Background);
        }

        private void RefreshPresets()
        {
            _presets.Clear();
            if (_editor != null) _presets.AddRange(Library.For(_editor.Gear.Definition.Id));
        }

        private void Update()
        {
            if (_editor == null) return;
            if (pockets != null) pockets.ExternalBusy = true; // zbrojownia zwalnia go po zamknięciu swojego menu
            TickSeat(Time.deltaTime);
            var screen = new Vector2(Screen.width, Screen.height);
            _layout = _bench != null
                ? MolleBenchLayout.ComputeModelView(screen, _editor.Palette.Count, _presets.Count, _editor.Points.Count, _editor.Items.Count)
                : MolleBenchLayout.Compute(screen, _editor.Grids, _editor.Palette.Count, _presets.Count, _editor.Points.Count, _editor.Items.Count);
            var mouse = Mouse.current;
            if (CursorOverride.HasValue) _mouse = CursorOverride.Value;
            else if (mouse != null)
            {
                var p = mouse.position.ReadValue();
                _mouse = new Vector2(p.x, Screen.height - p.y);
            }
            _hover = _layout.HitTest(_mouse);
            if (_bench != null && (_hover.Kind == MolleHitKind.Background || _hover.Kind == MolleHitKind.None)) _hover = Pick3D(_mouse);
            else _surface = default;
            if (_bench != null)
            {
                var eye = _look != null && _look.CameraTransform != null ? _look.CameraTransform.position : transform.position + Vector3.up * 1.2f;
                _bench.SetLifted(_editor.DragPouch);
                _bench.Tick(Time.deltaTime, eye, _editor, _hover.Kind == MolleHitKind.Cell ? new MolleSurfaceHit(_hover.Panel, _hover.Cell, 0f, default) : default);
            }

            bool back = input != null && (input.CancelPressedThisFrame || input.MenuBackPressedThisFrame);
            if (back)
            {
                if (_editor.Dragging || _editor.DraggingItem) _editor.Cancel(); else Close();
                return;
            }
            if (_bench != null && input != null)
            {
                if (input.MenuNextPressedThisFrame) _bench.Turn(1);
                if (input.RingPrevPressedThisFrame) _bench.Turn(-1);
            }
            var kb = Keyboard.current;
            if (kb != null && !_editor.Dragging && !_editor.DraggingItem)
            {
                if (kb.zKey.wasPressedThisFrame) { SavePreset(); return; }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Take(); return; }
            }
            if (mouse == null) return;
            if (mouse.leftButton.wasPressedThisFrame) OnLeftDown(_hover);
            else if (mouse.leftButton.wasReleasedThisFrame && _editor != null && (_editor.Dragging || _editor.DraggingItem)) OnLeftUp(_hover);
            if (_editor != null && mouse.rightButton.wasPressedThisFrame)
            {
                if (_editor.Dragging || _editor.DraggingItem) _editor.Cancel();
                else if (_hover.Kind == MolleHitKind.Cell && _editor.RemoveAt(_hover.Panel, _hover.Cell)) _message = _editor.Message;
                else if (_hover.Kind == MolleHitKind.Point && _editor.RemoveFromPoint(_hover.Index)) _message = _editor.Message;
            }
        }

        /// <summary>Wciśnięcie LPM w punkcie ekranu (GUI: y w dół), jak myszą; do testów w trybie wsadowym.</summary>
        public MolleHit PressAt(Vector2 guiPoint) { var h = HitAt(guiPoint); OnLeftDown(h); return h; }
        /// <summary>Puszczenie LPM w punkcie ekranu (koniec przeciągania).</summary>
        public MolleHit ReleaseAt(Vector2 guiPoint)
        {
            var h = HitAt(guiPoint);
            if (_editor != null && (_editor.Dragging || _editor.DraggingItem)) OnLeftUp(h);
            return h;
        }
        /// <summary>PPM w punkcie ekranu: zdejmuje ładownicę spod kursora.</summary>
        public bool RightClickAt(Vector2 guiPoint)
        {
            var h = HitAt(guiPoint);
            if (_editor == null || h.Kind != MolleHitKind.Cell || !_editor.RemoveAt(h.Panel, h.Cell)) return false;
            _message = _editor.Message;
            return true;
        }

        public MolleHit HitAt(Vector2 guiPoint)
        {
            if (_editor == null || _layout == null) return default;
            var h = _layout.HitTest(guiPoint);
            if (_bench != null && (h.Kind == MolleHitKind.Background || h.Kind == MolleHitKind.None)) h = Pick3D(guiPoint);
            return h;
        }

        /// <summary>Punkt świata → punkt ekranu GUI (y w dół) w kamerze gracza.</summary>
        public Vector2 ToGui(Vector3 world)
        {
            var cam = _look != null && _look.CameraTransform != null ? _look.CameraTransform.GetComponent<Camera>() : Camera.main;
            var p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, Screen.height - p.y);
        }

        private void OnLeftDown(MolleHit hit)
        {
            switch (hit.Kind)
            {
                case MolleHitKind.Cell: _editor.BeginFromGrid(hit.Panel, hit.Cell); break;
                case MolleHitKind.Palette: _editor.BeginFromPalette(hit.Index); break;
                case MolleHitKind.Point: _editor.BeginFromPoint(hit.Index); break;
                case MolleHitKind.ItemTile: _editor.BeginItemFromPalette(hit.Index); break;
                case MolleHitKind.Save: SavePreset(); break;
                case MolleHitKind.Take: Take(); break;
                case MolleHitKind.Exit: Close(); break;
                case MolleHitKind.TurnLeft: _bench?.Turn(-1); break;
                case MolleHitKind.TurnRight: _bench?.Turn(1); break;
                case MolleHitKind.Preset:
                    if (hit.Index >= 0 && hit.Index < _presets.Count) { _editor.Apply(_presets[hit.Index]); _message = _editor.Message; }
                    break;
            }
        }

        private void OnLeftUp(MolleHit hit)
        {
            if (_editor.DraggingItem) _editor.DropItem(hit.Kind == MolleHitKind.Point ? hit.Index : -1);
            else _editor.Drop(hit.Kind == MolleHitKind.Cell ? hit.Panel : null, hit.Cell);
            _message = _editor.Message;
        }

        /// <summary>Zapisuje układ jako preset (nazwa automatyczna „Układ N”); pojawia się w skrzyni ze sprzętem.</summary>
        public MollePreset SavePreset()
        {
            if (_editor == null) return null;
            var def = _editor.Gear.Definition;
            var preset = _editor.Capture(Library.NextName(def.Id, "Układ"));
            Library.Add(preset);
            bool saved = PersistPresets && Library.Save(PresetFile);
            RefreshPresets();
            _message = $"Zapisany preset: {preset.Name} ({preset.Count} ładownic){(saved ? "" : ", tylko na tę sesję")}";
            return preset;
        }

        /// <summary>Element z ułożeniem trafia na postać (zastępuje swoją linię: kamizelka – oporządzenie, plecak – plecak).</summary>
        public string Take()
        {
            if (_editor == null) return "";
            var gear = _editor.Gear;
            if (_worn) { LastResult = $"Na sobie: {gear.Definition.DisplayName}"; Close(); return LastResult; }
            if (equipment == null) return "";
            if (backpack != null && (backpack.Current != null || backpack.Busy)) { _message = "Najpierw załóż albo odłóż plecak (B)"; return _message; }
            var def = gear.Definition as WearableDefinition;
            var removed = new List<ItemInstance>();
            Armory.TakeOffLine(equipment, InventoryLines.LineOf(def), removed);
            bool ok = Armory.Wear(equipment, gear, removed);
            if (_station != null) foreach (var r in removed) if (r.Definition != gear.Definition) _station.Return(r);
            if (!ok) { _message = $"Nie da się założyć: {def.DisplayName}"; return _message; }
            _taken = true;
            var names = new List<string>();
            foreach (var r in removed) names.Add(r.Definition.DisplayName);
            LastResult = $"Założone: {def.DisplayName}{(names.Count > 0 ? $" (zdjęte: {string.Join(", ", names)})" : "")}";
            Close();
            return LastResult;
        }

        // --- Ekran (IMGUI) ---

        private void OnGUI()
        {
            if (_editor == null || _layout == null) return;
            Styles();
            var l = _layout;
            var old = GUI.color;
            if (l.ModelView)
            {
                // Widok 3D: tło tylko pod napisami, środek zostaje na model na blacie.
                Fill(new Rect(l.Frame.x, l.Frame.y, l.Palette.x - l.Frame.x - 10f, l.Header.height + 16f), new Color(0.05f, 0.06f, 0.05f, 0.7f));
                Fill(new Rect(l.Frame.x, l.ModelArea.yMax + 4f, l.Palette.x - l.Frame.x - 10f, l.Frame.yMax - l.ModelArea.yMax - 4f), new Color(0.05f, 0.06f, 0.05f, 0.7f));
                Button(l.TurnLeft, "◀\nQ", _hover.Kind == MolleHitKind.TurnLeft);
                Button(l.TurnRight, "▶\nE", _hover.Kind == MolleHitKind.TurnRight);
            }
            else Fill(l.Frame, new Color(0.05f, 0.06f, 0.05f, 0.88f));
            GUI.Label(l.Header, $"Stół MOLLE: {_editor.Gear.Definition.DisplayName}{(_worn ? " (na sobie)" : "")}", _title);

            // Panele: komórki, ładownice, podgląd przeciąganej.
            foreach (var p in l.Panels)
            {
                GUI.Label(p.Title, $"{p.Spec.DisplayName} ({p.Spec.Columns}×{p.Spec.Rows})", _small);
                Fill(p.Area, new Color(0.22f, 0.24f, 0.18f, 1f));
                for (int c = 0; c < p.Spec.Columns; c++)
                    for (int r = 0; r < p.Spec.Rows; r++)
                    {
                        var cell = new Rect(p.Area.x + c * l.Cell + 2f, p.Area.y + r * l.Cell + 2f, l.Cell - 4f, l.Cell - 4f);
                        Fill(cell, new Color(0.30f, 0.32f, 0.25f, 1f));
                        // Taśmy MOLLE: poziome paski w komórce.
                        Fill(new Rect(cell.x, cell.y + cell.height * 0.3f, cell.width, 3f), new Color(0.16f, 0.17f, 0.13f, 1f));
                        Fill(new Rect(cell.x, cell.y + cell.height * 0.7f, cell.width, 3f), new Color(0.16f, 0.17f, 0.13f, 1f));
                    }
                foreach (var (pouch, a) in Molle.Placed(_editor.Gear, p.Spec.Id))
                {
                    var def = pouch.Definition as PouchDefinition;
                    bool lifted = _editor.DragPouch == pouch;
                    DrawPouch(l.CellRect(p.Spec.Id, a.Cell, Molle.Footprint(def)), def, lifted ? 0.3f : 1f, pouch);
                }
            }

            if (_editor.Dragging)
            {
                var size = Molle.Footprint(_editor.DragDef);
                if (_hover.Kind == MolleHitKind.Cell && l.ModelView)
                {
                    // Podgląd rysuje model 3D (zielony / czerwony prostokąt na taśmach); tu tylko powód odmowy.
                    if (!_editor.CanDrop(_hover.Panel, _hover.Cell, out string why3d)) GUI.Label(new Rect(_mouse.x + 16f, _mouse.y + 18f, 360f, 22f), why3d, _small);
                }
                else if (_hover.Kind == MolleHitKind.Cell)
                {
                    bool ok = _editor.CanDrop(_hover.Panel, _hover.Cell, out string reason);
                    var at = _editor.TopLeft(_hover.Cell);
                    var panel = l.Panel(_hover.Panel);
                    var r = new Rect(panel.Area.x + at.x * l.Cell, panel.Area.y + at.y * l.Cell, size.x * l.Cell, size.y * l.Cell);
                    Fill(r, ok ? new Color(0.2f, 0.85f, 0.3f, 0.45f) : new Color(0.95f, 0.2f, 0.15f, 0.45f));
                    if (!ok) GUI.Label(new Rect(_mouse.x + 16f, _mouse.y + 18f, 360f, 22f), reason, _small);
                }
                float gc = l.ModelView ? 26f : l.Cell;
                var ghost = new Rect(_mouse.x - (_editor.Grab.x + 0.5f) * gc, _mouse.y - (_editor.Grab.y + 0.5f) * gc, size.x * gc, size.y * gc);
                if (!(l.ModelView && _hover.Kind == MolleHitKind.Cell)) DrawPouch(ghost, _editor.DragDef, 0.75f, null, !l.ModelView);
                if (_editor.DragPouch != null && _hover.Kind != MolleHitKind.Cell)
                    GUI.Label(new Rect(_mouse.x + 16f, _mouse.y + 18f, 360f, 22f), l.ModelView ? "puść poza modelem: zdejmij" : "puść poza siatką: zdejmij", _small);
            }

            // Karabińczyki i troki: kafelek na punkt, w nim wiszący przedmiot.
            if (l.Points.Count > 0)
                GUI.Label(new Rect(l.Points[0].x, l.Points[0].y - 22f, 600f, 20f), "Karabińczyki i troki (przeciągnij przedmiot z palety)", _small);
            for (int i = 0; i < l.Points.Count && i < _editor.Points.Count; i++)
            {
                var r = l.Points[i];
                var point = _editor.Points[i];
                var hanging = MolleEditor.ItemIn(point);
                bool strap = point.Spec.Mount == MountKind.Strap;
                var bg = strap ? new Color(0.24f, 0.22f, 0.16f, 1f) : new Color(0.20f, 0.23f, 0.26f, 1f);
                if (_editor.DraggingItem && _hover.Kind == MolleHitKind.Point && _hover.Index == i)
                    bg = _editor.CanDropOnPoint(i, out _) ? new Color(0.2f, 0.6f, 0.25f, 1f) : new Color(0.7f, 0.2f, 0.15f, 1f);
                Fill(r, bg);
                GUI.Label(new Rect(r.x + 4f, r.y + 2f, r.width - 8f, 18f), $"{point.Spec.DisplayName}", _small);
                bool lifted = hanging != null && _editor.DragItem == hanging;
                string text = hanging == null ? (strap ? "(wolne: długie, duże)" : "(wolny: małe)") : hanging.Definition.DisplayName;
                var old2 = GUI.color;
                if (lifted) GUI.color = new Color(1f, 1f, 1f, 0.35f);
                GUI.Label(new Rect(r.x + 4f, r.y + 22f, r.width - 8f, 40f), text, _small);
                GUI.color = old2;
            }
            if (_editor.DraggingItem)
            {
                var ghost = new Rect(_mouse.x - 50f, _mouse.y - 14f, 160f, 28f);
                Fill(ghost, new Color(0.35f, 0.33f, 0.25f, 0.85f));
                GUI.Label(new Rect(ghost.x + 4f, ghost.y + 4f, ghost.width - 8f, 22f), _editor.DragItemDef.DisplayName, _small);
                if (_hover.Kind == MolleHitKind.Point && !_editor.CanDropOnPoint(_hover.Index, out string why))
                    GUI.Label(new Rect(_mouse.x + 16f, _mouse.y + 18f, 360f, 22f), why, _small);
                else if (_editor.DragItem != null && _hover.Kind != MolleHitKind.Point)
                    GUI.Label(new Rect(_mouse.x + 16f, _mouse.y + 18f, 360f, 22f), "puść poza punktem: odepnij", _small);
            }

            // Paleta.
            Fill(l.Palette, new Color(0.10f, 0.11f, 0.09f, 0.95f));
            GUI.Label(new Rect(l.Palette.x + 10f, l.Palette.y + 6f, l.Palette.width - 20f, 24f), l.ModelView ? "Ładownice (przeciągnij na model)" : "Ładownice (przeciągnij na siatkę)", _label);
            for (int i = 0; i < l.Tiles.Count && i < _editor.Palette.Count; i++)
            {
                var t = l.Tiles[i];
                var def = _editor.Palette[i];
                bool hot = _hover.Kind == MolleHitKind.Palette && _hover.Index == i;
                Fill(t, hot ? new Color(0.32f, 0.33f, 0.26f, 1f) : new Color(0.20f, 0.21f, 0.17f, 1f));
                var size = Molle.Footprint(def);
                float unit = Mathf.Min(18f, (t.width - 20f) / 4f);
                var shape = new Rect(t.x + 8f, t.y + 8f, size.x * unit, size.y * unit);
                DrawPouch(shape, def, 1f, null, false);
                GUI.Label(new Rect(t.x + 8f + 4f * unit + 4f, t.y + 6f, t.width - 4f * unit - 16f, 36f), $"{size.x}×{size.y}", _small);
                GUI.Label(new Rect(t.x + 6f, t.yMax - 40f, t.width - 12f, 38f), def.DisplayName, _small);
            }

            if (l.ItemTiles.Count > 0) GUI.Label(l.ItemsHeader, "Przedmioty (na karabińczyk / troki)", _label);
            for (int i = 0; i < l.ItemTiles.Count && i < _editor.Items.Count; i++)
            {
                var t = l.ItemTiles[i];
                bool hot = _hover.Kind == MolleHitKind.ItemTile && _hover.Index == i;
                Fill(t, hot ? new Color(0.32f, 0.33f, 0.26f, 1f) : new Color(0.20f, 0.21f, 0.17f, 1f));
                GUI.Label(new Rect(t.x + 6f, t.y + 4f, t.width - 12f, t.height - 8f), _editor.Items[i].DisplayName, _small);
            }

            // Przyciski i presety.
            Button(l.SaveButton, "Zapisz preset (Z)", _hover.Kind == MolleHitKind.Save);
            Button(l.TakeButton, _worn ? "Gotowe (Enter)" : "Weź (Enter)", _hover.Kind == MolleHitKind.Take);
            Button(l.ExitButton, l.ModelView ? "Wstań (R / Esc)" : "Wyjdź (Esc)", _hover.Kind == MolleHitKind.Exit);
            for (int i = 0; i < l.PresetButtons.Count && i < _presets.Count; i++)
                Button(l.PresetButtons[i], $"Wczytaj: {_presets[i].Name} ({_presets[i].Count})", _hover.Kind == MolleHitKind.Preset && _hover.Index == i);

            GUI.color = old;
            string help = l.ModelView ? "LPM: przeciągnij (paleta, kratownica, model)   PPM: zdejmij   Q / E: obróć   R / Esc: wstań" : "LPM: przeciągnij   PPM: zdejmij   poza siatkę: zdejmij";
            GUI.Label(l.Footer, string.IsNullOrEmpty(_message) ? help : _message, _label);
        }

        private void DrawPouch(Rect r, PouchDefinition def, float alpha, ItemInstance instance, bool label = true)
        {
            if (def == null) return;
            var icon = RadialIcons.For(def);
            var c = Color.Lerp(RadialIcons.ColorOf(icon), new Color(0.25f, 0.27f, 0.2f), 0.55f);
            c.a = alpha;
            Fill(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), c);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            float s = Mathf.Min(r.width, r.height) * 0.5f;
            if (s >= 8f) GUI.DrawTexture(new Rect(r.center.x - s * 0.5f, r.y + 4f, s, s), RadialIcons.Texture(icon));
            GUI.color = old;
            if (!label || r.height < 30f) return;
            string text = !string.IsNullOrEmpty(def.ShortName) ? def.ShortName : def.DisplayName;
            int items = 0;
            if (instance != null) foreach (var p in InventoryQuery.PocketsOf(instance)) items += p.ItemCount;
            if (items > 0) text += $" [{items}]";
            GUI.Label(new Rect(r.x + 3f, r.yMax - 20f, r.width - 6f, 18f), text, _small);
        }

        private void Button(Rect r, string text, bool hot)
        {
            Fill(r, hot ? new Color(0.45f, 0.47f, 0.36f, 1f) : new Color(0.28f, 0.30f, 0.23f, 1f));
            GUI.Label(r, text, _button);
        }

        private void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        private void Styles()
        {
            if (_white == null) { _white = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave }; _white.SetPixel(0, 0, Color.white); _white.Apply(); }
            _label ??= new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Color.white } };
            _small ??= new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.92f, 0.92f, 0.86f) } };
            _title ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _button ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        }
    }
}
