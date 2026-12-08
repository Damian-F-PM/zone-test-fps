using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = Strefa.Editor.Building.TestSceneKit;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Osobna scena „Strzelnica”: pełna obsługa broni. Tor z tarczami (10, 25, 50, 100 m, ślady trafień, rozrzut serii na 25 m),
    /// otwarty panel strojenia (<see cref="Strefa.Debugging.WeaponTuningPanel"/>, F1), a za plecami: stojak ze wszystkimi broniami,
    /// skrzynia z oporządzeniem (ładownice na magazynki), skrzynka z amunicją i magazynkami do każdej broni, stół rusznikarza
    /// i stół z opaskami (latarka na łoże). Klocki wspólne z TestGym (<see cref="TestSceneKit"/>).
    /// </summary>
    public static class WeaponRangeBuilder
    {
        public const string ScenePath = "Assets/Strefa/Scenes/Strzelnica.unity";
        public static readonly float[] Distances = { 10f, 25f, 50f, 100f };
        public const float GroupDistance = 25f;

        /// <summary>Skrzynka strzelnicy: amunicja, magazynki (do wszystkich broni dochodzą same), granat i opatrunki.</summary>
        public static readonly string[] Supplies =
        {
            "mag_stanag30", "ammo_556_loose", "ammo_can", "grenade_frag",
            "bandage", "tourniquet", "gloves_work", "organizer_pouch",
        };

        [MenuItem("Strefa/Zbuduj strzelnicę (strojenie broni)", priority = 3)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        public static Scene Build()
        {
            var scene = K.NewScene();
            var level = new GameObject("Strzelnica").transform;
            float length = Mathf.Max(Distances) + 6f;
            // Podłoga szersza od toru: za startem stoją zbrojownia (x od −7,5 do 6,2) i rusznikarz (x ≈ 9,5).
            GreyboxFactory.Box("Floor", level, new Vector3(0f, -0.1f, length / 2f - 6f), new Vector3(26f, 0.2f, length + 12f), K.Floor);
            var group = K.BuildRangeLane(level, Distances, GroupDistance);
            K.Label(level, "STRZELNICA: F1 panel strojenia (Esc zwalnia kursor). Za plecami: stojak z bronią, skrzynie z amunicją i oporządzeniem,\n" +
                "rusznikarz (prawo) i stół z opaskami (lewo). Zmień broń przy stojaku, weź magazynki ze skrzynki, ustaw ją u rusznikarza i strzelaj.",
                new Vector3(0f, 3.2f, 3f));

            // Stół z opaskami po lewej za startem (front do gracza od −Z, jak w piwnicy).
            var straps = K.Group(level, "StrapBench", new Vector3(-10f, 0f, -2f));
            K.BuildStrapBench(straps, Vector3.zero);
            K.MarkStatic(level);

            var catalog = Strefa.Editor.Inventory.ItemCatalogBuilder.Generate();
            var player = K.CreatePlayer(TestGymBuilder.GetOrCreateCarbineDefinition(), catalog);
            K.BuildArmory(catalog, K.ArmoryOrigin, K.ArmoryParts.Weapons | K.ArmoryParts.Kit | K.ArmoryParts.Supplies, Supplies);
            GunsmithBuilder.Build(Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.Generate());
            K.AddTuningPanel(player, group, startOpen: true);

            // Stół strzelecki (ława przed startem): po pobraniu broni wykłada pasujące magazynki.
            var tableTop = K.Group(level, "BenchTop", new Vector3(0f, 0.9f, 1.2f));
            var table = tableTop.gameObject.AddComponent<Strefa.Debugging.RangeMagazineTable>();
            table.Configure(player.GetComponentInChildren<Strefa.Weapons.ModularWeapon>(true),
                catalog.Items.OfType<Strefa.Inventory.MagazineDefinition>(), tableTop,
                MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white));
            K.Label(level, "Stół: magazynki do broni w rękach (zmiana broni wykłada nowe)", new Vector3(0f, 1.35f, 1.55f), 0.05f);

            K.SaveScene(scene, ScenePath);
            Debug.Log($"[Strefa] Zbudowano strzelnicę: {ScenePath}");
            return scene;
        }
    }
}
