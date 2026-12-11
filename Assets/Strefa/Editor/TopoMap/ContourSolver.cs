using System;
using System.Collections.Generic;

namespace Strefa.Editor.TopoMap
{
    /// <summary>
    /// Rzeźba z poziomic i punktów wysokościowych. Poziomice i punkty przypinają wysokość komórek, reszta to rozwiązanie
    /// równania Laplace'a (najgładsza powierzchnia przez przypięte komórki), liczone wielosiatkowo: najpierw zgrubnie,
    /// potem dokładniej. Na koniec kilka przejść wygładzania z miękkim przypięciem usuwa załamania na samych poziomicach.
    /// </summary>
    public static class ContourSolver
    {
        public sealed class Settings
        {
            /// <summary>Przejścia SOR na każdym poziomie (najdrobniejszy dostaje dwa razy więcej).</summary>
            public int Iterations = 80;
            /// <summary>Przejścia wygładzania po rozwiązaniu (0 = surowy Laplace z kantami na poziomicach).</summary>
            public int SmoothPasses = 6;
            /// <summary>Jak mocno wygładzanie wraca do wysokości poziomicy (1 = dokładnie, 0 = ignoruje).</summary>
            public double PinStrength = 0.6;
        }

        public readonly struct HeightLine
        {
            public readonly IList<Vec2> Points;
            public readonly double Height;
            public HeightLine(IList<Vec2> points, double height) { Points = points; Height = height; }
        }

        /// <summary>Wypełnia <paramref name="field"/>. Bez żadnej wysokości teren zostaje płaski (0 m).</summary>
        public static void Solve(HeightField field, IEnumerable<HeightLine> lines, Settings settings = null)
        {
            settings = settings ?? new Settings();
            int n = field.Size;
            var sum = new double[n * n];
            var count = new int[n * n];

            foreach (var line in lines)
            {
                if (line.Points == null || line.Points.Count == 0) continue;
                if (line.Points.Count == 1) { Pin(field, line.Points[0], line.Height, sum, count); continue; }
                for (int i = 1; i < line.Points.Count; i++)
                {
                    Vec2 a = line.Points[i - 1], b = line.Points[i];
                    double len = (b - a).Length;
                    int steps = Math.Max(1, (int)Math.Ceiling(len / (field.Cell * 0.5)));
                    for (int s = 0; s <= steps; s++) Pin(field, a + (b - a) * (s / (double)steps), line.Height, sum, count);
                }
            }

            var pinned = new bool[n * n];
            var value = new double[n * n];
            int pins = 0;
            double mean = 0;
            for (int i = 0; i < n * n; i++)
            {
                if (count[i] == 0) continue;
                pinned[i] = true;
                value[i] = sum[i] / count[i];
                mean += value[i];
                pins++;
            }
            if (pins == 0) { Array.Clear(field.H, 0, field.H.Length); return; }
            mean /= pins;

            double[] solved = SolveLevel(n, n, pinned, value, mean, settings.Iterations, isFinest: true);

            if (settings.SmoothPasses > 0) Smooth(n, solved, pinned, value, settings.SmoothPasses, settings.PinStrength);
            for (int i = 0; i < n * n; i++) field.H[i] = (float)solved[i];
        }

        private static void Pin(HeightField field, Vec2 p, double h, double[] sum, int[] count)
        {
            int x = (int)Math.Round(p.X / field.Cell), y = (int)Math.Round(p.Y / field.Cell);
            if (x < 0 || y < 0 || x >= field.Size || y >= field.Size) return;
            int i = y * field.Size + x;
            sum[i] += h;
            count[i]++;
        }

        /// <summary>Rozwiązanie na siatce w×h: najpierw rekurencyjnie na siatce o połowę rzadszej, potem SOR.</summary>
        private static double[] SolveLevel(int w, int h, bool[] pinned, double[] value, double mean, int iterations, bool isFinest)
        {
            var u = new double[w * h];
            if (w > 24 && h > 24)
            {
                int cw = (w + 1) / 2, ch = (h + 1) / 2;
                var cPinned = new bool[cw * ch];
                var cSum = new double[cw * ch];
                var cCount = new int[cw * ch];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (!pinned[i]) continue;
                        int ci = (y / 2) * cw + x / 2;
                        cSum[ci] += value[i];
                        cCount[ci]++;
                    }
                var cValue = new double[cw * ch];
                for (int i = 0; i < cw * ch; i++)
                    if (cCount[i] > 0) { cPinned[i] = true; cValue[i] = cSum[i] / cCount[i]; }
                double[] coarse = SolveLevel(cw, ch, cPinned, cValue, mean, iterations, isFinest: false);
                // Interpolacja dwuliniowa na gęstszą siatkę.
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double gx = Math.Min(cw - 1, x * 0.5), gy = Math.Min(ch - 1, y * 0.5);
                        int x0 = Math.Min(cw - 2, (int)gx), y0 = Math.Min(ch - 2, (int)gy);
                        double fx = gx - x0, fy = gy - y0;
                        double a = coarse[y0 * cw + x0] * (1 - fx) + coarse[y0 * cw + x0 + 1] * fx;
                        double b = coarse[(y0 + 1) * cw + x0] * (1 - fx) + coarse[(y0 + 1) * cw + x0 + 1] * fx;
                        u[y * w + x] = a * (1 - fy) + b * fy;
                    }
            }
            else
            {
                for (int i = 0; i < u.Length; i++) u[i] = mean;
                iterations = Math.Max(iterations, w * h); // najrzadsza siatka: do zbieżności
            }

            for (int i = 0; i < u.Length; i++) if (pinned[i]) u[i] = value[i];
            int passes = isFinest ? iterations * 2 : iterations;
            const double omega = 1.85;
            for (int it = 0; it < passes; it++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (pinned[i]) continue;
                        // Brzeg: odbicie lustrzane (zerowy spadek w poprzek krawędzi).
                        double l = u[x > 0 ? i - 1 : i + 1], r = u[x < w - 1 ? i + 1 : i - 1];
                        double d = u[y > 0 ? i - w : i + w], t = u[y < h - 1 ? i + w : i - w];
                        double gs = 0.25 * (l + r + d + t);
                        u[i] += omega * (gs - u[i]);
                    }
            return u;
        }

        private static void Smooth(int n, double[] u, bool[] pinned, double[] value, int passes, double pinStrength)
        {
            var tmp = new double[u.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        double s = 0;
                        int c = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                                s += u[yy * n + xx];
                                c++;
                            }
                        int i = y * n + x;
                        double blur = s / c;
                        tmp[i] = pinned[i] ? blur + (value[i] - blur) * pinStrength : blur;
                    }
                Array.Copy(tmp, u, u.Length);
            }
        }
    }
}
