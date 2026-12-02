using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Ładownica montowana w slocie oporządzenia. Zdjęta jest zwykłym przedmiotem (np. w plecaku).</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Ładownica", fileName = "Pouch")]
    public sealed class PouchDefinition : ItemDefinition
    {
        public PocketSpec Pocket = new PocketSpec();
        [Tooltip("Ile kolumn slotu / siatki MOLLE zajmuje.")]
        [Min(1)] public int MountWidth = 1;
        [Tooltip("Ile rzędów siatki MOLLE zajmuje.")]
        [Min(1)] public int MountHeight = 1;

        protected override void OnCreateInstance(ItemInstance item) => item.AddState(new ContainerState(new[] { Pocket }));

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            foreach (var t in Pocket.ReferencedTags()) yield return t;
        }
    }

}
