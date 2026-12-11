using System;
using System.Collections.Generic;
using System.Linq;

namespace Strefa.Editor.TopoMap
{
    /// <summary>
    /// Operacje na rzeźbie z obiektów mapy: drogi, wąwozy, rzeki, nasypy, wykopy, skarpy, wypłaszczenia, jeziora, skały.
    /// Wszystkie działają na wysokościach w metrach i tylko w pobliżu obiektu.
    /// </summary>
    public static class TerrainSculptor
    {
        /// <summary>Komórka w pobliżu linii: odległość, odległość ze znakiem (dodatnia po lewej od kierunku rysowania), pozycja wzdłuż linii.</summary>
        public readonly struct LineHit
        {
            public readonly int X, Y;
            public readonly double Distance, Signed, Along;
            public LineHit(int x, int y, double distance, double signed, double along) { X = x; Y = y; Distance = distance; Signed = signed; Along = along; }
        }

        /// <summary>Komórki w promieniu <paramref name="radius"/> od linii, każda raz, z najbliższym odcinkiem.</summary>
        public static List<LineHit> CellsNearLine(HeightField f, IList<Vec2> line, double radius)
        {
            var best = new Dictionary<int, LineHit>();
            if (line.Count < 2) return best.Values.ToList();
            double[] cum = Geometry2D.CumulativeLengths(line);
            for (int i = 1; i < line.Count; i++)
            {
                Vec2 a = line[i - 1], b = line[i];
                f.CellRange(Math.Min(a.X, b.X) - radius, Math.Min(a.Y, b.Y) - radius, Math.Max(a.X, b.X) + radius, Math.Max(a.Y, b.Y) + radius,
                    out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vec2 p = f.PositionOf(x, y);
                        double d = Geometry2D.DistanceToSegment(p, a, b, out double t);
                        if (d > radius) continue;
                        int key = y * f.Size + x;
                        if (best.TryGetValue(key, out LineHit old) && old.Distance <= d) continue;
                        double side = Vec2.Cross(b - a, p - a) >= 0 ? 1 : -1;
                        best[key] = new LineHit(x, y, d, d * side, cum[i - 1] + (cum[i] - cum[i - 1]) * t);
                    }
            }
            return best.Values.ToList();
        }

        /// <summary>Profil wysokości wzdłuż linii (próbki co komórkę, wygładzone średnią ruchomą o oknie <paramref name="window"/> m).</summary>
        public sealed class Profile
        {
            public readonly double Step;
            public readonly double[] Heights;
            public readonly double Length;

            public Profile(double step, double[] heights, double length) { Step = step; Heights = heights; Length = length; }

            public double At(double along)
            {
                double g = Math.Max(0, Math.Min(Heights.Length - 1, along / Step));
                int i = Math.Min(Heights.Length - 2, (int)g);
                if (Heights.Length == 1) return Heights[0];
                double t = g - i;
                return Heights[i] + (Heights[i + 1] - Heights[i]) * t;
            }

            public static Profile Sample(HeightField f, IList<Vec2> line, double window, bool monotonic = false)
            {
                double[] cum = Geometry2D.CumulativeLengths(line);
                double length = cum[cum.Length - 1];
                double step = f.Cell;
                int n = Math.Max(2, (int)Math.Ceiling(length / step) + 1);
                step = length > 0 ? length / (n - 1) : 1;
                var raw = new double[n];
                for (int i = 0; i < n; i++) raw[i] = f.Sample(Geometry2D.PointAt(line, cum, i * step));
                int half = Math.Max(0, (int)Math.Round(window * 0.5 / step));
                var h = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double s = 0; int c = 0;
                    for (int k = Math.Max(0, i - half); k <= Math.Min(n - 1, i + half); k++) { s += raw[k]; c++; }
                    h[i] = s / c;
                }
                if (monotonic)
                {
                    // Woda płynie w dół: od wyższego końca profil nie może rosnąć.
                    bool forward = h[0] >= h[n - 1];
                    if (forward) for (int i = 1; i < n; i++) h[i] = Math.Min(h[i], h[i - 1]);
                    else for (int i = n - 2; i >= 0; i--) h[i] = Math.Min(h[i], h[i + 1]);
                }
                return new Profile(step, h, length);
            }
        }

