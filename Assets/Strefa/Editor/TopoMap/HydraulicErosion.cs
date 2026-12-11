using System;

namespace Strefa.Editor.TopoMap
{
    /// <summary>
    /// Erozja wodna kroplami (H. Beyer, „Implementation of a method for hydraulic erosion”, 2015): każda kropla spływa po
    /// spadku, zabiera materiał, gdy płynie szybko, i odkłada, gdy zwalnia albo jest przeładowana. Daje żłobienia na stokach
    /// i namuły w dolinach, czego sama interpolacja poziomic nie ma.
    /// </summary>
    public static class HydraulicErosion
    {
        public sealed class Settings
        {
            /// <summary>Krople na komórkę siatki przy sile 1.</summary>
            public double DropletsPerCell = 0.6;
            public int MaxLifetime = 40;
            public double Inertia = 0.05;
            public double SedimentCapacity = 4;
            public double MinCapacity = 0.01;
            public double ErodeSpeed = 0.3;
            public double DepositSpeed = 0.3;
            public double EvaporateSpeed = 0.02;
            public double Gravity = 4;
            /// <summary>Górna granica prędkości kropli (bez niej długie stoki wyżłabiają doły głębsze niż dolina).</summary>
            public double MaxSpeed = 4;
            /// <summary>Promień pędzla erozji w komórkach.</summary>
            public int Radius = 3;
            public int Seed = 1;
            /// <summary>Przejścia łagodnego rozmycia po erozji (zdejmuje szum z pojedynczych komórek, zostawia żłobienia).</summary>
            public int PostSmooth = 1;
        }

        /// <param name="strength">Siła erozji w komórce (0 = brak, 1 = pełna, więcej = mocniej); null = 1 wszędzie.</param>
        /// <param name="globalStrength">Mnożnik liczby kropli dla całej mapy.</param>
        public static void Erode(HeightField f, float[] strength, double globalStrength, Settings s = null)
        {
            s = s ?? new Settings();
            int n = f.Size;
            if (n < 4 || globalStrength <= 0) return;
            var rng = new Random(s.Seed);
            float[] h = f.H;

            // Pędzel: wagi komórek w promieniu.
            int r = Math.Max(1, s.Radius);
            var bx = new System.Collections.Generic.List<int>();
            var by = new System.Collections.Generic.List<int>();
            var bw = new System.Collections.Generic.List<double>();
            double wsum = 0;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > r) continue;
                    double w = 1 - d / (r + 1);
                    bx.Add(dx); by.Add(dy); bw.Add(w); wsum += w;
                }
            for (int i = 0; i < bw.Count; i++) bw[i] /= wsum;

            // Wysokości są w metrach, a komórka może mieć inny rozmiar niż 1 m: spadek liczony na komórkę.
            var touched = new bool[n * n];
            int droplets = (int)(n * n * s.DropletsPerCell * globalStrength);
            for (int k = 0; k < droplets; k++)
            {
                double px = rng.NextDouble() * (n - 2), py = rng.NextDouble() * (n - 2);
                int startCell = (int)py * n + (int)px;
                if (strength != null && rng.NextDouble() > Math.Min(1, strength[startCell])) continue;
                double dirX = 0, dirY = 0, speed = 1, water = 1, sediment = 0;

                for (int life = 0; life < s.MaxLifetime; life++)
                {
                    int cx = (int)px, cy = (int)py;
                    double ox = px - cx, oy = py - cy;
                    Gradient(h, n, px, py, out double height, out double gx, out double gy);

                    dirX = dirX * s.Inertia - gx * (1 - s.Inertia);
                    dirY = dirY * s.Inertia - gy * (1 - s.Inertia);
                    double len = Math.Sqrt(dirX * dirX + dirY * dirY);
                    if (len < 1e-9) break;
                    dirX /= len; dirY /= len;
                    px += dirX; py += dirY;
                    if (px < 0 || py < 0 || px >= n - 1 || py >= n - 1) break;

                    Gradient(h, n, px, py, out double newHeight, out _, out _);
                    double dh = newHeight - height;
                    double local = strength != null ? Math.Max(0, strength[cy * n + cx]) : 1;
                    // Przy krawędzi mapy krople uciekają bez odkładania i żłobią rów: wygaszenie na 8 komórkach.
                    local *= Math.Min(1, Math.Min(Math.Min(cx, cy), Math.Min(n - 1 - cx, n - 1 - cy)) / 8.0);
                    double capacity = Math.Max(-dh * speed * water * s.SedimentCapacity, s.MinCapacity);

                    if (sediment > capacity || dh > 0)
                    {
                        // Odkładanie: pod górę zasyp dołek (najwyżej do wysokości kroku), inaczej część nadmiaru.
                        double amount = dh > 0 ? Math.Min(dh, sediment) : (sediment - capacity) * s.DepositSpeed;
                        sediment -= amount;
                        h[cy * n + cx] += (float)(amount * (1 - ox) * (1 - oy));
                        h[cy * n + cx + 1] += (float)(amount * ox * (1 - oy));
                        h[(cy + 1) * n + cx] += (float)(amount * (1 - ox) * oy);
                        h[(cy + 1) * n + cx + 1] += (float)(amount * ox * oy);
                        touched[cy * n + cx] = touched[cy * n + cx + 1] = touched[(cy + 1) * n + cx] = touched[(cy + 1) * n + cx + 1] = true;
                    }
                    else
                    {
                        double amount = Math.Min((capacity - sediment) * s.ErodeSpeed * local, -dh);
                        for (int b = 0; b < bw.Count; b++)
                        {
                            int x = cx + bx[b], y = cy + by[b];
                            if (x < 0 || y < 0 || x >= n || y >= n) continue;
                            int i = y * n + x;
                            double take = amount * bw[b];
                            h[i] -= (float)take;
                            touched[i] = true;
                            sediment += take;
                        }
                    }

                    speed = Math.Min(s.MaxSpeed, Math.Sqrt(Math.Max(0, speed * speed - dh * s.Gravity)));
                    water *= 1 - s.EvaporateSpeed;
                }
            }
            if (s.PostSmooth > 0) SoftBlur(h, n, s.PostSmooth, touched);
        }

        private static void SoftBlur(float[] h, int n, int passes, bool[] only)
        {
            var tmp = new float[h.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        double s = 0; int c = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                                s += h[yy * n + xx]; c++;
                            }
                        int i = y * n + x;
                        tmp[i] = only[i] ? (float)(h[i] * 0.5 + s / c * 0.5) : h[i];
                    }
                Array.Copy(tmp, h, h.Length);
            }
        }

        private static void Gradient(float[] h, int n, double px, double py, out double height, out double gx, out double gy)
        {
            int x = (int)px, y = (int)py;
            double u = px - x, v = py - y;
            int i = y * n + x;
            double nw = h[i], ne = h[i + 1], sw = h[i + n], se = h[i + n + 1];
            gx = (ne - nw) * (1 - v) + (se - sw) * v;
            gy = (sw - nw) * (1 - u) + (se - ne) * u;
            height = nw * (1 - u) * (1 - v) + ne * u * (1 - v) + sw * (1 - u) * v + se * u * v;
        }
    }
}
