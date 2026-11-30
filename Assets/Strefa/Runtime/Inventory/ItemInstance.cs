using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Konkretny egzemplarz przedmiotu: definicja + unikalne id + liczność (dla stosów) + stany komponentów.
    /// Tworzony przez <see cref="ItemDefinition.CreateItem"/>.
    /// </summary>
    [Serializable]
    public sealed class ItemInstance
    {
        [SerializeField] private string id;
        [SerializeField] private ItemDefinition definition;
        [SerializeField] private int count = 1;
        [SerializeReference] private List<ItemState> states = new List<ItemState>();

        private ItemInstance() { }

        internal ItemInstance(ItemDefinition definition, int count)
        {
            id = Guid.NewGuid().ToString("N");
            this.definition = definition;
            this.count = Mathf.Max(1, count);
        }

        public string Id => id;
        public ItemDefinition Definition => definition;
        public TagSet Tags => definition.Tags;
        public Vector2Int Size => definition.Size;
        public IReadOnlyList<ItemState> States => states;

        /// <summary>Liczba sztuk w stosie (1 dla przedmiotów niestackowalnych).</summary>
        public int Count
        {
            get => count;
            set => count = Mathf.Clamp(value, 0, definition != null ? definition.MaxStack : 1);
        }

        public T GetState<T>() where T : ItemState
        {
            for (int i = 0; i < states.Count; i++)
                if (states[i] is T t) return t;
            return null;
        }

        public bool HasState<T>() where T : ItemState => GetState<T>() != null;

        internal void AddState(ItemState state)
        {
            if (state != null) states.Add(state);
        }

        /// <summary>Stos można połączyć tylko z egzemplarzem tej samej definicji, stackowalnej i bez własnego stanu.</summary>
        public bool CanMergeWith(ItemInstance other) =>
            other != null && other != this && other.definition == definition
            && definition.MaxStack > 1 && states.Count == 0 && other.states.Count == 0;

        public override string ToString()
        {
            var sb = new StringBuilder(definition != null ? definition.DisplayName : "?");
            if (count > 1) sb.Append(" ×").Append(count);
            foreach (var s in states)
            {
                string d = s.Describe();
                if (!string.IsNullOrEmpty(d)) sb.Append(" [").Append(d).Append(']');
            }
            return sb.ToString();
        }
    }
}