        /// <summary>Droga: pas o szerokości <paramref name="width"/> na wygładzonym profilu, łagodne pobocze <paramref name="falloff"/>.</summary>
        public static void FlattenRoad(HeightField f, IList<Vec2> line, double width, double falloff, double profileWindow = 30)
        {
            if (line.Count < 2) return;
            var prof = Profile.Sample(f, line, profileWindow);
            double hw = width * 0.5;
            foreach (var hit in CellsNearLine(f, line, hw + falloff))
            {
                double target = prof.At(hit.Along);
                double w = hit.Distance <= hw ? 1 : Geometry2D.Smoothstep(1 - (hit.Distance - hw) / falloff);
                f[hit.X, hit.Y] = (float)(f[hit.X, hit.Y] + (target - f[hit.X, hit.Y]) * w);
            }
        }

        /// <summary>
        /// Koryto (wąwóz, rów, rzeka): przekrój w kształcie U o szerokości górnej <paramref name="width"/> i głębokości
        /// <paramref name="depth"/> poniżej wygładzonego profilu. Teren tylko się obniża.
        /// </summary>
        /// <param name="flatBottom">Część szerokości z płaskim dnem (0 = V/parabola, 0,6 = szerokie dno rzeki).</param>
        /// <param name="monotonic">Dno stale opada (rzeka).</param>
        /// <param name="reuse">Profil z wcześniejszego cięcia (drugie pogłębienie po erozji nie może liczyć profilu z już wyciętego dna).</param>
        /// <param name="natural">Wąwóz naturalny: płytki początek u góry, szerokość i głębokość falują wzdłuż (szum), brzeg nierówny.</param>
        public static Profile CutChannel(HeightField f, IList<Vec2> line, double width, double depth, double flatBottom, bool monotonic, double profileWindow,
            bool natural = false, int seed = 0, Profile reuse = null)
        {
            if (line.Count < 2) return null;
            var prof = reuse ?? Profile.Sample(f, line, profileWindow, monotonic);
            double hw = width * 0.5;
            bool headAtStart = prof.Heights[0] >= prof.Heights[prof.Heights.Length - 1];
            foreach (var hit in CellsNearLine(f, line, natural ? hw * 1.35 : hw))
            {
                double localHw = hw, localDepth = depth;
                if (natural)
                {
                    double fromHead = headAtStart ? hit.Along : prof.Length - hit.Along;
                    localDepth *= Geometry2D.Smoothstep(fromHead / Math.Max(1, prof.Length * 0.3)) * (1 + 0.3 * ValueNoise(hit.Along / 30, 0.5, seed));
                    localHw *= (0.7 + 0.3 * Geometry2D.Smoothstep(fromHead / Math.Max(1, prof.Length * 0.3)))
                               * (1 + 0.25 * ValueNoise(hit.Along / 20, hit.Signed > 0 ? 3.5 : 7.5, seed + 1));
                }
                if (hit.Distance >= localHw) continue;
                double t = hit.Distance / localHw;
                double shape = t <= flatBottom ? 1 : 1 - Geometry2D.Smoothstep((t - flatBottom) / Math.Max(1e-6, 1 - flatBottom));
                double target = prof.At(hit.Along) - localDepth * shape;
                if (target < f[hit.X, hit.Y]) f[hit.X, hit.Y] = (float)target;
            }
            return prof;
        }

