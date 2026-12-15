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
        }

        /// <summary>
        /// Spójne kawałki siatki do tylu wierzchołków są sztywne (ładownice, kieszenie, klamry): przesuwają się w całości
        /// (mediana przesunięcia, średnia normalna) i chowają w całości (gdy ukryta jest większość wierzchołków). Inaczej
        /// ładownica 15 cm od ciała, której wierzchołki trafiają w różne punkty UV ciała, gniecie się i strzępi na brzegu maski.
        /// </summary>
        public const int DefaultRigidMaxVertices = 1500;

        /// <param name="layer">Miejsce rzeczy w stosie (−1 = ciało: tylko ukrywanie).</param>
        /// <param name="vertices">Położenia w pozie wiązania (układ siatki).</param>
        /// <param name="bodyUv">UV ciała per wierzchołek (kanał <c>UVCiala</c>); dla ciała jego własne UV.</param>
        /// <param name="bodyNormalAt">Normalna ciała w punkcie UV, już w układzie tej siatki; zero = brak (wierzchołek zostaje).</param>
        /// <param name="triangles">Trójkąty (wszystkie podsiatki) do wykrycia sztywnych kawałków; null = każdy wierzchołek osobno.</param>
        public static Result Fit(LayerStack stack, int layer, IReadOnlyList<Vector3> vertices, IReadOnlyList<Vector2> bodyUv,
            System.Func<Vector2, Vector3> bodyNormalAt, IReadOnlyList<int> triangles = null, int rigidMaxVertices = DefaultRigidMaxVertices)
        {
            var result = new Result();
            if (stack == null || vertices == null || bodyUv == null || bodyUv.Count != vertices.Count) return result;
            int n = vertices.Count;
            var parts = triangles != null && rigidMaxVertices > 0 ? RigidParts(vertices, triangles, rigidMaxVertices) : null;
            if (layer >= 0 && stack.Pushes(layer) && bodyNormalAt != null)
            {
                var push = new float[n];
                var normal = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    push[i] = stack.PushAt(layer, bodyUv[i]);
                    normal[i] = Mathf.Abs(push[i]) < 1e-5f ? Vector3.zero : bodyNormalAt(bodyUv[i]);
                }
                if (parts != null)
                    foreach (var part in parts)
                    {
                        var values = new List<float>(part.Count);
                        var sum = Vector3.zero;
                        foreach (int i in part) { values.Add(push[i]); sum += bodyNormalAt(bodyUv[i]); }
                        values.Sort();
                        float d = values[values.Count / 2];
                        var nrm = sum.sqrMagnitude > 1e-12f ? sum.normalized : Vector3.zero;
                        foreach (int i in part) { push[i] = d; normal[i] = Mathf.Abs(d) < 1e-5f ? Vector3.zero : nrm; }
                    }
                var moved = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    moved[i] = vertices[i];
                    if (normal[i] == Vector3.zero) continue;
                    moved[i] += normal[i] * push[i];
                    result.Moved++;
                    result.MaxPush = Mathf.Max(result.MaxPush, push[i]);
                    result.MinPush = Mathf.Min(result.MinPush, push[i]);
                }
                if (result.Moved > 0) result.Vertices = moved;
            }
            if (stack.AnyMaskAbove(layer))
            {
                var hidden = new bool[n];
                for (int i = 0; i < n; i++) hidden[i] = stack.HiddenAt(layer, bodyUv[i]);
                if (parts != null)
                    foreach (var part in parts)
                    {
                        int h = 0;
                        foreach (int i in part) if (hidden[i]) h++;
                        bool all = h * 2 > part.Count;
                        foreach (int i in part) hidden[i] = all;
                    }
                for (int i = 0; i < n; i++) if (hidden[i]) result.HiddenCount++;
                if (result.HiddenCount > 0) result.Hidden = hidden;
            }
            return result;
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
