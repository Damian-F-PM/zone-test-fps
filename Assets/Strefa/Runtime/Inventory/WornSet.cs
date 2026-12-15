using System.Collections.Generic;
using Strefa.Inventory.Layers;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Zestaw założonych elementów (czysty C#, bez Unity): kolizje strefa + warstwa, sumy właściwości per strefa
    /// i dla wszystkiego, co niesie gracz, oraz kieszenie dostępne bez zdejmowania.
    /// </summary>
    public sealed class WornSet
    {
        private readonly List<ItemInstance> _worn = new List<ItemInstance>();
        private readonly Dictionary<ItemInstance, float> _order = new Dictionary<ItemInstance, float>();
        private readonly HashSet<ItemInstance> _reordered = new HashSet<ItemInstance>();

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
            _order[item] = KeyForNew(WearableOf(item));
            _worn.Add(item);
            return true;
        }

        public bool Remove(ItemInstance item)
        {
            if (!_worn.Remove(item)) return false;
            _order.Remove(item);
            _reordered.Remove(item);
            return true;
        }

        // --- Kolejność ubierania (warstwy dynamiczne) ---

        /// <summary>
        /// Domyślne miejsce elementu w kolejności ubierania (mniejsze = bliżej ciała), jak rangi generatora ubrań
        /// (rdzen/kolejnosc.py): bielizna 0,5, ubranie 1,5, wierzchnie 3, pancerz 4, oporządzenie 4,5, okrycie wierzchnie 5.
        /// <see cref="WearableDefinition.LayerRank"/> &gt; 0 nadpisuje; inaczej najwyższa warstwa z pokrycia (ogrodniczki: wierzchnie).
        /// </summary>
        public static float RankOf(WearableDefinition def)
        {
            if (def == null) return 0f;
            if (def.LayerRank > 0f) return def.LayerRank;
            float rank = 0f;
            foreach (var c in def.Coverage) if (c != null) rank = Mathf.Max(rank, RankOf(c.Layer));
            return rank > 0f ? rank : RankOf(WearLayer.Clothing);
        }

        public static float RankOf(WearLayer layer) => layer switch
        {
            WearLayer.Underwear => 0.5f,
            WearLayer.Clothing => 1.5f,
            WearLayer.Outer => 3f,
            WearLayer.Armor => 4f,
            WearLayer.Gear => 4.5f,
            WearLayer.Back => 4.6f,    // pas biodrowy i podobne (plecak i tak zawsze ostatni)
            WearLayer.Overcoat => 5f,
            _ => 3f,
        };

        /// <summary>Plecak jest zawsze na ostatniej warstwie (Damian 15.12), niezależnie od przestawiania.</summary>
        public static bool AlwaysLast(WearableDefinition def) => def is BackpackDefinition;

        /// <summary>Założone elementy od ciała na zewnątrz: kolejność ubierania, plecak na końcu.</summary>
        public List<ItemInstance> Layered => LayerOrder.Sort(_worn, KeyOf, IsLast);

        /// <summary>Miejsce elementu w <see cref="Layered"/> (0 = najbliżej ciała); −1, gdy niezałożony.</summary>
        public int LayerIndexOf(ItemInstance item) => _worn.Contains(item) ? Layered.IndexOf(item) : -1;

        /// <summary>Gracz przestawił ten element (albo inny przestawił się przez niego) w kolejności ubierania.</summary>
        public bool IsReordered(ItemInstance item) => _reordered.Contains(item);

        /// <summary>
        /// Przesuwa element o <paramref name="step"/> miejsc w kolejności (−1 = bliżej ciała, np. kamizelka pod kurtkę;
        /// +1 = na zewnątrz). Plecak nie zmienia miejsca i nic nie wchodzi za niego. False, gdy nic się nie zmieniło.
        /// </summary>
        public bool MoveLayer(ItemInstance item, int step)
        {
            if (!_worn.Contains(item)) return false;
            var movable = LayerOrder.Move(Layered, item, step, IsLast, out int from, out int to);
            if (movable == null) return false;
            // Elementy, które zamieniły się miejscami, liczą zakrywanie kieszeni po kolejności, nie po warstwach.
            for (int i = Mathf.Min(from, to); i <= Mathf.Max(from, to); i++) _reordered.Add(movable[i]);
            for (int i = 0; i < movable.Count; i++) _order[movable[i]] = i + 1f;
            return true;
        }

        /// <summary>Jedno miejsce bliżej ciała; z samego spodu wraca na wierzch (pod plecak). Do jednego przycisku w lustrze.</summary>
        public bool CycleInward(ItemInstance item)
        {
            if (MoveLayer(item, -1)) return true;
            return MoveLayer(item, _worn.Count);
        }

        private static bool IsLast(ItemInstance item) => AlwaysLast(WearableOf(item));

        private float KeyOf(ItemInstance item) => _order.TryGetValue(item, out float k) ? k : RankOf(WearableOf(item));

        /// <summary>Klucz nowego elementu: za ostatnim założonym o randze nie wyższej, przed resztą (koszula pod kurtkę).</summary>
        private float KeyForNew(WearableDefinition def)
        {
            var worn = new List<(float, float, bool)>();
            foreach (var w in _worn) worn.Add((KeyOf(w), RankOf(WearableOf(w)), IsLast(w)));
            return LayerOrder.KeyForNew(worn, RankOf(def));
        }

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

        /// <summary>
        /// Kieszenie założonych elementów. Domyślnie tylko te pod ręką: bez wymagających zdjęcia (plecak)
        /// i bez zakrytych przez element na wyższej warstwie w tej samej strefie (np. kieszeń koszuli pod kamizelką).
        /// </summary>
        public IEnumerable<(ItemInstance owner, Pocket pocket)> Pockets(bool includeRemovalRequired = false, bool includeCovered = false)
        {
            foreach (var worn in _worn)
            {
                var def = WearableOf(worn);
                var container = worn.GetState<ContainerState>();
                if (container != null)
                    foreach (var p in container.Pockets)
                        if (Accessible(worn, def, p, p.Spec.Zone, includeRemovalRequired, includeCovered)) yield return (worn, p);

                // Ładownice (sloty i MOLLE). Na plecaku dostępne jak jego komory: dopiero po zdjęciu.
                bool onBackpack = def is BackpackDefinition;
                foreach (var m in Molle.Placements(worn))
                    foreach (var p in InventoryQuery.PocketsOf(m.Pouch))
                    {
                        if (onBackpack && !includeRemovalRequired) continue;
                        if (Accessible(worn, def, p, m.Zone, includeRemovalRequired, includeCovered)) yield return (worn, p);
                    }
            }
        }

        /// <summary>
        /// Kieszeń w strefie jest zakryta, gdy inny założony element zajmuje tę strefę na wyższej warstwie niż właściciel.
        /// Po przestawieniu w kolejności ubierania (<see cref="MoveLayer"/>) liczy się kolejność: kamizelka wsunięta pod
        /// zapiętą kurtkę ma zakryte ładownice (okrycie wierzchnie, np. rozpięta kurtka, dalej tylko zasłania).
        /// </summary>
        public bool IsCovered(ItemInstance owner, BodyZone zone)
        {
            var def = WearableOf(owner);
            if (def == null) return false;
            if (_reordered.Count > 0)
            {
                var layered = Layered;
                int own = layered.IndexOf(owner);
                foreach (var other in _worn)
                {
                    if (other == owner) continue;
                    if (!_reordered.Contains(owner) && !_reordered.Contains(other)) continue; // te pary liczy reguła warstw niżej
                    if (layered.IndexOf(other) <= own) continue;
                    foreach (var c in WearableOf(other).Coverage)
                        if (c.Zone == zone && c.Layer != WearLayer.Back && c.Layer != WearLayer.Overcoat) return true;
                }
            }
            int ownerLayer = -1;
            foreach (var c in def.Coverage)
                if (c.Zone == zone) ownerLayer = Mathf.Max(ownerLayer, (int)c.Layer);
            if (ownerLayer < 0)
                foreach (var c in def.Coverage) ownerLayer = Mathf.Max(ownerLayer, (int)c.Layer);
            foreach (var other in _worn)
            {
                if (other == owner || _reordered.Contains(owner) || _reordered.Contains(other)) continue;
                foreach (var c in WearableOf(other).Coverage)
                    if (c.Zone == zone && (int)c.Layer > ownerLayer && c.Layer != WearLayer.Back && c.Layer != WearLayer.Overcoat) return true;
            }
            return false;
        }

        /// <summary>Krok obrotu pierścienia w kieszeni zasłoniętej okryciem wierzchnim jest tyle razy dłuższy.</summary>
        public const float VeiledStepFactor = 3f;

        /// <summary>Okrycie wierzchnie (inne niż właściciel), które zasłania punkt (strefa + położenie przy kości strefy); null, gdy żadne.</summary>
        public ItemInstance VeiledBy(ItemInstance owner, BodyZone zone, Vector3 offset)
        {
            foreach (var other in _worn)
                if (other != owner && other.Definition is ClothingDefinition c && c.IsOvercoat && c.Veils(zone, offset)) return other;
            return null;
        }

        /// <summary>Okrycie wierzchnie, które zasłania kieszeń (wszytą albo ładownicę) założonego elementu; null, gdy odsłonięta albo niezałożona.</summary>
        public ItemInstance VeiledBy(Pocket pocket)
        {
            if (pocket == null) return null;
            foreach (var worn in _worn)
            {
                var container = worn.GetState<ContainerState>();
                if (container != null)
                    foreach (var p in container.Pockets)
                        if (p == pocket) return VeiledBy(worn, p.Spec.Zone, p.Spec.LocalOffset);
                foreach (var m in Molle.Placements(worn))
                    foreach (var p in InventoryQuery.PocketsOf(m.Pouch))
                        if (p == pocket) return VeiledBy(worn, m.Zone, m.Center);
            }
            return null;
        }

        public bool IsVeiled(Pocket pocket) => VeiledBy(pocket) != null;

        /// <summary>Właściciel i strefa ciała kieszeni (wszytej albo ładownicy) założonego elementu; false, gdy nie jest założona.</summary>
        public bool TryLocate(Pocket pocket, out ItemInstance owner, out BodyZone zone)
        {
            owner = null; zone = BodyZone.Chest;
            if (pocket == null) return false;
            foreach (var worn in _worn)
            {
                var container = worn.GetState<ContainerState>();
                if (container != null)
                    foreach (var p in container.Pockets)
                        if (p == pocket) { owner = worn; zone = p.Spec.Zone; return true; }
                foreach (var m in Molle.Placements(worn))
                    foreach (var p in InventoryQuery.PocketsOf(m.Pouch))
                        if (p == pocket) { owner = worn; zone = m.Zone; return true; }
            }
            return false;
        }

        private bool Accessible(ItemInstance owner, WearableDefinition def, Pocket p, BodyZone zone, bool includeRemovalRequired, bool includeCovered)
        {
            if (!includeRemovalRequired && p.Spec.Access == PocketAccess.RequiresRemoval) return false;
            if (!includeCovered && IsCovered(owner, zone)) return false;
            return true;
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
