using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Układ pola starcia (etap 4) we współrzędnych lokalnych (x −13..13, z 0..32, wejście od −Z): ogrodzenie, przeszkody,
    /// miejsca startu i trasy obu oddziałów. Jedno źródło dla pokoju w scenie testowej (<c>TestGymBuilder.BuildSkirmish</c>)
    /// i dla symulacji bez gracza (<see cref="CombatSimulation"/>), więc scenariusz sprawdza to samo pole.
    /// </summary>
    public static class SkirmishLayout
    {
        public const float Width = 26f;
        public const float Depth = 32f;
        public const float FenceHeight = 2.4f;
        public const float GateWidth = 3f;
        public const float Low = 1.1f;
        public const float High = 2.0f;

        public readonly struct Block
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly Vector3 Size;
            public Block(string name, Vector3 center, Vector3 size) { Name = name; Center = center; Size = size; }
        }

        private static Block Crate(string name, float x, float z, float sx, float h, float sz) =>
            new Block(name, new Vector3(x, h / 2f, z), new Vector3(sx, h, sz));

        /// <summary>Ogrodzenie z bramą od −Z (na środku).</summary>
        public static Block[] Fence()
        {
            float hw = Width / 2f, h = FenceHeight, t = 0.2f, side = (Width - GateWidth) / 2f;
            return new[]
            {
                new Block("Fence_W", new Vector3(-hw, h / 2f, Depth / 2f), new Vector3(t, h, Depth)),
                new Block("Fence_E", new Vector3(hw, h / 2f, Depth / 2f), new Vector3(t, h, Depth)),
                new Block("Fence_N", new Vector3(0f, h / 2f, Depth), new Vector3(Width + t, h, t)),
                new Block("Fence_S_L", new Vector3(-hw + side / 2f, h / 2f, 0f), new Vector3(side, h, t)),
                new Block("Fence_S_R", new Vector3(hw - side / 2f, h / 2f, 0f), new Vector3(side, h, t)),
            };
        }

        /// <summary>Osłony: murek w środku dzieli pole (obejścia z obu stron), skrzynie niskie (1,1 m) i wysokie (2 m).</summary>
        public static Block[] Cover() => new[]
        {
            new Block("Wall_Mid", new Vector3(-1f, FenceHeight / 2f, 16f), new Vector3(8f, FenceHeight, 0.4f)),
            Crate("Crate_L0", -8f, 9f, 1.2f, Low, 1.2f),
            Crate("Crate_L1", -3f, 11f, 2f, Low, 1f),
            Crate("Crate_L2", 5f, 10f, 1.2f, Low, 1.2f),
            Crate("Crate_L3", 9f, 14f, 2f, Low, 1f),
            Crate("Crate_L4", -9f, 20f, 1.2f, Low, 1.2f),
            Crate("Crate_L5", 4f, 21f, 2f, Low, 1f),
            Crate("Crate_L6", -4f, 24f, 1.2f, Low, 1.2f),
            Crate("Crate_L7", 8.5f, 23f, 1.2f, Low, 1.2f),
            Crate("Crate_H0", -6f, 14.5f, 1.5f, High, 1.5f),
            Crate("Crate_H1", 7f, 17f, 1.5f, High, 1.5f),
            Crate("Crate_H2", -10f, 27f, 1.2f, High, 1.2f),
            Crate("Crate_H3", 0.5f, 27.5f, 1.2f, High, 1.2f),
        };

        /// <summary>Obozowisko bandytów: ognisko (niskie, nie zasłania).</summary>
        public static readonly Vector3 Campfire = new Vector3(5f, 0f, 27f);

        /// <summary>Wojsko: dowódca (indeks 0) w środku, szpica wyjdzie z przodu klina.</summary>
        public static readonly Vector3[] ArmySpawn =
        {
            new Vector3(-8f, 0f, 2.5f), new Vector3(-8f, 0f, 4.5f), new Vector3(-9.8f, 0f, 1.6f), new Vector3(-6.2f, 0f, 1.6f),
        };
        public const float ArmyYaw = 0f;
        public const int ArmyLeader = 0;
        public static readonly Vector3[] ArmyRoute =
        {
            new Vector3(-8f, 0f, 6f), new Vector3(-10f, 0f, 12f), new Vector3(-10.5f, 0f, 22f), new Vector3(-5f, 0f, 29f),
            new Vector3(6f, 0f, 19f), new Vector3(10f, 0f, 8f), new Vector3(1f, 0f, 5f),
        };

        /// <summary>Bandyci przy ognisku; trasa: luźny łuk po północnej połowie.</summary>
        public static readonly Vector3[] BanditSpawn =
        {
            new Vector3(3.5f, 0f, 25.8f), new Vector3(6.5f, 0f, 25.8f), new Vector3(3.8f, 0f, 28.6f), new Vector3(6.4f, 0f, 28.6f),
        };
        public const float BanditYaw = 180f;
        public const int BanditLeader = 0;
        public static readonly Vector3[] BanditRoute =
        {
            new Vector3(5f, 0f, 24f), new Vector3(10f, 0f, 19f), new Vector3(4f, 0f, 18.5f), new Vector3(-2f, 0f, 21f), new Vector3(1f, 0f, 25f),
        };
    }
}
