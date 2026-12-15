using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory.Layers
{
    /// <summary>
    /// Normalne ciała w UV ciała: trójkąty siatki BaseBody (poza wiązania) wypełnione w siatce UV z interpolacją normalnych
    /// wierzchołków. Tu wierzchołek ubrania (kanał UV <c>UVCiala</c>) znajduje kierunek wypychania. Czysty C#.
    /// </summary>
    public sealed class BodyNormalAtlas
    {
        public const int DefaultResolution = 256;
        /// <summary>Teksele bez trójkąta: szukanie najbliższego wypełnionego do tylu tekseli.</summary>
        public const int SearchRadius = 6;

        private readonly UvGrid _grid;
        private readonly Vector3[] _normals;
        private readonly bool[] _filled;

        public UvGrid Grid => _grid;

        /// <param name="uv">UV ciała per wierzchołek (kanał 0 siatki BaseBody).</param>
        /// <param name="normals">Normalne per wierzchołek w układzie siatki ciała.</param>
        /// <param name="triangles">Trójkąty (wszystkie podsiatki razem).</param>
        public BodyNormalAtlas(IReadOnlyList<Vector2> uv, IReadOnlyList<Vector3> normals, IReadOnlyList<int> triangles, int resolution = DefaultResolution)
        {
            _grid = new UvGrid(resolution, resolution);
            _normals = new Vector3[_grid.Count];
            _filled = new bool[_grid.Count];
            if (uv == null || normals == null || triangles == null || uv.Count != normals.Count) return;
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (a >= uv.Count || b >= uv.Count || c >= uv.Count) continue;
                Rasterize(uv[a], uv[b], uv[c], normals[a], normals[b], normals[c]);
            }
            for (int i = 0; i < _normals.Length; i++)
                if (_filled[i]) _normals[i] = _normals[i].sqrMagnitude > 1e-12f ? _normals[i].normalized : Vector3.zero;
        }

        private void Rasterize(Vector2 a, Vector2 b, Vector2 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            float w = _grid.Width, h = _grid.Height;
            Vector2 pa = new Vector2(a.x * w, a.y * h), pb = new Vector2(b.x * w, b.y * h), pc = new Vector2(c.x * w, c.y * h);
            float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
            if (Mathf.Abs(area) < 1e-9f) return;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x))));
            int x1 = Mathf.Min(_grid.Width - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y))));
            int y1 = Mathf.Min(_grid.Height - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))));
            const float eps = -1e-4f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float wa = ((pb.x - p.x) * (pc.y - p.y) - (pc.x - p.x) * (pb.y - p.y)) / area;
                    float wb = ((pc.x - p.x) * (pa.y - p.y) - (pa.x - p.x) * (pc.y - p.y)) / area;
                    float wc = 1f - wa - wb;
                    if (wa < eps || wb < eps || wc < eps) continue;
                    int i = y * _grid.Width + x;
                    _normals[i] = na * wa + nb * wb + nc * wc;
                    _filled[i] = true;
                }
        }

        /// <summary>Normalna ciała (jednostkowa, układ siatki ciała) w punkcie UV; zero, gdy w pobliżu nie ma ciała.</summary>
        public Vector3 NormalAt(Vector2 uv)
        {
            int i = _grid.Find(uv, SearchRadius, t => _filled[t]);
            return i >= 0 ? _normals[i] : Vector3.zero;
        }

        /// <summary>Udział wypełnionych tekseli (BaseBody: ok. 0,4 kwadratu UV).</summary>
        public float Coverage
        {
            get
            {
                int n = 0;
                foreach (bool f in _filled) if (f) n++;
                return (float)n / _filled.Length;
            }
        }
    }
}
