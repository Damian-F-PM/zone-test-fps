using Strefa.Body;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = Strefa.Editor.Building.TestSceneKit;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Osobna scena „Ubrania”: trzy manekiny o różnej budowie (<see cref="Figures"/>) w kompletach z wtyczki kroju, przechodzące
    /// przez pozy (<see cref="OutfitPoses"/>), a za plecami gracza szafa, lustro i oporządzenie do przymierzenia tych samych rzeczy.
    /// </summary>
    public static class ClothingSceneBuilder
    {
        public const string ScenePath = "Assets/Strefa/Scenes/Ubrania.unity";
        public const string ProportionsFolder = "Assets/Strefa/Settings/Body";

        /// <summary>Sylwetka: nazwa pliku wymiarów (BodyProportions_*.asset), opis i wymiary startowe.</summary>
        public readonly struct Figure
        {
            public readonly string Key, Name;
            public readonly BodyProportions Start;
            public Figure(string key, string name, BodyProportions start) { Key = key; Name = name; Start = start; }
            public string PresetPath => $"{ProportionsFolder}/BodyProportions_{Key}.asset";
        }

        /// <summary>W kolejności kompletów <see cref="ItemCatalogBuilder.Outfits"/>.</summary>
        public static readonly Figure[] Figures =
        {
            new Figure("Szczupla", "wysoka, szczupła", new BodyProportions
            {
                TorsoLength = 0.57f, ChestWidth = 0.31f, TorsoDepth = 0.198f, HipWidth = 0.187f, ShoulderWidth = 0.305f, NeckLength = 0.112f,
                UpperArmLength = 0.315f, ForearmLength = 0.295f, ArmGirth = 0.9f, ThighLength = 0.48f, ShinLength = 0.45f, LegGirth = 0.92f,
            }),
            new Figure("Przecietna", "przeciętna", new BodyProportions()),
            new Figure("Krepa", "niższa, krępa", new BodyProportions
            {
                TorsoLength = 0.54f, ChestWidth = 0.39f, TorsoDepth = 0.262f, HipWidth = 0.225f, ShoulderWidth = 0.365f, NeckLength = 0.098f,
                UpperArmLength = 0.285f, ForearmLength = 0.265f, ArmGirth = 1.16f, ThighLength = 0.42f, ShinLength = 0.39f, LegGirth = 1.14f,
            }),
        };

        [MenuItem("Strefa/Zbuduj scenę ubrań (trzy sylwetki)", priority = 6)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        public static Scene Build()
        {
            var scene = K.NewScene();
            var level = new GameObject("Ubrania").transform;
            GreyboxFactory.Box("Floor", level, new Vector3(0f, -0.1f, 2f), new Vector3(18f, 0.2f, 18f), K.Floor);
            GreyboxFactory.Box("BackWall", level, new Vector3(0f, 1.5f, 6.5f), new Vector3(9f, 3f, 0.2f), K.Wall);
            K.Label(level, "UBRANIA: który komplet zakładasz na długi patrol? Obejdź manekiny i patrz na barki, łokcie i kolana w każdej pozie.\n" +
                "Potem ubierz to samo za plecami (szafa, lustro → „Nowy krój”), dołóż kamizelkę i kucnij.",
                new Vector3(0f, 2.75f, 6.3f), 0.06f);

            var catalog = ItemCatalogBuilder.Generate();
            for (int i = 0; i < Figures.Length; i++)
            {
                var at = new Vector3((i - 1) * 1.7f, 0f, 3.6f);
                var figure = BuildFigure(Figures[i], catalog.OutfitLoadouts[i], catalog, i);
                figure.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
                K.Label(level, $"{Figures[i].Name}\n{ItemCatalogBuilder.Outfits[i].Name}", at + new Vector3(0f, 2.3f, 0f), 0.05f);
            }
            K.MarkStatic(level);

            K.CreatePlayer(K.GetOrCreateM16Definition(), catalog);
            K.BuildArmory(catalog, K.ArmoryOrigin, K.ArmoryParts.Wardrobe | K.ArmoryParts.Mirror | K.ArmoryParts.Kit);
            K.SaveScene(scene, ScenePath);
            Debug.Log($"[Strefa] Zbudowano scenę ubrań: {ScenePath}");
            return scene;
        }

        /// <summary>Manekin z ciałem gracza, wymiarami sylwetki, zestawem ubrań i pozami. Bez ragdolla i broni.</summary>
        public static GameObject BuildFigure(Figure figure, LoadoutDefinition outfit, ItemCatalog catalog, int index, bool saveAssets = true)
        {
            var model = BodyMeshBinder.LoadBaseBody();
            var go = MannequinBuilder.Build($"Sylwetka_{figure.Key}", K.Mannequin, boxes: model == null);
            if (model != null) BodyMeshBinder.Attach(go, model, K.Mannequin, saveAssets);
            var animator = go.AddComponent<Animator>();
            animator.avatar = saveAssets ? TestGymBuilder.GetOrCreateAvatar() : MannequinBuilder.BuildAvatar(go);
            animator.applyRootMotion = false;
            var (joints, shapes) = MannequinBuilder.ShapeBones(go);
            go.AddComponent<BodyShape>().Configure(joints, shapes, saveAssets ? GetOrCreatePreset(figure) : null, figure.Start);
            MannequinBuilder.AddArmTwist(go);
            go.AddComponent<OutfitPoses>().Configure(index * 1.1f);
            go.AddComponent<Equipment>().Configure(animator, outfit, MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white), catalog.Mass, showDebugLines: false);
            return go;
        }

        /// <summary>Wymiary sylwetki jako asset poza Generated: poprawki w inspektorze przeżywają przebudowę sceny.</summary>
        public static BodyProportionsPreset GetOrCreatePreset(Figure figure)
        {
            var preset = AssetDatabase.LoadAssetAtPath<BodyProportionsPreset>(figure.PresetPath);
            if (preset != null) return preset;
            System.IO.Directory.CreateDirectory(ProportionsFolder);
            preset = ScriptableObject.CreateInstance<BodyProportionsPreset>();
            preset.Proportions = figure.Start.Clone();
            AssetDatabase.CreateAsset(preset, figure.PresetPath);
            AssetDatabase.SaveAssets();
            return preset;
        }
    }
}
