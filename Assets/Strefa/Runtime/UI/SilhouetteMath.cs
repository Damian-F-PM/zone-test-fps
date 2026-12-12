using System.Collections.Generic;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Odcinek konturu w obrazie planszy (0..1, x w prawo, y w górę).</summary>
    public struct Segment
    {
        public Vector2 A, B;
        public Segment(Vector2 a, Vector2 b) { A = a; B = b; }
    }

    /// <summary>
    /// Kontur sylwetki bez MonoBehaviour: trójkąty siatki rzutowane na płaszczyznę obrazu wypełniają siatkę komórek,
    /// a marching squares wyciąga z niej linie brzegu (rysunek techniczny: sam obrys, bez cieniowania).
    /// </summary>
    public static class SilhouetteMath
    {
        /// <summary>Wypełnia siatkę <paramref name="w"/>×<paramref name="h"/> (komórka zajęta, gdy jej środek leży w którymś trójkącie). Punkty w 0..1.</summary>
        public static bool[,] Rasterize(IList<Vector2> points, IList<int> triangles, int w, int h)
        {
            var grid = new bool[w, h];
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                Vector2 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) * w));
                int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) * w));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) * h));
                int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) * h));
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        if (!grid[x, y] && Inside(new Vector2((x + 0.5f) / w, (y + 0.5f) / h), a, b, c)) grid[x, y] = true;
            }
            return grid;
        }

        private static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        /// <summary>Linie brzegu wypełnionych komórek (marching squares po środkach komórek), w 0..1.</summary>
        public static List<Segment> Contour(bool[,] grid)
        {
            int w = grid.GetLength(0), h = grid.GetLength(1);
            var result = new List<Segment>();
            bool At(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && grid[x, y];
            Vector2 P(float x, float y) => new Vector2((x + 0.5f) / w, (y + 0.5f) / h);
            for (int x = -1; x < w; x++)
                for (int y = -1; y < h; y++)
                {
                    // Narożniki kwadratu: 0 = (x,y), 1 = (x+1,y), 2 = (x+1,y+1), 3 = (x,y+1)
                    int code = (At(x, y) ? 1 : 0) | (At(x + 1, y) ? 2 : 0) | (At(x + 1, y + 1) ? 4 : 0) | (At(x, y + 1) ? 8 : 0);
                    if (code == 0 || code == 15) continue;
                    Vector2 bottom = P(x + 0.5f, y), right = P(x + 1, y + 0.5f), top = P(x + 0.5f, y + 1), left = P(x, y + 0.5f);
                    switch (code)
                    {
                        case 1: case 14: result.Add(new Segment(left, bottom)); break;
                        case 2: case 13: result.Add(new Segment(bottom, right)); break;
                        case 3: case 12: result.Add(new Segment(left, right)); break;
                        case 4: case 11: result.Add(new Segment(right, top)); break;
                        case 6: case 9: result.Add(new Segment(bottom, top)); break;
                        case 7: case 8: result.Add(new Segment(left, top)); break;
                        case 5: result.Add(new Segment(left, top)); result.Add(new Segment(bottom, right)); break;
                        case 10: result.Add(new Segment(left, bottom)); result.Add(new Segment(right, top)); break;
                    }
                }
            return result;
        }
    }
}
