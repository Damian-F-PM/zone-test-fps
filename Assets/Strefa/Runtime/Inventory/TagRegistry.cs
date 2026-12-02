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

        /// <summary>Nazwa tagu dla gracza (np. „Consumable.Medical” → „leki i opatrunki”): opisy kieszeni w lustrze.</summary>
        [System.Serializable]
        public sealed class TagLabel
        {
            public string Tag;
            public string Label;
        }

        [Tooltip("Nazwy tagów dla gracza; tag dziedziczy nazwę najbliższego rodzica z listy.")]
        public List<TagLabel> Labels = new List<TagLabel>();

        /// <summary>Nazwa tagu: wpis dla niego albo dla najbliższego rodzica; null, gdy brak.</summary>
        public string LabelOf(string tag)
        {
            string best = null;
            int bestLength = -1;
            if (string.IsNullOrEmpty(tag) || Labels == null) return null;
            foreach (var l in Labels)
            {
                if (l == null || string.IsNullOrEmpty(l.Tag) || !TagPath.IsUnder(tag, l.Tag)) continue;
                if (l.Tag.Length > bestLength) { best = l.Label; bestLength = l.Tag.Length; }
            }
            return best;
        }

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
