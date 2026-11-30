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
        public override IEnumerable<PocketSpec> BuiltInPockets() => IntegratedPockets;
    }

}
