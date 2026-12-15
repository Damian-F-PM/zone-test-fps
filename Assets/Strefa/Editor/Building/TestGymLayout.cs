using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Wymiary sceny testowej (metry, stopnie). Jedno miejsce do strojenia.</summary>
    public static class TestGymLayout
    {
        public const float WallHeight = 3.0f;
        public const float WallThickness = 0.2f;

        // Strzelnica: wzdłuż +Z od punktu startu gracza (0,0,0).
        public const float RangeLaneHalfWidth = 5f;
        public static readonly float[] RangeTargetDistances = { 10f, 20f, 30f, 40f, 50f };
        /// <summary>Tarcza do rozrzutu serii w panelu strojenia (F1).</summary>
        public const float RangeGroupDistance = 20f;

        // Korytarze: równoległe, wzdłuż +Z, na prawo od strzelnicy.
        public static readonly Vector3 CorridorsOrigin = new Vector3(10f, 0f, 0f);
        public const float CorridorLength = 12f;
        public const float CorridorSpacing = 1.0f;
        public static readonly float[] CorridorWidths = { 0.8f, 1.0f, 1.2f, 1.5f, 2.0f, 3.0f };

        // Drzwi i framugi: jedna ściana z otworami.
        public static readonly Vector3 DoorsOrigin = new Vector3(10f, 0f, 18f);
        public const float DoorHeight = 2.0f;
        public static readonly float[] DoorWidths = { 0.8f, 0.9f, 1.2f, 1.6f };

        // Okna: ściana z otworami 1 x 1 m na różnych wysokościach parapetu.
        public static readonly Vector3 WindowsOrigin = new Vector3(-30f, 0f, 18f);
        public const float WindowSize = 1.0f;
        public static readonly float[] WindowSillHeights = { 0.5f, 1.0f, 1.5f };

        // Narożniki: dwie ściany po 4 m spotykające się pod kątem.
        public static readonly Vector3 CornersOrigin = new Vector3(-30f, 0f, 2f);
        public const float CornerWallLength = 4f;
        public static readonly float[] CornerAngles = { 45f, 90f, 135f };

        // Schody i rampy.
        public static readonly Vector3 StairsOrigin = new Vector3(10f, 0f, 28f);
        public const int StairSteps = 10;
        public const float StairRise = 0.18f;
        public const float StairRun = 0.28f;
        public const float StairWidth = 1.5f;
        public static readonly float[] RampAngles = { 10f, 20f, 30f };
        public const float RampLength = 6f;
        public const float RampWidth = 2f;

        // Tunel z obniżającym się stropem.
        public static readonly Vector3 TunnelOrigin = new Vector3(-30f, 0f, 30f);
        public const float TunnelWidth = 2.0f;
        public const float TunnelSegmentLength = 6f;
        public static readonly float[] TunnelCeilingHeights = { 2.2f, 1.8f, 1.4f };

        // Pokój testowy drzwi: rząd komórek z drzwiami w ścianie frontowej (od strony -Z), za korytarzami.
        public static readonly Vector3 DoorRoomOrigin = new Vector3(32f, 0f, 2f);
        public const float DoorCellWidth = 3.4f;
        public const float DoorCellDepth = 3.0f;
        public const float DoorRoomDoorWidth = 0.9f;

        // Pokój testowy liny: trzy stanowiska (bloki z krawędzią od strony -Z) o różnej wysokości, obok siebie wzdłuż +X.
        public static readonly Vector3 RopeRoomOrigin = new Vector3(36f, 0f, 20f);
        public const float RopeStationWidth = 5f;
        public const float RopeStationSpacing = 6f;
        public static readonly float[] RopeHeights = { 4f, 8f, 15f };

        // Pokój testowy ran: korytarz ze szkłem wzdłuż +X, obejście od -Z, rząd pól z ranami dalej w -Z.
        public static readonly Vector3 WoundRoomOrigin = new Vector3(36f, 0f, 40f);
        public const float GlassLength = 8f;
        public const float GlassWidth = 1.6f;

        // Pokój testowy leczenia: za pokojem ran (+Z). Pole zasadzki, szafka medyczna, korytarz do wyjścia wzdłuż +Z.
        public static readonly Vector3 HealRoomOrigin = new Vector3(36f, 0f, 50f);
        public const float HealCorridorLength = 20f;

        // Pokój testowy trafień: korytarz pod ostrzałem wzdłuż +Z (strzelec na końcu), osłony, stojak z oporządzeniem przy wejściu.
        public static readonly Vector3 HitRoomOrigin = new Vector3(50f, 0f, 52f);
        public const float HitCorridorLength = 18f;
        public const float HitCorridorWidth = 3f;
        /// <summary>Niska osłona: zasłania kucającego, stojący wystaje barkami.</summary>
        public const float HitLowCoverHeight = 1.1f;

        // Podwórko (przeciwnicy): trzy manekiny w rzędzie frontem do -Z, za nimi szopa z drzwiami na klucz.
        public static readonly Vector3 YardOrigin = new Vector3(18f, 0f, 50f);
        public const float YardEnemySpacing = 3f;

        // Plac (żołnierz, etap 2): ogrodzony plac ze skrzyniami za podwórkiem (+Z), wejście od -Z; x ≈ 12–28, z ≈ 66–84.
        public static readonly Vector3 SquareOrigin = new Vector3(20f, 0f, 66f);
        public const float SquareWidth = 16f;
        public const float SquareDepth = 18f;
        public const float SquareFenceHeight = 2.0f;

        // Pole starcia (oddziały, etap 4): wojsko przeciw bandytom, x ≈ -57..-31, z ≈ 54..86 (obóz od x -23, tunel do z 48).
        // Układ w środku: Strefa.Editor.Enemies.SkirmishLayout (wspólny z symulacją scenariuszy).
        public static readonly Vector3 SkirmishOrigin = new Vector3(-44f, 0f, 54f);

        // Pustkowie (oddziały poza bańką, etap 6): za placem i polem starcia (+Z), podłoga z ≈ 90..290, x -60..60; graf i ruiny
        // w Strefa.Editor.Enemies.WastelandLayout. Węzły od z ≈ 107, więc na starcie gracza (0,0,0) wszystkie oddziały są poza bańką (80 m).
        public static readonly Vector3 WastelandOrigin = new Vector3(0f, 0f, 95f);

        // Obóz testowy: ognisko w środku, namiot za nim (+Z), wejście i pola od strony -Z.
        public static readonly Vector3 CampOrigin = new Vector3(-20f, 0f, 62f);

        // Tor przeszkód (ruch): pas 10 m wzdłuż +Z, na lewo za strzelnicą; pole przeniesienia przy starcie gracza.
        public static readonly Vector3 ObstacleCourseOrigin = new Vector3(-48f, 0f, -24f);
        public static readonly Vector3 ObstacleCoursePad = new Vector3(-9f, 0f, -2f);
        public const float CulvertHeight = 0.55f;
        public const float FenceHoleHeight = 0.8f;
        public const float FenceHeight = 2.0f;
        public const float DropHeight = 3.2f;

        // Ciemna piwnica (latarka na opaskach): wejście od -Z, stół z opaskami przed wejściem, w środku dwie ścianki i tarcze.
        public static readonly Vector3 DarkRoomOrigin = new Vector3(-18f, 0f, 34f);

        /// <summary>Przebieralnia warstw (szafa z rzeczami z generatora i lustro): na lewo od zbrojowni, front do startu; x ≈ −16..−13.</summary>
        public static readonly Vector3 LayerRoomOrigin = new Vector3(-14f, 0f, -4f);

        /// <summary>Stół rusznikarza: obok zbrojowni, przed korytarzami (zadanie: krótka broń do korytarzy).</summary>
        public static readonly Vector3 GunsmithOrigin = new Vector3(9.5f, 0f, -4.5f);
        public const float DarkRoomWidth = 8f;
        public const float DarkRoomDepth = 12f;
        public const float DarkRoomDoorWidth = 1.2f;

        public const float FloorSize = 120f;
    }
}
