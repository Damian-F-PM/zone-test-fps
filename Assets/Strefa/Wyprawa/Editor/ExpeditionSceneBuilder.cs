using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Enemies;
using Strefa.Inventory;
using Strefa.TopoMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using K = Strefa.Editor.Building.TestSceneKit;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Scena wyprawy (MVP): cała wyprawa w jednej scenie, obszary daleko od siebie (gracz przenoszony z mapy podróży).
    /// Lokacja „osiedle”: teren z mapy <see cref="MapName"/> w początku układu (bloki, koszary, wieś, drogi), wejście na drodze przy
    /// krawędzi, wyjścia pasami wzdłuż skraju, ciało kuriera z notatnikiem przy bloku, banda patrolująca wokół osiedla (NavMesh
    /// i osłony w obszarze osiedla). Baza w <see cref="BaseOrigin"/> (stół odprawy, zbrojownia, brama), obóz w <see cref="CampOrigin"/>
    /// (ognisko, namiot, skraj polany). Treść (kontrakt, mapa, zdarzenia z <see cref="MvpContent"/>) zapisana jako assety.
    /// Scena i zasoby w <c>.gitignore</c>: budują się z menu albo w trybie batch.
    /// </summary>
    public static class ExpeditionSceneBuilder
    {
        public const string ModuleFolder = "Assets/Strefa/Wyprawa";
        public const string GeneratedFolder = ModuleFolder + "/Generated";
        public const string ContentFolder = GeneratedFolder + "/Content";
        public const string MaterialsFolder = GeneratedFolder + "/Materials";
        public const string NavigationFolder = GeneratedFolder + "/Navigation";
        public const string TerrainFolder = GeneratedFolder + "/Teren";
        public const string ScenePath = ModuleFolder + "/Scenes/Wyprawa.unity";
        public const string MapName = "Przyklad";

        /// <summary>Baza i obóz 2500 m od terenu i od siebie: dalej niż widzi kamera gracza (1000 m) i luneta (1500 m).</summary>
        public static readonly Vector3 BaseOrigin = new Vector3(-2500f, 0f, 0f);
        public static readonly Vector3 CampOrigin = new Vector3(-2500f, 0f, 2500f);

        /// <summary>Wejście do lokacji: tyle metrów wzdłuż drogi od krawędzi mapy.</summary>
        public const float SpawnInset = 40f;
        /// <summary>Szerokość pasów wyjścia wzdłuż skraju mapy (m).</summary>
        public const float EdgeExitWidth = 6f;
        /// <summary>Margines pętli patrolu wokół bloków osiedla (m).</summary>
        public const float PatrolMargin = 15f;
        /// <summary>Najmniejszy bok obszaru NavMesha wokół osiedla (m).</summary>
        public const float NavVolumeSize = 250f;

        private const string EdgeExitLabel = "Skraj mapy: mapa podróży";
        private const string GateLabel = "Brama: wyjście na mapę";
        private const string CampExitLabel = "Skraj polany: mapa podróży";

        [MenuItem("Strefa/Wyprawa (MVP)/Zbuduj scenę wyprawy", priority = 1)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary><c>Unity.exe -batchmode -projectPath … -executeMethod Strefa.Wyprawa.ExpeditionSceneBuilder.BuildBatch -quit</c></summary>
        public static void BuildBatch() => Build();

        /// <summary>
        /// Budowa i zrzuty bez okna: <c>-executeMethod Strefa.Wyprawa.ExpeditionSceneBuilder.CaptureBatch -zrzuty C:\claude\zrzuty_wyprawa -quit</c>.
        /// </summary>
        public static void CaptureBatch()
        {
            string outDir = Arg("-zrzuty") ?? Path.GetFullPath("Zrzuty/Wyprawa");
            Build();
            Capture(outDir);
        }

        [MenuItem("Strefa/Wyprawa (MVP)/Zrzuty (otwarta scena wyprawy)", priority = 2)]
        public static void CaptureFromMenu() => Capture(Path.GetFullPath("Zrzuty/Wyprawa"));

        public static Scene Build()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var scene = K.NewScene();
            TestGymBuilder.UseKitMaterials();
            TopoMapSceneBuilder.ApplyFog();
            ResetGenerated();

            var catalog = ItemCatalogBuilder.Generate();
            var site = new GameObject("Wyprawa").AddComponent<ExpeditionSite>();
            SaveContent(site);

            var locationSpawn = BuildLocation(catalog);
            site.Locations.Add(new LocationAnchor { NodeId = MvpContent.LocationId, Spawn = locationSpawn });
            site.BaseSpawn = BuildBase(catalog);
            site.CampSpawn = BuildCampArea();

            var player = K.CreatePlayer(TestGymBuilder.GetOrCreateCarbineDefinition(), catalog);
            player.transform.SetPositionAndRotation(site.BaseSpawn.position, site.BaseSpawn.rotation);

            K.SaveScene(scene, ScenePath);
            Debug.Log($"[Strefa] Zbudowano scenę wyprawy ({watch.Elapsed.TotalSeconds:0.#} s): {ScenePath}");
            return scene;
        }

        // ───────────────────────────── Treść ─────────────────────────────

        private static void ResetGenerated()
        {
            if (AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.DeleteAsset(GeneratedFolder);
            foreach (var f in new[] { ContentFolder, MaterialsFolder, NavigationFolder }) EnsureFolder(f);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Kontrakt, mapa podróży i zdarzenia z <see cref="MvpContent"/> jako assety (świeże przy każdej budowie).</summary>
        private static void SaveContent(ExpeditionSite site)
        {
            site.Contract = MvpContent.CreateContract();
            AssetDatabase.CreateAsset(site.Contract, $"{ContentFolder}/{site.Contract.name}.asset");
            site.Map = MvpContent.CreateMap();
            AssetDatabase.CreateAsset(site.Map, $"{ContentFolder}/{site.Map.name}.asset");
            site.Events = MvpContent.CreateEvents();
            foreach (var e in site.Events) AssetDatabase.CreateAsset(e, $"{ContentFolder}/{e.name}.asset");
        }

        private static Material Mat(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Napis (TextMesh) czytelny dla kamery patrzącej w kierunku <paramref name="yaw"/> (0: wzdłuż +Z).</summary>
        private static void Label(Transform parent, string text, Vector3 localPosition, float yaw = 0f, float size = 0.1f)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = size;
            mesh.fontSize = 48;
            mesh.color = Color.white;
        }

        private static Transform Point(Transform parent, string name, Vector3 localPosition, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        private static ExpeditionExit Exit(Transform parent, string name, string label, Vector3 localPosition, Vector2 halfExtents, float halfHeight = 3f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var exit = go.AddComponent<ExpeditionExit>();
            exit.Label = label;
            exit.Radius = 0f;
            exit.HalfExtents = halfExtents;
            exit.HalfHeight = halfHeight;
            return exit;
        }

        // ───────────────────────────── Lokacja: osiedle ─────────────────────────────

        private static Vector2 V(Vec2 p) => new Vector2((float)p.X, (float)p.Y);

        private static float Yaw(Vector2 facing) => Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg;

        /// <summary>Teren z mapy, wyjścia na skraju, kurier, banda z NavMeshem i osłonami. Zwraca miejsce wejścia gracza.</summary>
        private static Transform BuildLocation(ItemCatalog catalog)
        {
            var root = new GameObject("Lokacja_Osiedle").transform;
            var built = TopoMapSceneBuilder.BuildInto(MapName, root, TerrainFolder);
            var plan = built.Plan;
            float extent = (float)plan.Extent;

            var rings = plan.Buildings.Select(b => (IList<Vector2>)b.Footprint.Select(V).ToList()).ToList();
            var presets = plan.Buildings.Select(b => b.Preset ?? "").ToList();
            var blocks = rings.Where((r, i) => presets[i] == LocationLayout.BlockPreset).ToList();
            if (blocks.Count == 0)
            {
                Debug.LogWarning($"[Strefa] Mapa {MapName}: brak bloków ({LocationLayout.BlockPreset}), osiedle z wszystkich budynków.");
                blocks = rings;
                for (int i = 0; i < presets.Count; i++) presets[i] = LocationLayout.BlockPreset;
            }
            LocationLayout.Bounds(blocks, out var estateMin, out var estateMax);
            var estate = (estateMin + estateMax) / 2f;

            // Wejście: droga przy krawędzi mapy, przodem w głąb.
            var roads = built.Roads().Select(r => (IList<Vector2>)r.Select(V).ToList()).ToList();
            if (!LocationLayout.EdgeRoadSpawn(roads, extent, SpawnInset, EdgeExitWidth, estate, 250f, out var spawn))
            {
                var p = V(plan.Spawn);
                spawn = new LocationLayout.Placement { Position = p, Facing = (estate - p).normalized };
                Debug.LogWarning("[Strefa] Żadna droga nie dochodzi do krawędzi mapy: wejście w punkcie startu planu.");
            }
            var spawnPoint = Point(root, "Wejscie_Osiedle",
                new Vector3(spawn.Position.x, built.HeightAt(spawn.Position.x, spawn.Position.y) + 0.05f, spawn.Position.y), Yaw(spawn.Facing));

            // Wyjścia: pasy wzdłuż czterech krawędzi, z zapasem wysokości na cały teren.
            var strips = LocationLayout.EdgeExits(extent, EdgeExitWidth);
            if (LocationLayout.InsideAny(strips, spawn.Position)) Debug.LogWarning("[Strefa] Wejście do lokacji leży w pasie wyjścia.");
            float midY = (plan.MinHeight + plan.MaxHeight) / 2f, halfHeight = (plan.MaxHeight - plan.MinHeight) / 2f + 20f;
            var exits = new GameObject("Wyjscia").transform;
            exits.SetParent(root, false);
            foreach (var s in strips)
                Exit(exits, $"Wyjscie_{s.Name}", EdgeExitLabel, new Vector3(s.Center.x, midY, s.Center.y), s.HalfExtents, halfHeight);

            // NavMesh na terenie (kolidery: teren z drzewami, budynki) w obszarze osiedla, osłony przy budynkach.
            var navCenter = estate;
            var navSize = new Vector2(Mathf.Max(NavVolumeSize, estateMax.x - estateMin.x + 2f * PatrolMargin + 40f),
                Mathf.Max(NavVolumeSize, estateMax.y - estateMin.y + 2f * PatrolMargin + 40f));
            HeightRange(built, navCenter, navSize, out float lo, out float hi);
            var nav = new GameObject("Nawigacja_Osiedle").transform;
            nav.SetParent(root, false);
            var volumeCenter = new Vector3(navCenter.x, (lo + hi) / 2f, navCenter.y);
            var volumeSize = new Vector3(navSize.x, hi - lo + 20f, navSize.y);
            NavigationBaker.Bake(nav, volumeCenter, volumeSize, "Wyprawa_Osiedle", NavMeshCollectGeometry.PhysicsColliders, NavigationFolder);
            var cover = nav.gameObject.AddComponent<CoverSet>();
            var coverSize = new Vector3(estateMax.x - estateMin.x + 2f * PatrolMargin + 10f, volumeSize.y, estateMax.y - estateMin.y + 2f * PatrolMargin + 10f);
            cover.Points = NavigationBaker.BakeCover(volumeCenter, coverSize, 1f, 1.5f, built.HeightAt);

            var wounds = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var gear = MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white);
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));

            // Kurier: przy ścianie bloku najdalszego od wejścia, od strony wejścia; martwy od startu, z notatnikiem w kurtce.
            int courierBuilding = LocationLayout.ChooseCourierBuilding(rings, presets, spawn.Position);
            var place = LocationLayout.BesideWall(rings[courierBuilding], spawn.Position, 1.5f, rings);
            var courier = EnemyBuilder.Build("Kurier", "Kurier", CourierLoadout(catalog), catalog, wounds, K.Mannequin, gear, TestGymBuilder.GetOrCreateAvatar());
            courier.transform.SetParent(root, false);
            courier.transform.localPosition = new Vector3(place.Position.x, built.HeightAt(place.Position.x, place.Position.y), place.Position.y);
            courier.transform.localRotation = Quaternion.Euler(0f, Yaw(place.Facing), 0f);
            courier.gameObject.AddComponent<ExpeditionCorpse>();
            NavigationBaker.Exclude(courier.gameObject);

            // Banda: pętla wokół osiedla, start w punkcie pętli najbliższym wejścia (między wejściem a kurierem).
            var loop = LocationLayout.PatrolLoop(blocks, PatrolMargin);
            loop = LocationLayout.Rotate(loop, LocationLayout.NearestIndex(loop, spawn.Position));
            Vector3 OnGround(Vector2 p)
            {
                var q = new Vector3(p.x, built.HeightAt(p.x, p.y), p.y);
                if (NavMesh.SamplePosition(q, out var hit, 15f, NavMesh.AllAreas)) q = new Vector3(hit.position.x, built.HeightAt(hit.position.x, hit.position.z), hit.position.z);
                return q;
            }
            var route = loop.Select(OnGround).ToArray();
            var forward = route.Length > 1 ? route[1] - route[0] : Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            var right = new Vector3(forward.z, 0f, -forward.x);
            var members = new Vector3[4];
            for (int i = 0; i < members.Length; i++)
            {
                var at = route[0] + SquadToken.SpawnOffset(i, forward, right, 2.5f);
                members[i] = OnGround(new Vector2(at.x, at.z));
            }
            TestGymBuilder.BuildSquad(root, "Bandyci", "Herszt", "Bandyta", Strefa.Editor.Enemies.SquadDoctrineBuilder.GenerateBandits(),
                catalog.EnemyLoadout("loadout_enemy_bandit_gunman"), "akm", members, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 0, route,
                cover, catalog, wounds, gear, metal);

            float squadDistance = Vector2.Distance(new Vector2(route[0].x, route[0].z), spawn.Position);
            Debug.Log($"[Strefa] Lokacja: wejście ({spawn.Position.x:0}, {spawn.Position.y:0}), kurier ({place.Position.x:0}, {place.Position.y:0}) " +
                      $"przy budynku {courierBuilding}, banda {squadDistance:0} m od wejścia, osłon {cover.Points.Count}.");
            if (squadDistance < 80f) Debug.LogWarning("[Strefa] Banda startuje blisko wejścia do lokacji (mniej niż 80 m).");
            return spawnPoint;
        }

        /// <summary>Najniższa i najwyższa wysokość terenu w prostokącie (próbki co 5 m).</summary>
        private static void HeightRange(TopoMapBuild built, Vector2 center, Vector2 size, out float lo, out float hi)
        {
            lo = float.MaxValue; hi = float.MinValue;
            for (float x = center.x - size.x / 2f; x <= center.x + size.x / 2f; x += 5f)
                for (float z = center.y - size.y / 2f; z <= center.y + size.y / 2f; z += 5f)
                {
                    float h = built.HeightAt(x, z);
                    lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                }
        }

        /// <summary>Zestaw kuriera (asset w treści wyprawy): notatnik i dokumenty w kurtce, drobiazgi w spodniach.</summary>
        private static LoadoutDefinition CourierLoadout(ItemCatalog catalog)
        {
            ItemDefinition I(string id) => catalog.Get<ItemDefinition>(id);
            WearableDefinition W(string id) => catalog.Get<WearableDefinition>(id);
            var notebook = I(MvpContent.ObjectiveItemId);
            if (notebook == null) Debug.LogError($"[Strefa] Brak przedmiotu {MvpContent.ObjectiveItemId} w katalogu (ItemCatalogBuilder).");
            var loadout = ScriptableObject.CreateInstance<LoadoutDefinition>();
            loadout.name = "Loadout_Kurier";
            loadout.Entries = new List<LoadoutDefinition.Entry>
            {
                new LoadoutDefinition.Entry { Wearable = W("jacket"), Contents = new List<ItemDefinition> { notebook, I("documents"), I("matches") }.Where(x => x != null).ToList() },
                new LoadoutDefinition.Entry { Wearable = W("pants_cargo"), Contents = new List<ItemDefinition> { I("bandage"), I("lighter") }.Where(x => x != null).ToList() },
            };
            AssetDatabase.CreateAsset(loadout, $"{ContentFolder}/{loadout.name}.asset");
            return loadout;
        }

        // ───────────────────────────── Baza ─────────────────────────────

        /// <summary>
        /// Baza organizacji (greybox): plac 24 × 21 m w murze, stół odprawy (F), zbrojownia pod południowym murem, brama w północnym
        /// z podwórkiem za nią (wyjście na mapę). Gracz startuje na środku placu przodem do bramy.
        /// </summary>
        private static Transform BuildBase(ItemCatalog catalog)
        {
            var root = new GameObject("Baza").transform;
            root.position = BaseOrigin;
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var paper = Mat("Wyprawa_Mapa", new Color(0.85f, 0.80f, 0.65f));
            const float h = 3f, t = 0.3f;

            GreyboxFactory.Box("Podloga", root, new Vector3(0f, -0.1f, 6f), new Vector3(26f, 0.2f, 30f), K.Floor);
            GreyboxFactory.Box("Mur_S", root, new Vector3(0f, h / 2f, -8f), new Vector3(24f + t, h, t), K.Wall);
            GreyboxFactory.Box("Mur_W", root, new Vector3(-12f, h / 2f, 2.5f), new Vector3(t, h, 21f), K.Wall);
            GreyboxFactory.Box("Mur_E", root, new Vector3(12f, h / 2f, 2.5f), new Vector3(t, h, 21f), K.Wall);
            GreyboxFactory.Box("Mur_N_L", root, new Vector3(-7f, h / 2f, 13f), new Vector3(10f, h, t), K.Wall);
            GreyboxFactory.Box("Mur_N_R", root, new Vector3(7f, h / 2f, 13f), new Vector3(10f, h, t), K.Wall);
            GreyboxFactory.Box("Brama_Nadproze", root, new Vector3(0f, h - 0.2f, 13f), new Vector3(4f, 0.4f, t), K.Wall);
            // Podwórko za bramą (ogrodzone, żeby nie spaść z podłogi): całe jest wyjściem na mapę.
            GreyboxFactory.Box("Plot_W", root, new Vector3(-6f, 1f, 17f), new Vector3(t, 2f, 8f), wood);
            GreyboxFactory.Box("Plot_E", root, new Vector3(6f, 1f, 17f), new Vector3(t, 2f, 8f), wood);
            GreyboxFactory.Box("Plot_N", root, new Vector3(0f, 1f, 21f), new Vector3(12f + t, 2f, t), wood);
            Label(root, GateLabel, new Vector3(0f, h + 0.5f, 12.8f));
            Exit(root, "Wyjscie_Brama", GateLabel, new Vector3(0f, 0f, 17f), new Vector2(5.6f, 3.6f));

            // Stół odprawy: komponent na rodzicu, kolider na blacie (promień z oczu gracza trafia blat).
            var table = new GameObject("StolOdprawy").transform;
            table.SetParent(root, false);
            table.localPosition = new Vector3(-6f, 0f, 5f);
            table.gameObject.AddComponent<BriefingTable>().Label = "Stół odprawy";
            GreyboxFactory.Box("Blat", table, new Vector3(0f, 0.4f, 0f), new Vector3(2f, 0.8f, 1.1f), wood);
            GreyboxFactory.VisualBox("Mapa", table, new Vector3(0f, 0.805f, 0f), new Vector3(1.3f, 0.01f, 0.8f), Quaternion.Euler(0f, 8f, 0f), paper);
            Label(table, "Odprawa: F", new Vector3(0f, 1.7f, 0f));

            K.MarkStatic(root);
            K.BuildArmory(catalog, BaseOrigin + new Vector3(0f, 0f, -4f),
                K.ArmoryParts.Wardrobe | K.ArmoryParts.Weapons | K.ArmoryParts.Kit | K.ArmoryParts.Supplies);
            return Point(root, "Wejscie_Baza", new Vector3(0f, 0.02f, 1f), 0f);
        }

        // ───────────────────────────── Obóz ─────────────────────────────

        /// <summary>Polana 50 × 50 m z obozem z TestGym (ognisko, namiot, wejście; bez pól testowych), drzewa wokół, skraj = wyjście.</summary>
        private static Transform BuildCampArea()
        {
            var root = new GameObject("Polana").transform;
            root.position = CampOrigin;
            const float size = 50f, edge = 4f;
            GreyboxFactory.Box("Ziemia", root, new Vector3(0f, -0.1f, 0f), new Vector3(size, 0.2f, size), Mat("Wyprawa_Trawa", new Color(0.36f, 0.45f, 0.24f)));
            var trunk = Mat("Wyprawa_Pien", new Color(0.30f, 0.22f, 0.15f));
            var crown = Mat("Wyprawa_Korona", new Color(0.18f, 0.28f, 0.16f));
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f, r = 15f + (i * 7 % 5);
                var at = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (at.z < -12f && Mathf.Abs(at.x) < 6f) continue; // prześwit na południe, w stronę skraju
                GreyboxFactory.Box($"Drzewo_{i:00}_Pien", root, at + new Vector3(0f, 2f, 0f), new Vector3(0.4f, 4f, 0.4f), trunk);
                GreyboxFactory.VisualBox($"Drzewo_{i:00}_Korona", root, at + new Vector3(0f, 5.5f, 0f), new Vector3(3f, 3.5f, 3f), Quaternion.Euler(0f, i * 23f, 0f), crown);
            }
            K.MarkStatic(root);

            var camp = TestGymBuilder.BuildCamp(CampOrigin, testRoom: false);
            camp.SetParent(root, true);

            var exits = new GameObject("Wyjscia").transform;
            exits.SetParent(root, false);
            foreach (var s in LocationLayout.EdgeExits(size, edge))
                Exit(exits, $"Wyjscie_{s.Name}", CampExitLabel, new Vector3(s.Center.x - size / 2f, 0f, s.Center.y - size / 2f), s.HalfExtents);
            Label(root, CampExitLabel, new Vector3(0f, 2.2f, -size / 2f + edge + 1f), yaw: 180f);
            return Point(root, "Wejscie_Oboz", new Vector3(0f, 0.02f, -6f), 0f);
        }

        // ───────────────────────────── Zrzuty ─────────────────────────────

        /// <summary>Zrzuty otwartej sceny wyprawy: baza, obóz, wejście do lokacji, kurier z bliska, banda, osiedle z góry.</summary>
        public static void Capture(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var site = Object.FindFirstObjectByType<ExpeditionSite>();
            if (site == null) { Debug.LogError("[Strefa] Brak ExpeditionSite w scenie (zbuduj scenę wyprawy)."); return; }
            var views = new List<(string name, Vector3 pos, Vector3 target, bool fog)>();
            void Eye(string name, Transform t, float distance)
            {
                if (t == null) return;
                var eye = t.position + Vector3.up * 1.7f;
                views.Add((name, eye, eye + t.forward * distance, true));
            }
            if (site.BaseSpawn != null)
            {
                var b = site.BaseSpawn.position;
                views.Add(("01_baza", b + new Vector3(9f, 7f, -6f), b + new Vector3(-3f, 0.5f, 6f), true));
                Eye("02_baza_oczy", site.BaseSpawn, 10f);
            }
            if (site.CampSpawn != null)
            {
                var c = site.CampSpawn.position;
                views.Add(("03_oboz", c + new Vector3(5f, 3.5f, -4f), c + new Vector3(0f, 0.5f, 7f), true));
            }
            var location = site.Locations.Count > 0 ? site.Locations[0].Spawn : null;
            Eye("04_lokacja_wejscie", location, 60f);
            var courier = Object.FindFirstObjectByType<ExpeditionCorpse>();
            if (courier != null)
            {
                var p = courier.transform.position;
                views.Add(("05_kurier", p + courier.transform.forward * 3.5f + Vector3.up * 1.8f, p + Vector3.up * 0.9f, true));
                views.Add(("07_osiedle_z_gory", p + new Vector3(0f, 160f, -130f), p, false));
            }
            var squad = Object.FindFirstObjectByType<EnemySquad>();
            if (squad != null && squad.Members.Count > 0)
            {
                var center = Vector3.zero;
                foreach (var m in squad.Members) center += m.transform.position;
                center /= squad.Members.Count;
                var forward = squad.Members[0].transform.forward;
                views.Add(("06_banda", center + forward * 10f + Vector3.up * 3f, center + Vector3.up * 1f, true));
            }

            var terrain = Object.FindFirstObjectByType<Terrain>();
            float treeDistance = terrain != null ? terrain.treeDistance : 0f;
            if (terrain != null) terrain.treeDistance = 2000f;
            bool fog = RenderSettings.fog;
            var camGo = new GameObject("ZrzutKamera");
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 2000f;
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 70f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            foreach (var v in views)
            {
                camGo.transform.position = v.pos;
                camGo.transform.rotation = Quaternion.LookRotation(v.target - v.pos, Vector3.up);
                RenderSettings.fog = fog && v.fog;
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, v.name + ".png"), tex.EncodeToPNG());
            }
            RenderSettings.fog = fog;
            if (terrain != null) terrain.treeDistance = treeDistance;
            cam.targetTexture = null;
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log($"[Strefa] Zrzuty sceny wyprawy: {views.Count} → {outDir}");
        }

        private static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
