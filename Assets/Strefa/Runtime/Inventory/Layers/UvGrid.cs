using UnityEngine;

namespace Strefa.Inventory.Layers
{
    /// <summary>
    /// Siatka tekseli w UV ciała (wiersz 0 = v 0, jak <c>Texture2D.GetPixels32</c>). Najbliższy teksel i szukanie
    /// w pierścieniach wokół niego: wierzchołek ubrania leży czasem tuż obok wyspy UV ciała (brzeg, szew).
    /// </summary>
    public readonly struct UvGrid
    {
        public readonly int Width, Height;

        public UvGrid(int width, int height) { Width = Mathf.Max(1, width); Height = Mathf.Max(1, height); }

        public int Count => Width * Height;

        /// <summary>Teksel zawierający punkt UV (UV poza [0, 1] przycięte do brzegu).</summary>
        public void Cell(Vector2 uv, out int x, out int y)
        {
            x = Mathf.Clamp(Mathf.FloorToInt(uv.x * Width), 0, Width - 1);
            y = Mathf.Clamp(Mathf.FloorToInt(uv.y * Height), 0, Height - 1);
        }

        public int Index(Vector2 uv) { Cell(uv, out int x, out int y); return y * Width + x; }

        /// <summary>Środek teksela w UV.</summary>
        public Vector2 Center(int index) => new Vector2((index % Width + 0.5f) / Width, (index / Width + 0.5f) / Height);

        /// <summary>
        /// Najbliższy teksel spełniający warunek: najpierw ten pod punktem, potem kolejne pierścienie (kwadratowe)
        /// do <paramref name="radius"/>; w pierścieniu wygrywa najbliższy środkiem. −1, gdy żaden.
        /// </summary>
        public int Find(Vector2 uv, int radius, System.Func<int, bool> ok)
        {
            Cell(uv, out int cx, out int cy);
            int c = cy * Width + cx;
            if (ok(c)) return c;
            for (int r = 1; r <= radius; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        int x = cx + dx, y = cy + dy;
                        if (x < 0 || y < 0 || x >= Width || y >= Height) continue;
                        int i = y * Width + x;
                        if (!ok(i)) continue;
                        float d = dx * dx + dy * dy;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }
    }
}
