using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Zgrubny graf punktów lokacji (czysty C#) dla oddziałów poza bańką: węzły (pozycje świata) i nieskierowane krawędzie.
    /// Oddział offline stoi w węźle albo idzie krawędzią; starcia wybuchają w tym samym albo sąsiednim węźle.
    /// </summary>
    [Serializable]
    public sealed class WaypointGraph
    {
        public List<Vector3> Nodes = new List<Vector3>();
        [Tooltip("Pary indeksów węzłów (x, y).")]
        public List<Vector2Int> Edges = new List<Vector2Int>();

        [NonSerialized] private List<int>[] _adjacency;

        public int Count => Nodes.Count;

        public void AddEdge(int a, int b)
        {
            Edges.Add(new Vector2Int(a, b));
            _adjacency = null;
        }

        public IReadOnlyList<int> Neighbors(int node)
        {
            Build();
            return node >= 0 && node < _adjacency.Length ? _adjacency[node] : (IReadOnlyList<int>)Array.Empty<int>();
        }

        public bool Adjacent(int a, int b)
        {
            if (a == b) return true;
            foreach (int n in Neighbors(a)) if (n == b) return true;
            return false;
        }

        /// <summary>Najbliższy węzeł (w poziomie) albo -1 przy pustym grafie.</summary>
        public int Nearest(Vector3 position)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < Nodes.Count; i++)
            {
                float d = Flat(Nodes[i] - position);
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>Najkrótsza droga (Dijkstra po długościach krawędzi) z <paramref name="from"/> do <paramref name="to"/> bez węzła startowego; pusta, gdy brak.</summary>
        public List<int> Path(int from, int to)
        {
            var path = new List<int>();
            if (from < 0 || to < 0 || from >= Count || to >= Count || from == to) return path;
            Build();
            var dist = new float[Count];
            var prev = new int[Count];
            var done = new bool[Count];
            for (int i = 0; i < Count; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[from] = 0f;
            for (int step = 0; step < Count; step++)
            {
                int u = -1;
                for (int i = 0; i < Count; i++)
                    if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0 || u == to) break;
                done[u] = true;
                foreach (int v in _adjacency[u])
                {
                    float d = dist[u] + Flat(Nodes[v] - Nodes[u]);
                    if (d < dist[v]) { dist[v] = d; prev[v] = u; }
                }
            }
            if (prev[to] < 0) return path;
            for (int n = to; n != from; n = prev[n]) path.Add(n);
            path.Reverse();
            return path;
        }

        private void Build()
        {
            if (_adjacency != null && _adjacency.Length == Nodes.Count) return;
            _adjacency = new List<int>[Nodes.Count];
            for (int i = 0; i < _adjacency.Length; i++) _adjacency[i] = new List<int>();
            foreach (var e in Edges)
            {
                if (e.x < 0 || e.y < 0 || e.x >= Nodes.Count || e.y >= Nodes.Count || e.x == e.y) continue;
                if (!_adjacency[e.x].Contains(e.y)) _adjacency[e.x].Add(e.y);
                if (!_adjacency[e.y].Contains(e.x)) _adjacency[e.y].Add(e.x);
            }
        }

        public static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
    }
}
