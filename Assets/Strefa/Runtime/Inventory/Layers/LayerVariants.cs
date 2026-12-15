using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Warianty kształtu rzeczy w stosie warstw (czysty C#): kiedy rozpięte okrycie rozwiera poły nad oporządzeniem i jak
    /// dopasowanie liczy się na siatce z kluczami kształtu (blendshape'y dodaje GPU do położeń z siatki).
    /// </summary>
    public static class LayerVariants
    {
        /// <summary>Od tej rangi w górę (do okrycia wierzchniego, bez niego) rzecz pod spodem rozwiera poły: pancerz, oporządzenie.</summary>
        public const float GearRankMin = 4f;
        public const float GearRankMax = 5f;

        /// <summary>
        /// Czy rzecz z danymi <paramref name="data"/> ma się rozewrzeć: ma wariant „rozwarcie”, a pod nią (rangi rzeczy założonych
        /// bliżej ciała) jest pancerz albo oporządzenie.
        /// </summary>
        public static bool UseOpen(WearableLayerData data, IEnumerable<float> ranksBelow)
        {
            if (data == null || data.Open == null || !data.Open.IsSet || ranksBelow == null) return false;
            foreach (float r in ranksBelow)
                if (r >= GearRankMin && r < GearRankMax) return true;
            return false;
        }

        /// <summary>
        /// Przy nakładaniu dopasowuje się tylko szpej (pancerz, oporządzenie, plecak): leży na tym, co pod nim. Ubrania
        /// i okrycia zostają w kształcie z eksportu.
        /// </summary>
        public static bool Conforms(float rank, bool alwaysLast) => alwaysLast || (rank >= GearRankMin && rank < GearRankMax);

        /// <summary>Mapy warstw w danym stanie: wariantu „rozwarcie”, gdy włączony, inaczej zwykłe (wysokość, maska ciała).</summary>
        public static (Texture2D Height, Texture2D Mask) Maps(WearableLayerData data, bool open) =>
            data == null ? (null, null)
            : open && data.Open != null && data.Open.IsSet ? (data.Open.HeightMap, data.Open.BodyMask) : (data.HeightMap, data.BodyMask);

        /// <summary>Położenia, które pokaże GPU: siatka plus klucze kształtu z wagami 0..1.</summary>
        public static Vector3[] Posed(Vector3[] vertices, IReadOnlyList<Vector3[]> deltas, IReadOnlyList<float> weights)
        {
            var posed = (Vector3[])vertices.Clone();
            if (deltas == null || weights == null) return posed;
            for (int s = 0; s < deltas.Count && s < weights.Count; s++)
            {
                var d = deltas[s];
                float w = weights[s];
                if (d == null || w == 0f) continue;
                for (int i = 0; i < posed.Length && i < d.Length; i++) posed[i] += d[i] * w;
            }
            return posed;
        }

        /// <summary>
        /// Siatka do zapisania, żeby po dodaniu kluczy kształtu wyszły dopasowane położenia: siatka + (dopasowane − pokazane).
        /// </summary>
        public static Vector3[] Unposed(Vector3[] vertices, Vector3[] posed, Vector3[] fitted)
        {
            if (fitted == null) return vertices;
            var result = new Vector3[vertices.Length];
            for (int i = 0; i < result.Length; i++) result[i] = vertices[i] + (fitted[i] - posed[i]);
            return result;
        }
    }
}
