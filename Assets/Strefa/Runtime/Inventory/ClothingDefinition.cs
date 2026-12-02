using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Ubranie z kieszeniami zintegrowanymi (spodnie, ogrodniczki, kurtka).</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Ubranie", fileName = "Clothing")]
    public sealed class ClothingDefinition : WearableDefinition
    {
        public List<PocketSpec> IntegratedPockets = new List<PocketSpec>();
        [Tooltip("Kategoria w lustrze przy szafie (np. „Spodnie”, „Góra”, „Kurtka”): menu kołowe najpierw kategorie, potem warianty.")]
        public string Category = "Ubranie";
        public override IEnumerable<PocketSpec> BuiltInPockets() => IntegratedPockets;
    }

}
