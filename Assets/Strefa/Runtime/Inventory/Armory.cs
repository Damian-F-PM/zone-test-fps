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
        /// Chowa przedmiot na ciele, plecak na końcu: kieszenie ubrania (linia 1) i oporządzenia (2), potem wolny karabińczyk
        /// albo troki (oporządzenie, ubranie), a dopiero gdy na ciele nie ma miejsca: kieszenie plecaka (3), potem jego troki.
        /// Null, gdy nic nie pasuje.
        /// </summary>
        public static Pocket StoreOnBody(Equipment equipment, ItemInstance item) => StoreOnBody(equipment, item, out _);

        /// <inheritdoc cref="StoreOnBody(Equipment, ItemInstance)"/>
        /// <param name="line">Linia, do której trafił przedmiot (do komunikatu: plecak jest poza zasięgiem bez zdjęcia).</param>
        public static Pocket StoreOnBody(Equipment equipment, ItemInstance item, out InventoryLine line)
        {
            line = InventoryLine.Clothing;
            if (equipment == null || item == null) return null;
            foreach (var l in new[] { InventoryLine.Clothing, InventoryLine.Combat })
            {
                var pocket = StoreInLine(equipment, item, l);
                if (pocket != null) { line = l; return pocket; }
            }
            foreach (var l in new[] { InventoryLine.Combat, InventoryLine.Clothing })
            {
                var point = AttachInLine(equipment, item, l);
                if (point != null) { line = l; return point; }
            }
            line = InventoryLine.Backpack;
            return StoreInLine(equipment, item, InventoryLine.Backpack) ?? AttachInLine(equipment, item, InventoryLine.Backpack);
        }

        /// <summary>Gdzie trafił przedmiot, do komunikatu: kieszeń, a w plecaku „plecak: komora…”.</summary>
        public static string Describe(Pocket pocket, InventoryLine line) =>
            pocket == null ? "" : line == InventoryLine.Backpack ? $"plecak: {pocket.Spec.DisplayName}" : pocket.Spec.DisplayName;

        private static Pocket StoreInLine(Equipment equipment, ItemInstance item, InventoryLine line)
        {
            foreach (var worn in equipment.Items)
            {
                if (InventoryLines.LineOf(WornSet.WearableOf(worn)) != line) continue;
                var pocket = InventoryQuery.TryStore(worn, item);
                if (pocket != null) return pocket;
            }
            return null;
        }

        private static Pocket AttachInLine(Equipment equipment, ItemInstance item, InventoryLine line)
        {
            var owners = new List<ItemInstance>();
            foreach (var worn in equipment.Items)
                if (InventoryLines.LineOf(WornSet.WearableOf(worn)) == line) owners.Add(worn);
            return Attachments.TryAttach(owners, item);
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
