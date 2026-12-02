using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Zestaw startowy: elementy do założenia, ładownice w slotach i przedmioty rozłożone po kieszeniach.</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Zestaw startowy", fileName = "Loadout")]
    public sealed class LoadoutDefinition : ScriptableObject
    {
        [Serializable]
        public sealed class Mount
        {
            public string SlotId;
            public PouchDefinition Pouch;
        }

        [Serializable]
        public sealed class Entry
        {
            public WearableDefinition Wearable;
            public List<Mount> Mounts = new List<Mount>();
            [Tooltip("Przedmioty wkładane do pierwszej pasującej kieszeni tego elementu (stosy pełne).")]
            public List<ItemDefinition> Contents = new List<ItemDefinition>();
        }

        public List<Entry> Entries = new List<Entry>();

        /// <summary>Nowe egzemplarze elementów z ładownicami i zawartością. Co się nie zmieści, jest pomijane (z ostrzeżeniem).</summary>
        public List<ItemInstance> CreateItems()
        {
            var result = new List<ItemInstance>();
            foreach (var e in Entries)
            {
                var item = CreateItem(e, name, this);
                if (item != null) result.Add(item);
            }
            return result;
        }

        /// <summary>Nowy egzemplarz jednego elementu z ładownicami i zawartością (też dla zbrojowni testowej). Co się nie zmieści, jest pomijane.</summary>
        public static ItemInstance CreateItem(Entry e, string source = "zestaw", UnityEngine.Object context = null)
        {
            if (e?.Wearable == null) return null;
            var item = e.Wearable.CreateItem();
            foreach (var m in e.Mounts)
                if (m?.Pouch != null && !InventoryQuery.TryMount(item, m.SlotId, m.Pouch.CreateItem()))
                    Debug.LogWarning($"[Strefa] {source}: nie zamontowano {m.Pouch.DisplayName} w slocie {m.SlotId} ({e.Wearable.DisplayName})", context);
            foreach (var d in e.Contents)
                if (d != null && InventoryQuery.TryStore(item, d.CreateItem(d.MaxStack)) == null)
                    Debug.LogWarning($"[Strefa] {source}: {d.DisplayName} nie mieści się w {e.Wearable.DisplayName}", context);
            return item;
        }
    }
}
