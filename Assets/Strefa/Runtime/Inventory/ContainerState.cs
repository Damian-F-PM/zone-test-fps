using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Kieszenie egzemplarza (ubranie, oporządzenie, ładownica, plecak). Tworzone z PocketSpec definicji.</summary>
    [Serializable]
    public sealed class ContainerState : ItemState
    {
        [SerializeField] private List<Pocket> pockets = new List<Pocket>();

        public ContainerState() { }
        public ContainerState(IEnumerable<PocketSpec> specs)
        {
            foreach (var s in specs) if (s != null) pockets.Add(new Pocket(s));
        }

        public IReadOnlyList<Pocket> Pockets => pockets;

        public Pocket Find(string pocketId)
        {
            foreach (var p in pockets)
                if (p.Spec.Id == pocketId) return p;
            return null;
        }

        public override string Describe()
        {
            int n = 0;
            foreach (var p in pockets) n += p.ItemCount;
            return $"{pockets.Count} kiesz., {n} przedm.";
        }
    }

    /// <summary>Ładownice zamontowane w slotach oporządzenia (id slotu → egzemplarz ładownicy).</summary>
    [Serializable]
    public sealed class MountState : ItemState
    {
        [Serializable]
        public sealed class Mounted
        {
            public string SlotId;
            [SerializeReference] public ItemInstance Pouch;
        }

        [SerializeField] private List<Mounted> mounted = new List<Mounted>();

        public IReadOnlyList<Mounted> All => mounted;

        public ItemInstance InSlot(string slotId)
        {
            foreach (var m in mounted)
                if (m.SlotId == slotId) return m.Pouch;
            return null;
        }

        internal void Set(string slotId, ItemInstance pouch)
        {
            mounted.RemoveAll(m => m.SlotId == slotId);
            if (pouch != null) mounted.Add(new Mounted { SlotId = slotId, Pouch = pouch });
        }

        public override string Describe() => $"{mounted.Count} ładownic";
    }
}
