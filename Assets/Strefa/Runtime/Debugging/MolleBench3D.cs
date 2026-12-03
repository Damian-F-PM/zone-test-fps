using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Debugging
{
    /// <summary>
    /// Scena stołu MOLLE (spina model ze sceną, logika w <see cref="MolleSurface"/> i <see cref="MolleEditor"/>):
    /// model 3D kamizelki albo plecaka stojący na blacie (obrót skokowy o 90°), półprzezroczyste prostokąty slotów
    /// na taśmach paneli widocznych z miejsca gracza, ładownice jako klocki na modelu, podgląd zielony/czerwony
    /// i metalowa kratownica obok z nieprzypiętymi ładownicami pasującymi do elementu.
    /// </summary>
    public sealed class MolleBench3D
    {
        private const float SlotLift = 0.012f, PouchDepth = 0.055f;
        private static readonly Color SlotFree = new Color(0.85f, 0.9f, 0.7f, 0.28f);
        private static readonly Color SlotOk = new Color(0.2f, 0.9f, 0.3f, 0.6f);
        private static readonly Color SlotBad = new Color(0.95f, 0.2f, 0.15f, 0.6f);

        private readonly ItemInstance _gear;
        private readonly WearableDefinition _def;
        private readonly Material _material;
        private readonly GameObject _root;
        private readonly Transform _pivot, _model;
        private readonly Quaternion _baseRotation;
        private readonly Dictionary<BodyZone, Transform> _frames = new Dictionary<BodyZone, Transform>();
        private readonly List<(MolleGridSpec spec, Transform frame, Renderer[] cells)> _panels = new List<(MolleGridSpec, Transform, Renderer[])>();
        private readonly Dictionary<Collider, ItemInstance> _pouchColliders = new Dictionary<Collider, ItemInstance>();
        private readonly Dictionary<Collider, int> _grateColliders = new Dictionary<Collider, int>();
        private readonly List<GameObject> _pouches = new List<GameObject>();
        private readonly Dictionary<ItemInstance, Renderer> _pouchRenderers = new Dictionary<ItemInstance, Renderer>();
        private readonly Renderer _preview;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly RaycastHit[] _hits = new RaycastHit[32];
        private float _yaw, _yawVelocity;

        /// <summary>Widok: 0 przód do gracza, 1..3 kolejne obroty o 90°.</summary>
        public int View { get; private set; }
        public Vector3 ModelCenter { get; private set; }
        public Vector3 GrateCenter { get; private set; }
        public Transform Root => _root.transform;
        public int GrateCount => _grateColliders.Count;
        public int PouchCount => _pouches.Count;

        /// <param name="top">Środek blatu (wierzch).</param>
        /// <param name="towardPlayer">Poziomy kierunek od stołu do gracza (przód modelu patrzy na gracza).</param>
        /// <param name="side">Poziomy kierunek wzdłuż blatu, w którą stronę od modelu leży kratownica.</param>
        public MolleBench3D(ItemInstance gear, Material material, Animator body, Vector3 top, Vector3 towardPlayer, Vector3 side,
            IReadOnlyList<PouchDefinition> palette)
        {
            _gear = gear;
            _def = gear.Definition as WearableDefinition;
            _material = material;
            _root = new GameObject("MolleBench3D");
            _baseRotation = Quaternion.LookRotation(towardPlayer, Vector3.up);
            _pivot = new GameObject("Turntable").transform;
            _pivot.SetParent(_root.transform, false);
            _pivot.SetPositionAndRotation(top, _baseRotation);

            // Model: kopia modelu elementu (skórowany w pozie wiązania, sztywny plecak), postawiony na blacie.
            _model = new GameObject("Holder").transform;
            _model.SetParent(_pivot, false);
            if (_def != null && _def.Model != null)
            {
                var go = GearModel.Create(_def, _model, material);
                GearModel.ShowHarness(go, false);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.updateWhenOffscreen = true; smr.shadowCastingMode = ShadowCastingMode.Off; }
                foreach (var z in ZonesOf(_def)) _frames[z] = FrameFor(go.transform, z, body);
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(_model, false);
                box.transform.localScale = new Vector3(0.35f, 0.45f, 0.2f);
                foreach (var z in ZonesOf(_def)) _frames[z] = _model;
            }
            Seat(top);

            foreach (var spec in Molle.GridsOf(gear))
            {
                if (spec == null || !_frames.TryGetValue(spec.Zone, out var frame)) continue;
                var cells = new Renderer[spec.Columns * spec.Rows];
                for (int r = 0; r < spec.Rows; r++)
                    for (int c = 0; c < spec.Columns; c++)
                        cells[r * spec.Columns + c] = Quad($"Slot_{spec.Id}_{c}_{r}", frame, spec, new Vector2Int(c, r), Vector2Int.one, 0.84f, SlotFree, SlotLift);
                _panels.Add((spec, frame, cells));
            }
            var previewSpec = _panels.Count > 0 ? _panels[0].spec : null;
            _preview = previewSpec != null ? Quad("Preview", _panels[0].frame, previewSpec, Vector2Int.zero, Vector2Int.one, 1f, SlotOk, SlotLift + 0.004f) : null;
            if (_preview != null) _preview.enabled = false;

            BuildGrate(top, towardPlayer, side, palette);
            RebuildPouches(null);
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
        }

        // --- Model ---

        private static IEnumerable<BodyZone> ZonesOf(WearableDefinition def)
        {
            var zones = new HashSet<BodyZone>();
            if (def?.MolleGrids != null) foreach (var g in def.MolleGrids) if (g != null) zones.Add(g.Zone);
            zones.Add(BodyZone.Chest);
            return zones;
        }

        /// <summary>Układ, w którym leżą panele strefy: kość modelu skórowanego o tej samej nazwie co kość postaci; model sztywny: sam model (pivot = Chest).</summary>
        private static Transform FrameFor(Transform model, BodyZone zone, Animator body)
        {
            if (!GearModel.IsSkinnedModel(model.gameObject)) return model;
            var bone = body != null ? body.GetBoneTransform(BodyZoneMap.PrimaryBone(zone)) : null;
            var found = bone != null ? Find(model, bone.name) : null;
            return found != null ? found : model;
        }

        private static Transform Find(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var f = Find(child, name);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>Stawia model na blacie: dół obrysu (model + panele) na wierzchu, środek nad środkiem obrotnicy.</summary>
        private void Seat(Vector3 top)
        {
            var b = new Bounds(top, Vector3.zero);
            bool any = false;
            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            foreach (var spec in Molle.GridsOf(_gear))
            {
                if (spec == null || !_frames.TryGetValue(spec.Zone, out var f)) continue;
                var c = f.TransformPoint(spec.LocalCenter);
                if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c);
            }
            if (!any) return;
            Vector3 shift = new Vector3(top.x - b.center.x, top.y + 0.01f - b.min.y, top.z - b.center.z);
            _model.position += shift;
            b.center += shift;
            ModelCenter = b.center;
        }

        /// <summary>Obrót modelu skokowo o 90° (+1 w prawo, −1 w lewo); płynnie w <see cref="Tick"/>.</summary>
        public void Turn(int dir) => View = ((View + dir) % 4 + 4) % 4;

        public static float ViewYaw(int view) => (((view % 4) + 4) % 4) * 90f;

        /// <summary>Co klatkę: obrót obrotnicy, widoczność slotów z oka, zajęte komórki, podgląd.</summary>
        public void Tick(float dt, Vector3 eye, MolleEditor editor, MolleSurfaceHit hover)
        {
            float target = ViewYaw(View);
            _yaw = Mathf.SmoothDampAngle(_yaw, target, ref _yawVelocity, 0.08f, Mathf.Infinity, dt);
            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, target)) < 0.05f) { _yaw = target; _yawVelocity = 0f; }
            _pivot.rotation = _baseRotation * Quaternion.Euler(0f, _yaw, 0f);

            foreach (var (spec, frame, cells) in _panels)
            {
                bool facing = MolleSurface.Facing(spec, frame.localToWorldMatrix, eye);
                for (int i = 0; i < cells.Length; i++)
                {
                    var cell = new Vector2Int(i % spec.Columns, i / spec.Columns);
                    var at = Molle.At(_gear, spec.Id, cell);
                    cells[i].enabled = facing && (at == null || (editor != null && at == editor.DragPouch));
                }
            }

            if (_preview == null) return;
            _preview.enabled = false;
            if (editor == null || !editor.Dragging || !hover.Valid) return;
            var p = _panels.Find(x => x.spec.Id == hover.Panel);
            if (p.spec == null) return;
            var size = Molle.Footprint(editor.DragDef);
            var topLeft = editor.TopLeft(hover.Cell);
            bool ok = editor.CanDrop(hover.Panel, hover.Cell, out _);
            Place(_preview.transform, p.frame, p.spec, topLeft, size, 1f, SlotLift + 0.004f);
            Color(_preview, ok ? SlotOk : SlotBad);
            _preview.enabled = true;
        }

        /// <summary>Panele z bieżącymi macierzami kości (do trafień kursora).</summary>
        public IEnumerable<MollePanelPose> Panels()
        {
            foreach (var (spec, frame, _) in _panels) yield return new MollePanelPose(spec, frame.localToWorldMatrix);
        }

        // --- Ładownice na modelu ---

        /// <summary>Klocki zamontowanych ładownic (po każdej zmianie układu). <paramref name="lifted"/> (przeciągana) jest ukryta.</summary>
        public void RebuildPouches(ItemInstance lifted)
        {
            foreach (var go in _pouches) if (go != null) Object.Destroy(go);
            _pouches.Clear();
            _pouchColliders.Clear();
            _pouchRenderers.Clear();
            foreach (var m in Molle.Placements(_gear))
            {
                if (m.Normal == Vector3.zero || !_frames.TryGetValue(m.Zone, out var frame)) continue;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"Pouch_{m.Address}";
                go.transform.SetParent(frame, false);
                go.transform.localPosition = m.Center + m.Normal * (PouchDepth * 0.5f + SlotLift);
                go.transform.localRotation = Quaternion.LookRotation(m.Normal, Vector3.up);
                go.transform.localScale = new Vector3(m.Face.x, m.Face.y, PouchDepth);
                var col = go.GetComponent<Collider>();
                col.isTrigger = true;
                var r = go.GetComponent<Renderer>();
                if (_material != null) r.sharedMaterial = _material;
                Color(r, PouchColor(m.Pouch.Definition as PouchDefinition));
                r.enabled = m.Pouch != lifted;
                _pouches.Add(go);
                _pouchColliders[col] = m.Pouch;
                _pouchRenderers[m.Pouch] = r;
            }
        }

        public void SetLifted(ItemInstance lifted)
        {
            foreach (var kv in _pouchRenderers) if (kv.Value != null) kv.Value.enabled = kv.Key != lifted;
        }

        private static Color PouchColor(PouchDefinition def) =>
            def == null ? UnityEngine.Color.gray : UnityEngine.Color.Lerp(RadialIcons.ColorOf(RadialIcons.For(def)), new Color(0.25f, 0.27f, 0.2f), 0.45f);

        // --- Kratownica ---

        private void BuildGrate(Vector3 top, Vector3 towardPlayer, Vector3 side, IReadOnlyList<PouchDefinition> palette)
        {
            var fits = new List<int>();
            if (palette != null)
                for (int i = 0; i < palette.Count; i++) if (MolleSurface.Fits(_def, palette[i])) fits.Add(i);
            const float width = 0.46f, depth = 0.34f;
            GrateCenter = top + side.normalized * 0.44f + towardPlayer.normalized * 0.08f;
            var grate = new GameObject("Kratownica").transform;
            grate.SetParent(_root.transform, false);
            grate.SetPositionAndRotation(GrateCenter, Quaternion.LookRotation(towardPlayer, Vector3.up));
            var metal = new Color(0.32f, 0.34f, 0.36f);
            // Rama i pręty (kratownica stoi na nóżkach 2 cm nad blatem).
            Bar(grate, new Vector3(0f, 0.02f, depth * 0.5f), new Vector3(width, 0.012f, 0.012f), metal);
            Bar(grate, new Vector3(0f, 0.02f, -depth * 0.5f), new Vector3(width, 0.012f, 0.012f), metal);
            Bar(grate, new Vector3(width * 0.5f, 0.02f, 0f), new Vector3(0.012f, 0.012f, depth), metal);
            Bar(grate, new Vector3(-width * 0.5f, 0.02f, 0f), new Vector3(0.012f, 0.012f, depth), metal);
            for (int i = 1; i < 8; i++) Bar(grate, new Vector3(-width * 0.5f + i * width / 8f, 0.018f, 0f), new Vector3(0.005f, 0.005f, depth), metal);
            for (int i = 1; i < 6; i++) Bar(grate, new Vector3(0f, 0.016f, -depth * 0.5f + i * depth / 6f), new Vector3(width, 0.004f, 0.004f), metal);
            for (int i = 0; i < 4; i++) Bar(grate, new Vector3((i % 2 == 0 ? -1 : 1) * width * 0.45f, 0.007f, (i < 2 ? -1 : 1) * depth * 0.45f), new Vector3(0.012f, 0.014f, 0.012f), metal);

            // Ładownice leżą rzędami (czołem do góry), od lewej z tyłu.
            float x = -width * 0.5f + 0.02f, z = depth * 0.5f - 0.02f, rowDepth = 0f;
            foreach (int index in fits)
            {
                var def = palette[index];
                var size = Molle.Footprint(def);
                float w = size.x * 0.045f + 0.01f, d = size.y * 0.05f + 0.01f;
                if (x + w > width * 0.5f - 0.01f) { x = -width * 0.5f + 0.02f; z -= rowDepth + 0.02f; rowDepth = 0f; }
                if (z - d < -depth * 0.5f) break;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"Grate_{def.Id}";
                go.transform.SetParent(grate, false);
                go.transform.localPosition = new Vector3(x + w * 0.5f, 0.026f + 0.02f, z - d * 0.5f);
                go.transform.localScale = new Vector3(w, 0.04f, d);
                var r = go.GetComponent<Renderer>();
                if (_material != null) r.sharedMaterial = _material;
                Color(r, PouchColor(def));
                _grateColliders[go.GetComponent<Collider>()] = index;
                x += w + 0.02f;
                rowDepth = Mathf.Max(rowDepth, d);
            }
        }

        private void Bar(Transform parent, Vector3 local, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Pret";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (_material != null) r.sharedMaterial = _material;
            Color(r, color);
        }

        // --- Trafienia ---

        /// <summary>Co jest pod promieniem kursora: ładownica na modelu, ładownica na kratownicy, komórka panelu (najbliższe).</summary>
        public bool Pick(Ray ray, ItemInstance ignore, out ItemInstance pouch, out int grateIndex, out MolleSurfaceHit cell)
        {
            pouch = null; grateIndex = -1;
            MolleSurface.Pick(ray, Panels(), out cell);
            float best = cell.Valid ? cell.Distance : float.MaxValue;
            int n = Physics.RaycastNonAlloc(ray, _hits, 5f, ~0, QueryTriggerInteraction.Collide);
            Collider nearest = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == null || (!_pouchColliders.ContainsKey(c) && !_grateColliders.ContainsKey(c))) continue;
                if (ignore != null && _pouchColliders.TryGetValue(c, out var owner) && owner == ignore) continue;
                if (_hits[i].distance < nearestDistance) { nearestDistance = _hits[i].distance; nearest = c; }
            }
            if (nearest == null) return cell.Valid;
            if (_grateColliders.TryGetValue(nearest, out int g)) { if (nearestDistance < best) { grateIndex = g; cell = default; } return true; }
            pouch = _pouchColliders[nearest];
            return true;
        }

        /// <summary>Punkt świata na kratownicy dla ładownicy z palety (do testów i podpowiedzi).</summary>
        public bool GratePoint(int paletteIndex, out Vector3 point)
        {
            foreach (var kv in _grateColliders)
                if (kv.Value == paletteIndex) { point = kv.Key.bounds.center + Vector3.up * kv.Key.bounds.extents.y; return true; }
            point = default;
            return false;
        }

        /// <summary>Środek klocka ładownicy na modelu (świat).</summary>
        public bool PouchPoint(ItemInstance pouch, out Vector3 point)
        {
            if (pouch != null && _pouchRenderers.TryGetValue(pouch, out var r) && r != null) { point = r.bounds.center; return true; }
            point = default;
            return false;
        }

        /// <summary>Środek komórki panelu w świecie (z lekkim odsunięciem na zewnątrz).</summary>
        public bool CellPoint(string panel, Vector2Int cell, out Vector3 point)
        {
            foreach (var (spec, frame, _) in _panels)
                if (spec.Id == panel)
                {
                    var m = frame.localToWorldMatrix;
                    point = MolleSurface.AreaCenter(spec, m, cell, Vector2Int.one) + MolleSurface.Normal(spec, m) * SlotLift;
                    return true;
                }
            point = default;
            return false;
        }

        public bool PanelVisible(string panel, Vector3 eye)
        {
            foreach (var (spec, frame, _) in _panels)
                if (spec.Id == panel) return MolleSurface.Facing(spec, frame.localToWorldMatrix, eye);
            return false;
        }

        // --- Pomocnicze ---

        private Renderer Quad(string name, Transform frame, MolleGridSpec spec, Vector2Int cell, Vector2Int size, float fill, Color color, float lift)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Flat();
            r.shadowCastingMode = ShadowCastingMode.Off;
            Place(go.transform, frame, spec, cell, size, fill, lift);
            Color(r, color);
            return r;
        }

        private static void Place(Transform t, Transform frame, MolleGridSpec spec, Vector2Int cell, Vector2Int size, float fill, float lift)
        {
            if (t.parent != frame) t.SetParent(frame, false);
            t.localPosition = spec.AreaCenter(cell, size) + spec.Normal * lift;
            t.localRotation = Quaternion.LookRotation(-spec.Normal, spec.Up.normalized);
            t.localScale = new Vector3(size.x * spec.Pitch.x * fill, size.y * spec.Pitch.y * fill, 1f);
        }

        private void Color(Renderer r, Color c)
        {
            _block.Clear();
            _block.SetColor("_BaseColor", c);
            _block.SetColor("_Color", c);
            r.SetPropertyBlock(_block);
        }

        private static Material _flat;
        private static Material Flat()
        {
            if (_flat == null) _flat = new Material(Shader.Find("Sprites/Default")) { name = "MolleSlot" };
            return _flat;
        }
    }
}
