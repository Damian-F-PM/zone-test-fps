using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Debugging
{
    /// <summary>
    /// Widok w lustrze przy szafie: gracz staje przed lustrem, ekran pokazuje odbicie (kamera w odbitym punkcie oka renderuje do
    /// tekstury, rysowanej w poziomym odbiciu), broń idzie na pas. Menu kołowe: kategorie ubrań → warianty (ten sam egzemplarz
    /// z szafy, z zawartością kieszeni). Przy kieszeniach na noszonych ubraniach strzałki z opisem z danych
    /// (<see cref="PocketDescriptions"/>). PPM/Esc w wariantach wraca do kategorii, w kategoriach wychodzi z lustra.
    /// </summary>
    public sealed class MirrorView : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private WeaponHandler handler;
        [Tooltip("Pole widzenia kamery odbicia (°).")]
        public float FieldOfView = 46f;

        public readonly struct PocketLabel
        {
            public readonly Pocket Pocket;
            public readonly string Text;
            public readonly Vector2 Target;
            public PocketLabel(Pocket pocket, string text, Vector2 target) { Pocket = pocket; Text = text; Target = target; }
        }

        private LookController _look;
        private BodyRigController _rig;
        private ArmoryMirror _mirror;
        private Camera _cam;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<Renderer> _signs = new List<Renderer>();
        private readonly RingSession _radial = new RingSession();
        [Tooltip("Pierścień ubrań: krótki obrót i kółko myszy.")]
        public float RingStepTime = 0.12f;
        private List<string> _categories = new List<string>();
        private List<WardrobeMenu.Variant> _variants = new List<WardrobeMenu.Variant>();
        private string _category;
        private bool _confirmed;
        private string _message = "";
        private readonly List<PocketLabel> _labels = new List<PocketLabel>();
        private readonly Dictionary<PocketSpec, string> _texts = new Dictionary<PocketSpec, string>();
        private GUIStyle _style, _title;
        private Texture2D _white;

        public bool IsOpen => _mirror != null;
        public ArmoryMirror Mirror => _mirror;
        public Camera MirrorCamera => _cam;
        public RingSession Radial => _radial;
        /// <summary>Wybrana kategoria (null = menu kategorii).</summary>
        public string Category => _category;
        public IReadOnlyList<string> Categories => _categories;
        public IReadOnlyList<WardrobeMenu.Variant> Variants => _variants;
        public IReadOnlyList<PocketLabel> Labels => _labels;
        public string Message => _message;
        public string LastResult { get; private set; } = "";

        public void Configure(PlayerInputReader reader, PocketInteraction pocketInteraction, Equipment playerEquipment, PlayerMotor playerMotor, WeaponHandler weaponHandler)
        {
            input = reader; pockets = pocketInteraction; equipment = playerEquipment; motor = playerMotor; handler = weaponHandler;
        }

        private void Start()
        {
            _look = GetComponent<LookController>();
            _rig = GetComponent<BodyRigController>();
        }

        private void OnDisable() => Close();

        public bool Begin(ArmoryMirror mirror)
        {
            if (mirror == null || equipment == null) return false;
            Close();
            _mirror = mirror;
            _look ??= GetComponent<LookController>();
            _rig ??= GetComponent<BodyRigController>();

            // Gracz przed lustrem, twarzą do niego.
            var n = mirror.Normal;
            var flat = new Vector3(n.x, 0f, n.z).normalized;
            var feet = mirror.Center + flat * mirror.ViewDistance;
            feet.y = transform.position.y;
            if (motor != null) { motor.Teleport(feet); motor.MovementLocked = true; }
            if (_look != null) { _look.SetBodyYaw(Mathf.Atan2(-flat.x, -flat.z) * Mathf.Rad2Deg); _look.MouseCaptured = true; }
            if (input != null) input.HandsBusy = true;
            if (pockets != null) pockets.ExternalBusy = true;
            if (handler != null) handler.Hands.ClaimFreeHands(this);

            var go = new GameObject("MirrorCamera");
            _cam = go.AddComponent<Camera>();
            _cam.fieldOfView = FieldOfView;
            // Kamera lustra rysuje prosto na ekran nad kamerą gracza (pierścień 3D jest w jej stosie).
            var main = _look != null && _look.CameraTransform != null ? _look.CameraTransform.GetComponent<Camera>() : Camera.main;
            _cam.depth = (main != null ? main.depth : 0f) + 1f;
            _radial.ViewCamera = _cam;
            _hidden.Clear();
            if (_rig != null) _hidden.AddRange(_rig.HiddenRenderers());
            // Tabliczki z napisami (TextMesh) w odbiciu byłyby lustrzane i zasłaniały postać: kamera lustra ich nie rysuje.
            _signs.Clear();
            foreach (var t in FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                if (t.TryGetComponent<Renderer>(out var sr) && sr.enabled) _signs.Add(sr);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
            _texts.Clear();
            _message = "Lustro: wybierz kategorię ubrań";
            OpenCategories();
            PlaceCamera();
            return true;
        }

        public void Close()
        {
            if (_mirror == null) return;
            _mirror = null;
            _radial.Close();
            _category = null;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            if (_cam != null) Destroy(_cam.gameObject);
            _cam = null;
            _radial.ViewCamera = null;
            if (motor != null) motor.MovementLocked = false;
            if (_look != null) _look.MouseCaptured = false;
            if (input != null) input.HandsBusy = false;
            if (pockets != null) { pockets.ExternalBusy = false; pockets.RefreshHotkeys(); }
            if (handler != null) handler.Hands.Release(this);
            LastResult = string.IsNullOrEmpty(_message) ? "Lustro zamknięte" : _message;
            _labels.Clear();
        }

        private void OpenCategories()
        {
            _category = null;
            _categories = WardrobeMenu.Categories(_mirror.Wardrobe != null ? _mirror.Wardrobe.Clothing : null, equipment.Worn.Layered);
            var entries = new List<RadialEntry>();
            foreach (var c in _categories) entries.Add(new RadialEntry(c, RadialIcon.Clothing));
            _confirmed = false;
            Configure(_radial);
            _radial.Open(input, _look, "Lustro: kategoria", entries, i => { _confirmed = true; OpenVariants(_categories[i]); });
        }

        private void OpenVariants(string category)
        {
            if (category == WardrobeMenu.OrderCategory) { OpenOrder(); return; }
            _category = category;
            _variants = WardrobeMenu.Variants(category, _mirror.Wardrobe != null ? _mirror.Wardrobe.Clothing : null, equipment.Items);
            var entries = new List<RadialEntry>();
            foreach (var v in _variants)
                entries.Add(new RadialEntry(v.Label, v.TakeOff != null ? RadialIcon.Remove : RadialIcon.Clothing, v.TakeOff != null || !v.IsWorn));
            _confirmed = false;
            Configure(_radial);
            int keep = _variants.FindIndex(v => v.IsWorn && v.Wear != null);
            _radial.Open(input, _look, $"Lustro: {category}", entries, i => { _confirmed = true; Apply(_variants[i]); OpenVariants(category); }, 0f, Mathf.Max(0, keep));
            if (!_radial.IsOpen) OpenCategories();
        }

        /// <summary>Kolejność ubierania: wybór elementu przesuwa go o warstwę bliżej ciała (ze spodu na wierzch); plecak zawsze ostatni.</summary>
        private void OpenOrder()
        {
            _category = WardrobeMenu.OrderCategory;
            var order = WardrobeMenu.OrderEntries(equipment.Worn.Layered);
            if (order.Count < 2) { OpenCategories(); return; }
            _variants = new List<WardrobeMenu.Variant>();
            var entries = new List<RadialEntry>();
            foreach (var (_, label) in order) entries.Add(new RadialEntry(label, RadialIcon.Clothing));
            entries.Add(new RadialEntry(WardrobeMenu.LayerModeLabel(equipment.LayerMode == Strefa.Inventory.Layers.LayerFitMode.Flatten), RadialIcon.Clothing));
            _confirmed = false;
            Configure(_radial);
            _message = $"Od ciała: {WardrobeMenu.OrderText(equipment.Worn.Layered)}";
            _radial.Open(input, _look, "Lustro: kolejność warstw (wybór = o warstwę bliżej ciała)", entries, i =>
            {
                _confirmed = true;
                if (i >= order.Count) equipment.ToggleLayerMode();
                else if (equipment.CycleLayerInward(order[i].Item)) _texts.Clear();
                _message = $"Od ciała: {WardrobeMenu.OrderText(equipment.Worn.Layered)}";
                OpenOrder();
            });
            if (!_radial.IsOpen) OpenCategories();
        }

        private void Configure(RingSession ring)
        {
            ring.StepTime = RingStepTime;
            ring.Wheel = true;
            ring.Width = 0.42f;
            ring.Height = 0.45f;
            ring.DisabledSuffix = "(założone)";
            ring.Hint = "E / Q / kółko: obróć   F / LPM: wybierz   R / PPM: wstecz";
            ring.ViewCamera = _cam;
        }

        /// <summary>Zakłada wariant (kolidujące wracają do szafy) albo zdejmuje element do szafy.</summary>
        public string Apply(WardrobeMenu.Variant v)
        {
            var wardrobe = _mirror != null ? _mirror.Wardrobe : null;
            if (v.TakeOff != null)
            {
                if (!equipment.TakeOff(v.TakeOff)) return _message = $"Nie da się zdjąć: {v.TakeOff.Definition.DisplayName}";
                wardrobe?.Return(v.TakeOff);
                _texts.Clear();
                return _message = $"Zdjęte: {v.TakeOff.Definition.DisplayName} (wisi w szafie)";
            }
            if (v.Wear == null || wardrobe == null) return _message = "";
            var item = wardrobe.Take(v.Wear);
            var removed = new List<ItemInstance>();
            bool ok = Armory.Wear(equipment, item, removed);
            foreach (var r in removed) wardrobe.Return(r);
            if (!ok) { wardrobe.Return(item); return _message = $"Nie da się założyć: {v.Wear.DisplayName}"; }
            var names = new List<string>();
            foreach (var r in removed) names.Add(r.Definition.DisplayName);
            _texts.Clear();
            return _message = $"Założone: {v.Wear.DisplayName}{(names.Count > 0 ? $" (do szafy: {string.Join(", ", names)})" : "")}";
        }

        private void Update()
        {
            if (_mirror == null) return;
            if (pockets != null) pockets.ExternalBusy = true;
            if (input != null)
            {
                _confirmed = false;
                _radial.Tick();
                if (!_radial.IsOpen && !_confirmed)
                {
                    // Zamknięte bez wyboru: z wariantów do kategorii, z kategorii – wyjście.
                    if (_category != null) OpenCategories(); else { Close(); return; }
                }
            }
            if (_look != null) _look.MouseCaptured = true;
            if (input != null) input.HandsBusy = true;
        }

        private void LateUpdate()
        {
            if (_mirror == null) return;
            PlaceCamera();
            UpdateLabels();
        }

        /// <summary>Kamera w odbiciu oka, patrzy na odbicie postaci; bliska płaszczyzna tuż za taflą (ściana za lustrem nie zasłania).</summary>
        private void PlaceCamera()
        {
            if (_cam == null || _mirror == null) return;
            var eye = _look != null && _look.CameraTransform != null ? _look.CameraTransform.position : transform.position + Vector3.up * 1.6f;
            var chest = transform.position + Vector3.up * 1.15f;
            var from = _mirror.Reflect(eye);
            // Odbicie widziane z oka: kamera w odbitym oku patrzy na prawdziwą postać (przez taflę), obraz odbity w poziomie.
            _cam.transform.position = from;
            _cam.transform.rotation = Quaternion.LookRotation(chest - from, Vector3.up);
            float behind = Mathf.Abs(Vector3.Dot(from - _mirror.Center, _mirror.Normal));
            _cam.nearClipPlane = Mathf.Max(0.05f, behind * 0.5f);
            _cam.farClipPlane = 30f;
            // Ukośna płaszczyzna bliska = tafla lustra (+3 cm): kamera patrzy w dół, więc zwykła płaszczyzna bliska
            // ucięłaby górę lustra, a dół ramy i tafli zasłoniłby nogi postaci.
            _cam.ResetProjectionMatrix();
            var view = _cam.worldToCameraMatrix;
            var p = view.MultiplyPoint(_mirror.Center + _mirror.Normal * 0.03f);
            var n = view.MultiplyVector(_mirror.Normal).normalized;
            // Odbicie w poziomie (lustro): odwrócona oś x rzutu, przy renderze odwrócone ścianki (GL.invertCulling).
            _cam.projectionMatrix = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * _cam.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n)));
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _cam) return;
            GL.invertCulling = true;
            // Odświeżane przy każdym renderze: nakrycie głowy założone przy lustrze ma od razu być widoczne w odbiciu.
            _hidden.Clear();
            if (_rig != null) _hidden.AddRange(_rig.HiddenRenderers());
            foreach (var r in _hidden) if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
            foreach (var r in _signs) if (r != null) r.enabled = false;
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _cam) return;
            GL.invertCulling = false;
            foreach (var r in _hidden) if (r != null) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            foreach (var r in _signs) if (r != null) r.enabled = true;
        }

        /// <summary>Punkt na ekranie (GUI, y w dół) w obrazie lustra (odbicie w poziomie jest już w rzucie kamery).</summary>
        public bool ToScreen(Vector3 world, out Vector2 gui)
        {
            gui = default;
            if (_cam == null) return false;
            var p = _cam.WorldToViewportPoint(world);
            if (p.z <= 0f) return false;
            gui = new Vector2(p.x * Screen.width, (1f - p.y) * Screen.height);
            return true;
        }

        private void UpdateLabels()
        {
            _labels.Clear();
            if (equipment == null) return;
            foreach (var (_, pocket) in equipment.Worn.Pockets())
            {
                var anchor = equipment.AnchorOf(pocket);
                if (anchor == null || !ToScreen(anchor.position, out var gui)) continue;
                if (!_texts.TryGetValue(pocket.Spec, out var text))
                    _texts[pocket.Spec] = text = PocketDescriptions.Describe(pocket.Spec, _mirror.Catalog, _mirror.Tags != null ? (System.Func<string, string>)_mirror.Tags.LabelOf : null);
                _labels.Add(new PocketLabel(pocket, text, gui));
            }
        }

        private void OnGUI()
        {
            if (_mirror == null || _cam == null) return;
            Styles();
            var screen = new Vector2(Screen.width, Screen.height);
            GUI.Label(new Rect(16f, 8f, screen.x - 32f, 30f), "Lustro", _title);

            float width = Mathf.Clamp(screen.x * 0.27f, 220f, 420f);
            var targets = new List<Vector2>();
            foreach (var l in _labels) targets.Add(l.Target);
            var placed = MirrorLabels.Layout(targets, screen, width, 40f, 44f);
            foreach (var p in placed)
            {
                var a = p.Anchor;
                Line(a, p.Target, new Color(1f, 0.85f, 0.35f, 0.9f), 2f);
                Fill(new Rect(p.Target.x - 4f, p.Target.y - 4f, 8f, 8f), new Color(1f, 0.85f, 0.35f, 1f));
                Fill(p.Box, new Color(0f, 0f, 0f, 0.72f));
                GUI.Label(new Rect(p.Box.x + 6f, p.Box.y + 2f, p.Box.width - 12f, p.Box.height - 4f), _labels[p.Index].Text, _style);
            }
            GUI.Label(new Rect(16f, screen.y - 34f, screen.x - 32f, 28f),
                $"{_message}    (kategorie → warianty, PPM/Esc: wstecz / wyjście)", _style);
        }

        private void Line(Vector2 a, Vector2 b, Color c, float width)
        {
            var d = b - a;
            float length = d.magnitude;
            if (length < 1f) return;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - width * 0.5f, length, width), c);
            GUI.matrix = matrix;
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
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true, normal = { textColor = new Color(0.95f, 0.93f, 0.85f) } };
            _title ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        }
    }
}
