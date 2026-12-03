using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Debugging
{
    public enum ArmoryStationKind { Wardrobe, Weapons, Kit, Supplies, MolleTable, Mirror }

    /// <summary>
    /// Stanowisko zbrojowni testowej (placeholder do szybkiego debugowania): szafa z ubraniami, stojak z bronią,
    /// skrzynia ze sprzętem (zestawy oporządzenia i plecaki) albo skrzynka z narzędziami i przedmiotami.
    /// Gracz patrzy na stanowisko i F otwiera listę (<see cref="ArmoryInteraction"/>). Zdjęte rzeczy wracają do stanowiska.
    /// </summary>
    public sealed class ArmoryStation : MonoBehaviour
    {
        public string Label = "Stanowisko";
        public ArmoryStationKind Kind = ArmoryStationKind.Wardrobe;
        [Tooltip("Szafa: ubrania do założenia. Stół MOLLE: kamizelki i plecaki z MOLLE do ułożenia.")]
        public List<WearableDefinition> Clothing = new List<WearableDefinition>();
        [Tooltip("Skrzynia ze sprzętem: zestawy oporządzenia i plecaki z zawartością.")]
        public List<ArmoryKit> Kits = new List<ArmoryKit>();
        [Tooltip("Skrzynka: przedmioty (narzędzia, leki, dokumenty, przetrwanie). Stół MOLLE: ładownice na paletę.")]
        public List<ItemDefinition> Items = new List<ItemDefinition>();
        [Tooltip("Stół MOLLE: blat (gracz siada przed nim, model elementu stoi na wierzchu).")]
        public Transform Desk;

        /// <summary>Zdjęte egzemplarze (wracają z zawartością kieszeni) według definicji.</summary>
        private readonly Dictionary<WearableDefinition, ItemInstance> _stash = new Dictionary<WearableDefinition, ItemInstance>();

        /// <summary>Egzemplarz z szafy: odłożony wcześniej albo nowy.</summary>
        public ItemInstance Take(WearableDefinition def)
        {
            if (def == null) return null;
            if (_stash.TryGetValue(def, out var kept)) { _stash.Remove(def); return kept; }
            return def.CreateItem();
        }

        /// <summary>Zdjęty element wraca do stanowiska (ten sam egzemplarz, z zawartością).</summary>
        public void Return(ItemInstance item)
        {
            var def = WornSet.WearableOf(item);
            if (def != null) _stash[def] = item;
        }

        public bool Holds(WearableDefinition def) => def != null && _stash.ContainsKey(def);
    }
}