        /// <summary>Nasyp albo wał: korona <paramref name="topWidth"/> na wysokości profil+<paramref name="height"/>, skarpy o nachyleniu 1:<paramref name="slope"/>.</summary>
        public static void Embankment(HeightField f, IList<Vec2> line, double topWidth, double height, double slope, double profileWindow = 40)
        {
            if (line.Count < 2) return;
            var prof = Profile.Sample(f, line, profileWindow);
            double hw = topWidth * 0.5;
            foreach (var hit in CellsNearLine(f, line, hw + height * slope + f.Cell))
            {
                double top = prof.At(hit.Along) + height;
                double target = hit.Distance <= hw ? top : top - (hit.Distance - hw) / slope;
                if (target > f[hit.X, hit.Y]) f[hit.X, hit.Y] = (float)target;
            }
        }

        /// <summary>Wykop: dno <paramref name="bottomWidth"/> na głębokości profil−<paramref name="depth"/>, ściany 1:<paramref name="slope"/>.</summary>
        public static void Cutting(HeightField f, IList<Vec2> line, double bottomWidth, double depth, double slope, double profileWindow = 40)
        {
            if (line.Count < 2) return;
            var prof = Profile.Sample(f, line, profileWindow);
            double hw = bottomWidth * 0.5;
            foreach (var hit in CellsNearLine(f, line, hw + depth * slope + f.Cell))
            {
                double bottom = prof.At(hit.Along) - depth;
                double target = hit.Distance <= hw ? bottom : bottom + (hit.Distance - hw) / slope;
                if (target < f[hit.X, hit.Y]) f[hit.X, hit.Y] = (float)target;
            }
        }

        /// <summary>
        /// Skarpa: w pasie <paramref name="width"/> stromy próg między terenem po obu stronach linii. Niżej jest strona prawa
        /// (patrząc wzdłuż kierunku rysowania). <paramref name="drop"/> &gt; 0 wymusza co najmniej taki uskok.
        /// </summary>
        public static void Escarpment(HeightField f, IList<Vec2> line, double width, double drop)
        {
            if (line.Count < 2) return;
            var src = f.Clone();
            double hw = width * 0.5;
            double[] cum = Geometry2D.CumulativeLengths(line);
            foreach (var hit in CellsNearLine(f, line, hw))
            {
                if (hit.Along <= 0 || hit.Along >= cum[cum.Length - 1]) continue; // za końcami linii zostaw teren
                Vec2 c = Geometry2D.PointAt(line, cum, hit.Along);
                Vec2 n = SideNormal(line, cum, hit.Along); // w lewo
                double high = src.Sample(c + n * hw), low = src.Sample(c - n * hw);
                if (low > high) { double tmp = low; low = high; high = tmp; }
                if (drop > 0 && high - low < drop) low = high - drop;
                double t = (hit.Signed + hw) / (2 * hw); // 0 prawa krawędź pasa, 1 lewa
                double steep = Geometry2D.Smoothstep(Math.Max(0, Math.Min(1, (t - 0.5) * 2.5 + 0.5)));
                f[hit.X, hit.Y] = (float)(low + (high - low) * steep);
            }
        }

        private static Vec2 SideNormal(IList<Vec2> line, double[] cum, double along)
        {
            int i = 1;
            while (i < line.Count - 1 && cum[i] < along) i++;
            Vec2 d = line[i] - line[i - 1];
            double len = d.Length;
            if (len < 1e-9) return new Vec2(0, 1);
            return new Vec2(-d.Y / len, d.X / len);
        }

        /// <summary>Komórki wewnątrz poligonu i w pasie <paramref name="outside"/> m na zewnątrz: (x, y, odległość ze znakiem: ujemna w środku).</summary>
        public static IEnumerable<(int x, int y, double signed)> CellsNearPolygon(HeightField f, IList<List<Vec2>> rings, double outside)
        {
            if (rings.Count == 0 || rings[0].Count < 3) yield break;
            Geometry2D.Bounds(rings[0], out double minX, out double minY, out double maxX, out double maxY);
            f.CellRange(minX - outside, minY - outside, maxX + outside, maxY + outside, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vec2 p = f.PositionOf(x, y);
                    bool inside = Geometry2D.PointInPolygon(rings, p);
                    double d = Geometry2D.DistanceToBoundary(rings, p);
                    if (!inside && d > outside) continue;
                    yield return (x, y, inside ? -d : d);
                }
        }

