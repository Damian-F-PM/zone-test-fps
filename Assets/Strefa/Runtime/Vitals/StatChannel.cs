using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Jak łączyć wkłady wielu źródeł do jednego kanału.</summary>
    public enum ChannelAggregation { Sum, Product, Max }

    /// <summary>
    /// Kanał statystyki gracza (amplituda oddechu, drżenie, mnożnik szybkości ADS...). Statusy i efekty czasowe
    /// dokładają do kanałów wkłady, a systemy (broń, ruch) czytają tylko kanały, nie znając statusów.
    /// Nowy kanał = nowe pole statyczne (np. w <see cref="VitalChannels"/>) albo instancja tworzona przez dowolny kod.
    /// </summary>
    public sealed class StatChannel
    {
        public string Id { get; }
        public string DisplayName { get; }
        public ChannelAggregation Aggregation { get; }
        /// <summary>Wartość, gdy nikt nic nie dołożył (suma 0, iloczyn 1, maksimum 0).</summary>
        public float Identity { get; }

        public StatChannel(string id, string displayName, ChannelAggregation aggregation)
        {
            Id = id; DisplayName = displayName; Aggregation = aggregation;
            Identity = aggregation == ChannelAggregation.Product ? 1f : 0f;
        }

        public float Combine(float a, float b) => Aggregation switch
        {
            ChannelAggregation.Product => a * b,
            ChannelAggregation.Max => Mathf.Max(a, b),
            _ => a + b,
        };

        public override string ToString() => Id;
    }

    /// <summary>Bieżące wartości kanałów w jednej klatce.</summary>
    public sealed class StatTotals
    {
        private readonly Dictionary<StatChannel, float> _values = new Dictionary<StatChannel, float>();

        public IReadOnlyDictionary<StatChannel, float> Values => _values;
        public void Clear() => _values.Clear();

        public void Add(StatChannel channel, float value)
        {
            if (channel == null) return;
            _values[channel] = channel.Combine(_values.TryGetValue(channel, out float current) ? current : channel.Identity, value);
        }

        public float Get(StatChannel channel) =>
            channel == null ? 0f : _values.TryGetValue(channel, out float v) ? v : channel.Identity;
    }

    /// <summary>Wkład do kanału od konkretnego źródła; z czasem trwania albo bezterminowy.</summary>
    [Serializable]
    public sealed class StatModifier
    {
        public object Source;
        public StatChannel Channel;
        public float Value;
        /// <summary>Pozostały czas (s); nieskończoność = do zdjęcia przez źródło.</summary>
        public float Remaining = float.PositiveInfinity;
    }
}
