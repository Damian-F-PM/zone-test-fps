using System;
using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>Zestaw ze skrzyni ze sprzętem w zbrojowni testowej: element (oporządzenie albo plecak) z ładownicami i zawartością.</summary>
    [Serializable]
    public sealed class ArmoryKit
    {
        public string Name = "Zestaw";
        public LoadoutDefinition.Entry Entry = new LoadoutDefinition.Entry();
    }

    /// <summary>
    /// Logika zbrojowni testowej (bez MonoBehaviour poza <see cref="Equipment"/>): zakładanie z oddaniem kolidujących elementów,
    /// zestawy oporządzenia i plecaków, chowanie przedmiotów po kolei: linia 1 (ubranie), 2 (oporządzenie), 3 (plecak).
    /// </summary>
    public static class Armory
    {
        /// <summary>Zakłada element; kolidujące zdejmuje i dopisuje do <paramref name="removed"/> (wracają do szafy/skrzyni).</summary>
        public static bool Wear(Equipment equipment, ItemInstance item, List<ItemInstance> removed)
        {
            if (equipment == null || item == null) return false;
            if (equipment.TryWear(item)) return true;
            equipment.CanWear(item, out var conflicts);
            foreach (var c in conflicts)
                if (equipment.TakeOff(c)) removed?.Add(c);
            return equipment.TryWear(item);
        }

        /// <summary>Zdejmuje wszystkie założone elementy danej linii (np. całe oporządzenie albo plecak) i dopisuje je do <paramref name="removed"/>.</summary>
        public static int TakeOffLine(Equipment equipment, InventoryLine line, List<ItemInstance> removed)
        {
            int n = 0;
            foreach (var item in new List<ItemInstance>(equipment.Items))
                if (InventoryLines.LineOf(WornSet.WearableOf(item)) == line && equipment.TakeOff(item)) { removed?.Add(item); n++; }
            return n;
        }

        /// <summary>Nowy egzemplarz zestawu (ładownice i zawartość z definicji).</summary>
        public static ItemInstance CreateKit(ArmoryKit kit) => kit != null ? LoadoutDefinition.CreateItem(kit.Entry, kit.Name) : null;

        /// <summary>
        /// Chowa przedmiot do pierwszej pasującej kieszeni: najpierw ubranie (linia 1), potem oporządzenie (2), plecak (3),
        /// a gdy nigdzie się nie mieści: wolny karabińczyk albo troki (oporządzenie, potem plecak). Null, gdy nic nie pasuje.
        /// </summary>
        public static Pocket StoreOnBody(Equipment equipment, ItemInstance item)
        {
            if (equipment == null || item == null) return null;
            foreach (var line in new[] { InventoryLine.Clothing, InventoryLine.Combat, InventoryLine.Backpack })
                foreach (var worn in equipment.Items)
                {
                    if (InventoryLines.LineOf(WornSet.WearableOf(worn)) != line) continue;
                    var pocket = InventoryQuery.TryStore(worn, item);
                    if (pocket != null) return pocket;
                }
            return AttachOnBody(equipment, item);
        }

        /// <summary>Przypina przedmiot do wolnego karabińczyka albo troków: najpierw oporządzenie (linia 2), potem plecak (3).</summary>
        public static Pocket AttachOnBody(Equipment equipment, ItemInstance item)
        {
            if (equipment == null || item == null) return null;
            foreach (var line in new[] { InventoryLine.Combat, InventoryLine.Clothing, InventoryLine.Backpack })
            {
                var owners = new List<ItemInstance>();
                foreach (var worn in equipment.Items)
                    if (InventoryLines.LineOf(WornSet.WearableOf(worn)) == line) owners.Add(worn);
                var point = Attachments.TryAttach(owners, item);
                if (point != null) return point;
            }
            return null;
        }
    }
}
