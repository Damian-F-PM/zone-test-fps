using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Lista rodzajów ran dostępnych w grze (asset), wyszukiwanie po identyfikatorze.</summary>
    [CreateAssetMenu(menuName = "Strefa/Rany/Katalog ran", fileName = "WoundCatalog")]
    public sealed class WoundCatalog : ScriptableObject
    {
        public List<WoundDefinition> Wounds = new List<WoundDefinition>();

        public WoundDefinition Get(string id)
        {
            foreach (var w in Wounds) if (w != null && w.Id == id) return w;
            return null;
        }
    }
}
