using System;
using System.Collections.Generic;
using System.Text;
using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Ekwipunek gracza: zakładanie i zdejmowanie elementów (reguły w <see cref="WornSet"/>), klocki greybox
    /// na kościach Humanoid i punkty kieszeni (miejsce ikon i cel dłoni w kolejnych etapach). Linie na F3.
    /// </summary>
    public sealed partial class Equipment : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private LoadoutDefinition startingLoadout;
        [Tooltip("Materiał klocków greybox; kolor z WearableDefinition.GreyboxColor przez MaterialPropertyBlock.")]
        [SerializeField] private Material greyboxMaterial;
        [Tooltip("Właściwość pokazywana na F3 jako masa niesiona.")]
        [SerializeField] private PropertyDefinition massProperty;
        [Tooltip("Linie ekwipunku w nakładce F3 (gracz); przeciwnicy ich nie piszą.")]
        [SerializeField] private bool debugLines = true;

        private readonly WornSet _worn = new WornSet();
        private readonly Dictionary<ItemInstance, WornVisual> _visuals = new Dictionary<ItemInstance, WornVisual>();
        private MaterialPropertyBlock _block;

        public WornSet Worn => _worn;
        /// <summary>Sloty lewego przedramienia (zegarek, kompas, panel detektora); zmiana wywołuje <see cref="Changed"/>.</summary>
        public ForearmSlots Forearm
        {
            get
            {
                if (_forearm == null) { _forearm = new ForearmSlots(); _forearm.Changed += OnChanged; }
                return _forearm;
            }
        }
        private ForearmSlots _forearm;
        public Material GreyboxMaterial => greyboxMaterial;
        public IReadOnlyList<ItemInstance> Items => _worn.Items;
        public event Action Changed;

        public void Configure(Animator humanoid, LoadoutDefinition loadout, Material material, PropertyDefinition mass, bool showDebugLines = true)
        {
            animator = humanoid; startingLoadout = loadout; greyboxMaterial = material; massProperty = mass; debugLines = showDebugLines;
        }

        private void Start()
        {
            if (startingLoadout == null) { RefreshDebug(); return; }
            // Zestaw startowy zakładamy w całości i dopiero wtedy jedno Changed: słuchacze (np. numery kieszeni)
            // widzą stan końcowy, a nie pośredni (kieszeń koszuli dostałaby numer, zanim zakryje ją kamizelka).
            _suppressChanged = true;
            try
            {
                foreach (var item in startingLoadout.CreateItems())
                    if (!TryWear(item))
                        Debug.LogWarning($"[Strefa] Nie można założyć {item.Definition.DisplayName}: koliduje z {Names(_worn.Conflicts(item))}", this);
            }
            finally { _suppressChanged = false; }
            OnChanged();
        }

        private bool _suppressChanged;

        private void OnDestroy()
        {
            RestoreBody();
            foreach (var v in _visuals.Values) v.Destroy();
            _visuals.Clear();
            if (!debugLines) return;
            foreach (var key in new[] { "Założone", "Warstwy", "Przedramię", "Masa niesiona", "Kieszenie", "Izolacja" }) DebugOverlay.RemoveLine(key);
        }

        public bool CanWear(ItemInstance item, out List<ItemInstance> conflicts)
        {
            conflicts = _worn.Conflicts(item);
            return _worn.CanWear(item);
        }

        public bool TryWear(ItemInstance item)
        {
            if (!_worn.TryWear(item)) return false;
            _visuals[item] = BuildVisual(item);
            _layersDirty = true;
            OnChanged();
            return true;
        }

        public bool TakeOff(ItemInstance item)
        {
            if (!_worn.Remove(item)) return false;
            if (_visuals.TryGetValue(item, out var v)) { v.Destroy(); _visuals.Remove(item); }
            _layersDirty = true;
            OnChanged();
            return true;
        }

        /// <summary>Masa wszystkiego, co założone, z zawartością (kg); 0 bez właściwości masy. Liczy od nowa przy każdym wywołaniu.</summary>
        public float CarriedMass => massProperty != null ? _worn.CarriedTotals().Get(massProperty) : 0f;

        /// <summary>Masa egzemplarza z zawartością (ładownice, kieszenie), wg właściwości masy; 0 bez niej.</summary>
        public float MassOf(ItemInstance item)
        {
            if (massProperty == null || item == null) return 0f;
            var totals = new PropertyTotals();
            foreach (var i in InventoryQuery.CarriedItems(item)) totals.Add(i.Definition.Properties, i.Count);
            return totals.Get(massProperty);
        }

        /// <summary>Punkt kieszeni na postaci (ikona, cel dłoni); null, gdy kieszeń nie jest założona.</summary>
        public Transform AnchorOf(Pocket pocket)
        {
            foreach (var v in _visuals.Values)
                if (v.Anchors.TryGetValue(pocket, out var t)) return t;
            return null;
        }

        private void OnChanged()
        {
            if (_suppressChanged) return;
            if (_layersDirty) RefitLayers();
            RefreshDebug();
            Changed?.Invoke();
        }

        // --- Greybox na kościach ---

        private sealed class WornVisual
        {
            public readonly List<GameObject> Parts = new List<GameObject>();
            public readonly Dictionary<Pocket, Transform> Anchors = new Dictionary<Pocket, Transform>();
            /// <summary>Skórowane siatki z danymi warstw (generator): wypychane i maskowane przy każdym przebraniu.</summary>
            public readonly List<LayerTarget> Fits = new List<LayerTarget>();
            /// <summary>Klucze korekcyjne rąk (długie okrycia): ustawiane co klatkę z kierunku ramienia.</summary>
            public readonly List<CorrectiveBinding> Correctives = new List<CorrectiveBinding>();
            /// <summary>Mapy zmarszczek (generator, sekcja normalne): wagi shadera ustawiane co klatkę z kątów stawów.</summary>
            public readonly List<WrinkleBinding> Wrinkles = new List<WrinkleBinding>();

            /// <summary>Klucze korekcyjne z wtyczki kroju (barki, łokcie, biodra, kolana): ustawiane co klatkę z kątów stawów.</summary>
            public readonly List<GarmentBinding> Garments = new List<GarmentBinding>();

            public void Destroy()
            {
                Fits.Clear();
                Garments.Clear();
                Correctives.Clear();
                Wrinkles.Clear();
                foreach (var p in Parts)
                {
                    if (p == null) continue;
                    if (p.TryGetComponent<SkinnedMeshRenderer>(out var smr) && smr.sharedMesh != null && smr.name.EndsWith(ShellSuffix))
                    {
                        if (Application.isPlaying) UnityEngine.Object.Destroy(smr.sharedMesh); else UnityEngine.Object.DestroyImmediate(smr.sharedMesh);
                    }
                    if (Application.isPlaying) UnityEngine.Object.Destroy(p); else UnityEngine.Object.DestroyImmediate(p);
                }
                Parts.Clear();
                Anchors.Clear();
            }
        }

        /// <summary>Kość z mapowania Humanoid; awaryjnie po nazwie (manekin nazywa kości jak HumanBodyBones).</summary>
        private Transform Bone(HumanBodyBones bone)
        {
            if (animator == null) return null;
            var t = animator.isHuman ? animator.GetBoneTransform(bone) : null;
            return t != null ? t : FindDeep(animator.transform, bone.ToString());
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private WornVisual BuildVisual(ItemInstance item)
        {
            var visual = new WornVisual();
            var def = WornSet.WearableOf(item);
            if (def == null) return visual;
            Color color = def.GreyboxColor;
            Color pocketColor = Color.Lerp(color, Color.black, 0.3f);

            // Model skórowany (ubranie, kamizelka: WearableModelBinder) zamiast warstw z kształtu ciała.
            var body = BodyRenderer();
            var surfaces = AttachSkinned(def, body, color);
            foreach (var smr in surfaces) visual.Parts.Add(smr.gameObject);
            BindCorrectives(def, surfaces, visual.Correctives);
            BindWrinkles(def, surfaces, color, visual.Wrinkles);
            BindGarmentShapes(surfaces, visual.Garments);
            if (def.LayerData != null && def.LayerData.IsSet)
                foreach (var smr in surfaces)
                {
                    var target = LayerTarget.Capture(smr, def.LayerData);
                    if (target != null) visual.Fits.Add(target);
                }
            bool skinned = surfaces.Count > 0;

            // Bryły placeholdera (nakrycia głowy i twarzy, okrycia wierzchnie) zamiast powłoki z kształtu ciała.
            var parts = (def as ClothingDefinition)?.Parts;
            bool hasParts = parts != null && parts.Count > 0;
            if (hasParts)
                foreach (var part in parts)
                {
                    var bone = Bone(part.Bone);
                    if (bone == null || part == null) continue;
                    var go = Box($"{def.Id}_{part.Bone}_{part.Shape}", bone, part.Offset, Quaternion.Euler(part.Euler), part.Size,
                        part.Color.a > 0f ? part.Color : color, part.Shape);
                    // Na głowie: z oczu niewidoczne (jak głowa), widać w lustrze i w cieniu.
                    if (part.OnHead) go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    visual.Parts.Add(go);
                }

            // Z meshem ciała: warstwy na kształcie ciała (jedna na warstwę), kieszenie przyklejone do ich powierzchni.
            if (body != null && !skinned && !hasParts)
            {
                var byLayer = new Dictionary<WearLayer, HashSet<BodyZone>>();
                foreach (var c in def.Coverage)
                {
                    if (c.Layer == WearLayer.Back) continue;
                    if (!byLayer.TryGetValue(c.Layer, out var set)) byLayer[c.Layer] = set = new HashSet<BodyZone>();
                    set.Add(c.Zone);
                }
                foreach (var kv in byLayer)
                {
                    var shell = Shell(body, def, kv.Key, kv.Value, color);
                    if (shell == null) continue;
                    visual.Parts.Add(shell.gameObject);
                    surfaces.Add(shell);
                }
            }

            foreach (var c in def.Coverage)
            {
                float inflate = 0.006f + 0.006f * (int)c.Layer;
                if (c.Zone == BodyZone.Back && c.Layer == WearLayer.Back)
                {
                    var chest = Bone(HumanBodyBones.Chest);
                    if (chest != null && def.Model != null)
                        visual.Parts.Add(GearModel.Create(def, chest, greyboxMaterial));
                    else if (chest != null)
                        visual.Parts.Add(Box($"{def.Id}_Back", chest, new Vector3(0f, 0.12f, -0.25f), Quaternion.identity, new Vector3(0.32f, 0.42f, 0.22f), color));
                    continue;
                }
                if (body != null || skinned || hasParts) continue; // warstwa już jest z meshu ciała, modelu albo brył
                foreach (var s in BodyZoneMap.Segments(c.Zone))
                {
                    var from = Bone(s.From);
                    var to = Bone(s.To);
                    if (from == null || to == null) continue;
                    Vector3 local = from.InverseTransformPoint(to.position);
                    float length = local.magnitude;
                    if (length < 0.001f) continue;
                    float t = s.Thickness + inflate * 2f;
                    float d = s.Depth + inflate * 2f;
                    var rotation = Quaternion.FromToRotation(Vector3.up, local / length);
                    visual.Parts.Add(Box($"{def.Id}_{c.Zone}_{s.From}", from, local * 0.5f, rotation, new Vector3(t, length * 0.98f, d), color));
                }
            }

            var container = item.GetState<ContainerState>();
            if (container != null)
                foreach (var pocket in container.Pockets) AddPocket(visual, def, pocket, pocket.Spec.Zone, pocket.Spec.LocalOffset, pocketColor, surfaces, body, false);

            // Ładownice w slotach i na MOLLE: klocek na miejscu z siatki (rozmiar z liczby komórek), punkt kieszeni na nim.
            foreach (var m in Molle.Placements(item))
                foreach (var pocket in InventoryQuery.PocketsOf(m.Pouch))
                    AddPocket(visual, def, pocket, m.Zone, m.Center, pocketColor, surfaces, body, true, m.Normal, m.Face);
            return visual;
        }

        /// <summary>Przebudowuje wygląd założonego elementu po zmianie (np. ładownice przełożone na stole MOLLE) i powiadamia słuchaczy.</summary>
        public void RefreshItem(ItemInstance item)
        {
            if (item == null || !_visuals.ContainsKey(item)) return;
            if (_visuals.TryGetValue(item, out var v)) v.Destroy();
            _visuals[item] = BuildVisual(item);
            _layersDirty = true;
            OnChanged();
        }

        private void AddPocket(WornVisual visual, WearableDefinition def, Pocket pocket, BodyZone zone, Vector3 offset, Color color,
            List<SkinnedMeshRenderer> surfaces, SkinnedMeshRenderer body, bool pouch, Vector3 normal = default, Vector2 face = default)
        {
            var bone = Bone(BodyZoneMap.PrimaryBone(zone));
            if (bone == null) return;
            if (pocket.Spec.IsAttachPoint)
            {
                // Karabińczyk / troki: punkt na zewnątrz elementu (+Z punktu = Outward), przedmiot wisi na nim widocznie.
                var point = new GameObject($"{def.Id}_Attach_{pocket.Spec.Id}").transform;
                point.SetParent(bone, false);
                point.localPosition = offset;
                var up = Mathf.Abs(Vector3.Dot(pocket.Spec.Outward, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
                point.localRotation = Quaternion.LookRotation(pocket.Spec.Outward, up);
                AttachVisual.Add(point, pocket, greyboxMaterial);
                visual.Parts.Add(point.gameObject);
                visual.Anchors[pocket] = point;
                return;
            }
            if (def.Model != null && !pouch)
            {
                // Model ma własne kieszenie: tylko niewidoczny punkt kieszeni (ikona, cel dłoni). Ładownice w slotach
                // (np. MOLLE plate carriera) model nie ma: te zostają klockami przyklejonymi do jego powierzchni.
                var anchor = new GameObject($"{def.Id}_Pocket_{pocket.Spec.Id}").transform;
                anchor.SetParent(bone, false);
                anchor.localPosition = offset;
                visual.Parts.Add(anchor.gameObject);
                visual.Anchors[pocket] = anchor;
                return;
            }
            // Realne rozmiary: ładownica (np. podwójna na STANAG ok. 16 × 13 × 6 cm), kieszeń ubrania płaska (2 cm).
            var grid = pocket.Spec.Grid;
            var size = pouch
                ? new Vector3(0.06f * grid.x + 0.035f, 0.035f * grid.y + 0.09f, 0.055f)
                : new Vector3(0.035f * grid.x + 0.04f, 0.035f * grid.y + 0.06f, 0.014f);
            if (pouch && face != Vector2.zero) size = new Vector3(face.x, face.y, size.z);
            var rotation = normal != Vector3.zero ? Quaternion.LookRotation(normal, Vector3.up) : Quaternion.identity;
            var axis = BoneAxis(zone, bone);
            if (body != null && axis.sqrMagnitude > 1e-6f && !(def is BackpackDefinition))
            {
                var surface = SurfaceInBone(surfaces.Count > 0 ? surfaces : new List<SkinnedMeshRenderer> { body }, bone);
                offset = ClothingShell.SnapToSurface(offset, axis, surface, size.z);
                var radial = Vector3.ProjectOnPlane(offset, axis);
                if (radial.sqrMagnitude > 1e-6f) rotation = Quaternion.LookRotation(radial.normalized, axis.normalized);
            }
            else if (pouch && normal != Vector3.zero) offset += normal * (size.z * 0.5f); // plecak: ładownica na zewnętrznej ściance panelu
            var box = Box($"{def.Id}_Pocket_{pocket.Spec.Id}", bone, offset, rotation, size, color);
            visual.Parts.Add(box);
            visual.Anchors[pocket] = box.transform;
        }

        // --- Modele skórowane (ubrania, kamizelki) ---

        /// <summary>
        /// Skórowane siatki z <see cref="WearableDefinition.Model"/> (prefab z WearableModelBinder: szkielet manekina w T-pozie
        /// + mesh) podpięte pod kości tej postaci po nazwach; bindpose z prefabu pasuje, bo szkielet to ten sam manekin.
        /// Mesh jest kopią (jak powłoki: niszczony z warstwą). Pusta lista dla modelu sztywnego (plecak) albo bez modelu.
        /// </summary>
        private List<SkinnedMeshRenderer> AttachSkinned(WearableDefinition def, SkinnedMeshRenderer body, Color color)
        {
            var result = new List<SkinnedMeshRenderer>();
            if (def.Model == null || animator == null) return result;
            var parent = body != null ? body.transform.parent : animator.transform;
            foreach (var source in def.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (source.sharedMesh == null) continue;
                var sourceBones = source.bones;
                var bones = new Transform[sourceBones.Length];
                bool complete = true;
                for (int i = 0; i < sourceBones.Length; i++)
                {
                    bones[i] = sourceBones[i] != null ? FindDeep(animator.transform, sourceBones[i].name) : null;
                    if (bones[i] == null) complete = false;
                }
                if (!complete || bones.Length == 0)
                {
                    Debug.LogWarning($"[Strefa] {def.Id}: model {source.name} ma kości spoza szkieletu postaci, zostaje powłoka z ciała.", this);
                    continue;
                }
                var go = new GameObject($"{def.Id}_{source.name}{ShellSuffix}");
                go.transform.SetParent(parent, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = UnityEngine.Object.Instantiate(source.sharedMesh);
                smr.sharedMesh.name = source.sharedMesh.name;
                smr.bones = bones;
                smr.rootBone = source.rootBone != null ? FindDeep(animator.transform, source.rootBone.name) : null;
                if (smr.rootBone == null) smr.rootBone = bones[0];
                smr.updateWhenOffscreen = true;
                bool detail = def.LayerData != null && def.LayerData.IsDetail(source.sharedMesh);
                // Rzecz z maską chowa ciało pod sobą, więc sama musi rzucać cień (inaczej zostaje cień dłoni i stóp).
                smr.shadowCastingMode = def.LayerData?.BodyMask != null && !detail ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                int slots = GearModel.SlotCount(smr);
                // Slot 0 (tkanina) rzeczy z normal mapami: materiał Strefa/Ubranie z teksturami rzeczy (Equipment.Wrinkles).
                var fabric = FabricMaterial(def, source);
                var own = detail && def.DetailMaterial != null ? def.DetailMaterial : def.ClothMaterial;
                var plain = own != null ? own : greyboxMaterial;
                if (plain != null || fabric != null)
                {
                    var mats = new Material[slots];
                    for (int i = 0; i < slots; i++) mats[i] = i == 0 && fabric != null ? fabric : plain != null ? plain : fabric;
                    smr.sharedMaterials = mats;
                }
                else smr.sharedMaterials = source.sharedMaterials;
                _block ??= new MaterialPropertyBlock();
                // Blok koloru tylko dla istniejących slotów materiałów (bez materiału Unity zgłasza błąd indeksu).
                int colored = Mathf.Min(slots, smr.sharedMaterials.Length);
                for (int i = 0; i < colored; i++)
                {
                    var c = def.ColorOf(source.name, i);
                    _block.Clear();
                    _block.SetColor("_BaseColor", c);
                    _block.SetColor("_Color", c);
                    smr.SetPropertyBlock(_block, i);
                }
                result.Add(smr);
            }
            return result;
        }

        // --- Warstwy z meshu ciała ---

        /// <summary>Skórowany mesh ciała (największy renderer postaci poza głową i warstwami ubrań); null przy manekinie z klocków.</summary>
        private SkinnedMeshRenderer BodyRenderer()
        {
            if (animator == null) return null;
            SkinnedMeshRenderer best = null;
            foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null || !r.sharedMesh.isReadable || r.name.EndsWith("_Head") || r.name.EndsWith(ShellSuffix)) continue;
                if (best == null || r.sharedMesh.vertexCount > best.sharedMesh.vertexCount) best = r;
            }
            return best;
        }

        private const string ShellSuffix = "_Shell";
        private Dictionary<Transform, HumanBodyBones> _humanByTransform;

        private HumanBodyBones? HumanOf(Transform t)
        {
            if (t == null) return null;
            if (_humanByTransform == null)
            {
                _humanByTransform = new Dictionary<Transform, HumanBodyBones>();
                for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
                {
                    var b = Bone((HumanBodyBones)i);
                    if (b != null && !_humanByTransform.ContainsKey(b)) _humanByTransform[b] = (HumanBodyBones)i;
                }
            }
            if (_humanByTransform.TryGetValue(t, out var h)) return h;
            // Siatki są skórowane na dzieci kształtu kości (Strefa.Body.SkeletonLayout): liczy się kość-rodzic.
            return t.name.EndsWith(Strefa.Body.SkeletonLayout.ShapeSuffix) ? HumanOf(t.parent) : null;
        }

        private SkinnedMeshRenderer Shell(SkinnedMeshRenderer body, WearableDefinition def, WearLayer layer, HashSet<BodyZone> zones, Color color)
        {
            var humans = new List<HumanBodyBones?>();
            foreach (var b in body.bones) humans.Add(HumanOf(b));
            var mesh = ClothingShell.Build(SourceMesh(body), humans, zones, ClothingShell.Offset(layer), $"{def.Id}_{layer}");
            if (mesh == null) return null;
            var go = new GameObject($"{def.Id}_{layer}{ShellSuffix}");
            go.transform.SetParent(body.transform.parent, false);
            go.transform.localPosition = body.transform.localPosition;
            go.transform.localRotation = body.transform.localRotation;
            go.transform.localScale = body.transform.localScale;
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = body.bones;
            smr.rootBone = body.rootBone;
            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (greyboxMaterial != null) smr.sharedMaterial = greyboxMaterial;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_Color", color);
            smr.SetPropertyBlock(_block);
            return smr;
        }

        /// <summary>Oś kości strefy (do jej dziecka w odcinku strefy), w układzie kości; plecy i głowa: w górę.</summary>
        private Vector3 BoneAxis(BodyZone zone, Transform bone)
        {
            foreach (var s in BodyZoneMap.Segments(zone))
            {
                var to = Bone(s.To);
                if (Bone(s.From) == bone && to != null) return bone.InverseTransformPoint(to.position);
            }
            return Vector3.up;
        }

        /// <summary>Wierzchołki powierzchni (w pozie wiązania) w układzie kości: tu przyklejają się kieszenie.</summary>
        private static List<Vector3> SurfaceInBone(List<SkinnedMeshRenderer> renderers, Transform bone)
        {
            var result = new List<Vector3>();
            foreach (var r in renderers)
            {
                int index = System.Array.IndexOf(r.bones, bone);
                if (index < 0 || r.sharedMesh == null) continue;
                var bind = r.sharedMesh.bindposes[index];
                foreach (var v in r.sharedMesh.vertices) result.Add(bind.MultiplyPoint3x4(v));
            }
            return result;
        }

        private GameObject Box(string name, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 size, Color color,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (Application.isPlaying) UnityEngine.Object.Destroy(collider); else UnityEngine.Object.DestroyImmediate(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (greyboxMaterial != null) renderer.sharedMaterial = greyboxMaterial;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_Color", color);
            renderer.SetPropertyBlock(_block);
            return go;
        }

        // --- F3 ---

        private void RefreshDebug()
        {
            if (!debugLines) return;
            DebugOverlay.SetLine("Założone", _worn.Items.Count == 0 ? "—" : Names(_worn.Items));
            DebugOverlay.SetLine("Warstwy", _worn.Items.Count == 0 ? "—" : Names(_worn.Layered)
                + (LayerMode == Strefa.Inventory.Layers.LayerFitMode.Flatten ? " (spłaszczanie)" : LayerMode == Strefa.Inventory.Layers.LayerFitMode.Push ? " (wypychanie)" : "") + (LayerReport.Length > 0 ? $"  [{LayerReport}]" : ""));
            var onForearm = new List<ItemInstance>();
            foreach (var (_, item) in Forearm.Worn()) onForearm.Add(item);
            DebugOverlay.SetLine("Przedramię", onForearm.Count == 0 ? "—" : Names(onForearm));
            if (massProperty != null) DebugOverlay.SetLine("Masa niesiona", massProperty.Format(_worn.CarriedTotals().Get(massProperty)));

            int open = 0, all = 0, items = 0;
            foreach (var (_, p) in _worn.Pockets(true, true))
            {
                all++;
                items += p.ItemCount;
                if (p.Spec.Access != PocketAccess.RequiresRemoval) open++;
            }
            int covered = 0;
            foreach (var _ in _worn.Pockets(false, true)) covered++;
            foreach (var _ in _worn.Pockets()) covered--;
            DebugOverlay.SetLine("Kieszenie", $"{open - covered} pod ręką, {covered} zakrytych, {all - open} po zdjęciu, {items} przedmiotów");

            // Właściwości per strefa: każda właściwość, która występuje w jakiejś strefie.
            var properties = new List<PropertyDefinition>();
            foreach (var worn in _worn.Items)
                foreach (var c in WornSet.WearableOf(worn).Coverage)
                    foreach (var v in c.Properties.Values)
                        if (v.Property != null && !properties.Contains(v.Property)) properties.Add(v.Property);
            foreach (var property in properties)
            {
                var sb = new StringBuilder();
                foreach (BodyZone zone in Enum.GetValues(typeof(BodyZone)))
                {
                    var totals = _worn.ZoneTotals(zone);
                    if (!totals.Values.ContainsKey(property)) continue;
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(BodyZoneMap.DisplayName(zone)).Append(' ').Append(property.Format(totals.Get(property)));
                }
                DebugOverlay.SetLine(property.DisplayName, sb.ToString());
            }
        }

        private static string Names(IEnumerable<ItemInstance> items)
        {
            var names = new List<string>();
            foreach (var i in items) names.Add(i.Definition.DisplayName);
            return string.Join(", ", names);
        }
    }
}
