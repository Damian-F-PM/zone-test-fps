using System;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.World
{
    public enum RopeGearKind { Rope, Gloves }

    /// <summary>Sprzęt linowy doklejany do definicji przedmiotu: lina (długość) albo rękawice (chronią dłonie przy zjeździe).</summary>
    [Serializable]
    public sealed class RopeGearComponent : ItemComponent
    {
        public RopeGearKind Kind = RopeGearKind.Rope;
        [Tooltip("Długość liny (m).")]
        [Min(1f)] public float Length = 15f;
    }
}
