using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Jak łączyć wartości tej samej właściwości z wielu przedmiotów (np. masa = suma, ochrona = maksimum).</summary>
    public enum PropertyAggregation { Sum, Max, Min, Product }

    /// <summary>
    /// Definicja parametru gry (masa, izolacja, odporność na skażenie...). Nowy parametr = nowy asset, bez zmian w kodzie.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Właściwość", fileName = "Property")]
    public sealed class PropertyDefinition : ScriptableObject
    {
        public string Id = "property";
        public string DisplayName = "Właściwość";
        public string Unit = "";
        public PropertyAggregation Aggregation = PropertyAggregation.Sum;

        /// <summary>Wartość neutralna dla sposobu łączenia (sumy zaczynają od 0, iloczyny od 1).</summary>
        public float Identity => Aggregation switch
        {
            PropertyAggregation.Max => float.NegativeInfinity,
            PropertyAggregation.Min => float.PositiveInfinity,
            PropertyAggregation.Product => 1f,
            _ => 0f,
        };

        public float Combine(float a, float b) => Aggregation switch
        {
            PropertyAggregation.Max => Mathf.Max(a, b),
            PropertyAggregation.Min => Mathf.Min(a, b),
            PropertyAggregation.Product => a * b,
            _ => a + b,
        };

        public string Format(float value) => string.IsNullOrEmpty(Unit) ? value.ToString("0.##") : $"{value:0.##} {Unit}";
    }
}
