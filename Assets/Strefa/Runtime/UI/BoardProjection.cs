using System.Collections.Generic;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Kieszeń na rzucie postaci: prostokąt w obrazie planszy (0..1, x w prawo, y w górę), głębokość i czy leży z tyłu ciała.</summary>
    public struct BoardRegion
    {
        public Rect Rect;
        public float Depth;
        public bool Behind;

        public BoardRegion(Rect rect, float depth, bool behind) { Rect = rect; Depth = depth; Behind = behind; }
        public Vector2 Center => Rect.center;
    }

    /// <summary>
    /// Plansza pod H jako rzut prawdziwej postaci (kamera ortograficzna od przodu, obraz odbity jak w lustrze, więc lewa strona ciała jest po lewej).
    /// Model bez MonoBehaviour: kadr kamery, prostokąty kieszeni z narożników ich klocków, kieszeń pod znacznikiem dłoni.
    /// </summary>
    public static class BoardProjection
    {
        /// <summary>Najmniejszy bok prostokąta kieszeni w obrazie (mała kieszonka też da się trafić).</summary>
        public const float MinSize = 0.07f;
        /// <summary>Margines trafienia wokół prostokąta (ułamek obrazu).</summary>
        public const float Margin = 0.015f;
        /// <summary>Start znacznika dłoni: środek klatki.</summary>
        public static readonly Vector2 CursorStart = new Vector2(0.5f, 0.62f);
        /// <summary>Proporcje obrazu planszy (szerokość / wysokość).</summary>
        public const float Aspect = 0.75f;

        /// <summary>Kadr: pół wysokości kamery ortograficznej i wysokość jej środka nad stopami (cała postać z zapasem).</summary>
        public static (float orthoSize, float centerHeight) Frame(float stature, float margin = 0.06f)
        {
            float h = stature * (1f + 2f * margin);
            return (h * 0.5f, stature * 0.5f);
        }

        /// <summary>Punkt z ekranu kamery (viewport 0..1) do obrazu planszy: odbicie w poziomie (lustro).</summary>
        public static Vector2 Mirror(Vector2 viewport) => new Vector2(1f - viewport.x, viewport.y);

        /// <summary>Prostokąt kieszeni z rzutów narożników jej klocka (viewport kamery), odbity, powiększony do <see cref="MinSize"/>.</summary>
        public static Rect RegionOf(IList<Vector3> viewportCorners)
        {
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var c in viewportCorners)
            {
                var p = Mirror(c);
                xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
                yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
            }
            var r = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            var size = new Vector2(Mathf.Max(MinSize, r.width), Mathf.Max(MinSize * Aspect, r.height));
            return new Rect(r.center - size * 0.5f, size);
        }

        /// <summary>Kieszeń z tyłu: jej otwór (normalna od ciała) patrzy od kamery.</summary>
        public static bool IsBehind(Vector3 outward, Vector3 cameraForward) => Vector3.Dot(outward.normalized, cameraForward.normalized) > 0.25f;

        private static Rect Grow(Rect r, float m) => new Rect(r.x - m, r.y - m, r.width + 2f * m, r.height + 2f * m);

        /// <summary>
        /// Kieszeń pod znacznikiem dłoni (−1 żadna). Z kilku trafionych wygrywa kieszeń z przodu, potem bliższa kamerze, potem mniejsza
        /// (ładownica na kieszeni ma pierwszeństwo). Obecna zostaje, dopóki dłoń jest w jej prostokącie z marginesem, a inna nie leży pod dłonią na pewno.
        /// </summary>
        public static int RegionAt(IList<BoardRegion> regions, Vector2 cursor, int current)
        {
            int best = -1;
            for (int i = 0; i < regions.Count; i++)
            {
                if (!Grow(regions[i].Rect, Margin).Contains(cursor)) continue;
                if (best < 0 || Better(regions[i], regions[best])) best = i;
            }
            if (current < 0 || current >= regions.Count || current == best) return best;
            if (!Grow(regions[current].Rect, Margin * 2f).Contains(cursor)) return best;
            // Obecna trzyma się, chyba że dłoń jest już w środku lepszej (bez marginesu), a z obecnej wyszła.
            if (best >= 0 && regions[best].Rect.Contains(cursor) && !regions[current].Rect.Contains(cursor)) return best;
            return current;
        }

        private static bool Better(BoardRegion a, BoardRegion b)
        {
            if (a.Behind != b.Behind) return !a.Behind;
            if (Mathf.Abs(a.Depth - b.Depth) > 0.03f) return a.Depth < b.Depth;
            return a.Rect.width * a.Rect.height < b.Rect.width * b.Rect.height;
        }

        /// <summary>Znacznik dłoni po ruchu myszy (ułamek obrazu), w granicach obrazu.</summary>
        public static Vector2 MoveCursor(Vector2 cursor, Vector2 delta) =>
            new Vector2(Mathf.Clamp01(cursor.x + delta.x), Mathf.Clamp01(cursor.y + delta.y));
    }
}
