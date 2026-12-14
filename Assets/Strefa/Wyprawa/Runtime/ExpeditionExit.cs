using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Wyjście na mapę podróży: brama bazy, skraj obozu, krawędź lokacji. Wejście w obszar (kolider jako trigger albo promień
    /// <see cref="Radius"/> od środka na płaszczyźnie) otwiera mapę.
    /// </summary>
    public sealed class ExpeditionExit : MonoBehaviour
    {
        public string Label = "Wyjście";
        [Tooltip("Promień obszaru wyjścia (m), liczony w poziomie; 0: tylko kolider-trigger.")]
        [Min(0f)] public float Radius = 2f;
        [Tooltip("Pół-wymiary prostokąta wyjścia (m, lokalnie X i Z); zero: koło o promieniu Radius.")]
        public Vector2 HalfExtents;
        [Tooltip("Pół-wysokość obszaru (m, lokalnie Y): pas wzdłuż skraju terenu ma duży zapas na różnice wysokości.")]
        [Min(0.1f)] public float HalfHeight = 3f;

        /// <summary>Czy punkt (świat) leży w obszarze wyjścia (w poziomie, ±<see cref="HalfHeight"/> m w pionie).</summary>
        public bool Contains(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            if (Mathf.Abs(local.y) > HalfHeight) return false;
            if (HalfExtents.x > 0f && HalfExtents.y > 0f) return Mathf.Abs(local.x) <= HalfExtents.x && Mathf.Abs(local.z) <= HalfExtents.y;
            return new Vector2(local.x, local.z).magnitude <= Radius;
        }
    }
}
