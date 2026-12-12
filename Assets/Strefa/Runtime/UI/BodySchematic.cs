using System.Collections.Generic;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Kieszeń do schematu: numer cyfry (0 = klawisz 1 … 9 = klawisz 0), linia (1 ubranie, 2 oporządzenie), nazwa, zawartość i punkt na ciele.</summary>
    public readonly struct SchematicPocket
    {
        public readonly int Digit;
        public readonly int Line;
        public readonly string Name;
        /// <summary>Punkt w układzie postaci (m): x w prawo, y w górę od stóp, z do przodu.</summary>
        public readonly Vector3 Local;
        public readonly IReadOnlyList<string> Contents;
        /// <summary>Zasłonięta okryciem wierzchnim (płaszcz, rozpięta kurtka): dostępna, ale wolniej się w niej szuka. Na schemacie kreskowana.</summary>
        public readonly bool Veiled;
        public SchematicPocket(int digit, int line, string name, Vector3 local, IReadOnlyList<string> contents, bool veiled = false)
        {
            Digit = digit; Line = line; Name = name; Local = local; Contents = contents ?? new string[0]; Veiled = veiled;
        }
    }

    /// <summary>Znacznik na schemacie: punkt na sylwetce i miejsce opisu (oba w układzie schematu, wysokość postaci = 1, y w górę).</summary>
    public sealed class SchematicMarker
    {
        public SchematicPocket Pocket;
        /// <summary>Punkt na sylwetce: x od osi ciała (−0,5…0,5 to rozpiętość ramion w T), y od stóp (0…1).</summary>
        public Vector2 Point;
        /// <summary>Kieszeń z tyłu ciała (np. na plecach, tylna kieszeń spodni): znacznik pusty w środku.</summary>
        public bool Back;
        /// <summary>Kolumna opisu: −1 lewa, +1 prawa.</summary>
        public int Side;
        /// <summary>Środek opisu (kolumna poza sylwetką).</summary>
        public Vector2 Label;
        /// <summary>Klawisz: „V” dla linii 1 (cała linia pod V), „3” dla linii 2.</summary>
        public string Key;
        /// <summary>Krótka lista zawartości, np. „STANAG ×2, Woda”.</summary>
        public string Contents;
    }

    /// <summary>
    /// Schemat ciała pod klawiszem (H): półprzezroczysta sylwetka w pozie T z czerwonymi znacznikami kieszeni linii 1 i 2,
    /// numerem cyfry i krótką zawartością. Widok od tyłu (jak gracz widzi siebie): lewa strona ciała po lewej.
    /// Logika bez MonoBehaviour: punkty z położeń kieszeni na ciele, rozsunięcie nakładających się znaczników, kolumny opisów.
    /// </summary>
    public static class BodySchematic
    {
        /// <summary>Najmniejszy odstęp znaczników (część wysokości postaci).</summary>
        public const float MinMarkerGap = 0.04f;
        /// <summary>Odstęp opisów w kolumnie.</summary>
        public const float LabelGap = 0.085f;
        /// <summary>Odległość kolumny opisów od osi ciała (poza końcami dłoni w pozie T).</summary>
        public const float LabelColumn = 0.62f;
        /// <summary>Kieszeń dalej za osią ciała niż tyle (m) liczy się jako tylna.</summary>
        public const float BackDepth = 0.06f;

        /// <summary>Punkt sylwetki dla położenia na ciele (wysokość postaci <paramref name="height"/> m).</summary>
        public static Vector2 PointOf(Vector3 local, float height)
        {
            height = Mathf.Max(0.5f, height);
            return new Vector2(Mathf.Clamp(local.x / height, -0.5f, 0.5f), Mathf.Clamp01(local.y / height));
        }

        public static string KeyOf(int digit, int line) => line == 1 ? "V" : ((digit + 1) % 10).ToString();

        /// <summary>Zawartość krótko: te same nazwy zliczone („STANAG ×2”), najwyżej <paramref name="max"/> pozycji, reszta jako „+N”.</summary>
        public static string ContentsLine(IReadOnlyList<string> names, int max = 3)
        {
            if (names == null || names.Count == 0) return "pusta";
            var order = new List<string>();
            var count = new Dictionary<string, int>();
            foreach (var n in names)
            {
                if (string.IsNullOrEmpty(n)) continue;
                if (count.ContainsKey(n)) count[n]++;
                else { count[n] = 1; order.Add(n); }
            }
            if (order.Count == 0) return "pusta";
            var parts = new List<string>();
            for (int i = 0; i < order.Count && i < max; i++)
                parts.Add(count[order[i]] > 1 ? $"{order[i]} ×{count[order[i]]}" : order[i]);
            if (order.Count > max)
            {
                int rest = 0;
                for (int i = max; i < order.Count; i++) rest += count[order[i]];
                parts.Add($"+{rest}");
            }
            return string.Join(", ", parts);
        }

        /// <summary>Układ znaczników i opisów.</summary>
        public static List<SchematicMarker> Layout(IReadOnlyList<SchematicPocket> pockets, float height)
        {
            var result = new List<SchematicMarker>();
            if (pockets == null) return result;
            foreach (var p in pockets)
                result.Add(new SchematicMarker
                {
                    Pocket = p, Point = PointOf(p.Local, height), Back = p.Local.z < -BackDepth,
                    Key = KeyOf(p.Digit, p.Line), Contents = ContentsLine(p.Contents),
                });

            Separate(result);

            // Kolumny opisów: strona wg znacznika, kolejność od góry, stały odstęp.
            foreach (var m in result) m.Side = m.Point.x < 0f || (Mathf.Approximately(m.Point.x, 0f) && m.Pocket.Line == 1) ? -1 : 1;
            foreach (int side in new[] { -1, 1 })
            {
                var column = result.FindAll(m => m.Side == side);
                column.Sort((a, b) => b.Point.y.CompareTo(a.Point.y));
                float y = float.MaxValue;
                foreach (var m in column)
                {
                    y = Mathf.Min(m.Point.y, y - LabelGap);
                    m.Label = new Vector2(side * LabelColumn, y);
                }
                // Za nisko: cała kolumna w górę.
                if (column.Count > 0)
                {
                    float lowest = column[column.Count - 1].Label.y;
                    if (lowest < 0.03f)
                        foreach (var m in column) m.Label.y += 0.03f - lowest;
                }
            }
            return result;
        }

        /// <summary>Rozsuwa znaczniki bliżej niż <see cref="MinMarkerGap"/> (kieszenie w jednym miejscu, np. ładownice obok siebie).</summary>
        private static void Separate(List<SchematicMarker> markers)
        {
            for (int iter = 0; iter < 20; iter++)
            {
                bool moved = false;
                for (int i = 0; i < markers.Count; i++)
                    for (int j = i + 1; j < markers.Count; j++)
                    {
                        Vector2 d = markers[j].Point - markers[i].Point;
                        float dist = d.magnitude;
                        if (dist >= MinMarkerGap - 1e-4f) continue;
                        Vector2 dir = dist > 1e-4f ? d / dist : (j % 2 == 0 ? Vector2.right : Vector2.left);
                        Vector2 push = dir * (MinMarkerGap - dist) * 0.5f;
                        markers[i].Point -= push;
                        markers[j].Point += push;
                        moved = true;
                    }
                if (!moved) break;
            }
        }

        /// <summary>Plansza (wariant H): znacznik dłoni startuje na środku klatki.</summary>
        public static readonly Vector2 CursorStart = new Vector2(0f, 0.68f);
        /// <summary>Promień „dotyku” znacznika dłoni na planszy (część wysokości postaci).</summary>
        public const float CursorRadius = 0.035f;

        /// <summary>Znacznik dłoni po ruchu myszy (<paramref name="delta"/> w częściach wysokości planszy, y w górę), w granicach sylwetki.</summary>
        public static Vector2 MoveCursor(Vector2 cursor, Vector2 delta) =>
            new Vector2(Mathf.Clamp(cursor.x + delta.x, -0.5f, 0.5f), Mathf.Clamp(cursor.y + delta.y, 0f, 1f));

        /// <summary>
        /// Znacznik pod dłonią (−1: żaden): najbliższy w promieniu <paramref name="radius"/>; obecny zostaje do promienia × 1,4
        /// (drobny ruch myszy go nie gasi).
        /// </summary>
        public static int MarkerAt(IReadOnlyList<SchematicMarker> markers, Vector2 cursor, int current, float radius = CursorRadius)
        {
            if (markers == null) return -1;
            if (current >= 0 && current < markers.Count && Vector2.Distance(markers[current].Point, cursor) <= radius * 1.4f)
            {
                int other = MarkerAt(markers, cursor, -1, radius);
                if (other < 0 || other == current) return current;
                return Vector2.Distance(markers[other].Point, cursor) < Vector2.Distance(markers[current].Point, cursor) * 0.6f ? other : current;
            }
            int best = -1;
            float bestDist = radius;
            for (int i = 0; i < markers.Count; i++)
            {
                float d = Vector2.Distance(markers[i].Point, cursor);
                if (d <= bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        /// <summary>Sylwetka w pozie T (prostokąty w układzie schematu: x, y = lewy dolny róg, szerokość, wysokość) i głowa (środek, promień).</summary>
        public static readonly Rect[] Body =
        {
            new Rect(-0.13f, 0.50f, 0.26f, 0.32f),  // tułów
            new Rect(-0.47f, 0.765f, 0.34f, 0.05f), // lewe ramię
            new Rect(0.13f, 0.765f, 0.34f, 0.05f),  // prawe ramię
            new Rect(-0.12f, 0.02f, 0.10f, 0.50f),  // lewa noga
            new Rect(0.02f, 0.02f, 0.10f, 0.50f),   // prawa noga
            new Rect(-0.03f, 0.82f, 0.06f, 0.04f),  // szyja
        };
        public static readonly Vector3 Head = new Vector3(0f, 0.92f, 0.065f);
    }
}
