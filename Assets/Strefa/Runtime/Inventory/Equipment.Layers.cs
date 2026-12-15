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
            _layers = new LayerStack(fields);
            var body = BodyRenderer();
            var atlas = Atlas(body);
            var report = new System.Text.StringBuilder();
            for (int k = 0; k < layered.Count; k++)
            {
                if (!_visuals.TryGetValue(layered[k], out var visual)) continue;
                foreach (var target in visual.Fits)
                {
                    var r = target.Apply(_layers, k, body, SourceMesh(body), atlas);
                    if (r != null) report.Append($"{layered[k].Definition.DisplayName}: {r.Moved} przes. ({r.MinPush * 100f:0.0}…{r.MaxPush * 100f:0.0} cm), {r.HiddenCount} ukr.; ");
                }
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
            _atlas = new BodyNormalAtlas(mesh.uv, normals, mesh.triangles);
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
                return new LayerTarget { Renderer = smr, Vertices = mesh.vertices, Triangles = tris, BodyUv = uv, AllTriangles = all.ToArray() };
            }

            public LayerFit.Result Apply(LayerStack stack, int layer, SkinnedMeshRenderer body, Mesh bodyMesh, BodyNormalAtlas atlas)
            {
                if (Renderer == null || Renderer.sharedMesh == null) return null;
                var toMesh = BodyToMesh(body, bodyMesh);
                System.Func<Vector2, Vector3> normalAt = null;
                if (atlas != null && toMesh.HasValue)
                {
                    var m = toMesh.Value;
                    normalAt = uv => { var n = atlas.NormalAt(uv); return n == Vector3.zero ? n : m.MultiplyVector(n).normalized; };
                }
                var fit = LayerFit.Fit(stack, layer, Vertices, BodyUv, normalAt, AllTriangles);
                var mesh = Renderer.sharedMesh;
                mesh.vertices = fit.Vertices ?? Vertices;
                for (int s = 0; s < Triangles.Length && s < mesh.subMeshCount; s++)
                    mesh.SetTriangles(LayerFit.VisibleTriangles(Triangles[s], fit.Hidden), s);
                mesh.RecalculateBounds();
                return fit;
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
