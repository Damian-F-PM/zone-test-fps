using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = Strefa.Editor.Building.TestSceneKit;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Osobna scena „Tor przeszkód”: testy ruchu ze sprzętem (skok, przeskok, płot, czołganie, obrys sprzętu, upadki).
    /// Tor zaczyna się przed startem gracza, za plecami konfiguracja ekwipunku: szafa i lustro (ubrania, kieszenie),
    /// skrzynia z kamizelkami i plecakami, stół MOLLE (ładownice) i skrzynka z magazynkami do M16 i rzeczami na troki.
    /// Broń jedna: M16A2 (<see cref="TestSceneKit.GetOrCreateM16Definition"/>), bez stojaka i bez przełączania F4.
    /// Klocki wspólne z TestGym (<see cref="TestSceneKit"/>).
    /// </summary>
    public static class ObstacleCourseSceneBuilder
    {
        public const string ScenePath = "Assets/Strefa/Scenes/TorPrzeszkod.unity";

        /// <summary>Tor lokalnie startuje w (5, 0, −3); przesunięty tak, żeby start toru wypadł w punkcie startu gracza.</summary>
        public static readonly Vector3 CourseOrigin = new Vector3(-5f, 0f, 3f);

        /// <summary>Skrzynka toru: magazynki do M16, amunicja i ciężkie albo nieporęczne rzeczy do plecaka i na troki.</summary>
        public static readonly string[] Supplies =
        {
            "mag_stanag30", "mag_stanag20", "ammo_556_loose", "ammo_can",
            "rope_15", "rope_30", "water_bottle", "food_can", "thermos", "mug",
            "hatchet", "sleeping_pad", "sleeping_bag", "gloves_work",
            "organizer_pouch", "organizer_clothes", "organizer_cover",
        };

        [MenuItem("Strefa/Zbuduj tor przeszkód (ruch i ekwipunek)", priority = 4)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        public static Scene Build()
        {
            var scene = K.NewScene();
            var level = new GameObject("TorPrzeszkod").transform;
            // Tor: x od −7 do 7 (płot 14 m), z do ~38; zbrojownia za startem (z ≈ −4).
            GreyboxFactory.Box("Floor", level, new Vector3(0f, -0.1f, 16f), new Vector3(24f, 0.2f, 52f), K.Floor);
            K.BuildObstacleCourse(K.Group(level, "ObstacleCourse", CourseOrigin), null, new Vector3(0f, 0.05f, -1f));
            K.Label(level, "TOR PRZESZKÓD: ruch ze sprzętem. Za plecami: szafa i lustro, kamizelki i plecaki, stół MOLLE, magazynki do M16.\n" +
                "Ubierz się, spakuj i sprawdź, którędy przejdziesz. Na końcu toru niebieskie pole wraca na start.",
                new Vector3(0f, 3.6f, 1.5f));
            K.MarkStatic(level);

            var catalog = Strefa.Editor.Inventory.ItemCatalogBuilder.Generate();
            K.CreatePlayer(K.GetOrCreateM16Definition(), catalog);
            K.BuildArmory(catalog, K.ArmoryOrigin,
                K.ArmoryParts.Wardrobe | K.ArmoryParts.Mirror | K.ArmoryParts.Kit | K.ArmoryParts.Supplies | K.ArmoryParts.Molle,
                Supplies, allMagazines: false);

            K.SaveScene(scene, ScenePath);
            Debug.Log($"[Strefa] Zbudowano tor przeszkód: {ScenePath}");
            return scene;
        }
    }
}
