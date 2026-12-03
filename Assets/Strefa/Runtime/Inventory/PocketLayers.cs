using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Strona, z której otwiera się komorę: góra/klapa, dolny zamek, boczny zamek, panel przedni.</summary>
    public enum EntrySide { Top, Bottom, Side, Front }

    /// <summary>
    /// Wejście do komory (dane plecaka). Kilka wejść = kilka kropek na plecaku; każde pokazuje zawartość od swojej strony.
    /// <see cref="Sign"/>: która ściana dla wejścia bocznego (+1 prawa, −1 lewa, w układzie plecaka).
    /// </summary>
    [Serializable]
    public sealed class PocketEntry
    {
        public string Id = "top";
        public string DisplayName = "z góry";
        public EntrySide Side = EntrySide.Top;
        public int Sign = 1;

        public PocketEntry() { }
        public PocketEntry(string id, string displayName, EntrySide side, int sign = 1) { Id = id; DisplayName = displayName; Side = side; Sign = sign >= 0 ? 1 : -1; }
    }

    /// <summary>
    /// Warstwy w komorze (bez MonoBehaviour): przedmioty leżą w kolejności wkładania, ostatnio włożony na wierzchu.
    /// Pierścień otwarty z góry pokazuje je od wierzchu w dół, z dołu od spodu w górę, z boku i z przodu od środka na zmianę
    /// w górę i w dół. Dostęp z innej strony skraca szukanie rzeczy leżących blisko tego wejścia – bez dodatkowych statystyk.
    /// </summary>
    public static class PocketLayers
    {
        /// <summary>Wejścia komory: z danych, a bez nich jedno domyślne (z góry).</summary>
        public static IReadOnlyList<PocketEntry> EntriesOf(PocketSpec spec)
        {
            if (spec != null && spec.Entries != null && spec.Entries.Count > 0) return spec.Entries;
            return Default;
        }

        private static readonly PocketEntry[] Default = { new PocketEntry("top", "z góry", EntrySide.Top) };

        /// <summary>Kolejność na pierścieniu dla wejścia (pierwsza pozycja = najbliżej wejścia).</summary>
        public static List<ItemInstance> Order(Pocket pocket, EntrySide side)
        {
            var bottomUp = pocket != null ? pocket.ItemsByLayer() : new List<ItemInstance>();
            return Order(bottomUp, side);
        }

        /// <summary>Kolejność dla listy od spodu do wierzchu.</summary>
        public static List<T> Order<T>(IReadOnlyList<T> bottomUp, EntrySide side)
        {
            var result = new List<T>();
            int n = bottomUp.Count;
            switch (side)
            {
                case EntrySide.Top:
                    for (int i = n - 1; i >= 0; i--) result.Add(bottomUp[i]);
                    break;
                case EntrySide.Bottom:
                    for (int i = 0; i < n; i++) result.Add(bottomUp[i]);
                    break;
                default:
                    // Od środka: środkowa warstwa, potem na zmianę wyżej i niżej.
                    int mid = (n - 1) / 2;
                    for (int k = 0; result.Count < n; k++)
                    {
                        int up = mid + k, down = mid - k;
                        if (k == 0) { result.Add(bottomUp[mid]); continue; }
                        if (up < n) result.Add(bottomUp[up]);
                        if (down >= 0 && result.Count < n) result.Add(bottomUp[down]);
                    }
                    break;
            }
            return result;
        }

        /// <summary>Opis wejścia dla gracza, np. „Komora główna – z dołu”.</summary>
        public static string Title(PocketSpec spec, PocketEntry entry) =>
            spec == null ? "" : EntriesOf(spec).Count > 1 && entry != null ? $"{spec.DisplayName} – {entry.DisplayName}" : spec.DisplayName;
    }
}
