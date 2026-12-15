using System;
using System.Collections.Generic;

namespace Strefa.Inventory.Layers
{
    /// <summary>
    /// Kolejność ubierania (czysty C#, jak rdzen/kolejnosc.py generatora): każda rzecz ma klucz (mniejszy = bliżej ciała).
    /// Nowa rzecz wchodzi za ostatnią o randze nie wyższej niż jej, przed resztą, więc zwykłe ubieranie układa się samo
    /// (koszula pod kurtkę, nawet założona po niej). Rzeczy „zawsze ostatnie” (plecak) są na końcu i nie biorą udziału
    /// w przestawianiu. Po przestawieniu klucze to kolejne liczby 1, 2, …
    /// </summary>
    public static class LayerOrder
    {
        /// <summary>Klucz nowej rzeczy o randze <paramref name="rank"/> wśród założonych (klucz, ranga, zawsze ostatnia).</summary>
        public static float KeyForNew(IEnumerable<(float Key, float Rank, bool Last)> worn, float rank)
        {
            bool any = false;
            float lowMax = float.NegativeInfinity, highMin = float.PositiveInfinity;
            var list = new List<(float Key, float Rank, bool Last)>(worn);
            foreach (var w in list)
            {
                if (w.Last) continue;
                any = true;
                if (w.Rank <= rank) lowMax = Math.Max(lowMax, w.Key);
            }
            if (!any) return 1f;
            foreach (var w in list)
                if (!w.Last && w.Rank > rank && w.Key > lowMax) highMin = Math.Min(highMin, w.Key);
            if (float.IsNegativeInfinity(lowMax))
            {
                float min = float.PositiveInfinity;
                foreach (var w in list) if (!w.Last) min = Math.Min(min, w.Key);
                return min - 1f;
            }
            return float.IsPositiveInfinity(highMin) ? lowMax + 1f : (lowMax + highMin) * 0.5f;
        }

        /// <summary>Od ciała na zewnątrz: „zawsze ostatnie” na końcu, potem po kluczu; przy równych kluczach kolejność wejścia.</summary>
        public static List<T> Sort<T>(IReadOnlyList<T> items, Func<T, float> key, Func<T, bool> last)
        {
            var index = new List<(T Item, int Index)>();
            for (int i = 0; i < items.Count; i++) index.Add((items[i], i));
            index.Sort((a, b) =>
            {
                int la = last(a.Item) ? 1 : 0, lb = last(b.Item) ? 1 : 0;
                if (la != lb) return la.CompareTo(lb);
                int c = key(a.Item).CompareTo(key(b.Item));
                return c != 0 ? c : a.Index.CompareTo(b.Index);
            });
            var result = new List<T>(index.Count);
            foreach (var e in index) result.Add(e.Item);
            return result;
        }

        /// <summary>
        /// Kolejność po przesunięciu rzeczy o <paramref name="step"/> miejsc wśród ruchomych (−1 = bliżej ciała). Null, gdy
        /// nic się nie zmienia (rzecz zawsze ostatnia, nieobecna, już na brzegu). <paramref name="from"/>..<paramref name="to"/>:
        /// zakres miejsc, które się zmieniły (w liście ruchomych).
        /// </summary>
        public static List<T> Move<T>(IReadOnlyList<T> layered, T item, int step, Func<T, bool> last, out int from, out int to)
        {
            from = to = -1;
            if (step == 0 || last(item)) return null;
            var movable = new List<T>();
            foreach (var i in layered) if (!last(i)) movable.Add(i);
            from = movable.IndexOf(item);
            if (from < 0) return null;
            to = Math.Max(0, Math.Min(movable.Count - 1, from + step));
            if (to == from) return null;
            movable.RemoveAt(from);
            movable.Insert(to, item);
            return movable;
        }
    }
}
