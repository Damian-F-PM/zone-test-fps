using System;
using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Devices
{
    /// <summary>
    /// Części zamontowane w slotach tego egzemplarza. Część nosi swoje dzieci ze sobą:
    /// zdjęte łoże zabiera zamontowany na nim chwyt (jak w Tarkovie).
    /// </summary>
    [Serializable]
    public sealed class PartSlotsState : ItemState
    {
        [Serializable]
        public sealed class Mounted
        {
            public string SlotId;
            [SerializeReference] public ItemInstance Part;
            [Tooltip("Ząbek na szynie (slot z RailLength > 0), 0 = początek szyny.")]
            public int Notch;
            [Tooltip("Położenie na odcinku montażowym (slot z Zone): wzdłuż, godzina, mocowanie.")]
            public RailPlacement Placement;
        }

        [SerializeField] private List<Mounted> mounted = new List<Mounted>();

        public IReadOnlyList<Mounted> All => mounted;

        public ItemInstance InSlot(string slotId)
        {
            foreach (var m in mounted)
                if (m.SlotId == slotId) return m.Part;
            return null;
        }

        public int NotchOf(string slotId)
        {
            foreach (var m in mounted)
                if (m.SlotId == slotId) return m.Notch;
            return 0;
        }

        public RailPlacement PlacementOf(string slotId)
        {
            foreach (var m in mounted)
                if (m.SlotId == slotId) return m.Placement;
            return default;
        }

        internal bool SetPlacement(string slotId, RailPlacement placement)
        {
            foreach (var m in mounted)
                if (m.SlotId == slotId) { m.Placement = placement; return true; }
            return false;
        }

        internal void Set(string slotId, ItemInstance part, int notch = 0)
        {
            mounted.RemoveAll(m => m.SlotId == slotId);
            if (part != null) mounted.Add(new Mounted { SlotId = slotId, Part = part, Notch = notch });
        }

        internal bool SetNotch(string slotId, int notch)
        {
            foreach (var m in mounted)
                if (m.SlotId == slotId) { m.Notch = notch; return true; }
            return false;
        }
    }

    /// <summary>
    /// Brud i zużycie podzespołu (wzór: STALKER GAMMA). Każde użycie (strzał, godzina pracy detektora) brudzi część,
    /// a zużywa ją wolniej, tym szybciej, im jest brudniejsza. Czyszczenie zdejmuje brud; zużycie usuwa tylko naprawa albo wymiana.
    /// </summary>
    [Serializable]
    public sealed class ConditionComponent : ItemComponent
    {
        [Tooltip("Przyrost brudu na jedno użycie (0..1).")]
        [Min(0f)] public float DirtPerUse = 0.003f;
        [Tooltip("Przyrost zużycia na jedno użycie przy czystej części (0..1).")]
        [Min(0f)] public float WearPerUse = 0.0003f;
        [Tooltip("O ile szybciej zużywa się całkiem brudna część (1 = dwa razy szybciej).")]
        [Min(0f)] public float DirtWearBoost = 2f;

        public override ItemState CreateState() => new PartConditionState();
    }

    [Serializable]
    public sealed class PartConditionState : ItemState
    {
        [Range(0f, 1f)] public float Dirt;
        [Range(0f, 1f)] public float Wear;

        /// <summary>Jedno użycie; <paramref name="dirtScale"/> to mnożnik z całego urządzenia (np. tłumik brudzi szybciej).</summary>
        public void ApplyUse(ConditionComponent c, float dirtScale = 1f)
        {
            if (c == null) return;
            Wear = Mathf.Clamp01(Wear + c.WearPerUse * (1f + c.DirtWearBoost * Dirt));
            Dirt = Mathf.Clamp01(Dirt + c.DirtPerUse * Mathf.Max(0f, dirtScale));
        }

        public void Clean() => Dirt = 0f;

        public override string Describe() => $"brud {Dirt:P0}, zużycie {Wear:P0}";
    }
}
