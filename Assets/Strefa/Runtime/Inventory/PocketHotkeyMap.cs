using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Stałe numery kieszeni (klawisze 1–9 i 0). Nowe kieszenie dostają wolne numery w kolejności:
    /// rzędami z góry na dół, w rzędzie od lewej do prawej (położenie w układzie gracza). Raz nadany numer zostaje,
    /// dopóki kieszeń jest założona, więc ta sama ładownica ma zawsze ten sam klawisz.
    /// </summary>
    public sealed class PocketHotkeyMap
    {
        public const int SlotCount = 10;
        private readonly Pocket[] _slots = new Pocket[SlotCount];

        public Pocket this[int index] => index >= 0 && index < SlotCount ? _slots[index] : null;

        /// <summary>Napis klawisza: indeks 0 → "1", ..., 8 → "9", 9 → "0".</summary>
        public static string Label(int index) => ((index + 1) % 10).ToString();

        public int IndexOf(Pocket pocket)
        {
            for (int i = 0; i < SlotCount; i++)
                if (_slots[i] == pocket) return i;
            return -1;
        }

        /// <param name="pockets">Kieszenie pod ręką z położeniem w układzie gracza (x w prawo, y w górę).</param>
        /// <param name="rowHeight">Wysokość „rzędu” w metrach przy sortowaniu.</param>
        public void Refresh(IList<(Pocket pocket, Vector3 position)> pockets, float rowHeight = 0.08f)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] == null) continue;
                bool present = false;
                foreach (var p in pockets) if (p.pocket == _slots[i]) { present = true; break; }
                if (!present) _slots[i] = null;
            }

            var fresh = new List<(Pocket pocket, Vector3 position)>();
            foreach (var p in pockets)
                if (p.pocket != null && IndexOf(p.pocket) < 0) fresh.Add(p);
            fresh.Sort((a, b) =>
            {
                int rowA = Mathf.RoundToInt(a.position.y / rowHeight), rowB = Mathf.RoundToInt(b.position.y / rowHeight);
                return rowA != rowB ? rowB.CompareTo(rowA) : a.position.x.CompareTo(b.position.x);
            });

            foreach (var p in fresh)
            {
                int free = System.Array.IndexOf(_slots, null);
                if (free < 0) break;
                _slots[free] = p.pocket;
            }
        }

        /// <summary>Krótki opis zawartości na ikonę: „pusta”, „Woda”, „STANAG 30/30”, „2× STANAG 30/30, 17/30”, „3 przedm.”.</summary>
        public static string Summary(Pocket pocket)
        {
            if (pocket == null || pocket.IsEmpty) return "pusta";
            ItemDefinition first = null;
            int count = 0, units = 0;
            bool mixed = false;
            foreach (var item in pocket.Items)
            {
                if (first == null) first = item.Definition;
                else if (item.Definition != first) mixed = true;
                count++;
                units += item.Count;
            }
            if (mixed) return $"{count} przedm.";
            string states = States(pocket);
            if (count == 1) return units > 1 ? $"{first.Label} ×{units}" : first.Label + states;
            return $"{count}× {first.Label}{states}";
        }

        /// <summary>Opisy stanów (np. naboje w magazynkach) po przecinku, ze spacją na początku; pusty, gdy brak.</summary>
        private static string States(Pocket pocket)
        {
            var parts = new List<string>();
            foreach (var item in pocket.Items)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var state in item.States)
                {
                    if (!state.ShowOnIcon) continue;
                    string d = state.Describe();
                    if (string.IsNullOrEmpty(d)) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(d);
                }
                if (sb.Length > 0) parts.Add(sb.ToString());
            }
            return parts.Count == 0 ? "" : " " + string.Join(", ", parts);
        }
    }
}
