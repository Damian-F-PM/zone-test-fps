using System;
using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>
    /// Skrzynia na rzeczy zdjęte na stole MOLLE (logika bez MonoBehaviour). Ładownice są na razie pulą nieograniczoną:
    /// pusta ładownica wraca do puli i nie trafia tutaj. Ładownica z zawartością i odpięty przedmiot (lina, kubek)
    /// czekają w skrzyni razem z zawartością, aż gracz je wyjmie.
    /// </summary>
    public sealed class ItemDeposit
    {
        private readonly List<ItemInstance> _items = new List<ItemInstance>();

        public IReadOnlyList<ItemInstance> Items => _items;
        public int Count => _items.Count;

        /// <summary>Czy w kieszeniach egzemplarza (także zamontowanych ładownic) coś leży.</summary>
        public static bool HasContents(ItemInstance item)
        {
            foreach (var p in InventoryQuery.PocketsOf(item)) if (!p.IsEmpty) return true;
            return false;
        }

        /// <summary>Czy zdjęta rzecz idzie do skrzyni: pusta ładownica nie (wraca do puli), reszta tak.</summary>
        public static bool Keeps(ItemInstance item) =>
            item != null && !(item.Definition is PouchDefinition && !HasContents(item));

        /// <summary>Odkłada rzecz; false, gdy wraca do puli (pusta ładownica) albo już tu leży.</summary>
        public bool Add(ItemInstance item)
        {
            if (!Keeps(item) || _items.Contains(item)) return false;
            _items.Add(item);
            return true;
        }

        /// <summary>Odkłada wszystkie; zwraca, ile trafiło do skrzyni.</summary>
        public int AddAll(IEnumerable<ItemInstance> items)
        {
            int n = 0;
            if (items == null) return 0;
            foreach (var i in items) if (Add(i)) n++;
            return n;
        }

        public bool Remove(ItemInstance item) => _items.Remove(item);
        public bool Contains(ItemInstance item) => _items.Contains(item);

        /// <summary>Wszystkie przedmioty w kieszeniach odłożonej rzeczy (od wierzchu).</summary>
        public static List<ItemInstance> ContentsOf(ItemInstance item)
        {
            var list = new List<ItemInstance>();
            foreach (var p in InventoryQuery.PocketsOf(item))
            {
                var layer = p.ItemsByLayer();
                for (int i = layer.Count - 1; i >= 0; i--) list.Add(layer[i]);
            }
            return list;
        }

        /// <summary>
        /// Wyjmuje zawartość odłożonej rzeczy: każdy przedmiot oddaje <paramref name="give"/> (true = przyjęty, np. schowany w kieszeni).
        /// Nieprzyjęte zostają w środku. Opróżniona ładownica znika ze skrzyni (wraca do puli). Zwraca liczbę wyjętych.
        /// </summary>
        public int Unpack(ItemInstance item, Func<ItemInstance, bool> give)
        {
            if (item == null || give == null || !_items.Contains(item)) return 0;
            int moved = 0;
            foreach (var p in new List<Pocket>(InventoryQuery.PocketsOf(item)))
            {
                var layer = p.ItemsByLayer();
                for (int i = layer.Count - 1; i >= 0; i--) // od wierzchu
                {
                    var content = layer[i];
                    p.Remove(content);
                    if (give(content)) moved++;
                    else p.TryAdd(content);
                }
            }
            if (item.Definition is PouchDefinition && !HasContents(item)) _items.Remove(item);
            return moved;
        }

        /// <summary>Oddaje całą odłożoną rzecz (z zawartością) przez <paramref name="give"/>; znika ze skrzyni, gdy przyjęta.</summary>
        public bool Take(ItemInstance item, Func<ItemInstance, bool> give)
        {
            if (item == null || give == null || !_items.Contains(item)) return false;
            _items.Remove(item);
            if (give(item)) return true;
            _items.Add(item);
            return false;
        }
    }
}
