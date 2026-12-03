using System;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Strefy ciała, na które zakłada się elementy (mapowane na kości riga Humanoid w etapie 2).</summary>
    public enum BodyZone
    {
        Head, Face, Neck,
        Chest, Abdomen, Back, Hips,
        LeftArm, RightArm, Hands,
        LeftThigh, RightThigh, LeftShin, RightShin, Feet,
    }

    /// <summary>
    /// Warstwy od ciała na zewnątrz. Dwa elementy kolidują tylko w tej samej strefie i na tej samej warstwie.
    /// <see cref="Overcoat"/> (okrycie wierzchnie na oporządzeniu: płaszcz, rozpięta kurtka) nie blokuje kieszeni pod spodem, tylko je zasłania.
    /// </summary>
    public enum WearLayer { Underwear, Clothing, Outer, Armor, Gear, Back, Overcoat }

    /// <summary>Jedna strefa zajmowana przez element zakładany, z warstwą i właściwościami zależnymi od strefy.</summary>
    [Serializable]
    public sealed class ZoneCoverage
    {
        public BodyZone Zone;
        public WearLayer Layer = WearLayer.Clothing;
        [Tooltip("Właściwości tylko w tej strefie (np. izolacja nóg).")]
        public PropertyBag Properties = new PropertyBag();

        public ZoneCoverage() { }
        public ZoneCoverage(BodyZone zone, WearLayer layer) { Zone = zone; Layer = layer; }
    }
}
