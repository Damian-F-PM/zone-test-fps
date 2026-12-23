using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory.Layers
{
    /// <summary>
    /// Dopasowanie siatki jednej rzeczy do stosu warstw (czysty C#): wierzchołki przesunięte wzdłuż normalnej ciała,
    /// trójkąty z ukrytym wierzchołkiem usunięte (jak modyfikator Mask w podglądzie generatora: ściana znika, gdy
    /// któryś jej wierzchołek jest ukryty).
    /// </summary>
    public static class LayerFit
    {
        /// <summary>Wynik dla jednej siatki: nowe położenia (null = bez zmian) i maska ukrytych wierzchołków (null = żaden).</summary>
        public sealed class Result
        {
            public Vector3[] Vertices;
            public bool[] Hidden;
            public int Moved, HiddenCount;
            public float MaxPush, MinPush;
            /// <summary>Wysokość nad skórą per wierzchołek po przesunięciu (m; NaN = nieznana). Null bez położeń ciała.</summary>
            public float[] Heights;
            /// <summary>Sztywne kawałki (indeksy wierzchołków); null, gdy nie szukano.</summary>
            public List<List<int>> Parts;
            /// <summary>Cała siatka jest jednym sztywnym kawałkiem (osobny obiekt: ładownica).</summary>
            public bool WholeRigid;
            /// <summary>Położenia wejściowe (do rozmiaru kawałków przy ukrywaniu, gdy nic się nie przesunęło).</summary>
            public IReadOnlyList<Vector3> Source;
        }

        /// <summary>
        /// Spójne kawałki siatki do tylu wierzchołków są sztywne (ładownice, kieszenie, klamry): przesuwają się w całości
        /// i chowają w całości. Inaczej ładownica 15 cm od ciała, której wierzchołki trafiają w różne punkty UV ciała,
        /// gniecie się i strzępi na brzegu maski.
        /// </summary>
        public const int DefaultRigidMaxVertices = 1500;

        /// <summary>Sztywny kawałek dłuższy niż tyle (m; pas, taśma) chowa się wierzchołkami, nie w całości.</summary>
        public const float LongPart = 0.3f;

        /// <summary>Ile przebiegów wygładzania przesunięcia po siatce (każdy: pół własnego, pół średniej sąsiadów).</summary>
        public const int DefaultSmoothIterations = 8;

        /// <summary>Sztywny kawałek chowa się pod wyższą rzeczą, gdy co najmniej taka część jego wierzchołków leży pod jej wierzchem.</summary>
        public const float RigidCoveredShare = 0.8f;
        /// <summary>
        /// To samo dla osobnego obiektu (ładownica): już od połowy, bo ładownica w połowie pod połą przebija jej brzeg
        /// (poła wygładzona po siatce leży niżej niż wierzch w UV), a schowana nie razi.
        /// </summary>
        public const float WholeRigidCoveredShare = 0.5f;
        /// <summary>
        /// Przy spłaszczaniu poła nie wychodzi nad sztywny kawałek (zostaje w kształcie z eksportu), więc ładownica chowa się
        /// już od ćwierci pod połą (kawałek siatki, np. panel, od połowy); widoczne mają być w szerzej rozchylonych połach
        /// (blendshape rozwarcia z generatora).
        /// </summary>
        public const float FlattenCoveredShare = 0.25f;

        /// <param name="layer">Miejsce rzeczy w stosie (−1 = ciało: tylko ukrywanie).</param>
        /// <param name="vertices">Położenia w pozie wiązania (układ siatki).</param>
        /// <param name="bodyUv">UV ciała per wierzchołek (kanał <c>UVCiala</c>); dla ciała jego własne UV.</param>
        /// <param name="bodyNormalAt">Normalna ciała w punkcie UV, już w układzie tej siatki; zero = brak (wierzchołek zostaje).</param>
        /// <param name="triangles">Trójkąty (wszystkie podsiatki) do wykrycia sztywnych kawałków; null = każdy wierzchołek osobno.</param>
        /// <param name="bodyPointAt">Punkt skóry w punkcie UV (układ tej siatki); null = bez prawdziwych wysokości. Z nim sztywny
        /// kawałek idzie za przesunięciem w miejscu, gdzie jest najbliżej ciała (zaczep ładownicy na panelu, klapka razem
        /// z ładownicą), a wynik ma <see cref="Result.Heights"/> do <see cref="LayerStack.Raise"/>.</param>
        /// <param name="wholeRigid">Cała siatka to jeden sztywny kawałek (osobny obiekt <c>rzecz__część</c> z generatora:
        /// ładownica z klapką, pas, doszywka), o ile ma najwyżej <paramref name="rigidMaxVertices"/> wierzchołków.</param>
        /// <param name="smoothIterations">Wygładzanie przesunięcia po siatce rzeczy (krawędzie, szwy zszyte po położeniu): na
        /// granicy wysp UV ciała (pacha, bok) sąsiednie wierzchołki dostają różne przesunięcia i poła się strzępi.</param>
        /// <param name="hide">false: tylko przesunięcie (ukrywanie osobno, <see cref="Hide"/>, gdy cały stos jest policzony).</param>
        public static Result Fit(LayerStack stack, int layer, IReadOnlyList<Vector3> vertices, IReadOnlyList<Vector2> bodyUv,
            System.Func<Vector2, Vector3> bodyNormalAt, IReadOnlyList<int> triangles = null, int rigidMaxVertices = DefaultRigidMaxVertices,
            System.Func<Vector2, Vector3?> bodyPointAt = null, bool hide = true, bool wholeRigid = false, int smoothIterations = DefaultSmoothIterations)
        {
            var result = new Result { Source = vertices };
            if (stack == null || vertices == null || bodyUv == null || bodyUv.Count != vertices.Count) return result;
            int n = vertices.Count;
            List<List<int>> parts;
            if (wholeRigid && n > 1 && n <= rigidMaxVertices)
            {
                var all = new List<int>(n);
                for (int i = 0; i < n; i++) all.Add(i);
                parts = new List<List<int>> { all };
                result.WholeRigid = true;
            }
            else parts = triangles != null && rigidMaxVertices > 0 ? RigidParts(vertices, triangles, rigidMaxVertices) : null;
            result.Parts = parts;
            Vector3[] bodyNormal = null;
            if (bodyNormalAt != null)
            {
                bodyNormal = new Vector3[n];
                for (int i = 0; i < n; i++) bodyNormal[i] = bodyNormalAt(bodyUv[i]);
            }
            float[] height = null;
            if (bodyPointAt != null && bodyNormalAt != null)
            {
                height = new float[n];
                for (int i = 0; i < n; i++)
                {
                    var p = bodyPointAt(bodyUv[i]);
                    var nrm = p.HasValue ? bodyNormal[i] : Vector3.zero;
                    height[i] = nrm == Vector3.zero ? float.NaN : Vector3.Dot(vertices[i] - p.Value, nrm);
                }
            }
            var push = new float[n];
            if (layer >= 0 && stack.Pushes(layer) && bodyNormalAt != null)
            {
                var found = new bool[n];
                var normal = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    found[i] = stack.TryPushAt(layer, bodyUv[i], out push[i]);
                    normal[i] = Mathf.Abs(push[i]) < 1e-5f ? Vector3.zero : bodyNormal[i];
                }
                if (parts != null)
                    foreach (var part in parts)
                    {
                        var sum = Vector3.zero;
                        foreach (int i in part) sum += bodyNormal[i];
                        float d = RigidPush(stack, part, push, found, height, bodyUv);
                        var nrm = sum.sqrMagnitude > 1e-12f ? sum.normalized : Vector3.zero;
                        foreach (int i in part) { push[i] = d; normal[i] = Mathf.Abs(d) < 1e-5f ? Vector3.zero : nrm; }
                    }
                var disp = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    if (normal[i] == Vector3.zero) { push[i] = 0f; continue; }
                    disp[i] = normal[i] * push[i];
                }
                if (triangles != null)
                {
                    var rigid = new bool[n];
                    if (parts != null) foreach (var part in parts) foreach (int i in part) rigid[i] = true;
                    var node = new int[n];
                    int nodes = Weld(vertices, node);
                    // Wierzchołki bez wartości w mapie (dziura w mapie, klamra poza obrysem) idą za sąsiadami po siatce,
                    // zamiast zostać na wysokości z eksportu (wisiały przed koszulą, gdy reszta LBV zeszła).
                    var unknown = new bool[n];
                    for (int i = 0; i < n; i++) unknown[i] = !found[i] && !rigid[i];
                    SmoothDisplacement(disp, triangles, rigid, smoothIterations, node, nodes, unknown);
                    Untangle(disp, vertices, triangles, rigid, node, nodes);
                }
                var moved = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    moved[i] = vertices[i];
                    if (disp[i].sqrMagnitude < 1e-12f) { push[i] = 0f; continue; }
                    var nrm = bodyNormal[i];
                    push[i] = nrm == Vector3.zero ? disp[i].magnitude : Vector3.Dot(disp[i], nrm);
                    moved[i] += disp[i];
                    result.Moved++;
                    result.MaxPush = Mathf.Max(result.MaxPush, push[i]);
                    result.MinPush = Mathf.Min(result.MinPush, push[i]);
                }
                if (result.Moved > 0) result.Vertices = moved;
            }
            if (height != null)
            {
                for (int i = 0; i < n; i++) height[i] += push[i];
                result.Heights = height;
            }
            if (hide) Hide(stack, layer, bodyUv, result);
            return result;
        }

        /// <summary>
        /// Przesunięcie sztywnego kawałka: z wysokościami to w wierzchołku najbliżej ciała (zaczep), ale nie mniej, niż trzeba,
        /// żeby ten wierzchołek leżał na tym, co pod spodem; gdy rzeczy w tym miejscu nie ma w mapie (pas poza mapą), kawałek
        /// kładzie się na tym, co pod spodem. Bez wysokości mediana. Wierzchołki, przy których rzeczy nie ma w mapie, nie głosują.
        /// </summary>
        private static float RigidPush(LayerStack stack, List<int> part, float[] push, bool[] found, float[] height, IReadOnlyList<Vector2> bodyUv)
        {
            if (height != null)
            {
                int anchor = -1, lowest = -1;
                foreach (int i in part)
                {
                    if (float.IsNaN(height[i])) continue;
                    if (lowest < 0 || height[i] < height[lowest]) lowest = i;
                    if (found[i] && (anchor < 0 || height[i] < height[anchor])) anchor = i;
                }
                if (lowest >= 0)
                {
                    float rest = stack.BelowAt(bodyUv[lowest]) + LayerStack.Clearance - height[lowest];
                    float d = anchor >= 0 ? Mathf.Max(push[anchor], rest) : rest;
                    return Mathf.Clamp(d, -LayerStack.MaxInward, LayerStack.MaxOutward);
                }
            }
            var values = new List<float>(part.Count);
            foreach (int i in part) if (found[i]) values.Add(push[i]);
            if (values.Count == 0) return 0f;
            values.Sort();
            return values[values.Count / 2];
        }

        /// <summary>Kawałek krótszy niż to (m) to klamra albo okucie: pod połą chowa się przy <see cref="SmallPartCoveredShare"/>.</summary>
        public const float SmallPart = 0.06f, SmallPartCoveredShare = 0.25f;

        /// <summary>
        /// Maska warstw dla wyniku <see cref="Fit"/>: wierzchołek ukryty pod maską ciała wyższej rzeczy; sztywny kawałek
        /// w całości, gdy ukryta jest większość jego wierzchołków albo (z wysokościami) gdy prawie cały leży pod wierzchem
        /// wyższej rzeczy (ładownica pod połą rozpiętej kurtki, gdzie kurtka nie dotyka ciała i nie ma maski).
        /// </summary>
        public static void Hide(LayerStack stack, int layer, IReadOnlyList<Vector2> bodyUv, Result result, float maskShare = 0.5f)
        {
            if (stack == null || bodyUv == null || result == null) return;
            int n = bodyUv.Count;
            bool masks = stack.AnyMaskAbove(layer);
            bool surfaces = result.Heights != null && result.Parts != null && layer + 1 < stack.Built;
            result.Hidden = null; result.HiddenCount = 0;
            if (!masks && !surfaces && !(stack.Mode == LayerFitMode.Overlap && layer + 1 < stack.Count)) return;
            var hidden = new bool[n];
            if (masks) for (int i = 0; i < n; i++) hidden[i] = stack.HiddenAt(layer, bodyUv[i]);
            // Nakładanie: pod nieruchomą połą (miękkie wierzchołki od razu, sztywne kawałki w całości niżej).
            var underFixed = new bool[n];
            for (int i = 0; i < n; i++) underFixed[i] = stack.UnderFixedAbove(layer, bodyUv[i]);
            var inPart = new bool[n];
            if (result.Parts != null)
                foreach (var part in result.Parts)
                {
                    int h = 0, covered = 0, known = 0, fixedCover = 0;
                    foreach (int i in part)
                    {
                        inPart[i] = true;
                        if (underFixed[i]) fixedCover++;
                        if (hidden[i]) h++;
                        if (!surfaces || float.IsNaN(result.Heights[i])) continue;
                        known++;
                        if (Covered(stack, layer, bodyUv[i], result.Heights[i], false)) covered++;
                    }
                    if (surfaces && covered > 0 && Extent(result, part) > LongPart)
                    {
                        // Długi sztywny kawałek (pas): chowa się tam, gdzie leży pod połą, i widać go w rozpięciu.
                        foreach (int i in part)
                            hidden[i] = hidden[i] || underFixed[i] || (!float.IsNaN(result.Heights[i]) && Covered(stack, layer, bodyUv[i], result.Heights[i], true));
                        continue;
                    }
                    bool flat = stack.Mode == LayerFitMode.Flatten;
                    float share = result.WholeRigid ? (flat ? FlattenCoveredShare : WholeRigidCoveredShare) : (flat ? WholeRigidCoveredShare : RigidCoveredShare);
                    // Mały kawałek (klamra) pod nieruchomą połą chowa się już przy ćwierci pod nią (inaczej przebijał połę).
                    float fixedShare = fixedCover > 0 && Extent(result, part) < SmallPart ? SmallPartCoveredShare : share;
                    bool all = h > maskShare * part.Count || (known > 0 && covered >= share * part.Count) || fixedCover >= fixedShare * part.Count;
                    foreach (int i in part) hidden[i] = all;
                }
            // Nakładanie: miękki szpej (panele, taśmy, klamry na nich) pod nieruchomą połą chowa się wierzchołkami; sztywne
            // ładownice tylko w całości (cięte po wierzchołkach traciły klapki w rozpięciu).
            for (int i = 0; i < n; i++) if (!inPart[i]) hidden[i] = hidden[i] || underFixed[i];
            for (int i = 0; i < n; i++) if (hidden[i]) result.HiddenCount++;
            if (result.HiddenCount > 0) result.Hidden = hidden;
        }

        /// <summary>
        /// Spójne kawałki siatki o najwyżej <paramref name="maxVertices"/> wierzchołkach: połączone trójkątami albo wspólnym
        /// położeniem (import rozcina wierzchołki na szwach UV i ostrych krawędziach; bez tego ładownica rozpadłaby się na płaty).
        /// </summary>
        public static List<List<int>> RigidParts(IReadOnlyList<Vector3> vertices, IReadOnlyList<int> triangles, int maxVertices)
        {
            int vertexCount = vertices.Count;
            var parent = new int[vertexCount];
            for (int i = 0; i < vertexCount; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var byPosition = new Dictionary<(int, int, int), int>();
            for (int i = 0; i < vertexCount; i++)
            {
                var v = vertices[i];
                var key = (Mathf.RoundToInt(v.x * 1e4f), Mathf.RoundToInt(v.y * 1e4f), Mathf.RoundToInt(v.z * 1e4f));
                if (byPosition.TryGetValue(key, out int other)) parent[Find(i)] = Find(other); else byPosition[key] = i;
            }
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = Find(triangles[t]), b = Find(triangles[t + 1]), c = Find(triangles[t + 2]);
                parent[b] = a; parent[Find(c)] = a;
            }
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < vertexCount; i++)
            {
                int r = Find(i);
                if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
                g.Add(i);
            }
            var result = new List<List<int>>();
            foreach (var g in groups.Values) if (g.Count > 1 && g.Count <= maxVertices) result.Add(g);
            return result;
        }

        private static float Extent(Result result, List<int> part)
        {
            if (result.Vertices == null && result.Source == null) return 0f;
            IReadOnlyList<Vector3> v = result.Vertices != null ? result.Vertices : result.Source;
            Vector3 min = v[part[0]], max = v[part[0]];
            foreach (int i in part) { min = Vector3.Min(min, v[i]); max = Vector3.Max(max, v[i]); }
            var d = max - min;
            return Mathf.Max(d.x, Mathf.Max(d.y, d.z));
        }

        /// <summary>Ile razy najwyżej poprawiać odwrócone trójkąty (<see cref="Untangle"/>).</summary>
        public const int UntangleIterations = 40;

        /// <summary>
        /// Trójkąt, który po przesunięciu odwrócił się względem eksportu (pacha, kołnierz: różne normalne ciała, duże
        /// wypchnięcie), w grze znika przez odrzucanie tylnych ścian i wygląda jak dziura. Przesunięcie jego wierzchołków
        /// maleje o połowę, aż żaden się nie odwraca (sztywne kawałki zostają, odwrócić się nie mogą).
        /// </summary>
        private static void Untangle(Vector3[] disp, IReadOnlyList<Vector3> vertices, IReadOnlyList<int> triangles, bool[] rigid, int[] node, int nodes)
        {
            int n = disp.Length;
            var shrinkNode = new bool[nodes];
            for (int it = 0; it < UntangleIterations; it++)
            {
                bool any = false;
                for (int t = 0; t + 2 < triangles.Count; t += 3)
                {
                    int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                    var before = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                    if (before.sqrMagnitude < 1e-14f) continue;
                    var after = Vector3.Cross(vertices[b] + disp[b] - vertices[a] - disp[a], vertices[c] + disp[c] - vertices[a] - disp[a]);
                    if (Vector3.Dot(before, after) > 0.1f * before.sqrMagnitude) continue;
                    shrinkNode[node[a]] = shrinkNode[node[b]] = shrinkNode[node[c]] = true;
                    any = true;
                }
                if (!any) return;
                for (int i = 0; i < n; i++)
                    if (shrinkNode[node[i]] && !rigid[i]) disp[i] *= 0.5f;
                System.Array.Clear(shrinkNode, 0, nodes);
            }
        }

        /// <summary>Wierzchołki w tym samym miejscu (szew UV, ostra krawędź) dostają wspólny węzeł; zwraca liczbę węzłów.</summary>
        private static int Weld(IReadOnlyList<Vector3> vertices, int[] node)
        {
            var byPosition = new Dictionary<(int, int, int), int>(vertices.Count);
            int count = 0;
            for (int i = 0; i < vertices.Count; i++)
            {
                var v = vertices[i];
                var key = (Mathf.RoundToInt(v.x * 1e4f), Mathf.RoundToInt(v.y * 1e4f), Mathf.RoundToInt(v.z * 1e4f));
                if (!byPosition.TryGetValue(key, out int k)) byPosition[key] = k = count++;
                node[i] = k;
            }
            return count;
        }

        /// <summary>
        /// Wygładzanie wektorów przesunięcia po krawędziach siatki (Laplace, λ = 0,5); wierzchołki w tym samym miejscu
        /// są jednym węzłem, sztywne kawałki się nie zmieniają.
        /// </summary>
        private static void SmoothDisplacement(Vector3[] disp, IReadOnlyList<int> triangles, bool[] rigid, int iterations, int[] node, int count,
            bool[] unknown = null)
        {
            int n = disp.Length;
            var value = new Vector3[count];
            var members = new int[count];
            var locked = new bool[count];
            var known = new bool[count];
            for (int i = 0; i < n; i++)
            {
                if (unknown != null && unknown[i]) continue;
                value[node[i]] += disp[i]; members[node[i]]++; locked[node[i]] |= rigid[i]; known[node[i]] = true;
            }
            for (int k = 0; k < count; k++) if (members[k] > 0) value[k] /= members[k];
            // Sąsiedzi w jednej tablicy (CSR): każda krawędź trójkąta w obie strony.
            var degree = new int[count + 1];
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = node[triangles[t]], b = node[triangles[t + 1]], c = node[triangles[t + 2]];
                degree[a] += 2; degree[b] += 2; degree[c] += 2;
            }
            var start = new int[count + 1];
            for (int k = 0; k < count; k++) start[k + 1] = start[k] + degree[k];
            var fill = (int[])start.Clone();
            var adj = new int[start[count]];
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = node[triangles[t]], b = node[triangles[t + 1]], c = node[triangles[t + 2]];
                adj[fill[a]++] = b; adj[fill[a]++] = c;
                adj[fill[b]++] = a; adj[fill[b]++] = c;
                adj[fill[c]++] = a; adj[fill[c]++] = b;
            }
            var next = new Vector3[count];
            // Wypełnienie: węzły bez wartości dostają średnią znanych sąsiadów, front po froncie (do skutku).
            if (unknown != null)
            {
                var front = new List<int>();
                for (bool grew = true; grew;)
                {
                    grew = false;
                    front.Clear();
                    for (int k = 0; k < count; k++)
                    {
                        if (known[k]) continue;
                        var sum = Vector3.zero; int c = 0;
                        for (int e = start[k]; e < start[k + 1]; e++) if (known[adj[e]]) { sum += value[adj[e]]; c++; }
                        if (c == 0) continue;
                        next[k] = sum / c;
                        front.Add(k);
                    }
                    foreach (int k in front) { value[k] = next[k]; known[k] = true; grew = true; }
                }
            }
            for (int it = 0; it < iterations; it++)
            {
                for (int k = 0; k < count; k++)
                {
                    int s0 = start[k], s1 = start[k + 1];
                    if (locked[k] || s1 == s0) { next[k] = value[k]; continue; }
                    float sx = 0f, sy = 0f, sz = 0f;
                    for (int e = s0; e < s1; e++) { var v = value[adj[e]]; sx += v.x; sy += v.y; sz += v.z; }
                    float f = 0.5f / (s1 - s0);
                    var self = value[k];
                    next[k] = new Vector3(self.x * 0.5f + sx * f, self.y * 0.5f + sy * f, self.z * 0.5f + sz * f);
                }
                var swap = value; value = next; next = swap;
            }
            for (int i = 0; i < n; i++) if (!rigid[i]) disp[i] = value[node[i]];
        }

        /// <summary>Punkt rzeczy leży pod wyższą rzeczą: ta jest nad tym miejscem skóry (mapa, A) albo jej wierzch jest wyżej.</summary>
        private static bool Covered(LayerStack stack, int layer, Vector2 uv, float height, bool exact) =>
            stack.PresentAbove(layer, uv) || stack.UnderSurfaceAbove(layer, uv, height, exact: exact);

        /// <summary>
        /// Wysokości sztywnych kawałków (reszta NaN) do <see cref="LayerStack.Raise"/>: ładownice i pas podnoszą wierzch
        /// dla następnych warstw (miękka reszta rzeczy jest już w jej mapie wysokości). Bez kawałków, które i tak schowają się
        /// pod wyższą rzeczą (jest nad nimi w mapie: ładownice pod połą rozpiętej kurtki), i bez wierzchołków długich kawałków
        /// pod nią: poła leży na kamizelce, nie wybrzusza się nad schowanymi ładownicami. Null bez wysokości.
        /// </summary>
        public static float[] RigidHeights(Result result, LayerStack stack = null, int layer = -1, IReadOnlyList<Vector2> bodyUv = null)
        {
            if (result == null || result.Heights == null || result.Parts == null) return null;
            var h = new float[result.Heights.Length];
            for (int i = 0; i < h.Length; i++) h[i] = float.NaN;
            bool check = stack != null && bodyUv != null && bodyUv.Count == h.Length;
            foreach (var part in result.Parts)
            {
                if (check)
                {
                    int under = 0;
                    foreach (int i in part) if (stack.PresentAbove(layer, bodyUv[i])) under++;
                    if (under > 0 && Extent(result, part) > LongPart)
                    {
                        foreach (int i in part) if (!stack.PresentAbove(layer, bodyUv[i])) h[i] = result.Heights[i];
                        continue;
                    }
                    if (under >= (result.WholeRigid ? WholeRigidCoveredShare : RigidCoveredShare) * part.Count) continue;
                }
                foreach (int i in part) h[i] = result.Heights[i];
            }
            return h;
        }

        /// <summary>Trójkąty bez tych, które mają ukryty wierzchołek. Bez maski: ta sama tablica.</summary>
        public static int[] VisibleTriangles(int[] triangles, bool[] hidden)
        {
            if (hidden == null || triangles == null) return triangles;
            var kept = new List<int>(triangles.Length);
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (hidden[a] || hidden[b] || hidden[c]) continue;
                kept.Add(a); kept.Add(b); kept.Add(c);
            }
            return kept.ToArray();
        }
    }
}
