using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Strefa.UI
{
    /// <summary>
    /// Wygląd pierścienia wyboru: okrąg 3D przed kamerą, pochylony do gracza (w rzucie spłaszczona elipsa w górnej części ekranu,
    /// szeroka na ok. 60% ekranu), przód elipsy u dołu = pozycja wybrana. Obwód podzielony na wycinki proporcjonalne do wag
    /// (miejsca w kieszeni), na przemian w dwóch odcieniach szarości; wolne miejsce to prawie przezroczysty łuk. Na wycinkach
    /// stoją małe modele przedmiotów (<see cref="ItemModels"/>) albo ikony-billboardy; pod wybraną nazwa, nad pierścieniem tytuł.
    /// Rysowane osobną kamerą nakładkową (stos kamer URP, warstwa <see cref="Layer"/>): nie wchodzi w ściany i jest na zrzutach.
    /// </summary>
    public sealed class RingView
    {
        /// <summary>Warstwa pierścienia (wolna w projekcie); kamera bazowa jej nie rysuje.</summary>
        public const int Layer = 31;
        /// <summary>Odległość środka pierścienia od kamery (m, w kamerze nakładkowej).</summary>
        public float Distance = 1f;
        /// <summary>Szerokość pierścienia jako część szerokości ekranu.</summary>
        public float ScreenWidth = 0.6f;
        /// <summary>Wysokość środka elipsy nad środkiem ekranu (część połowy wysokości ekranu).</summary>
        public float CenterHeight = 0.32f;
        /// <summary>Pochylenie pierścienia do gracza (stopnie): im większe, tym grubsza elipsa.</summary>
        public float Tilt = 20f;

        private GameObject _root;
        private Camera _base, _overlay;
        private Transform _ring, _spin;
        private Mesh _mesh;
        private Color[] _colors;
        private readonly List<(int start, int count, Color color)> _segments = new List<(int, int, Color)>();
        private readonly List<Transform> _items = new List<Transform>();
        private readonly List<float> _itemSize = new List<float>();
        private TextMesh _name, _title, _hint;
        private Transform _nameBack;
        private int _lit = -2;
        private float _radius;
        /// <summary>Mnożnik wielkości przy węższym kącie widzenia (np. kamera lustra), żeby rzeczy i napisy miały podobny rozmiar na ekranie.</summary>
        private float _fovScale = 1f;
        /// <summary>Dopisek przy pozycji, której nie da się wybrać.</summary>
        public string DisabledSuffix = "(niedostępne)";
        private static Material _flat;
        private static Font _font;

        public bool Visible => _root != null && _root.activeSelf;
        public Camera OverlayCamera => _overlay;
        /// <summary>Punkt przodu pierścienia (świat) – tam stoi wybrana pozycja.</summary>
        public Vector3 FrontPoint => _ring != null ? _ring.TransformPoint(new Vector3(0f, 0f, -_radius)) : Vector3.zero;
        public string NameText => _name != null ? _name.text : "";

        public void Show(Camera baseCamera, RingMenu menu, string title, string hint, Material modelMaterial)
        {
            if (baseCamera == null || menu == null) return;
            EnsureRoot(baseCamera);
            _root.SetActive(true);
            _overlay.enabled = true;
            Rebuild(menu, modelMaterial);
            _title.text = title ?? "";
            _hint.text = hint ?? "";
            _lit = -2;
            Update(menu);
        }

        public void Hide()
        {
            if (_root == null) return;
            _root.SetActive(false);
            if (_overlay != null) _overlay.enabled = false;
        }

        private void EnsureRoot(Camera baseCamera)
        {
            if (_root == null)
            {
                _root = new GameObject("Ring3D");
                var camGo = new GameObject("RingCamera");
                camGo.transform.SetParent(_root.transform, false);
                _overlay = camGo.AddComponent<Camera>();
                _overlay.clearFlags = CameraClearFlags.Depth;
                _overlay.cullingMask = 1 << Layer;
                _overlay.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
                _ring = new GameObject("Ring").transform;
                _ring.SetParent(_root.transform, false);
                _spin = new GameObject("Spin").transform;
                _spin.SetParent(_ring, false);
                var mf = _spin.gameObject.AddComponent<MeshFilter>();
                var mr = _spin.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Flat();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                _mesh = new Mesh { name = "RingSegments" };
                _mesh.MarkDynamic();
                mf.sharedMesh = _mesh;
                _name = Text("RingName", 64);
                _title = Text("RingTitle", 52);
                _hint = Text("RingHint", 40);
                _hint.color = new Color(0.85f, 0.85f, 0.8f, 0.85f);
                _nameBack = Quad("RingNameBack", null, new Color(0f, 0f, 0f, 0.55f)).transform;
                _nameBack.SetParent(_root.transform, false);
                _nameBack.GetComponent<Renderer>().sortingOrder = 1;
                SetLayer(_root);
            }
            if (_base != baseCamera)
            {
                if (_base != null) _base.GetUniversalAdditionalCameraData().cameraStack.Remove(_overlay);
                _base = baseCamera;
                _root.transform.SetParent(_base.transform, false);
                _root.transform.localPosition = Vector3.zero;
                _root.transform.localRotation = Quaternion.identity;
                _root.transform.localScale = Vector3.one;
                _base.cullingMask &= ~(1 << Layer);
                var stack = _base.GetUniversalAdditionalCameraData().cameraStack;
                if (!stack.Contains(_overlay)) stack.Add(_overlay);
            }
            _overlay.fieldOfView = _base.fieldOfView;
            _overlay.nearClipPlane = 0.02f;
            _overlay.farClipPlane = 10f;
        }

        private void Rebuild(RingMenu menu, Material modelMaterial)
        {
            foreach (var t in _items)
            {
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.gameObject.name == "Icon" || r.gameObject.name == "Disc") Object.Destroy(r.sharedMaterial);
                Object.Destroy(t.gameObject);
            }
            _items.Clear();
            _itemSize.Clear();
            Layout();
            BuildSegments(menu);
            for (int i = 0; i < menu.Count; i++)
            {
                var e = menu.Entries[i];
                var holder = new GameObject($"RingItem_{i}").transform;
                holder.SetParent(_ring, false);
                float size = Mathf.Clamp(menu.Arcs[i].y * Mathf.Deg2Rad * _radius * 0.5f, 0.035f * _fovScale, 0.075f * _fovScale) * Distance;
                GameObject model = e.Item != null ? ItemModels.Create(e.Item.Definition, holder, modelMaterial) : null;
                if (model != null)
                {
                    model.transform.localRotation = Quaternion.Euler(-60f, 30f, 0f);
                    Fit(holder, model.transform, size);
                }
                else
                {
                    var color = RadialIcons.ColorOf(e.Icon);
                    if (!e.Enabled) color = Color.Lerp(color, new Color(0.4f, 0.4f, 0.4f), 0.6f);
                    var q = Quad("Icon", RadialIcons.Texture(e.Icon), color);
                    q.transform.SetParent(holder, false);
                    q.transform.localScale = Vector3.one * size;
                }
                // Ciemne kółko pod ikoną/modelem: czytelność na jasnym niebie i na tle świata.
                var disc = Quad("Disc", Disc(), new Color(0.05f, 0.05f, 0.05f, 0.5f));
                disc.transform.SetParent(holder, false);
                disc.transform.localPosition = new Vector3(0f, 0f, size * 0.6f);
                disc.transform.localScale = Vector3.one * size * 1.35f;
                disc.GetComponent<Renderer>().sortingOrder = -1;
                SetLayer(holder.gameObject);
                _items.Add(holder);
                _itemSize.Add(size);
            }
        }

        /// <summary>Promień i poza pierścienia z kąta widzenia kamery (szerokość jako część ekranu).</summary>
        private void Layout()
        {
            float vHalf = Mathf.Tan(_base.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float hHalf = vHalf * Mathf.Max(0.1f, _base.aspect);
            _radius = ScreenWidth * Distance * hHalf;
            _fovScale = vHalf / Mathf.Tan(30f * Mathf.Deg2Rad);
            _ring.localPosition = new Vector3(0f, CenterHeight * Distance * vHalf, Distance);
            _ring.localRotation = Quaternion.Euler(-Tilt, 0f, 0f);
        }

        private void BuildSegments(RingMenu menu)
        {
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            _segments.Clear();
            float width = _radius * 0.045f;
            for (int i = 0; i < menu.Count; i++)
            {
                var arc = menu.Arcs[i];
                float gap = Mathf.Min(1.2f, arc.y * 0.1f);
                var color = i % 2 == 0 ? new Color(0.62f, 0.62f, 0.60f, 0.8f) : new Color(0.38f, 0.38f, 0.37f, 0.8f);
                int start = verts.Count;
                Arc(verts, cols, tris, arc.x + gap, arc.y - 2f * gap, _radius - width, _radius + width, color);
                _segments.Add((start, verts.Count - start, color));
            }
            if (menu.FreeWeight > 0f && menu.Count > 0)
            {
                var last = menu.Arcs[menu.Count - 1];
                float from = last.x + last.y, to = menu.Arcs[0].x + 360f;
                Arc(verts, cols, tris, from + 1f, to - from - 2f, _radius - width * 0.25f, _radius + width * 0.25f, new Color(1f, 1f, 1f, 0.12f));
            }
            _mesh.Clear();
            _mesh.SetVertices(verts);
            _mesh.SetColors(cols);
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateBounds();
            _colors = cols.ToArray();
        }

        private static void Arc(List<Vector3> v, List<Color> c, List<int> t, float startDeg, float sweepDeg, float inner, float outer, Color color)
        {
            if (sweepDeg <= 0.01f) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(sweepDeg / 3f));
            int b = v.Count;
            for (int s = 0; s <= steps; s++)
            {
                float a = (startDeg + sweepDeg * s / steps) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                v.Add(dir * inner); v.Add(dir * outer);
                c.Add(color); c.Add(color);
                if (s == 0) continue;
                int k = b + s * 2;
                t.Add(k - 2); t.Add(k - 1); t.Add(k + 1);
                t.Add(k - 2); t.Add(k + 1); t.Add(k);
            }
        }

        /// <summary>Co klatkę: obrót, pozycje i wielkość przedmiotów (przód większy), podświetlenie i nazwa wybranej pozycji.</summary>
        public void Update(RingMenu menu)
        {
            if (_root == null || !_root.activeSelf || menu == null) return;
            if (_base != null) { _overlay.fieldOfView = _base.fieldOfView; Layout(); }
            _spin.localRotation = Quaternion.Euler(0f, menu.Rotation, 0f);
            int front = menu.FrontIndex;
            float t = Time.unscaledTime;
            for (int i = 0; i < _items.Count; i++)
            {
                float phi = (menu.CenterOf(i) - menu.Rotation) * Mathf.Deg2Rad;
                var local = new Vector3(Mathf.Sin(phi) * _radius, 0f, -Mathf.Cos(phi) * _radius);
                bool on = i == front;
                float size = _itemSize[i];
                var item = _items[i];
                // Perspektywa częściowo wyrównana: przód pierścienia jest blisko kamery, więc rzeczy z przodu się zmniejsza.
                float depth = _root.transform.InverseTransformPoint(_ring.TransformPoint(local)).z;
                float scale = Mathf.Pow(Mathf.Max(0.05f, depth) / Distance, 0.6f) * (on ? 1.3f : 1f);
                item.localPosition = local + Vector3.up * size * scale * 0.65f;
                // Billboard: twarzą do kamery (w układzie pierścienia), wybrana większa i lekko się obraca, jeśli to model.
                var camLocal = _ring.InverseTransformPoint(_root.transform.position);
                item.localRotation = Quaternion.LookRotation(item.localPosition - camLocal, Vector3.up);
                item.localScale = Vector3.one * scale;
                if (on && item.childCount > 0 && item.GetChild(0).name != "Icon")
                    item.GetChild(0).localRotation = Quaternion.Euler(-60f, 30f + t * 40f, 0f);
            }
            if (front != _lit)
            {
                _lit = front;
                for (int s = 0; s < _segments.Count; s++)
                {
                    var (start, count, color) = _segments[s];
                    var c = s == front ? (menu.Entries[s].Enabled ? new Color(0.95f, 0.82f, 0.45f, 0.95f) : new Color(0.75f, 0.75f, 0.72f, 0.9f)) : color;
                    for (int k = 0; k < count; k++) _colors[start + k] = c;
                }
                _mesh.colors = _colors;
                var e = front >= 0 ? menu.Entries[front] : default;
                _name.text = front < 0 ? "" : e.Enabled || e.Label.EndsWith(")") ? e.Label : $"{e.Label}  {DisabledSuffix}"; // pozycja z własnym powodem w nawiasie bez dopisku
            }
            // Napisy w układzie kamery: nazwa pod przodem, tytuł nad tyłem, podpowiedź pod nazwą.
            var cam = _root.transform;
            var frontLocal = cam.InverseTransformPoint(FrontPoint);
            var backLocal = cam.InverseTransformPoint(_ring.TransformPoint(new Vector3(0f, 0f, _radius)));
            float lineH = 0.045f * frontLocal.z * _fovScale;
            Place(_name.transform, frontLocal + new Vector3(0f, -lineH * 1.1f, 0f), lineH);
            Place(_hint.transform, frontLocal + new Vector3(0f, -lineH * 2.2f, 0f), lineH * 0.6f);
            Place(_title.transform, backLocal + new Vector3(0f, backLocal.z * 0.16f, 0f), 0.035f * backLocal.z * _fovScale);
            var nb = _name.GetComponent<Renderer>().bounds;
            bool hasName = !string.IsNullOrEmpty(_name.text);
            _nameBack.gameObject.SetActive(hasName);
            if (hasName)
            {
                // Tło pod nazwą i podpowiedzią.
                var hb = _hint.GetComponent<Renderer>().bounds;
                var ext = cam.InverseTransformVector(nb.size);
                var hext = cam.InverseTransformVector(hb.size);
                _nameBack.localPosition = frontLocal + new Vector3(0f, -lineH * 1.6f, 0.002f);
                _nameBack.localRotation = Quaternion.identity;
                _nameBack.localScale = new Vector3(Mathf.Max(Mathf.Abs(ext.x), Mathf.Abs(hext.x)) + lineH * 0.6f, lineH * 2.2f, 1f);
            }
        }

        private static void Place(Transform text, Vector3 local, float height)
        {
            text.localPosition = local;
            text.localRotation = Quaternion.identity;
            text.localScale = Vector3.one;
            var tm = text.GetComponent<TextMesh>();
            tm.characterSize = height * 10f / Mathf.Max(1, tm.fontSize);
        }

        private static void Fit(Transform holder, Transform model, float size)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) { b.Encapsulate(r.bounds); r.shadowCastingMode = ShadowCastingMode.Off; }
            float extent = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float scale = extent > 1e-4f ? size / extent : 1f;
            model.localScale = Vector3.one * scale;
            model.localPosition = -holder.InverseTransformPoint(b.center) * scale;
        }

        private TextMesh Text(string name, int fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var tm = go.AddComponent<TextMesh>();
            _font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = _font;
            tm.fontSize = fontSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _font.material;
            mr.sortingOrder = 2; // napisy zawsze nad tłem i ikonami
            return tm;
        }

        private static GameObject Quad(string name, Texture2D texture, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            var m = new Material(Flat()) { name = name };
            if (texture != null) m.mainTexture = texture;
            m.color = color;
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Texture2D _disc;

        private static Texture2D Disc()
        {
            if (_disc != null) return _disc;
            const int n = 64;
            _disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "RingDisc", hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - 31.5f, y - 31.5f).magnitude;
                    byte a = (byte)(255 * Mathf.Clamp01(31f - d));
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            _disc.SetPixels32(px);
            _disc.Apply();
            return _disc;
        }

        private static Material Flat()
        {
            if (_flat == null) _flat = new Material(Shader.Find("Sprites/Default")) { name = "RingFlat" };
            return _flat;
        }

        private static void SetLayer(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }
    }
}