        public static double MeanInside(HeightField f, IList<List<Vec2>> rings)
        {
            double s = 0; int c = 0;
            foreach (var (x, y, signed) in CellsNearPolygon(f, rings, 0))
                if (signed <= 0) { s += f[x, y]; c++; }
            if (c == 0 && rings.Count > 0 && rings[0].Count > 0)
            {
                foreach (var p in rings[0]) { s += f.Sample(p); c++; }
            }
            return c > 0 ? s / c : 0;
        }

        /// <summary>Wypłaszczenie (pod budynek, plac, płaskowyż): wnętrze na <paramref name="level"/>, łagodne przejście na zewnątrz.</summary>
        public static void FlattenPolygon(HeightField f, IList<List<Vec2>> rings, double level, double falloff)
        {
            foreach (var (x, y, signed) in CellsNearPolygon(f, rings, falloff).ToList())
            {
                double w = signed <= 0 ? 1 : Geometry2D.Smoothstep(1 - signed / falloff);
                f[x, y] = (float)(f[x, y] + (level - f[x, y]) * w);
            }
        }

        /// <summary>Jezioro: lustro wody na najniższym punkcie brzegu, dno <paramref name="depth"/> m niżej (spadek przy brzegu na 6 m). Zwraca poziom wody.</summary>
        public static double Lake(HeightField f, IList<List<Vec2>> rings, double depth)
        {
            if (rings.Count == 0 || rings[0].Count < 3) return 0;
            var outer = rings[0];
            double level = double.MaxValue;
            for (int i = 0, j = outer.Count - 1; i < outer.Count; j = i++)
            {
                double len = (outer[i] - outer[j]).Length;
                int steps = Math.Max(1, (int)Math.Ceiling(len / f.Cell));
                for (int s = 0; s < steps; s++) level = Math.Min(level, f.Sample(outer[j] + (outer[i] - outer[j]) * (s / (double)steps)));
            }
            const double shore = 6;
            foreach (var (x, y, signed) in CellsNearPolygon(f, rings, 0).ToList())
            {
                double target = level - 0.3 - depth * Geometry2D.Smoothstep(-signed / shore);
                if (target < f[x, y]) f[x, y] = (float)target;
            }
            return level - 0.3;
        }

        /// <summary>Szorstkość (skały, rumowisko): szum wartości o amplitudzie <paramref name="amplitude"/> m, wygaszany przy brzegu.</summary>
        public static void AddNoise(HeightField f, IList<List<Vec2>> rings, double amplitude, int seed, double falloff = 8)
        {
            foreach (var (x, y, signed) in CellsNearPolygon(f, rings, 0).ToList())
            {
                Vec2 p = f.PositionOf(x, y);
                double n = 0, amp = 1, freq = 1 / 12.0, norm = 0;
                for (int o = 0; o < 4; o++)
                {
                    n += ValueNoise(p.X * freq, p.Y * freq, seed + o * 101) * amp;
                    norm += amp;
                    amp *= 0.5; freq *= 2;
                }
                double w = Geometry2D.Smoothstep(-signed / falloff);
                f[x, y] = (float)(f[x, y] + (n / norm) * amplitude * w);
            }
        }

        /// <summary>Szum wartości w [-1, 1], deterministyczny dla ziarna.</summary>
        public static double ValueNoise(double x, double y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            double fx = x - xi, fy = y - yi;
            double sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
            double a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return (a + (b - a) * sx) + ((c + (d - c) * sx) - (a + (b - a) * sx)) * sy;
        }

        private static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (double)0xFFFFFF * 2 - 1;
            }
        }
    }
}
