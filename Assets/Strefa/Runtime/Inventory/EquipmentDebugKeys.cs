using System;
using System.Collections.Generic;
using Strefa.Debugging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Inventory
{
    /// <summary>
    /// Klawisze testowe: każdy przełącza po kolei warianty jednej grupy (np. spodnie → ogrodniczki → nic).
    /// Zdjęte egzemplarze są zapamiętane, więc wracają z zawartością kieszeni. Tylko do sprawdzania etapu.
    /// </summary>
    public sealed class EquipmentDebugKeys : MonoBehaviour
    {
        [Serializable]
        public sealed class Group
        {
            public string Name = "Grupa";
            public Key Key = Key.F6;
            [Tooltip("Warianty po kolei; po ostatnim jest „nic”.")]
            public List<WearableDefinition> Options = new List<WearableDefinition>();
        }

        [SerializeField] private Equipment equipment;
        [SerializeField] private List<Group> groups = new List<Group>();

        private readonly Dictionary<WearableDefinition, ItemInstance> _kept = new Dictionary<WearableDefinition, ItemInstance>();

        public void Configure(Equipment target, List<Group> keyGroups) { equipment = target; groups = keyGroups; }

        private void Start()
        {
            if (groups.Count == 0) return;
            var hints = new List<string>();
            foreach (var g in groups) hints.Add($"{g.Key} {g.Name}");
            DebugOverlay.SetLine("Ekwipunek (test)", string.Join(", ", hints));
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || equipment == null) return;
            foreach (var g in groups)
                if (keyboard[g.Key].wasPressedThisFrame) Cycle(g);
        }

        private void Cycle(Group g)
        {
            int current = -1;
            ItemInstance worn = null;
            foreach (var item in equipment.Items)
            {
                int i = g.Options.IndexOf(WornSet.WearableOf(item));
                if (i >= 0) { current = i; worn = item; break; }
            }
            if (worn != null)
            {
                equipment.TakeOff(worn);
                _kept[WornSet.WearableOf(worn)] = worn; // wraca ten sam egzemplarz, z zawartością
            }

            // Następny wariant, który da się założyć; po ostatnim „nic”.
            for (int step = 1; step <= g.Options.Count; step++)
            {
                int next = current + step;
                if (next >= g.Options.Count) break;
                var def = g.Options[next];
                if (def == null) continue;
                if (!_kept.TryGetValue(def, out var item)) _kept[def] = item = def.CreateItem();
                var lying = WorldItem.Find(item);
                if (lying != null) lying.Release(); // leżał na ziemi (np. zdjęty plecak): podnosimy go
                if (equipment.TryWear(item)) return;
                equipment.CanWear(item, out var conflicts);
                var names = new List<string>();
                foreach (var c in conflicts) names.Add(c.Definition.DisplayName);
                Debug.Log($"[Strefa] {def.DisplayName} koliduje z: {string.Join(", ", names)}");
            }
        }
    }
}
