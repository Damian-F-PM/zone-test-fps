using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Stół rusznikarza (warsztat w scenie testowej): blat, stołek i skrzynia luźnych części. Gracz patrzy na stół, F – siada,
    /// a jego broń kładzie się na blacie (<see cref="GunsmithBench"/>). Części zdjęte przy wymianie zostają w skrzyni tego stołu.
    /// </summary>
    public sealed class GunsmithStation : MonoBehaviour
    {
        public string Label = "Stół rusznikarza";
        [Tooltip("Części w skrzyni na start (po jednym egzemplarzu na wpis; ten sam wpis kilka razy = kilka sztuk).")]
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
