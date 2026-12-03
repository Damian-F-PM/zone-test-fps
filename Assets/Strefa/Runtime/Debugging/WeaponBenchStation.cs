using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Stół do broni (warsztat w scenie testowej): blat, stołek i skrzynia luźnych części. Gracz patrzy na stół, F – siada,
    /// a jego broń kładzie się na blacie (<see cref="WeaponBench"/>). Zdjęte części zostają w skrzyni tego stołu.
    /// </summary>
    public sealed class WeaponBenchStation : MonoBehaviour
    {
        public string Label = "Stół do broni";
        [Tooltip("Części w skrzyni na start (po jednym egzemplarzu).")]
        public List<PartDefinition> Spares = new List<PartDefinition>();
        [Tooltip("Gdzie stoi gracz przy stole (stopy) i w którą stronę patrzy (+Z).")]
        public Transform Seat;
        [Tooltip("Środek wierzchu blatu (tu leży broń).")]
        public Transform Top;

        private List<ItemInstance> _stash;

        /// <summary>Luźne części stołu (tworzone przy pierwszym użyciu ze <see cref="Spares"/>).</summary>
        public List<ItemInstance> Stash
        {
            get
            {
                if (_stash != null) return _stash;
                _stash = new List<ItemInstance>();
                foreach (var def in Spares)
                    if (def != null) _stash.Add(def.CreateItem());
                return _stash;
            }
        }
    }
}
