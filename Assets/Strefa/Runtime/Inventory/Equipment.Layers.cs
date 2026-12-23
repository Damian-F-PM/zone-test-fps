using System.Collections.Generic;
using Strefa.Inventory.Layers;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Warstwy dynamiczne na postaci: po każdym przebraniu (założenie, zdjęcie, przestawienie kolejności) rzeczy z danymi
    /// warstw z generatora wypychają się nad to, co pod nimi, a niższe warstwy i ciało chowają się pod maską wyższych
    /// (<see cref="LayerStack"/>). Kolejność: <see cref="WornSet.Layered"/> (plecak zawsze ostatni).
    /// </summary>
    public sealed partial class Equipment
    {
        private bool _layersDirty;
        private LayerStack _layers;
        private SkinnedMeshRenderer _maskedBody;
        private Mesh _bodyOriginal, _bodyCopy;
        private BodyNormalAtlas _atlas;
        private Mesh _atlasSource;
        private static readonly Dictionary<(Texture2D, Texture2D), LayerField> FieldCache = new Dictionary<(Texture2D, Texture2D), LayerField>();

        /// <summary>
        /// Nakładanie (domyślnie: ubrania nie rosną, tylko się przykrywają, szpej leży na ubraniach), wypychanie wyższych
        /// albo spłaszczanie niższych (do porównania, przełącznik w lustrze).
        /// </summary>
        public LayerFitMode LayerMode { get; private set; } = LayerFitMode.Overlap;

        /// <summary>Następny sposób dopasowania (nakładanie → wypychanie → spłaszczanie) i dopasowanie od nowa.</summary>
        public void ToggleLayerMode()
        {
            LayerMode = LayerMode == LayerFitMode.Overlap ? LayerFitMode.Push : LayerMode == LayerFitMode.Push ? LayerFitMode.Flatten : LayerFitMode.Overlap;
            _layersDirty = true;
            OnChanged();
        }

        /// <summary>Stos warstw z ostatniego przebrania (null, gdy żadna rzecz nie ma danych warstw).</summary>
        public LayerStack Layers => _layers;
        /// <summary>Krótki opis ostatniego dopasowania (F3, testy): ile wierzchołków przesuniętych i ukrytych per rzecz.</summary>
        public string LayerReport { get; private set; } = "";

        /// <summary>
        /// Przesuwa element w kolejności ubierania (−1 = bliżej ciała, np. kamizelka pod rozpiętą kurtkę) i dopasowuje warstwy.
        /// Plecak zostaje ostatni.
        /// </summary>
        public bool MoveLayer(ItemInstance item, int step)
        {
            if (!_worn.MoveLayer(item, step)) return false;
            _layersDirty = true;
            OnChanged();
            return true;
        }

        /// <summary>Jedno miejsce bliżej ciała, ze spodu na wierzch (lustro: jeden przycisk).</summary>
        public bool CycleLayerInward(ItemInstance item)
        {
            if (!_worn.CycleInward(item)) return false;
            _layersDirty = true;
            OnChanged();
            return true;
        }

        /// <summary>Siatka źródłowa renderera: dla zamaskowanego ciała oryginał (powłoki z kodu budują się na pełnym ciele); null bez renderera (postać bez siatki ciała).</summary>
        private Mesh SourceMesh(SkinnedMeshRenderer r) =>
            r == null ? null : r == _maskedBody && _bodyOriginal != null ? _bodyOriginal : r.sharedMesh;

        /// <summary>Dopasowanie wszystkich rzeczy z danymi warstw do bieżącej kolejności.</summary>
        public void RefitLayers()
        {
            _layersDirty = false;
            var layered = _worn.Layered;
            var fields = new List<LayerField>(layered.Count);
            var open = new bool[layered.Count];
            var ranksBelow = new List<float>(layered.Count);
            var conform = new bool[layered.Count];
            bool any = false;
            for (int k = 0; k < layered.Count; k++)
            {
                var def = WornSet.WearableOf(layered[k]);
                // Rozpięte okrycie nad pancerzem/oporządzeniem rozwiera poły (wariant „rozwarcie”: kształt, mapy, UV ciała).
                open[k] = LayerVariants.UseOpen(def != null ? def.LayerData : null, ranksBelow);
                conform[k] = LayerVariants.Conforms(WornSet.RankOf(def), WornSet.AlwaysLast(def));
                ranksBelow.Add(WornSet.RankOf(def));
                var field = FieldOf(def, open[k]);
                fields.Add(field);
                any |= field != null;
            }
            if (!any)
            {
                _layers = null;
                LayerReport = "";
                RestoreBody();
                foreach (var v in _visuals.Values) foreach (var t in v.Fits) t.Restore();
                return;
            }
            // Po kolei od ciała: wypchnięcie rzeczy, potem jej sztywne kawałki (ładownice, pas) podnoszą wierzch dla następnych.
            // Ukrywanie dopiero, gdy cały stos jest policzony (ładownica chowa się pod połą kurtki założonej później).
            _layers = new LayerStack(fields, deferred: true, mode: LayerMode, conform: conform);
            var body = BodyRenderer();
            var atlas = Atlas(body);
            var report = new System.Text.StringBuilder();
            var fitted = new List<(int layer, LayerTarget target, LayerFit.Result fit)>();
            for (int k = 0; k < layered.Count; k++)
            {
                _layers.Build(k);
                if (!_visuals.TryGetValue(layered[k], out var visual)) continue;
                foreach (var target in visual.Fits)
                {
                    target.SetOpen(open[k]);
                    var r = target.Move(_layers, k, body, SourceMesh(body), atlas);
                    if (r == null) continue;
                    fitted.Add((k, target, r));
                    _layers.Raise(target.BodyUv, LayerFit.RigidHeights(r, _layers, k, target.BodyUv), target.AllTriangles);
                }
            }
            foreach (var (k, target, r) in fitted)
            {
                target.Hide(_layers, k, r);
                report.Append($"{layered[k].Definition.DisplayName}: {r.Moved} przes. ({r.MinPush * 100f:0.0}…{r.MaxPush * 100f:0.0} cm), {r.HiddenCount} ukr.; ");
            }
            MaskBody(body, report);
            LayerReport = report.ToString();
        }

        private static LayerField FieldOf(WearableDefinition def, bool open)
        {
            var data = def != null ? def.LayerData : null;
            if (data == null || !data.IsSet) return null;
            var key = LayerVariants.Maps(data, open);
            if (!FieldCache.TryGetValue(key, out var field))
                FieldCache[key] = field = LayerField.FromTextures(key.Height, key.Mask);
            return field;
        }

        private BodyNormalAtlas Atlas(SkinnedMeshRenderer body)
        {
            var mesh = body != null ? SourceMesh(body) : null;
            if (mesh == null || !mesh.isReadable) return null;
            if (_atlas != null && _atlasSource == mesh) return _atlas;
            var normals = mesh.normals;
            if (normals.Length != mesh.vertexCount)
            {
                var temp = Object.Instantiate(mesh);
                temp.RecalculateNormals();
                normals = temp.normals;
                if (Application.isPlaying) Object.Destroy(temp); else Object.DestroyImmediate(temp);
            }
            _atlasSource = mesh;
            _atlas = new BodyNormalAtlas(mesh.uv, normals, mesh.triangles, positions: mesh.vertices);
            return _atlas;
        }

        /// <summary>Ciało chowa się pod maskami ciała założonych rzeczy (kopia siatki z mniejszą liczbą trójkątów).</summary>
        private void MaskBody(SkinnedMeshRenderer body, System.Text.StringBuilder report)
        {
            if (body == null || _layers == null || !_layers.AnyMaskAbove(-1)) { RestoreBody(); return; }
            var source = SourceMesh(body);
            if (source == null || !source.isReadable) return;
            if (_maskedBody != body)
            {
                RestoreBody();
                _maskedBody = body;
                _bodyOriginal = body.sharedMesh;
                _bodyCopy = Object.Instantiate(_bodyOriginal);
                _bodyCopy.name = _bodyOriginal.name;
                body.sharedMesh = _bodyCopy;
            }
            var uv = _bodyOriginal.uv;
            var fit = LayerFit.Fit(_layers, -1, _bodyOriginal.vertices, uv, null);
            for (int s = 0; s < _bodyOriginal.subMeshCount; s++)
                _bodyCopy.SetTriangles(LayerFit.VisibleTriangles(_bodyOriginal.GetTriangles(s), fit.Hidden), s);
            report.Append($"ciało: {fit.HiddenCount} ukr.");
        }

        private void RestoreBody()
        {
            if (_maskedBody != null && _bodyOriginal != null) _maskedBody.sharedMesh = _bodyOriginal;
            if (_bodyCopy != null) { if (Application.isPlaying) Object.Destroy(_bodyCopy); else Object.DestroyImmediate(_bodyCopy); }
            _maskedBody = null; _bodyOriginal = null; _bodyCopy = null;
        }

        /// <summary>
        /// Skórowana siatka rzeczy (kopia na postaci) z zapamiętanym stanem z eksportu: położenia, trójkąty podsiatek,
        /// UV ciała, klucze kształtu. Każde dopasowanie liczy od tego stanu, więc przestawianie kolejności się nie kumuluje.
        /// </summary>
        private sealed class LayerTarget
        {
            public SkinnedMeshRenderer Renderer;
            public Vector3[] Vertices;
            public int[][] Triangles;
            public int[] AllTriangles;
            /// <summary>UV ciała w bieżącym stanie (zwykłe albo wariantu „rozwarcie”).</summary>
            public List<Vector2> BodyUv => _open && _openUv != null ? _openUv : _baseUv;
            private List<Vector2> _baseUv, _openUv;
            private bool _open;
            // Klucze kształtu (blendshape'y): delty pełnej wagi i wagi z eksportu (0..100, jak w Unity).
            private string[] _shapeNames;
            private Vector3[][] _shapeDeltas;
            private float[] _baseWeights;
            private WearableLayerVariant _variant;

            public static LayerTarget Capture(SkinnedMeshRenderer smr, WearableLayerData data)
            {
                var mesh = smr != null ? smr.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) return null;
                int channel = data.BodyUvChannel;
                var uv = BodyUvOf(mesh, channel);
                if (uv == null)
                {
                    Debug.LogWarning($"[Strefa] {smr.name}: brak kanału UV ciała {channel} (UVCiala z generatora): bez wypychania i maski warstw.");
                    return null;
                }
                var tris = new int[mesh.subMeshCount][];
                for (int s = 0; s < tris.Length; s++) tris[s] = mesh.GetTriangles(s);
                var all = new List<int>();
                foreach (var t in tris) all.AddRange(t);
                int shapes = mesh.blendShapeCount;
                var names = new string[shapes];
                var deltas = new Vector3[shapes][];
                var weights = new float[shapes];
                for (int s = 0; s < shapes; s++)
                {
                    names[s] = mesh.GetBlendShapeName(s);
                    int frame = mesh.GetBlendShapeFrameCount(s) - 1;
                    deltas[s] = new Vector3[mesh.vertexCount];
                    if (frame >= 0)
                    {
                        mesh.GetBlendShapeFrameVertices(s, frame, deltas[s], null, null);
                        // Delta na wagę 100 (klatka może mieć inną wagę; jedna klatka = liniowo).
                        float fw = mesh.GetBlendShapeFrameWeight(s, frame);
                        if (fw > 0f && !Mathf.Approximately(fw, 100f))
                            for (int i = 0; i < deltas[s].Length; i++) deltas[s][i] *= 100f / fw;
                    }
                    weights[s] = smr.GetBlendShapeWeight(s);
                }
                var variant = data.Open != null && data.Open.IsSet ? data.Open : null;
                bool detail = data.IsDetail(mesh);
                return new LayerTarget
                {
                    Renderer = smr, Vertices = mesh.vertices, Triangles = tris, _baseUv = uv, AllTriangles = all.ToArray(),
                    _openUv = variant != null ? BodyUvOf(mesh, variant.BodyUvChannel) : null, _variant = variant,
                    _shapeNames = names, _shapeDeltas = deltas, _baseWeights = weights,
                    MaskShare = detail ? LayerFit.SmallPartCoveredShare : 0.5f,
                    RigidMax = data.Cloth && !detail ? 0 : LayerFit.DefaultRigidMaxVertices,
                    WholeRigid = data.Cloth ? detail : (mesh.name.Contains("__") || smr.name.Contains("__")) && mesh.vertexCount <= LayerFit.DefaultRigidMaxVertices,
                };
            }

            private static List<Vector2> BodyUvOf(Mesh mesh, int channel)
            {
                var uv = new List<Vector2>();
                if (channel >= 0 && channel < 8) mesh.GetUVs(channel, uv);
                return uv.Count == mesh.vertexCount ? uv : null;
            }

            /// <summary>
            /// Wariant „rozwarcie” włączony (klucz kształtu na 1, zastępowane na 0, UV ciała wariantu) albo stan z eksportu.
            /// </summary>
            public void SetOpen(bool open)
            {
                _open = open && _variant != null;
                if (Renderer == null) return;
                for (int s = 0; s < _shapeNames.Length; s++)
                {
                    float w = _baseWeights[s];
                    if (_open)
                    {
                        if (_shapeNames[s] == _variant.Shape) w = 100f;
                        else if (_variant.ReplacesShapes != null && System.Array.IndexOf(_variant.ReplacesShapes, _shapeNames[s]) >= 0) w = 0f;
                    }
                    if (s < Renderer.sharedMesh.blendShapeCount) Renderer.SetBlendShapeWeight(s, w);
                }
            }

            /// <summary>Położenia, które pokaże GPU przy bieżących wagach kluczy kształtu.</summary>
            private Vector3[] Posed()
            {
                if (_shapeNames.Length == 0 || Renderer == null) return Vertices;
                var weights = new float[_shapeNames.Length];
                // Klucze korekcyjne rąk zmieniają się co klatkę: dopasowanie warstw liczy bez nich.
                for (int s = 0; s < weights.Length; s++)
                    weights[s] = ArmCorrectives.IsCorrective(_shapeNames[s]) ? 0f : Renderer.GetBlendShapeWeight(s) * 0.01f;
                return LayerVariants.Posed(Vertices, _shapeDeltas, weights);
            }

            /// <summary>Osobny obiekt <c>rzecz__część</c> z generatora (ładownica z klapką, pas, doszywka): sztywny w całości.</summary>
            public bool WholeRigid;
            /// <summary>Do ilu wierzchołków spójny kawałek jest sztywny; 0 = sama tkanina (<see cref="WearableLayerData.Cloth"/>).</summary>
            public int RigidMax;
            /// <summary>Od jakiej części wierzchołków pod maską wyższej rzeczy sztywny kawałek znika w całości.</summary>
            public float MaskShare;

            /// <summary>Wypchnięcie (bez ukrywania): nowe położenia wierzchołków, wysokości do podniesienia wierzchu.</summary>
            public LayerFit.Result Move(LayerStack stack, int layer, SkinnedMeshRenderer body, Mesh bodyMesh, BodyNormalAtlas atlas)
            {
                if (Renderer == null || Renderer.sharedMesh == null) return null;
                var toMesh = BodyToMesh(body, bodyMesh);
                System.Func<Vector2, Vector3> normalAt = null;
                System.Func<Vector2, Vector3?> pointAt = null;
                if (atlas != null && toMesh.HasValue)
                {
                    var m = toMesh.Value;
                    normalAt = uv => { var n = atlas.NormalAt(uv); return n == Vector3.zero ? n : m.MultiplyVector(n).normalized; };
                    if (atlas.HasPoints)
                        pointAt = uv => { var p = atlas.PointAt(uv); return p.HasValue ? m.MultiplyPoint3x4(p.Value) : (Vector3?)null; };
                }
                // Dopasowanie na kształcie, który widać (z kluczami kształtu); do siatki idzie różnica, GPU doda klucze z powrotem.
                var posed = Posed();
                var fit = LayerFit.Fit(stack, layer, posed, BodyUv, normalAt, AllTriangles, RigidMax, bodyPointAt: pointAt, hide: false, wholeRigid: WholeRigid);
                var mesh = Renderer.sharedMesh;
                mesh.vertices = ReferenceEquals(posed, Vertices) ? fit.Vertices ?? Vertices : LayerVariants.Unposed(Vertices, posed, fit.Vertices);
                mesh.RecalculateBounds();
                return fit;
            }

            /// <summary>Maska warstw na policzonym stosie: trójkąty z ukrytym wierzchołkiem znikają.</summary>
            public void Hide(LayerStack stack, int layer, LayerFit.Result fit)
            {
                if (Renderer == null || Renderer.sharedMesh == null) return;
                LayerFit.Hide(stack, layer, BodyUv, fit, MaskShare);
                var mesh = Renderer.sharedMesh;
                for (int s = 0; s < Triangles.Length && s < mesh.subMeshCount; s++)
                    mesh.SetTriangles(LayerFit.VisibleTriangles(Triangles[s], fit.Hidden), s);
            }

            public void Restore()
            {
                if (Renderer == null || Renderer.sharedMesh == null) return;
                SetOpen(false);
                var mesh = Renderer.sharedMesh;
                mesh.vertices = Vertices;
                for (int s = 0; s < Triangles.Length && s < mesh.subMeshCount; s++) mesh.SetTriangles(Triangles[s], s);
                mesh.RecalculateBounds();
            }

            /// <summary>
            /// Układ siatki ciała → układ tej siatki przez wspólną kość (bindpose obu); obie skórowane na tym samym szkielecie
            /// w T-pozie, więc każda wspólna kość daje to samo. Null bez wspólnej kości.
            /// </summary>
            private Matrix4x4? BodyToMesh(SkinnedMeshRenderer body, Mesh bodyMesh)
            {
                if (body == null || bodyMesh == null) return null;
                var mine = Renderer.bones;
                var theirs = body.bones;
                var myBind = Renderer.sharedMesh.bindposes;
                var theirBind = bodyMesh.bindposes;
                for (int i = 0; i < mine.Length && i < myBind.Length; i++)
                {
                    if (mine[i] == null) continue;
                    int j = System.Array.IndexOf(theirs, mine[i]);
                    if (j < 0 || j >= theirBind.Length) continue;
                    return myBind[i].inverse * theirBind[j];
                }
                return null;
            }
        }
    }
}
