using System.IO;
using System.Linq;
using Strefa.Debugging;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Osobna scena „Strzelnica”: gracz z bronią, jeden tor z tarczami (10, 25, 50, 100 m) i otwarty panel strojenia broni
    /// (<see cref="WeaponTuningPanel"/>). Tarcza 25 m zostawia ślady trafień i liczy rozrzut serii.
    /// </summary>
    public static class WeaponRangeBuilder
    {
        public const string ScenePath = "Assets/Strefa/Scenes/Strzelnica.unity";
        public static readonly float[] Distances = { 10f, 25f, 50f, 100f };

        [MenuItem("Strefa/Zbuduj strzelnicę (strojenie broni)", priority = 3)]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        public static Scene Build()
        {
            ProjectSetup.EnsureRenderPipeline();
            var wall = MaterialLibrary.GetOrCreate("Greybox_Wall", new Color(0.62f, 0.62f, 0.62f));
            var floor = MaterialLibrary.GetOrCreate("Greybox_Floor", new Color(0.38f, 0.38f, 0.40f));
            var plateMat = MaterialLibrary.GetOrCreate("Greybox_Target", new Color(0.80f, 0.22f, 0.18f));
            var mannequin = MaterialLibrary.GetOrCreate("Greybox_Mannequin", new Color(0.90f, 0.50f, 0.20f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.50f);

            var level = new GameObject("Strzelnica").transform;
            float length = Distances.Max() + 6f;
            GreyboxFactory.Box("Floor", level, new Vector3(0f, -0.1f, length / 2f - 4f), new Vector3(12f, 0.2f, length + 8f), floor);
            GreyboxFactory.Box("Wall_L", level, new Vector3(-5f, 1f, length / 2f), new Vector3(0.2f, 2f, length), wall);
            GreyboxFactory.Box("Wall_R", level, new Vector3(5f, 1f, length / 2f), new Vector3(0.2f, 2f, length), wall);
            GreyboxFactory.Box("Backstop", level, new Vector3(0f, 2.5f, length), new Vector3(10f, 5f, 0.5f), wall);
            GreyboxFactory.Box("Bench", level, new Vector3(0f, 0.45f, 1.2f), new Vector3(2f, 0.9f, 0.6f), wall);

            RangeTarget group = null;
            for (int i = 0; i < Distances.Length; i++)
            {
                float d = Distances[i];
                var t = new GameObject($"Target_{d:0}m").transform;
                t.SetParent(level, false);
                t.localPosition = new Vector3((i - 1.5f) * 2f, 0f, d);
                GreyboxFactory.Box("Post", t, new Vector3(0f, 0.4f, 0f), new Vector3(0.05f, 0.8f, 0.05f), wall);
                var plate = GreyboxFactory.Box("Plate", t, new Vector3(0f, 1.5f, 0f), new Vector3(1f, 1f, 0.05f), plateMat);
                GreyboxFactory.VisualBox("AimPoint", t, new Vector3(0f, 1.5f, -0.0255f), new Vector3(0.1f, 0.1f, 0.001f), Quaternion.identity, wall);
                var target = t.gameObject.AddComponent<RangeTarget>();
                target.Label = $"{d:0} m";
                target.Plate = plate.GetComponent<Renderer>();
                target.ShowHoles = true;
                if (Mathf.Approximately(d, 25f)) group = target;
            }

            var player = PlayerBuilder.Build(mannequin, TestGymBuilder.GetOrCreateCarbineDefinition(),
                MaterialLibrary.GetOrCreate("Greybox_Weapon", new Color(0.18f, 0.18f, 0.20f)),
                MaterialLibrary.GetOrCreate("Greybox_Sights", new Color(0.95f, 0.85f, 0.20f)),
                TestGymBuilder.GetOrCreateAvatar(), Strefa.Editor.Inventory.ItemCatalogBuilder.Generate(),
                MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white),
                bodyModel: BodyMeshBinder.LoadBaseBody(), saveBodyMeshes: true,
                proportions: PlayerBuilder.GetOrCreateProportionsPreset());
            PlayerBuilder.AssignHandPosePresets(player);
            player.transform.position = Vector3.zero;
            var wounds = player.GetComponent<PlayerWounds>();
            if (wounds != null) wounds.Catalog = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var camp = player.GetComponent<Strefa.World.CampInteraction>();
            if (camp != null) camp.Settings = Strefa.Editor.Camp.CampSettingsBuilder.Generate();

            var panel = player.AddComponent<WeaponTuningPanel>();
            panel.Configure(player.GetComponent<WeaponHandler>(), player.GetComponentInChildren<ModularWeapon>(true),
                player.GetComponent<PlayerVitals>(), group, startOpen: true);
            new GameObject("DebugOverlay").AddComponent<DebugOverlay>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Strefa] Zbudowano strzelnicę: {ScenePath}");
            return scene;
        }
    }
}
