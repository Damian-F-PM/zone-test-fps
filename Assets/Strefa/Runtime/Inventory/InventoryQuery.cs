using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>Operacje na egzemplarzach z kieszeniami: wyliczanie kieszeni i montowanie ładownic.</summary>
    public static class InventoryQuery
    {
        /// <summary>Wszystkie kieszenie egzemplarza: własne oraz kieszenie zamontowanych ładownic.</summary>
        public static IEnumerable<Pocket> PocketsOf(ItemInstance item)
        {
            if (item == null) yield break;
            var container = item.GetState<ContainerState>();
            if (container != null)
                foreach (var p in container.Pockets) yield return p;
            var mounts = item.GetState<MountState>();
            if (mounts != null)
                foreach (var m in mounts.All)
                    foreach (var p in PocketsOf(m.Pouch)) yield return p;
        }

        /// <summary>
        /// Egzemplarz i wszystko, co niesie: zamontowane ładownice oraz zawartość kieszeni, rekurencyjnie
        /// (np. ładownica z magazynkami schowana w plecaku).
        /// </summary>
        public static IEnumerable<ItemInstance> CarriedItems(ItemInstance root)
        {
            if (root == null) yield break;
            yield return root;
            var mounts = root.GetState<MountState>();
            if (mounts != null)
                foreach (var m in mounts.All)
                    foreach (var i in CarriedItems(m.Pouch)) yield return i;
            var container = root.GetState<ContainerState>();
            if (container != null)
                foreach (var p in container.Pockets)
                    foreach (var item in p.Items)
                        foreach (var i in CarriedItems(item)) yield return i;
        }

        public static bool CanMount(ItemInstance gear, string slotId, ItemInstance pouch, out string reason)
        {
            reason = null;
            var address = MountAddress.Parse(slotId);
            if (address.Kind == MountKind.Molle)
            {
                if (pouch == null || !(pouch.Definition is PouchDefinition molleDef)) { reason = "to nie ładownica"; return false; }
                if (Molle.TryFind(gear, pouch, out _)) { reason = "ładownica już zamontowana"; return false; }
                return Molle.CanPlace(gear, molleDef, address.Point, address.Cell, out reason);
            }
            if (gear == null || !(gear.Definition is GearDefinition def)) { reason = "to nie oporządzenie"; return false; }
            var slot = def.FindSlot(slotId);
            if (slot == null) { reason = $"brak slotu {slotId}"; return false; }
            if (pouch == null || !(pouch.Definition is PouchDefinition pouchDef)) { reason = "to nie ładownica"; return false; }
            if (pouchDef.MountWidth > slot.Width) { reason = $"ładownica za szeroka ({pouchDef.MountWidth} > {slot.Width})"; return false; }
            if (!slot.Accepts.Matches(pouch.Tags)) { reason = "slot nie przyjmuje tej ładownicy"; return false; }
            var mounts = gear.GetState<MountState>();
            if (mounts == null) { reason = "brak stanu slotów"; return false; }
            if (mounts.InSlot(slotId) != null) { reason = "slot zajęty"; return false; }
            return true;
        }

        public static bool TryMount(ItemInstance gear, string slotId, ItemInstance pouch)
        {
            if (!CanMount(gear, slotId, pouch, out _)) return false;
            gear.GetState<MountState>().Set(slotId, pouch);
            return true;
        }

        /// <summary>Zdejmuje ładownicę ze slotu (razem z zawartością) i zwraca ją.</summary>
        public static ItemInstance Unmount(ItemInstance gear, string slotId)
        {
            var mounts = gear?.GetState<MountState>();
            var pouch = mounts?.InSlot(slotId);
            if (pouch != null) mounts.Set(slotId, null);
            return pouch;
        }

        /// <summary>
        /// Wkłada przedmiot do pierwszej kieszeni egzemplarza, która go przyjmie w całości. Punkty zewnętrzne (karabińczyki, troki)
        /// tylko z <paramref name="attachPoints"/>: zwykle chowanie ich nie zajmuje (<see cref="Attachments.TryAttach"/> jest osobno, na końcu).
        /// </summary>
        public static Pocket TryStore(ItemInstance container, ItemInstance item, bool attachPoints = false)
        {
            foreach (var p in PocketsOf(container))
                if ((attachPoints || !p.Spec.IsAttachPoint) && p.CanAdd(item) && p.TryAdd(item)) return p;
            return null;
        }
    }
}
