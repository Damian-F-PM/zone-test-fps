using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = Strefa.Editor.Building.TestSceneKit;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Osobna scena „Przeciwnicy”: wszystkie pokoje z przeciwnikami z TestGym w jednym miejscu, blisko startu gracza.
    /// Przed graczem (od lewej): pole starcia (dwa oddziały, morale), podwórko (trzy manekiny i szopa na klucz),
    /// korytarz pod ostrzałem (trafienie gracza, oględziny) i plac (wartownik z dyrektorem walki); na wprost, za 90 m,
    /// pustkowie (oddziały poza bańką). Za plecami zbrojownia: szafa, stojak z bronią, skrzynia z oporządzeniem i skrzynka
    /// z wytrychem, opatrunkami i magazynkami. Pokoje to te same funkcje co w TestGym (<see cref="TestGymBuilder"/>),
    /// tylko w innych miejscach; NavMesh ma własne assety (przedrostek <see cref="NavPrefix"/>).
    /// </summary>
    public static class EnemySceneBuilder
    {
        public const string ScenePath = "Assets/Strefa/Scenes/Przeciwnicy.unity";
        public const string NavPrefix = "Przeciwnicy_";

        // Wejścia pokoi (od strony −Z, gracz startuje w 0,0,0 frontem do +Z). Ogrodzone pokoje z żołnierzami stoją
        // dalej niż ich zasięg wzroku (35 m), żeby nie zaczynały walki ze startem gracza.
        public static readonly Vector3 SkirmishOrigin = new Vector3(-34f, 0f, 12f);  // x ≈ −47..−21, z ≈ 12..44
        public static readonly Vector3 YardOrigin = new Vector3(-8f, 0f, 10f);       // x ≈ −11..−5, szopa z ≈ 14..17
        public static readonly Vector3 HitRoomOrigin = new Vector3(8f, 0f, 8f);      // korytarz x ≈ 6,5..9,5, z ≈ 8..26
        public static readonly Vector3 SquareOrigin = new Vector3(26f, 0f, 8f);      // x ≈ 18..34, z ≈ 8..26
        /// <summary>Węzły pustkowia od z ≈ 107: na starcie wszystkie oddziały są poza bańką (80 m), jak w TestGym.</summary>
        public static readonly Vector3 WastelandOrigin = new Vector3(0f, 0f, 95f);

        [MenuItem("Strefa/Zbuduj scenę przeciwników", priority = 5)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        public static Scene Build()
        {
            var scene = K.NewScene();
            TestGymBuilder.UseKitMaterials();
            var level = new GameObject("Przeciwnicy").transform;
            // Podłoga od zbrojowni (z ≈ −10) do pustkowia (własna podłoga od z = 90).
            GreyboxFactory.Box("Floor", level, new Vector3(-5f, -0.1f, 40f), new Vector3(90f, 0.2f, 100f), K.Floor);
            K.Label(level, "PRZECIWNICY: pokoje z przeciwnikami w jednym miejscu. Za plecami zbrojownia (broń, oporządzenie, wytrych, opatrunki).\n" +
                "Od lewej: pole starcia (oddziały, morale), podwórko (manekiny, szopa na klucz), korytarz pod ostrzałem, plac (wartownik).\n" +
                "Prosto na północ, za 90 m: pustkowie (oddziały poza bańką). F3: plan oddziałów i morale.",
                new Vector3(0f, 3.4f, 3f));
            K.Label(level, "<-- pole starcia", new Vector3(-16f, 1.8f, 6f));
            K.Label(level, "pustkowie: prosto, 90 m", new Vector3(0f, 1.8f, 12f));
            K.Label(level, "plac -->", new Vector3(18f, 1.8f, 5f));
            K.MarkStatic(level);

            var catalog = Strefa.Editor.Inventory.ItemCatalogBuilder.Generate();
            K.CreatePlayer(TestGymBuilder.GetOrCreateCarbineDefinition(), catalog);
            K.BuildArmory(catalog, K.ArmoryOrigin,
                K.ArmoryParts.Wardrobe | K.ArmoryParts.Weapons | K.ArmoryParts.Kit | K.ArmoryParts.Supplies);

            TestGymBuilder.BuildSkirmish(catalog, SkirmishOrigin, NavPrefix);
            TestGymBuilder.BuildYard(catalog, YardOrigin);
            TestGymBuilder.BuildHitRoom(catalog, HitRoomOrigin);
            TestGymBuilder.BuildSquare(catalog, SquareOrigin, NavPrefix);
            TestGymBuilder.BuildWasteland(catalog, WastelandOrigin, NavPrefix);

            K.SaveScene(scene, ScenePath);
            Debug.Log($"[Strefa] Zbudowano scenę przeciwników: {ScenePath}");
            return scene;
        }
    }
}
