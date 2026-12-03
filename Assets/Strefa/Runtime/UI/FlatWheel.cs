using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Płaskie koło wyboru (czysty C#), np. linia 1 pod V: pozycje rozłożone równo wokół środka ekranu (0 = góra, dalej zgodnie
    /// z ruchem wskazówek), wybór kierunkiem myszy bez obrotu i bez opóźnienia. Ruch myszy przesuwa wirtualny kursor
    /// (przycięty do <see cref="Radius"/>); w martwej strefie przy środku nic nie jest wybrane.
    /// </summary>
    public sealed class FlatWheel
    {
        /// <summary>Promień wirtualnego kursora (jednostki ruchu myszy).</summary>
        public float Radius = 120f;
        /// <summary>Martwa strefa przy środku (część promienia).</summary>
        public float DeadZone = 0.3f;

        public int Count { get; private set; }
        /// <summary>Wirtualny kursor (x w prawo, y w górę).</summary>
        public Vector2 Cursor { get; private set; }
        /// <summary>Wskazana pozycja albo −1 (kursor przy środku).</summary>
        public int Hover { get; private set; } = -1;

        public void Open(int count)
        {
            Count = Mathf.Max(0, count);
            Cursor = Vector2.zero;
            Hover = -1;
        }

        /// <summary>Ruch myszy (y w górę) przesuwa kursor; zwraca wskazaną pozycję.</summary>
        public int Move(Vector2 delta)
        {
            Cursor = Vector2.ClampMagnitude(Cursor + delta, Radius);
            Hover = Cursor.magnitude < Radius * DeadZone ? -1 : Pick(Cursor, Count);
            return Hover;
        }

        /// <summary>Kąt pozycji (stopnie od góry, zgodnie z ruchem wskazówek).</summary>
        public static float AngleOf(int index, int count) => count <= 0 ? 0f : 360f * index / count;

        /// <summary>Kierunek pozycji na ekranie (x w prawo, y w górę).</summary>
        public static Vector2 DirectionOf(int index, int count)
        {
            float a = AngleOf(index, count) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        /// <summary>Pozycja najbliższa kierunkowi (−1 bez pozycji albo bez kierunku).</summary>
        public static int Pick(Vector2 direction, int count)
        {
            if (count <= 0 || direction.sqrMagnitude < 1e-8f) return -1;
            float angle = Mathf.Repeat(Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 360f);
            float sector = 360f / count;
            return Mathf.RoundToInt(angle / sector) % count;
        }
    }
}
