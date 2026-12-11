using System;
using System.Collections.Generic;

namespace Strefa.Editor.TopoMap
{
    /// <summary>Geometria płaska mapy: odległości od linii, wnętrze poligonu, triangulacja obrysu.</summary>
    public static class Geometry2D
    {
        /// <summary>Pole ze znakiem (dodatnie: przeciwnie do ruchu wskazówek zegara, X wschód, Y północ).</summary>
        public static double SignedArea(IList<Vec2> ring)
        {
            double a = 0;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                a += ring[j].X * ring[i].Y - ring[i].X * ring[j].Y;
            return a * 0.5;
        }

        public static bool PointInRing(IList<Vec2> ring, Vec2 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vec2 a = ring[i], b = ring[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        /// <summary>Wewnątrz obrysu (część 0) i poza dziurami (kolejne części).</summary>
        public static bool PointInPolygon(IList<List<Vec2>> rings, Vec2 p)
        {
            if (rings.Count == 0 || !PointInRing(rings[0], p)) return false;
            for (int i = 1; i < rings.Count; i++) if (PointInRing(rings[i], p)) return false;
            return true;
        }

        /// <summary>Odległość od odcinka ab i parametr t ∈ [0,1] najbliższego punktu.</summary>
        public static double DistanceToSegment(Vec2 p, Vec2 a, Vec2 b, out double t)
        {
            Vec2 ab = b - a;
            double len2 = Vec2.Dot(ab, ab);
            t = len2 > 1e-12 ? Math.Max(0, Math.Min(1, Vec2.Dot(p - a, ab) / len2)) : 0;
            return (p - (a + ab * t)).Length;
        }

        /// <summary>Odległość od brzegu poligonu (wszystkie pierścienie).</summary>
        public static double DistanceToBoundary(IList<List<Vec2>> rings, Vec2 p)
        {
            double best = double.MaxValue;
            foreach (var ring in rings)
                for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                    best = Math.Min(best, DistanceToSegment(p, ring[j], ring[i], out _));
            return best;
        }

        /// <summary>Długości narastające wzdłuż linii (pierwszy element 0).</summary>
        public static double[] CumulativeLengths(IList<Vec2> line)
        {
            var s = new double[line.Count];
            for (int i = 1; i < line.Count; i++) s[i] = s[i - 1] + (line[i] - line[i - 1]).Length;
            return s;
        }

        /// <summary>Punkt na linii w odległości <paramref name="distance"/> od początku.</summary>
        public static Vec2 PointAt(IList<Vec2> line, double[] cumulative, double distance)
        {
            if (line.Count == 1 || distance <= 0) return line[0];
            for (int i = 1; i < line.Count; i++)
            {
                if (distance <= cumulative[i] || i == line.Count - 1)
                {
                    double seg = cumulative[i] - cumulative[i - 1];
                    double t = seg > 1e-12 ? Math.Min(1, (distance - cumulative[i - 1]) / seg) : 0;
                    return line[i - 1] + (line[i] - line[i - 1]) * t;
                }
            }
            return line[line.Count - 1];
        }

        public static void Bounds(IEnumerable<Vec2> points, out double minX, out double minY, out double maxX, out double maxY)
        {
            minX = minY = double.MaxValue;
            maxX = maxY = double.MinValue;
            foreach (var p in points)
            {
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.X > maxX) maxX = p.X;
                if (p.Y > maxY) maxY = p.Y;
            }
        }

        /// <summary>
        /// Triangulacja prostego obrysu metodą obcinania uszu (także wklęsłe, bez dziur). Zwraca indeksy trójkątów
        /// przeciwnie do ruchu wskazówek zegara w układzie mapy (X wschód, Y północ).
        /// </summary>
        public static List<int> Triangulate(IList<Vec2> ring)
        {
            var tris = new List<int>();
            int n = ring.Count;
            if (n < 3) return tris;
            var idx = new List<int>(n);
            if (SignedArea(ring) >= 0) for (int i = 0; i < n; i++) idx.Add(i);
            else for (int i = n - 1; i >= 0; i--) idx.Add(i);

            int guard = 0;
            while (idx.Count > 3 && guard++ < n * n)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    Vec2 a = ring[ia], b = ring[ib], c = ring[ic];
                    if (Vec2.Cross(b - a, c - b) <= 1e-12) continue; // wklęsły albo zdegenerowany wierzchołek
                    bool contains = false;
                    foreach (int m in idx)
                    {
                        if (m == ia || m == ib || m == ic) continue;
                        if (InTriangle(ring[m], a, b, c)) { contains = true; break; }
                    }
                    if (contains) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // Obrys z samoprzecięciem albo współliniowymi punktami: domknij wachlarzem, żeby nie zgubić budynku.
                    for (int k = 1; k + 1 < idx.Count; k++) { tris.Add(idx[0]); tris.Add(idx[k]); tris.Add(idx[k + 1]); }
                    return tris;
                }
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        private static bool InTriangle(Vec2 p, Vec2 a, Vec2 b, Vec2 c)
        {
            double d1 = Vec2.Cross(b - a, p - a), d2 = Vec2.Cross(c - b, p - b), d3 = Vec2.Cross(a - c, p - c);
            return d1 >= 0 && d2 >= 0 && d3 >= 0;
        }

        public static double Smoothstep(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }
    }
}
