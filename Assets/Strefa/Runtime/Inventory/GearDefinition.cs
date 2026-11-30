using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Dyskretny slot montażowy (np. MOLLE) na ładownicę.</summary>
    [Serializable]
    public sealed class MountSlotSpec
    {
        public string Id = "slot";
        public string DisplayName = "Slot";
        [Tooltip("Szerokość slotu w kolumnach; ładownica musi mieć MountWidth nie większy.")]
        [Min(1)] public int Width = 1;
        [Tooltip("Jakie ładownice pasują (po tagach ładownicy). Pusto = każda.")]
        public TagFilter Accepts = new TagFilter();
        public BodyZone Zone = BodyZone.Chest;
        [Tooltip("Położenie slotu względem głównej kości strefy (BodyZoneMap.PrimaryBone).")]
        public Vector3 LocalOffset;

        public MountSlotSpec() { }
        public MountSlotSpec(string id, string displayName, int width, BodyZone zone)
        {
            Id = id; DisplayName = displayName; Width = Mathf.Max(1, width); Zone = zone;
        }

        public MountSlotSpec At(float x, float y, float z) { LocalOffset = new Vector3(x, y, z); return this; }
    }


    /// <summary>Oporządzenie (chest rig, kamizelka, pas): kieszenie stałe i/lub sloty na ładownice.</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Oporządzenie", fileName = "Gear")]
    public sealed class GearDefinition : WearableDefinition
    {
        public List<PocketSpec> FixedPockets = new List<PocketSpec>();
        public List<MountSlotSpec> MountSlots = new List<MountSlotSpec>();

        public override IEnumerable<PocketSpec> BuiltInPockets() => FixedPockets;

        public MountSlotSpec FindSlot(string slotId)
        {
            foreach (var s in MountSlots)
                if (s.Id == slotId) return s;
            return null;
        }

        protected override void OnCreateInstance(ItemInstance item)
        {
            base.OnCreateInstance(item);
            if (MountSlots.Count > 0) item.AddState(new MountState());
        }

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            foreach (var s in MountSlots)
                if (s != null) foreach (var t in s.Accepts.AllTags()) yield return t;
        }
    }

}
