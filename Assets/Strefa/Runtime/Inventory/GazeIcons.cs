using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Proste ikony HUD rysowane w kodzie (placeholder, ostre piksele w stylu PSX): kropka kieszeni, obracana strzałka
    /// (zgodnie z ruchem wskazówek zegara; w lewo – odbita) i prosta strzałka w górę. Kolor nadaje GUI.color.
    /// </summary>
    public static class GazeIcons
    {
        private const int Size = 32;
        private static Texture2D _dot, _turn, _straight;

        public static Texture2D Dot => _dot != null ? _dot : _dot = Make("GazeDot", (x, y) => (x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f) <= 14f * 14f);
        public static Texture2D TurnArrow => _turn != null ? _turn : _turn = Make("GazeTurn", InTurnArrow);
        public static Texture2D StraightArrow => _straight != null ? _straight : _straight = Make("GazeArrow", InStraightArrow);

        /// <summary>Łuk od 330° do 60° (przeciwnie do zegara, z przerwą u góry po prawej) z grotem na końcu wskazującym zgodnie z zegarem.</summary>
        public static bool InTurnArrow(float x, float y)
        {
            float dx = x - 15.5f, dy = y - 15.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (a < 0f) a += 360f;
            if (r >= 8.5f && r <= 12.5f && a >= 75f && a <= 345f) return true;
            // Grot: przy kącie 75°, skierowany w stronę malejącego kąta (zgodnie z ruchem wskazówek).
            float rad = 75f * Mathf.Deg2Rad;
            var radial = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            var tangent = new Vector2(radial.y, -radial.x);
            var baseMid = new Vector2(15.5f, 15.5f) + radial * 10.5f;
            var p = new Vector2(x, y) - baseMid;
            float along = Vector2.Dot(p, tangent), across = Vector2.Dot(p, radial);
            return along >= 0f && along <= 9f && Mathf.Abs(across) <= 7.5f * (1f - along / 9f);
        }

        public static bool InStraightArrow(float x, float y)
        {
            if (x >= 12.5f && x <= 18.5f && y >= 3f && y <= 19f) return true;
            float t = (y - 18f) / 12f; // grot od y = 18 do 30
            return t >= 0f && t <= 1f && Mathf.Abs(x - 15.5f) <= 11f * (1f - t);
        }

        private static Texture2D Make(string name, System.Func<float, float, bool> inside)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = inside(x, y) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
