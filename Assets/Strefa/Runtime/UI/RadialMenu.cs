using System.Collections.Generic;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Pozycja menu kołowego: napis (pokazywany dopiero po podświetleniu), ikona i czy da się ją wybrać (puste miejsce w kieszeni nie).</summary>
    public readonly struct RadialEntry
    {
        public readonly string Label;
        public readonly RadialIcon Icon;
        public readonly bool Enabled;
        public RadialEntry(string label, RadialIcon icon, bool enabled = true) { Label = label; Icon = icon; Enabled = enabled; }
        public static RadialEntry Empty(string label = "wolne miejsce") => new RadialEntry(label, RadialIcon.Empty, false);
    }

    /// <summary>
    /// Menu kołowe bez MonoBehaviour: N pozycji w równych odstępach na okręgu, pozycja 0 na górze, dalej zgodnie z ruchem wskazówek.
    /// Wybór kierunkiem skumulowanego ruchu myszy: wskaźnik ma martwą strefę (nic nie wybrane) i ograniczoną długość,
    /// więc zmiana wyboru to krótki ruch w nową stronę. Nieaktywnych pozycji (puste miejsca) nie da się zatwierdzić.
    /// Używane przez kieszenie, plecak i zbrojownię; później także lustro przy szafie.
    /// </summary>
    public sealed class RadialMenu
    {
        /// <summary>Promień martwej strefy wskaźnika (piksele ruchu myszy).</summary>
        public float DeadZone = 25f;
        /// <summary>Największa długość wskaźnika (piksele ruchu myszy): dalej wskaźnik się nie wydłuża.</summary>
        public float MaxLength = 90f;

        private readonly List<RadialEntry> _entries = new List<RadialEntry>();
        public IReadOnlyList<RadialEntry> Entries => _entries;
        public int Count => _entries.Count;
        /// <summary>Wskaźnik w układzie ekranu „y w górę” (ruch myszy w górę = +y).</summary>
        public Vector2 Pointer { get; private set; }

        public RadialMenu() { }
        public RadialMenu(IEnumerable<RadialEntry> entries) => SetEntries(entries);

        public void SetEntries(IEnumerable<RadialEntry> entries)
        {
            _entries.Clear();
            if (entries != null) _entries.AddRange(entries);
            Pointer = Vector2.zero;
        }

        public void Reset() => Pointer = Vector2.zero;

        /// <summary>Dodaje ruch myszy (x w prawo, y w górę), przycina do <see cref="MaxLength"/>.</summary>
        public void Move(Vector2 delta) => Pointer = Vector2.ClampMagnitude(Pointer + delta, MaxLength);

        /// <summary>Kąt pozycji (stopnie od góry, zgodnie z ruchem wskazówek).</summary>
        public static float AngleOf(int index, int count) => count <= 0 ? 0f : 360f * index / count;

        /// <summary>Kierunek pozycji (y w górę) dla rysowania: (sin, cos) kąta od góry.</summary>
        public static Vector2 DirectionOf(int index, int count)
        {
            float rad = AngleOf(index, count) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        }

        /// <summary>Pozycja wskazana kierunkiem: najbliższa kątowo; -1 w martwej strefie albo bez pozycji. Jedna pozycja: każdy kierunek poza martwą strefą.</summary>
        public static int IndexAt(Vector2 pointer, int count, float deadZone)
        {
            if (count <= 0 || pointer.magnitude < deadZone) return -1;
            float angle = Mathf.Atan2(pointer.x, pointer.y) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            float step = 360f / count;
            return Mathf.RoundToInt(angle / step) % count;
        }

        /// <summary>Podświetlona pozycja (także nieaktywna) albo -1.</summary>
        public int Highlighted => IndexAt(Pointer, Count, DeadZone);

        /// <summary>Czy podświetloną pozycję da się zatwierdzić.</summary>
        public bool CanConfirm => Highlighted >= 0 && _entries[Highlighted].Enabled;

        /// <summary>Indeks do zatwierdzenia albo -1 (martwa strefa, puste miejsce).</summary>
        public int Confirm() => CanConfirm ? Highlighted : -1;
    }
}
