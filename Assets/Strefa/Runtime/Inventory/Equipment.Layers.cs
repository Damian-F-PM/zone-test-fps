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

        /// <summary>Wypychanie wyższych warstw (domyślnie) albo spłaszczanie niższych (do porównania, przełącznik w lustrze).</summary>
        public LayerFitMode LayerMode { get; private set; } = LayerFitMode.Push;

        /// <summary>Przełącza wypychanie ↔ spłaszczanie i dopasowuje warstwy od nowa.</summary>
        public void ToggleLayerMode()
        {
            LayerMode = LayerMode == LayerFitMode.Push ? LayerFitMode.Flatten : LayerFitMode.Push;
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

        /// <summary>Siatka źródłowa renderera: dla zamaskowanego ciała oryginał (powłoki z kodu budują się na pełnym ciele).</summary>
        private Mesh SourceMesh(SkinnedMeshRenderer r) => r == _maskedBody && _bodyOriginal != null ? _bodyOriginal : r.sharedMesh;

        /// <summary>Dopasowanie wszystkich rzeczy z danymi warstw do bieżącej kolejności.</summary>
        public void RefitLayers()
        {
            _layersDirty = false;
            var layered = _worn.Layered;
            var fields = new List<LayerField>(layered.Count);
            bool any = false;
            foreach (var item in layered)
            {
                var field = FieldOf(WornSet.WearableOf(item));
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
            _layers = new LayerStack(fields, deferred: true, mode: LayerMode);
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

        private static LayerField FieldOf(WearableDefinition def)
        {
            var data = def != null ? def.LayerData : null;
            if (data == null || !data.IsSet) return null;
            var key = (data.HeightMap, data.BodyMask);
            if (!FieldCache.TryGetValue(key, out var field))
                FieldCache[key] = field = LayerField.FromTextures(data.HeightMap, data.BodyMask);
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
        /// UV ciała. Każde dopasowanie liczy od tego stanu, więc przestawianie kolejności się nie kumuluje.
        /// </summary>
        private sealed class LayerTarget
        {
            public SkinnedMeshRenderer Renderer;
            public Vector3[] Vertices;
            public int[][] Triangles;
            public List<Vector2> BodyUv;
            public int[] AllTriangles;

            public static LayerTarget Capture(SkinnedMeshRenderer smr, int channel)
            {
                var mesh = smr != null ? smr.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) return null;
                var uv = new List<Vector2>();
                if (channel >= 0 && channel < 8) mesh.GetUVs(channel, uv);
                if (uv.Count != mesh.vertexCount)
                {
                    Debug.LogWarning($"[Strefa] {smr.name}: brak kanału UV ciała {channel} (UVCiala z generatora): bez wypychania i maski warstw.");
                    return null;
                }
                var tris = new int[mesh.subMeshCount][];
                for (int s = 0; s < tris.Length; s++) tris[s] = mesh.GetTriangles(s);
                var all = new List<int>();
                foreach (var t in tris) all.AddRange(t);
                return new LayerTarget
                {
                    Renderer = smr, Vertices = mesh.vertices, Triangles = tris, BodyUv = uv, AllTriangles = all.ToArray(),
                    WholeRigid = (mesh.name.Contains("__") || smr.name.Contains("__")) && mesh.vertexCount <= LayerFit.DefaultRigidMaxVertices,
                };
            }

            /// <summary>Osobny obiekt <c>rzecz__część</c> z generatora (ładownica z klapką, pas, doszywka): sztywny w całości.</summary>
            public bool WholeRigid;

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
                var fit = LayerFit.Fit(stack, layer, Vertices, BodyUv, normalAt, AllTriangles, bodyPointAt: pointAt, hide: false, wholeRigid: WholeRigid);
                var mesh = Renderer.sharedMesh;
                mesh.vertices = fit.Vertices ?? Vertices;
                mesh.RecalculateBounds();
                return fit;
            }

            /// <summary>Maska warstw na policzonym stosie: trójkąty z ukrytym wierzchołkiem znikają.</summary>
            public void Hide(LayerStack stack, int layer, LayerFit.Result fit)
            {
                if (Renderer == null || Renderer.sharedMesh == null) return;
                LayerFit.Hide(stack, layer, BodyUv, fit);
                var mesh = Renderer.sharedMesh;
                for (int s = 0; s < Triangles.Length && s < mesh.subMeshCount; s++)
                    mesh.SetTriangles(LayerFit.VisibleTriangles(Triangles[s], fit.Hidden), s);
            }

            public void Restore()
            {
                if (Renderer == null || Renderer.sharedMesh == null) return;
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
