using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>
    /// Zestaw założonych elementów (czysty C#, bez Unity): kolizje strefa + warstwa, sumy właściwości per strefa
    /// i dla wszystkiego, co niesie gracz, oraz kieszenie dostępne bez zdejmowania.
    /// </summary>
    public sealed class WornSet
    {
        private readonly List<ItemInstance> _worn = new List<ItemInstance>();

        public IReadOnlyList<ItemInstance> Items => _worn;

        public static WearableDefinition WearableOf(ItemInstance item) => item?.Definition as WearableDefinition;

        /// <summary>Założone elementy, które zajmują którąś z par (strefa, warstwa) nowego elementu.</summary>
        public List<ItemInstance> Conflicts(ItemInstance item)
        {
            var result = new List<ItemInstance>();
            var def = WearableOf(item);
            if (def == null) return result;
            foreach (var worn in _worn)
            {
                if (worn == item) continue;
                if (Overlaps(def, WearableOf(worn)) && !result.Contains(worn)) result.Add(worn);
            }
            return result;
        }

        public bool CanWear(ItemInstance item) =>
            WearableOf(item) != null && !_worn.Contains(item) && Conflicts(item).Count == 0;

        public bool TryWear(ItemInstance item)
        {
            if (!CanWear(item)) return false;
            _worn.Add(item);
            return true;
        }

        public bool Remove(ItemInstance item) => _worn.Remove(item);

        public ItemInstance WornOn(BodyZone zone, WearLayer layer)
        {
            foreach (var worn in _worn)
                foreach (var c in WearableOf(worn).Coverage)
                    if (c.Zone == zone && c.Layer == layer) return worn;
            return null;
        }

        /// <summary>Właściwości strefy ze wszystkich warstw (np. izolacja nóg = spodnie + bielizna).</summary>
        public PropertyTotals ZoneTotals(BodyZone zone)
        {
            var totals = new PropertyTotals();
            foreach (var worn in _worn)
                foreach (var c in WearableOf(worn).Coverage)
                    if (c.Zone == zone) totals.Add(c.Properties);
            return totals;
        }

        /// <summary>Właściwości globalne wszystkiego, co niesie gracz (założone, ładownice, zawartość kieszeni), razy liczność stosów.</summary>
        public PropertyTotals CarriedTotals()
        {
            var totals = new PropertyTotals();
            foreach (var worn in _worn)
                foreach (var item in InventoryQuery.CarriedItems(worn))
                    totals.Add(item.Definition.Properties, item.Count);
            return totals;
        }

        /// <summary>Kieszenie założonych elementów; bez <paramref name="includeRemovalRequired"/> pomija te, które wymagają zdjęcia (plecak).</summary>
        public IEnumerable<(ItemInstance owner, Pocket pocket)> Pockets(bool includeRemovalRequired = false)
        {
            foreach (var worn in _worn)
                foreach (var p in InventoryQuery.PocketsOf(worn))
                    if (includeRemovalRequired || p.Spec.Access != PocketAccess.RequiresRemoval)
                        yield return (worn, p);
        }

        private static bool Overlaps(WearableDefinition a, WearableDefinition b)
        {
            if (a == null || b == null) return false;
            foreach (var ca in a.Coverage)
                foreach (var cb in b.Coverage)
                    if (ca.Zone == cb.Zone && ca.Layer == cb.Layer) return true;
            return false;
        }
    }
}
