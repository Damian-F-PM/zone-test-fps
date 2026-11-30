using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Jedna lista dozwolonych tagów, żeby literówka w tagu nie psuła po cichu filtrów kieszeni.
    /// Znany jest tag z listy oraz każdy jego rodzic (np. "Magazine.Rifle", gdy na liście jest "Magazine.Rifle.STANAG").
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Rejestr tagów", fileName = "TagRegistry")]
    public sealed class TagRegistry : ScriptableObject
    {
        public List<string> Tags = new List<string>();

        public bool IsKnown(string tag)
        {
            if (!TagPath.IsValid(tag)) return false;
            for (int i = 0; i < Tags.Count; i++)
                if (TagPath.IsUnder(Tags[i], tag)) return true;
            return false;
        }

        /// <summary>Nieznane tagi użyte w definicji: w jej tagach, filtrach kieszeni, regułach upakowania i slotach.</summary>
        public List<string> FindUnknown(ItemDefinition definition)
        {
            var unknown = new List<string>();
            if (definition == null) return unknown;
            foreach (var tag in definition.ReferencedTags())
                if (!IsKnown(tag) && !unknown.Contains(tag)) unknown.Add(tag);
            return unknown;
        }
    }
}
