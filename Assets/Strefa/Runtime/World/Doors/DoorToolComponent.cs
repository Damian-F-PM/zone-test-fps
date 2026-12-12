using System;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.World
{
    public enum DoorToolKind { Lockpick, Crowbar, Key }

    /// <summary>Narzędzie do drzwi (wytrych, łom, klucz). Doklejane do definicji przedmiotu; używane, gdy przedmiot jest w dłoni.</summary>
    [Serializable]
    public sealed class DoorToolComponent : ItemComponent
    {
        public DoorToolKind Kind = DoorToolKind.Lockpick;
        [Tooltip("Jakość: mnożnik tempa (1 = dobre narzędzie, 0,5 = prowizorka).")]
        [Min(0.05f)] public float Quality = 1f;
        [Tooltip("Klucz: pasuje do drzwi o tym samym DoorSpec.KeyId.")]
        public string KeyId = "";
    }
}
