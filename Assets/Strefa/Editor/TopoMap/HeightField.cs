using System;

namespace Strefa.Editor.TopoMap
{
    /// <summary>
    /// Siatka wysokości w metrach (n.p.m. z mapy). Komórka (x, y) leży w punkcie (x·Cell, y·Cell) układu mapy,
    /// więc siatka Size×Size obejmuje kwadrat o boku (Size−1)·Cell, jak heightmapa Unity.
    /// </summary>
    public sealed class HeightField
    {
        public readonly int Size;
        public readonly double Cell;
        public readonly float[] H;

        public HeightField(int size, double cell)
        {
            if (size < 2) throw new ArgumentOutOfRangeException(nameof(size));
            Size = size;
            Cell = cell;
            H = new float[size * size];
        }

        public double Extent => (Size - 1) * Cell;

        public float this[int x, int y]
        {
            get => H[y * Size + x];
            set => H[y * Size + x] = value;
        }

        public Vec2 PositionOf(int x, int y) => new Vec2(x * Cell, y * Cell);

        public HeightField Clone()
        {
            var c = new HeightField(Size, Cell);
            Array.Copy(H, c.H, H.Length);
            return c;
        }

        /// <summary>Wysokość w punkcie mapy (dwuliniowo, poza siatką brzeg).</summary>
        public double Sample(Vec2 p)
        {
            double gx = Math.Max(0, Math.Min(Size - 1, p.X / Cell));
            double gy = Math.Max(0, Math.Min(Size - 1, p.Y / Cell));
            int x0 = Math.Min(Size - 2, (int)gx), y0 = Math.Min(Size - 2, (int)gy);
            double fx = gx - x0, fy = gy - y0;
            double a = this[x0, y0] + (this[x0 + 1, y0] - this[x0, y0]) * fx;
            double b = this[x0, y0 + 1] + (this[x0 + 1, y0 + 1] - this[x0, y0 + 1]) * fx;
            return a + (b - a) * fy;
        }

        /// <summary>Nachylenie w stopniach w komórce (różnice centralne).</summary>
        public double SlopeDegrees(int x, int y)
        {
            int xa = Math.Max(0, x - 1), xb = Math.Min(Size - 1, x + 1);
            int ya = Math.Max(0, y - 1), yb = Math.Min(Size - 1, y + 1);
            double dx = (this[xb, y] - this[xa, y]) / ((xb - xa) * Cell);
            double dy = (this[x, yb] - this[x, ya]) / ((yb - ya) * Cell);
            return Math.Atan(Math.Sqrt(dx * dx + dy * dy)) * 180.0 / Math.PI;
        }

        public void MinMax(out float min, out float max)
        {
            min = float.MaxValue; max = float.MinValue;
            foreach (float v in H) { if (v < min) min = v; if (v > max) max = v; }
        }

        /// <summary>Zakres komórek pokrywający prostokąt mapy (przycięty do siatki).</summary>
        public void CellRange(double minX, double minY, double maxX, double maxY, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Math.Max(0, (int)Math.Floor(minX / Cell));
            y0 = Math.Max(0, (int)Math.Floor(minY / Cell));
            x1 = Math.Min(Size - 1, (int)Math.Ceiling(maxX / Cell));
            y1 = Math.Min(Size - 1, (int)Math.Ceiling(maxY / Cell));
        }
    }
}
