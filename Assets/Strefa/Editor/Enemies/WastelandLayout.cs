using System.Collections.Generic;
using Strefa.Enemies;
using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Pustkowie (etap 6, oddziały poza bańką) we współrzędnych lokalnych (x −60..60, z −5..195, wejście od −Z, od strony reszty
    /// sceny): zgrubny graf punktów, ruiny przy węzłach i trzy oddziały z trasami po grafie. Jedno źródło dla sceny testowej
    /// (<c>TestGymBuilder.BuildWasteland</c>) i scenariusza bez gracza (<see cref="OfflineSimulation"/>).
    /// </summary>
    public static class WastelandLayout
    {
        public const float Width = 120f;
        public const float Depth = 200f;
        /// <summary>Podłoga zaczyna się tyle przed początkiem układu (styk z podłogą sceny).</summary>
        public const float FloorStart = -5f;

        /// <summary>Węzły grafu: nazwa i pozycja (lokalnie).</summary>
        public static readonly (string name, Vector3 at)[] Nodes =
        {
            ("Wejście", new Vector3(0f, 0f, 12f)),
            ("Ruina zachodnia", new Vector3(-35f, 0f, 35f)),
            ("Szopa wschodnia", new Vector3(35f, 0f, 35f)),
            ("Rozdroże", new Vector3(0f, 0f, 62f)),
            ("Bagno", new Vector3(-40f, 0f, 95f)),
            ("Silos", new Vector3(40f, 0f, 95f)),
            ("Rozdroże północne", new Vector3(0f, 0f, 122f)),
            ("Las", new Vector3(-35f, 0f, 160f)),
            ("Wieża", new Vector3(35f, 0f, 160f)),
            ("Przełęcz", new Vector3(0f, 0f, 185f)),
        };

        public static readonly (int a, int b)[] Edges =
        {
            (0, 1), (0, 2), (0, 3), (1, 3), (2, 3), (1, 4), (3, 4), (3, 5), (2, 5),
            (4, 6), (5, 6), (3, 6), (4, 7), (6, 7), (6, 8), (5, 8), (7, 9), (8, 9),
        };

        /// <summary>Oddział na pustkowiu: doktryna (wojsko / bandyci), liczba, dowódca, trasa (węzły), start (indeks trasy), pancerz.</summary>
        public readonly struct Squad
        {
            public readonly string Id, Name;
            public readonly bool Army;
            public readonly int Members, Leader, Start;
            public readonly int[] Route;
            public readonly float Armor;

            public Squad(string id, string name, bool army, int members, int leader, int[] route, int start, float armor)
            {
                Id = id; Name = name; Army = army; Members = members; Leader = leader; Route = route; Start = start; Armor = armor;
            }
        }

        /// <summary>
        /// Wojsko krąży wschodem i środkiem, bandyci zachodem i północą; trasy krzyżują się na rozdrożach, więc oddziały
        /// ścierają się poza bańką. Pancerz: wojsko w płytach (część trafień w płytę), bandyci bez.
        /// </summary>
        public static readonly Squad[] Squads =
        {
            new Squad("Patrol", "Patrol wojska", true, 4, 0, new[] { 8, 5, 3, 6, 8, 9 }, 0, 0.6f),
            new Squad("Gang", "Banda z bagna", false, 4, 0, new[] { 4, 6, 5, 2, 3, 1 }, 0, 0f),
            new Squad("Looters", "Szabrownicy", false, 3, 0, new[] { 7, 9, 8, 6, 4 }, 0, 0f),
        };

        /// <summary>Ruiny przy węźle: dwa murki i skrzynia w kilku metrach od środka (osłony; środek wolny na rozstawienie oddziału).</summary>
        public static IEnumerable<SkirmishLayout.Block> Ruins()
        {
            for (int i = 0; i < Nodes.Length; i++)
            {
                Vector3 c = Nodes[i].at;
                Vector3 a = (i % 4) switch { 0 => Vector3.right, 1 => Vector3.forward, 2 => Vector3.left, _ => Vector3.back };
                Vector3 b = new Vector3(-a.z, 0f, a.x);
                Vector3 wall = a.x != 0f ? new Vector3(0.4f, 1.5f, 5f) : new Vector3(5f, 1.5f, 0.4f);
                yield return new SkirmishLayout.Block($"Ruin_{i}_Wall", c + a * 8f + Vector3.up * 0.75f, wall);
                yield return new SkirmishLayout.Block($"Ruin_{i}_Crate", c - a * 7f + b * 3f + Vector3.up * 0.55f, new Vector3(1.2f, 1.1f, 1.2f));
                yield return new SkirmishLayout.Block($"Ruin_{i}_High", c + b * 9f + Vector3.up * 1f, new Vector3(1.5f, 2f, 1.5f));
            }
        }

        /// <summary>Graf w układzie świata (<paramref name="toWorld"/>: lokalne → świat; null: lokalnie).</summary>
        public static WaypointGraph Graph(System.Func<Vector3, Vector3> toWorld = null)
        {
            var graph = new WaypointGraph();
            foreach (var n in Nodes) graph.Nodes.Add(toWorld != null ? toWorld(n.at) : n.at);
            foreach (var (a, b) in Edges) graph.AddEdge(a, b);
            return graph;
        }
    }
}
