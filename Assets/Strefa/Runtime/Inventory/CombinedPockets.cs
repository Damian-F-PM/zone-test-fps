using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>
    /// Kilka kieszeni jako jedna połączona ładownica (bez MonoBehaviour): przedmioty wszystkich kieszeni po kolei (kieszeń po kieszeni,
    /// w kolejności zawartości), każdy z liczbą zajętych kratek, i wolne miejsce zsumowane. Używane przez pierścień linii 1 (klawisz V).
    /// </summary>
    public static class CombinedPockets
    {
        public readonly struct Slot
        {
            public readonly Pocket Pocket;
            public readonly ItemInstance Item;
            /// <summary>Kratki zajęte przez przedmiot (waga wycinka pierścienia).</summary>
            public readonly int Cells;
            public Slot(Pocket pocket, ItemInstance item, int cells) { Pocket = pocket; Item = item; Cells = cells; }
        }

        /// <summary>Przedmioty z kieszeni (każda kieszeń raz, puste pominięte).</summary>
        public static List<Slot> Items(IEnumerable<Pocket> pockets)
        {
            var result = new List<Slot>();
            foreach (var p in Distinct(pockets))
                foreach (var item in p.Items)
                    result.Add(new Slot(p, item, CellsOf(item)));
            return result;
        }

        /// <summary>Wolne kratki wszystkich kieszeni razem.</summary>
        public static int FreeCells(IEnumerable<Pocket> pockets)
        {
            int free = 0;
            foreach (var p in Distinct(pockets)) free += p.FreeCells;
            return free;
        }

        public static int CellsOf(ItemInstance item) => item == null ? 0 : System.Math.Max(1, item.Size.x * item.Size.y);

        private static IEnumerable<Pocket> Distinct(IEnumerable<Pocket> pockets)
        {
            if (pockets == null) yield break;
            var seen = new HashSet<Pocket>();
            foreach (var p in pockets)
                if (p != null && seen.Add(p)) yield return p;
        }
    }
}
