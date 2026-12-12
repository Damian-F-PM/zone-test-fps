using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body
{
    [Serializable]
    public sealed class TorsoClearanceSettings
    {
        [Tooltip("Broń i dłonie trzymane co najmniej tyle (m) przed powierzchnią tułowia z oporządzeniem.")]
        public float Clearance = 0.025f;
        [Tooltip("Promień (m) wokół dołka strzeleckiego, w którym broń może dotykać ciała (kolba w ramieniu).")]
        public float StockZone = 0.12f;
        [Tooltip("Jaka część linii dłoń → bark (od dłoni) też ma być przed tułowiem (przedramię i łokieć, gdy ręka jest prawie prosta).")]
        public float ArmShare = 0.6f;
        [Tooltip("Łokieć wyprowadzony tyle (m) poza boczną krawędź obrysu, gdy ramię wchodziłoby w kamizelkę.")]
        public float ElbowMargin = 0.04f;
        [Tooltip("Rozmiar komórki obrysu (m): siatka w płaszczyźnie bok-pion tułowia.")]
        public float CellSize = 0.04f;
        [Tooltip("Co ile sekund sprawdzać, czy zmieniło się oporządzenie albo broń (wtedy obrys / punkty broni od nowa).")]
        public float RebuildInterval = 1f;
        [Tooltip("Ile punktów broni (najwyżej) sprawdza się co klatkę.")]
        public int WeaponSamples = 400;
        [Tooltip("Szybkość (m/s), z jaką odsunięcie broni maleje, gdy już nie jest potrzebne (rośnie od razu).")]
        public float ReleaseSpeed = 0.4f;
    }

    /// <summary>
    /// Obrys tułowia z oporządzeniem bez MonoBehaviour: siatka komórek w płaszczyźnie bok (x) – pion (y) układu tułowia,
    /// w każdej najbardziej wysunięty do przodu (z) i najbardziej cofnięty punkt powierzchni. Służy do odsuwania broni
    /// od ciała: <see cref="Penetration"/> mówi, o ile trzeba przesunąć punkty do przodu, żeby żaden nie był w tułowiu.
    /// </summary>
    public sealed class TorsoOutline
    {
        private readonly Dictionary<(int, int), (float front, float back)> _cells = new Dictionary<(int, int), (float, float)>();
        public float CellSize { get; }
        public int CellCount => _cells.Count;

        public TorsoOutline(float cellSize) { CellSize = Mathf.Max(0.005f, cellSize); }

        public void Clear() => _cells.Clear();

        private (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.y / CellSize));

        /// <summary>Dodaje punkt powierzchni ciała lub oporządzenia (w układzie tułowia: x w prawo, y w górę, z do przodu).</summary>
        public void Add(Vector3 p)
        {
            var k = Key(p);
            _cells[k] = _cells.TryGetValue(k, out var c) ? (Mathf.Max(c.front, p.z), Mathf.Min(c.back, p.z)) : (p.z, p.z);
        }

        /// <summary>Dodaje trójkąt powierzchni: próbkuje go gęściej niż komórka (siatki są niskopoligonowe, same wierzchołki zostawiają dziury).</summary>
        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            float longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
            int n = Mathf.Clamp(Mathf.CeilToInt(longest / (CellSize * 0.5f)), 1, 64);
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n - i; j++)
                {
                    float u = (float)i / n, v = (float)j / n;
                    Add(a + (b - a) * u + (c - a) * v);
                }
        }

        /// <summary>Punkt wewnątrz obrysu (między tyłem a przodem swojej komórki).</summary>
        public bool Contains(Vector3 p) => _cells.TryGetValue(Key(p), out var c) && p.z > c.back && p.z < c.front;

        /// <summary>Boczna krawędź obrysu na wysokości <paramref name="y"/> (x, strona +1 prawa / −1 lewa); NaN, gdy na tej wysokości nic nie ma.</summary>
        public float EdgeX(float y, float side)
        {
            int row = Mathf.FloorToInt(y / CellSize);
            float edge = float.NaN;
            foreach (var k in _cells.Keys)
            {
                if (k.Item2 != row) continue;
                float x = side > 0f ? (k.Item1 + 1) * CellSize : k.Item1 * CellSize;
                if (float.IsNaN(edge) || x * side > edge * side) edge = x;
            }
            return edge;
        }

        /// <summary>Przód powierzchni w punkcie (x, y) albo null, gdy tam nie ma ciała.</summary>
        public float? FrontAt(float x, float y) => _cells.TryGetValue(Key(new Vector3(x, y, 0f)), out var c) ? c.front : (float?)null;

        /// <summary>
        /// O ile (m) trzeba przesunąć punkty do przodu (+z), żeby każdy był co najmniej <paramref name="clearance"/> przed
        /// powierzchnią. Liczą się tylko punkty wewnątrz obrysu (między tyłem a przodem z zapasem); 0, gdy nic nie wchodzi.
        /// </summary>
        public float Penetration(IReadOnlyList<Vector3> points, float clearance)
        {
            float push = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (!_cells.TryGetValue(Key(p), out var c)) continue;
                float front = c.front + clearance;
                if (p.z <= c.back || p.z >= front) continue;
                push = Mathf.Max(push, front - p.z);
            }
            return push;
        }
    }
}
