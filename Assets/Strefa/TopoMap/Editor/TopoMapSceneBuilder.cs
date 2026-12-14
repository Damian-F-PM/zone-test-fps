using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strefa.TopoMap
{
    /// <summary>
    /// Scena „Teren”: teren Unity z mapy topograficznej (GeoJSON z QGIS w <c>TopoMap/Maps/&lt;mapa&gt;</c>), bryły budynków,
    /// woda, las i obserwator (<see cref="TerrainWalker"/>) na pierwszej drodze. Moduł jest niezależny od scen testowych:
    /// nie używa gracza ani zasobów TestGym i nie wchodzi do ich odcisku. Logika rzeźby jest w <see cref="TopoTerrainPlanner"/>, tu tylko przeniesienie
    /// wyniku do obiektów Unity. Scena i teren są pochodną plików mapy (kilka MB), więc nie trafiają do repo
    /// (<c>.gitignore</c>), tylko budują się z menu.
    /// </summary>
    public static class TopoMapSceneBuilder
    {
        public const string MapsFolder = "Assets/Strefa/TopoMap/Maps";
        public const string GeneratedFolder = "Assets/Strefa/TopoMap/Generated";
        public const string ScenePath = "Assets/Strefa/TopoMap/Scenes/Teren.unity";
        public const string DefaultMap = "Przyklad";

        private static readonly Color[] LayerColors =
        {
            new Color(0.42f, 0.55f, 0.27f), // trawa
            new Color(0.27f, 0.30f, 0.17f), // ściółka
            new Color(0.25f, 0.25f, 0.27f), // asfalt
            new Color(0.47f, 0.38f, 0.26f), // ziemia
            new Color(0.50f, 0.48f, 0.45f), // skała
        };

        private static readonly string[] LayerNames = { "Trawa", "Sciolka", "Asfalt", "Ziemia", "Skala" };

        [MenuItem("Strefa/Teren/Zbuduj teren z mapy (Przyklad)", priority = 1)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(DefaultMap);
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Strefa/Teren/Zbuduj teren z wybranej mapy…", priority = 2)]
        public static void BuildChosenFromMenu()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder mapy (pliki GeoJSON)", MapsFolder, "");
            if (string.IsNullOrEmpty(folder)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(Path.GetFileName(folder.TrimEnd('/', '\\')), folder);
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>
        /// Budowa mapy przykładowej i zrzuty bez okna:
        /// <c>Unity.exe -batchmode -projectPath … -executeMethod Strefa.TopoMap.TopoMapSceneBuilder.CaptureBatch -zrzuty C:\claude\zrzuty_teren -quit</c>.
        /// Widoki: z lotu ptaka nad rogiem mapy, z góry, z oczu gracza na starcie.
        /// </summary>
        public static void CaptureBatch()
        {
            string outDir = Arg("-zrzuty") ?? Path.GetFullPath("Zrzuty/Teren");
            string mapName = Arg("-mapa") ?? DefaultMap;
            Build(mapName);
            Capture(outDir);
        }

        [MenuItem("Strefa/Teren/Zrzuty terenu (otwarta scena Teren)", priority = 3)]
        public static void CaptureFromMenu() => Capture(Path.GetFullPath("Zrzuty/Teren"));

        public static void Capture(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var terrain = Object.FindFirstObjectByType<Terrain>();
            if (terrain == null) { Debug.LogError("[Strefa] Brak terenu w scenie."); return; }
            var size = terrain.terrainData.size;
            var origin = terrain.transform.position;
            var player = Object.FindFirstObjectByType<TerrainWalker>();
            Vector3 center = origin + new Vector3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f);

            var views = new List<(string name, Vector3 pos, Vector3 target, float fov)>
            {
                ("01_lot_ptaka", origin + new Vector3(-size.x * 0.15f, size.y + size.x * 0.35f, -size.z * 0.15f), center, 55f),
                ("02_z_gory", origin + new Vector3(size.x * 0.5f, size.y + size.x * 1.05f, size.z * 0.5f), center - Vector3.up * 1000f, 55f),
            };
            if (player != null)
            {
                Vector3 eye = player.transform.position + Vector3.up * 1.7f; // jak Oko obserwatora
                views.Add(("03_oczy_gracza_na_srodek", eye, new Vector3(center.x, eye.y, center.z), 75f));
                views.Add(("04_oczy_gracza_wstecz", eye, eye + (eye - new Vector3(center.x, eye.y, center.z)), 75f));
            }

            bool fog = RenderSettings.fog;
            float treeDistance = terrain.treeDistance, basemap = terrain.basemapDistance;
            float pixelError = terrain.heightmapPixelError;
            terrain.treeDistance = 3000f;
            terrain.basemapDistance = 3000f;
            terrain.heightmapPixelError = 1f;
            var camGo = new GameObject("ZrzutKamera");
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 4000f;
            cam.nearClipPlane = 0.1f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            foreach (var v in views)
            {
                camGo.transform.position = v.pos;
                camGo.transform.rotation = Quaternion.LookRotation(v.target - v.pos, Mathf.Abs((v.target - v.pos).normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
                cam.fieldOfView = v.fov;
                RenderSettings.fog = fog && v.name.Contains("oczy"); // widoki z góry bez mgły, z oczu gracza jak w grze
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
            terrain.treeDistance = treeDistance;
            terrain.basemapDistance = basemap;
            terrain.heightmapPixelError = pixelError;
            cam.targetTexture = null;
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log($"[Strefa] Zrzuty terenu: {views.Count} → {outDir}");
        }

        private static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        private static string _materialFolder = GeneratedFolder;

        /// <summary>Materiał terenu w folderze mapy (poza repo), nie we wspólnym Generated/Materials.</summary>
        private static Material Mat(string name, Color color)
        {
            string path = $"{_materialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Wczytuje wszystkie *.geojson z folderu; warstwa = nazwa pliku.</summary>
        public static TopoMapSource LoadMap(string folder)
        {
            var features = new List<MapFeature>();
            foreach (var path in Directory.GetFiles(folder, "*.geojson").OrderBy(p => p))
                features.AddRange(GeoJsonReader.Read(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path)));
            return TopoMapSource.Build(features);
        }

        public static Scene Build(string mapName, string folder = null)
        {
            string source = folder ?? $"{MapsFolder}/{mapName}";
            if (!Directory.Exists(source)) throw new DirectoryNotFoundException($"Brak folderu mapy {source}");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Slonce").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.50f);
            ApplyFog();

            var built = BuildInto(mapName, null, $"{GeneratedFolder}/{mapName}", folder);
            var plan = built.Plan;
            CreateWalker(plan);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Strefa] Teren z mapy {mapName}: {plan.Heights.Size} px, komórka {plan.Heights.Cell:0.##} m, " +
                      $"wysokości {plan.MinHeight:0.#}–{plan.MaxHeight:0.#} m, drzew {plan.Trees.Count}, budynków {plan.Buildings.Count}, " +
                      $"{watch.Elapsed.TotalSeconds:0.#} s → {ScenePath}");
            return scene;
        }

        /// <summary>Mgła terenu (liniowa 250–1400 m): widoki z oczu gracza jak w grze.</summary>
        public static void ApplyFog()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.64f, 0.66f);
            RenderSettings.fogStartDistance = 250f;
            RenderSettings.fogEndDistance = 1400f;
        }

        /// <summary>
        /// Teren, bryły budynków i woda z mapy <paramref name="mapName"/> w otwartej scenie, pod <paramref name="parent"/> (null: korzeń sceny),
        /// róg mapy (0, 0) w początku układu rodzica. Assety (TerrainData, warstwy, drzewa, siatki) w <paramref name="outFolder"/>,
        /// czyszczonym na starcie. Bez światła, mgły, obserwatora i zapisu sceny: to robi wołający (scena „Teren”, scena wyprawy).
        /// </summary>
        public static TopoMapBuild BuildInto(string mapName, Transform parent, string outFolder, string folder = null)
        {
            folder = folder ?? $"{MapsFolder}/{mapName}";
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException($"Brak folderu mapy {folder}");
            var map = LoadMap(folder);
            var plan = TopoTerrainPlanner.Plan(map);
            foreach (var w in plan.Warnings) Debug.LogWarning($"[Strefa] Mapa {mapName}: {w}");

            if (AssetDatabase.IsValidFolder(outFolder)) AssetDatabase.DeleteAsset(outFolder);
            Directory.CreateDirectory(outFolder);
            AssetDatabase.Refresh();
            _materialFolder = outFolder;

            var root = new GameObject($"Teren_{mapName}").transform;
            root.SetParent(parent, false);
            var terrain = CreateTerrain(plan, mapName, outFolder);
            terrain.transform.SetParent(root, false);
            CreateBuildings(plan, root, outFolder);
            CreateWater(plan, root, outFolder);
            foreach (var t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return new TopoMapBuild { Source = map, Plan = plan, Root = root, Terrain = terrain };
        }

        /// <summary>Obserwator na pierwszej drodze, patrzy wzdłuż niej (zamiast gracza gry).</summary>
        private static void CreateWalker(TopoTerrainResult plan)
        {
            var go = new GameObject("Obserwator");
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.slopeLimit = 45f;
            controller.stepOffset = 0.4f;
            float y = (float)plan.Heights.Sample(plan.Spawn) + 0.2f;
            go.transform.position = new Vector3((float)plan.Spawn.X, y, (float)plan.Spawn.Y);
            var eye = new GameObject("Oko") { tag = "MainCamera" };
            eye.transform.SetParent(go.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            var cam = eye.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            eye.AddComponent<AudioListener>();
            go.AddComponent<TerrainWalker>().Eye = eye.transform;
        }

        // ───────────────────────────── Teren ─────────────────────────────

        private static Terrain CreateTerrain(TopoTerrainResult plan, string mapName, string outFolder)
        {
            int res = plan.Heights.Size;
            float extent = (float)plan.Extent;
            float range = Mathf.Max(1f, plan.MaxHeight - plan.MinHeight);

            var data = new TerrainData { heightmapResolution = res };
            // Asset przed mapami warstw: tekstury splatu są podzasobami TerrainData i muszą się zapisać razem z nim.
            AssetDatabase.CreateAsset(data, $"{outFolder}/Teren.asset");
            data.size = new Vector3(extent, range, extent);
            var heights = new float[res, res];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                    heights[y, x] = (plan.Heights[x, y] - plan.MinHeight) / range;
            data.SetHeights(0, 0, heights);

            data.terrainLayers = CreateLayers(outFolder);
            data.alphamapResolution = plan.SplatSize;
            data.SetAlphamaps(0, 0, plan.Splat);
            data.baseMapResolution = Mathf.Min(1024, plan.SplatSize);

            data.treePrototypes = new[]
            {
                new TreePrototype { prefab = CreateTreePrefab(outFolder, "Sosna", conifer: true) },
                new TreePrototype { prefab = CreateTreePrefab(outFolder, "Lisciaste", conifer: false) },
            };
            var trees = new List<TreeInstance>(plan.Trees.Count);
            foreach (var t in plan.Trees)
            {
                float h = ((float)plan.Heights.Sample(t.Position) - plan.MinHeight) / range;
                trees.Add(new TreeInstance
                {
                    position = new Vector3((float)(t.Position.X / plan.Extent), h, (float)(t.Position.Y / plan.Extent)),
                    prototypeIndex = t.Kind,
                    widthScale = t.Scale,
                    heightScale = t.Scale,
                    color = Color.white,
                    lightmapColor = Color.white,
                    rotation = (float)(t.Position.X * 12.9898 + t.Position.Y * 78.233) % (2 * Mathf.PI),
                });
            }
            data.SetTreeInstances(trees.ToArray(), snapToHeightmap: true);
            EditorUtility.SetDirty(data);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Teren";
            go.transform.position = new Vector3(0f, plan.MinHeight, 0f);
            var terrain = go.GetComponent<Terrain>();
            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (shader != null)
            {
                var mat = new Material(shader) { name = "Teren_Lit" };
                AssetDatabase.CreateAsset(mat, $"{outFolder}/Teren_Lit.mat");
                terrain.materialTemplate = mat;
            }
            terrain.treeDistance = 900f;
            terrain.treeBillboardDistance = 250f;
            terrain.heightmapPixelError = 4f;
            return terrain;
        }

        private static TerrainLayer[] CreateLayers(string outFolder)
        {
            var layers = new TerrainLayer[LayerColors.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                // Mała tekstura z szumem w kolorze warstwy: bez obcych tekstur, a powierzchnia nie jest płaską plamą.
                var tex = new Texture2D(16, 16, TextureFormat.RGBA32, true) { name = $"Teren_{LayerNames[i]}", filterMode = FilterMode.Point };
                var rng = new System.Random(i * 97 + 13);
                var px = new Color[16 * 16];
                for (int p = 0; p < px.Length; p++)
                {
                    float k = 0.85f + (float)rng.NextDouble() * 0.3f;
                    px[p] = new Color(LayerColors[i].r * k, LayerColors[i].g * k, LayerColors[i].b * k, 0f); // alfa = gładkość w URP Terrain Lit: matowo
                }
                tex.SetPixels(px);
                tex.Apply();
                AssetDatabase.CreateAsset(tex, $"{outFolder}/Teren_{LayerNames[i]}_tex.asset");
                var layer = new TerrainLayer { name = LayerNames[i], diffuseTexture = tex, tileSize = new Vector2(3f, 3f), smoothness = 0f, metallic = 0f };
                AssetDatabase.CreateAsset(layer, $"{outFolder}/Teren_{LayerNames[i]}.terrainlayer");
                layers[i] = layer;
            }
            return layers;
        }

        /// <summary>Drzewo PSX: jedna siatka (pień + korona: stożki sosny albo bryła liściastego), dwa materiały, kolizja pnia.</summary>
        private static GameObject CreateTreePrefab(string outFolder, string name, bool conifer)
        {
            var verts = new List<Vector3>();
            var trunk = new List<int>();
            var crown = new List<int>();
            AddCone(verts, trunk, 0f, 0.18f, 0.14f, conifer ? 2.5f : 3.0f, 6);
            if (conifer)
            {
                AddCone(verts, crown, 1.8f, 2.0f, 0f, 6.0f, 7);
                AddCone(verts, crown, 4.2f, 1.5f, 0f, 8.5f, 7);
                AddCone(verts, crown, 6.4f, 1.0f, 0f, 10.0f, 7);
            }
            else
            {
                AddBlob(verts, crown, new Vector3(0f, 5.2f, 0f), new Vector3(2.6f, 2.4f, 2.6f));
            }
            var mesh = new Mesh { name = $"{name}_mesh" };
            mesh.SetVertices(verts);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunk, 0);
            mesh.SetTriangles(crown, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{outFolder}/{name}_mesh.asset");

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                Mat("Teren_Pien", new Color(0.30f, 0.22f, 0.15f)),
                Mat(conifer ? "Teren_Iglaste" : "Teren_Lisciaste",
                    conifer ? new Color(0.16f, 0.26f, 0.15f) : new Color(0.27f, 0.38f, 0.17f)),
            };
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.2f;
            col.height = 3f;
            col.center = new Vector3(0f, 1.5f, 0f);
            string path = $"{outFolder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Stożek ścięty (r1 = 0: szpic) z płaskimi ścianami (osobne wierzchołki na ścianę, wygląd PSX).</summary>
        private static void AddCone(List<Vector3> v, List<int> tris, float y0, float r0, float r1, float y1, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var b0 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                var b1 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                var t0 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                var t1 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                int s = v.Count;
                v.Add(b0); v.Add(b1); v.Add(t1); v.Add(t0);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
                tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
                if (r0 > 0.5f)
                {
                    // Spód korony.
                    int c = v.Count;
                    v.Add(new Vector3(0f, y0, 0f)); v.Add(b0); v.Add(b1);
                    tris.Add(c); tris.Add(c + 1); tris.Add(c + 2);
                }
            }
        }

        /// <summary>Korona liściastego: ośmiościan rozpięty na <paramref name="r"/>, płaskie ściany.</summary>
        private static void AddBlob(List<Vector3> v, List<int> tris, Vector3 c, Vector3 r)
        {
            var top = c + new Vector3(0f, r.y, 0f);
            var bottom = c - new Vector3(0f, r.y * 0.7f, 0f);
            const int sides = 6;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = c + new Vector3(Mathf.Cos(a0) * r.x, 0f, Mathf.Sin(a0) * r.z);
                var p1 = c + new Vector3(Mathf.Cos(a1) * r.x, 0f, Mathf.Sin(a1) * r.z);
                int s = v.Count;
                v.Add(top); v.Add(p1); v.Add(p0);
                v.Add(bottom); v.Add(p0); v.Add(p1);
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s + 3); tris.Add(s + 4); tris.Add(s + 5);
            }
        }

        // ───────────────────────────── Budynki ─────────────────────────────

        private static void CreateBuildings(TopoTerrainResult plan, Transform root, string outFolder)
        {
            if (plan.Buildings.Count == 0) return;
            var group = new GameObject("Budynki").transform;
            group.SetParent(root, false);
            Mesh container = null;
            string path = $"{outFolder}/Budynki.asset";
            for (int i = 0; i < plan.Buildings.Count; i++)
            {
                var b = plan.Buildings[i];
                var mesh = BuildingMesh(b, $"Budynek_{i:000}_{(string.IsNullOrEmpty(b.Preset) ? "bez_presetu" : b.Preset)}");
                if (container == null) { AssetDatabase.CreateAsset(mesh, path); container = mesh; }
                else AssetDatabase.AddObjectToAsset(mesh, container);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = BuildingMaterial(b.Preset);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        private static Material BuildingMaterial(string preset)
        {
            switch ((preset ?? "").ToLowerInvariant())
            {
                case "blok_wielka_plyta": return Mat("Teren_Budynek_Plyta", new Color(0.66f, 0.65f, 0.62f));
                case "koszary": return Mat("Teren_Budynek_Koszary", new Color(0.66f, 0.60f, 0.48f));
                case "magazyn": return Mat("Teren_Budynek_Magazyn", new Color(0.40f, 0.42f, 0.40f));
                case "dom": return Mat("Teren_Budynek_Dom", new Color(0.78f, 0.74f, 0.68f));
                default: return Mat("Teren_Budynek", new Color(0.60f, 0.60f, 0.60f));
            }
        }

        /// <summary>Bryła z obrysu: ściany (płaskie, normalne na zewnątrz) i dach z triangulacji obrysu.</summary>
        public static Mesh BuildingMesh(BuildingSpec b, string name)
        {
            var ring = b.Footprint;
            if (Geometry2D.SignedArea(ring) < 0) { ring = new List<Vec2>(ring); ring.Reverse(); } // przeciwnie do wskazówek
            float y0 = (float)b.BaseHeight, y1 = (float)(b.BaseHeight + b.Height);
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < ring.Count; i++)
            {
                Vec2 a = ring[i], c = ring[(i + 1) % ring.Count];
                int s = v.Count;
                v.Add(new Vector3((float)a.X, y0, (float)a.Y));
                v.Add(new Vector3((float)c.X, y0, (float)c.Y));
                v.Add(new Vector3((float)c.X, y1, (float)c.Y));
                v.Add(new Vector3((float)a.X, y1, (float)a.Y));
                // Obrys przeciwnie do wskazówek (patrząc z góry na X/Z): zewnętrzna strona ściany jest po prawej od krawędzi.
                t.Add(s); t.Add(s + 2); t.Add(s + 1);
                t.Add(s); t.Add(s + 3); t.Add(s + 2);
            }
            var roof = Geometry2D.Triangulate(ring);
            int r0 = v.Count;
            foreach (var p in ring) v.Add(new Vector3((float)p.X, y1, (float)p.Y));
            for (int i = 0; i < roof.Count; i += 3)
            {
                // Triangulacja jest przeciwnie do wskazówek w X/Y mapy; w Unity (X/Z, patrząc z góry) odwracamy kolejność.
                t.Add(r0 + roof[i]); t.Add(r0 + roof[i + 2]); t.Add(r0 + roof[i + 1]);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ───────────────────────────── Woda ─────────────────────────────

        private static void CreateWater(TopoTerrainResult plan, Transform root, string outFolder)
        {
            if (plan.Lakes.Count == 0 && plan.Rivers.Count == 0) return;
            var group = new GameObject("Woda").transform;
            group.SetParent(root, false);
            var material = Mat("Teren_Woda", new Color(0.16f, 0.24f, 0.26f));
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.85f);
            Mesh container = null;
            string path = $"{outFolder}/Woda.asset";
            void Add(Mesh m)
            {
                if (container == null) { AssetDatabase.CreateAsset(m, path); container = m; }
                else AssetDatabase.AddObjectToAsset(m, container);
                var go = new GameObject(m.name);
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            for (int i = 0; i < plan.Lakes.Count; i++)
            {
                var lake = plan.Lakes[i];
                var ring = lake.Rings[0];
                var tris = Geometry2D.Triangulate(ring);
                var v = ring.Select(p => new Vector3((float)p.X, (float)lake.Level, (float)p.Y)).ToList();
                var t = new List<int>();
                for (int k = 0; k < tris.Count; k += 3) { t.Add(tris[k]); t.Add(tris[k + 2]); t.Add(tris[k + 1]); }
                var m = new Mesh { name = $"Jezioro_{i:00}" };
                m.SetVertices(v);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                Add(m);
            }

            for (int i = 0; i < plan.Rivers.Count; i++)
            {
                var r = plan.Rivers[i];
                var v = new List<Vector3>();
                var t = new List<int>();
                for (int k = 0; k < r.Points.Count; k++)
                {
                    Vec2 prev = r.Points[Mathf.Max(0, k - 1)], next = r.Points[Mathf.Min(r.Points.Count - 1, k + 1)];
                    Vec2 d = next - prev;
                    double len = d.Length;
                    if (len < 1e-6) len = 1;
                    var n = new Vec2(-d.Y / len, d.X / len) * (r.Width * 0.5);
                    Vec2 a = r.Points[k] + n, b = r.Points[k] - n;
                    float y = (float)r.Levels[k];
                    v.Add(new Vector3((float)a.X, y, (float)a.Y));
                    v.Add(new Vector3((float)b.X, y, (float)b.Y));
                    if (k == 0) continue;
                    int s = v.Count - 4;
                    // Normalna w górę bez względu na kierunek rysowania: kolejność sprawdzana po iloczynie wektorowym.
                    var p0 = v[s]; var p1 = v[s + 1]; var p2 = v[s + 2];
                    bool up = Vector3.Cross(p2 - p0, p1 - p0).y > 0;
                    if (up) { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s + 1); t.Add(s + 2); t.Add(s + 3); }
                    else { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s + 1); t.Add(s + 3); t.Add(s + 2); }
                }
                var m = new Mesh { name = $"Rzeka_{i:00}" };
                m.SetVertices(v);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                Add(m);
            }
        }
    }

    /// <summary>Wynik <see cref="TopoMapSceneBuilder.BuildInto"/>: mapa źródłowa (drogi, warstwy), plan terenu (budynki, start), obiekty w scenie.</summary>
    public sealed class TopoMapBuild
    {
        public TopoMapSource Source;
        public TopoTerrainResult Plan;
        public Transform Root;
        public Terrain Terrain;

        /// <summary>Wysokość terenu (m, w układzie rodzica korzenia) w punkcie mapy x (wschód), z (północ).</summary>
        public float HeightAt(float x, float z) => (float)Plan.Heights.Sample(new Vec2(x, z));

        /// <summary>Linie dróg (wszystkie części) w metrach mapy.</summary>
        public IEnumerable<List<Vec2>> Roads() =>
            Source.Layer(TopoLayers.Roads).Where(f => f.Kind == FeatureKind.Line).SelectMany(f => f.Parts).Where(p => p.Count >= 2);
    }
}
