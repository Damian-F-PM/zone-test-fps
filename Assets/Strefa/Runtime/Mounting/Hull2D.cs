using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>Zamknięta pętla w płaszczyźnie przekroju: punkty i normalne na zewnątrz (dla każdego punktu).</summary>
    public sealed class Loop2D
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public readonly List<Vector2> Normals = new List<Vector2>();
        public int Count => Points.Count;

        public float Perimeter()
        {
            float sum = 0f;
            for (int i = 0; i < Points.Count; i++) sum += Vector2.Distance(Points[i], Points[(i + 1) % Points.Count]);
            return sum;
        }
    }

    /// <summary>
    /// Otoczka wypukła w 2D. Ciasna opaska (trytytka, taśma, opaska ślimakowa) fizycznie układa się właśnie w otoczkę
    /// wypukłą tego, co obejmuje, więc z przekroju broni i dodatku dostajemy kształt opaski.
    /// </summary>
    public static class Hull2D
    {
        /// <summary>Otoczka wypukła (łańcuch monotoniczny), wierzchołki przeciwnie do ruchu wskazówek zegara, bez współliniowych.</summary>
        public static List<Vector2> Compute(IReadOnlyList<Vector2> points)
        {
            var pts = new List<Vector2>(points);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            // Usunięcie duplikatów (siatki mają te same wierzchołki na szwach).
            for (int i = pts.Count - 1; i > 0; i--)
                if ((pts[i] - pts[i - 1]).sqrMagnitude < 1e-12f) pts.RemoveAt(i);
            if (pts.Count < 3) return pts;

            var hull = new List<Vector2>(pts.Count + 1);
            for (int i = 0; i < pts.Count; i++)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], pts[i]) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(pts[i]);
            }
            int lower = hull.Count + 1;
            for (int i = pts.Count - 2; i >= 0; i--)
            {
                while (hull.Count >= lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], pts[i]) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(pts[i]);
            }
            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        /// <summary>Najdalszy zasięg wielokąta w kierunku <paramref name="direction"/> (funkcja podparcia).</summary>
        public static float Support(IReadOnlyList<Vector2> polygon, Vector2 direction)
        {
            float best = float.NegativeInfinity;
            foreach (var p in polygon) best = Mathf.Max(best, Vector2.Dot(p, direction));
            return polygon.Count > 0 ? best : 0f;
        }

        /// <summary>
        /// Otoczka powiększona o <paramref name="radius"/> z zaokrąglonymi narożnikami (suma Minkowskiego z kołem):
        /// tak leży opaska o grubości ścianki na ostrych krawędziach. Krok łuku w stopniach.
        /// </summary>
        public static Loop2D Inflate(IReadOnlyList<Vector2> hull, float radius, float arcStepDeg = 30f)
        {
            var loop = new Loop2D();
            int n = hull.Count;
            if (n == 0) return loop;
            if (n == 1)
            {
                int k = Mathf.Max(6, Mathf.CeilToInt(360f / arcStepDeg));
                for (int i = 0; i < k; i++)
                {
                    float a = i * Mathf.PI * 2f / k;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    loop.Points.Add(hull[0] + d * radius);
                    loop.Normals.Add(d);
                }
                return loop;
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = hull[(i - 1 + n) % n], cur = hull[i], next = hull[(i + 1) % n];
                Vector2 n0 = EdgeNormal(prev, cur), n1 = EdgeNormal(cur, next);
                float a0 = Mathf.Atan2(n0.y, n0.x), a1 = Mathf.Atan2(n1.y, n1.x);
                float sweep = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg);
                // Dla dwóch punktów (odcinek) na końcach jest pełne pół koła.
                if (n == 2) sweep = 180f;
                if (sweep < 0f) sweep += 360f;
                int steps = Mathf.Max(1, Mathf.CeilToInt(sweep / arcStepDeg));
                for (int s = 0; s <= steps; s++)
                {
                    float a = a0 + sweep * Mathf.Deg2Rad * s / steps;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var p = cur + d * radius;
                    if (loop.Count > 0 && (loop.Points[loop.Count - 1] - p).sqrMagnitude < 1e-12f) continue;
                    loop.Points.Add(p);
                    loop.Normals.Add(d);
                }
            }
            if (loop.Count > 1 && (loop.Points[0] - loop.Points[loop.Count - 1]).sqrMagnitude < 1e-12f)
            {
                loop.Points.RemoveAt(loop.Count - 1);
                loop.Normals.RemoveAt(loop.Normals.Count - 1);
            }
            return loop;
        }

        /// <summary>Normalna na zewnątrz krawędzi a→b wielokąta przeciwnego do ruchu wskazówek zegara.</summary>
        public static Vector2 EdgeNormal(Vector2 a, Vector2 b)
        {
            var e = b - a;
            var n = new Vector2(e.y, -e.x);
            return n.sqrMagnitude > 1e-12f ? n.normalized : Vector2.up;
        }
    }
}
