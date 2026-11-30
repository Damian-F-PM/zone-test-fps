using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    [Serializable]
    public struct PropertyValue
    {
        public PropertyDefinition Property;
        public float Value;
        public PropertyValue(PropertyDefinition property, float value) { Property = property; Value = value; }
    }

    /// <summary>Właściwości przedmiotu albo jednej strefy elementu zakładanego.</summary>
    [Serializable]
    public sealed class PropertyBag
    {
        [SerializeField] private List<PropertyValue> values = new List<PropertyValue>();

        public IReadOnlyList<PropertyValue> Values => values;
        public int Count => values.Count;

        public bool TryGet(PropertyDefinition property, out float value)
        {
            for (int i = 0; i < values.Count; i++)
                if (values[i].Property == property) { value = values[i].Value; return true; }
            value = 0f;
            return false;
        }

        public float Get(PropertyDefinition property, float fallback = 0f) => TryGet(property, out float v) ? v : fallback;

        public PropertyBag Set(PropertyDefinition property, float value)
        {
            if (property == null) return this;
            for (int i = 0; i < values.Count; i++)
                if (values[i].Property == property) { values[i] = new PropertyValue(property, value); return this; }
            values.Add(new PropertyValue(property, value));
            return this;
        }
    }

    /// <summary>Suma właściwości z wielu źródeł, każda łączona według swojej <see cref="PropertyAggregation"/>.</summary>
    public sealed class PropertyTotals
    {
        private readonly Dictionary<PropertyDefinition, float> _totals = new Dictionary<PropertyDefinition, float>();

        public IReadOnlyDictionary<PropertyDefinition, float> Values => _totals;

        public void Clear() => _totals.Clear();

        public void Add(PropertyDefinition property, float value, int times = 1)
        {
            if (property == null) return;
            if (!_totals.TryGetValue(property, out float current)) current = property.Identity;
            for (int i = 0; i < times; i++) current = property.Combine(current, value);
            _totals[property] = current;
        }

        public void Add(PropertyBag bag, int times = 1)
        {
            if (bag == null) return;
            foreach (var v in bag.Values) Add(v.Property, v.Value, times);
        }

        public float Get(PropertyDefinition property, float fallback = 0f) =>
            property != null && _totals.TryGetValue(property, out float v) ? v : fallback;
    }
}
