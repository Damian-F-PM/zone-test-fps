using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strefa.Debugging;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Wspólne klocki scen testowych (TestGym, Strzelnica, Tor przeszkód): światło, napisy, pola przeniesienia, tor strzelecki,
    /// tor przeszkód, zbrojownia, stół z opaskami i gracz. Każda scena składa się z tych samych funkcji, więc stanowiska
    /// i gracz nie rozjeżdżają się między scenami: zmiana tutaj trafia do wszystkich po przebudowie.
    /// </summary>
    public static class TestSceneKit
    {
        public static Material Wall, Floor, Accent, Target, Mannequin;

        /// <summary>Punkt startu zbrojowni za graczem (front w stronę startu w 0,0,0).</summary>
        public static readonly Vector3 ArmoryOrigin = new Vector3(0f, 0f, -4f);

        /// <summary>Części zbrojowni do postawienia w scenie.</summary>
        [Flags]
        public enum ArmoryParts
        {
            None = 0,
            Wardrobe = 1,
            Mirror = 2,
            Weapons = 4,
            Kit = 8,
            Supplies = 16,
            Molle = 32,
            All = Wardrobe | Mirror | Weapons | Kit | Supplies | Molle,
        }

        /// <summary>Pełna skrzynka zbrojowni: narzędzia, leki, dokumenty, przetrwanie, amunicja (magazynki do wszystkich broni dochodzą same).</summary>
        public static readonly string[] AllSupplies =
        {
            "lockpick_set", "crowbar_short", "rope_15", "rope_30", "gloves_work",
            "bandage", "tourniquet", "splint", "painkillers", "stimulant", "gauze", "antiseptic",
            "documents", "passport", "map_local", "notes",
            "lighter", "matches", "knife_folding", "water_bottle", "food_can",
            "thermos", "mug", "hatchet", "sleeping_pad", "sleeping_bag",
            "wrist_watch", "wrist_compass",
            "mag_stanag30", "ammo_556_loose", "ammo_can", "grenade_frag",
            "organizer_pouch", "organizer_medkit", "organizer_clothes", "organizer_cover",
        };

        /// <summary>Nowa pusta scena ze słońcem i światłem otoczenia; ładuje materiały greyboxu.</summary>
        public static Scene NewScene()
        {
            ProjectSetup.EnsureRenderPipeline();
            Wall = MaterialLibrary.GetOrCreate("Greybox_Wall", new Color(0.62f, 0.62f, 0.62f));
            Floor = MaterialLibrary.GetOrCreate("Greybox_Floor", new Color(0.38f, 0.38f, 0.40f));
            Accent = MaterialLibrary.GetOrCreate("Greybox_Accent", new Color(0.85f, 0.75f, 0.35f));
            Target = MaterialLibrary.GetOrCreate("Greybox_Target", new Color(0.80f, 0.22f, 0.18f));
            Mannequin = MaterialLibrary.GetOrCreate("Greybox_Mannequin", new Color(0.90f, 0.50f, 0.20f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.50f);
            return scene;
        }

        /// <summary>Zapisuje scenę i dopisuje ją do Build Settings (<paramref name="first"/>: na początek listy, czyli scena startowa).</summary>
        public static void SaveScene(Scene scene, string path, bool first = false)
        {
            new GameObject("DebugOverlay").AddComponent<DebugOverlay>();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            EditorSceneManager.SaveScene(scene, path);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == path))
            {
                var entry = new EditorBuildSettingsScene(path, true);
                if (first) scenes.Insert(0, entry); else scenes.Add(entry);
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Statyczne (batching, GI) wszystko pod <paramref name="level"/> poza obiektami ruchomymi.</summary>
        public static void MarkStatic(Transform level, IEnumerable<GameObject> moving = null)
        {
            foreach (var t in level.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            if (moving == null) return;
            foreach (var m in moving)
                foreach (var t in m.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        public static Transform Group(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        public static void Label(Transform parent, string text, Vector3 localPosition, float size = 0.1f)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = size;
            mesh.fontSize = 48;
            mesh.color = Color.white;
        }

        /// <summary>Pole przeniesienia: wejście na nie przenosi gracza do <paramref name="target"/>.</summary>
        public static void Pad(Transform parent, string name, Vector3 center, Transform target, Material material, string label)
        {
            var pad = GreyboxFactory.VisualBox(name, parent, center, new Vector3(1.0f, 0.02f, 1.0f), Quaternion.identity, material);
            var tp = pad.AddComponent<TestTeleportPad>();
            tp.Target = target;
            tp.Radius = 0.5f;
            Label(pad.transform.parent, label, center + new Vector3(0f, 0.6f, 0f));
        }

        private static Transform Point(Transform parent, string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        // ───────────────────────────── Strzelnica ─────────────────────────────

        /// <summary>
        /// Tor strzelecki wzdłuż +Z od startu (0,0,0): ściany 2 m po bokach (±5 m), kulochwyt, ława przed startem i tarcze 1 × 1 m
        /// z punktem celowania, rozstawione w poprzek toru. Tarcze zostawiają ślady trafień. Zwraca tarczę
        /// <paramref name="groupDistance"/> (rozrzut serii w panelu strojenia, F1).
        /// </summary>
        public static RangeTarget BuildRangeLane(Transform g, float[] distances, float groupDistance)
        {
            float length = distances.Max() + 6f;
            GreyboxFactory.Box("Wall_L", g, new Vector3(-5f, 1f, length / 2f), new Vector3(0.2f, 2f, length), Wall);
            GreyboxFactory.Box("Wall_R", g, new Vector3(5f, 1f, length / 2f), new Vector3(0.2f, 2f, length), Wall);
            GreyboxFactory.Box("Backstop", g, new Vector3(0f, 2.5f, length), new Vector3(10f, 5f, 0.5f), Wall);
            GreyboxFactory.Box("Bench", g, new Vector3(0f, 0.45f, 1.2f), new Vector3(2f, 0.9f, 0.6f), Wall);

            RangeTarget group = null;
            for (int i = 0; i < distances.Length; i++)
            {
                float d = distances[i];
                var t = Group(g, $"Target_{d:0}m", new Vector3((i - (distances.Length - 1) / 2f) * 2f, 0f, d));
                GreyboxFactory.Box("Post", t, new Vector3(0f, 0.4f, 0f), new Vector3(0.05f, 0.8f, 0.05f), Wall);
                var plate = GreyboxFactory.Box("Plate", t, new Vector3(0f, 1.5f, 0f), new Vector3(1f, 1f, 0.05f), Target);
                GreyboxFactory.VisualBox("AimPoint", t, new Vector3(0f, 1.5f, -0.0255f), new Vector3(0.1f, 0.1f, 0.001f), Quaternion.identity, Wall);
                var target = t.gameObject.AddComponent<RangeTarget>();
                target.Label = $"{d:0} m";
                target.Plate = plate.GetComponent<Renderer>();
                target.ShowHoles = true;
                Label(t, $"{d:0} m", new Vector3(0f, 2.3f, 0f));
                if (Mathf.Approximately(d, groupDistance)) group = target;
            }
            return group;
        }

        // ───────────────────────────── Tor przeszkód ─────────────────────────────

        /// <summary>
        /// Tor przeszkód z zadaniem: przejdź na koniec z plecakiem. Murek i barierka (przeskok), skrzynia i mur (wejście, podciągnięcie),
        /// płot 2 m (górą; duży plecak trzeba przerzucić, B przy płocie), ściana z przepustem 0,55 m i dziurą 0,8 m (tylko leżąc;
        /// zahaczanie sprzętem na razie wyłączone, <see cref="Strefa.Player.EnvelopeSettings.GearCatches"/>), na końcu uskoki 2 m i 3,2 m (twarde lądowanie).
        /// Decyzja gracza: jaką drogą i z czym przejść — zdjąć plecak, przerzucić, zostawić czy obejść.
        /// Tor biegnie wzdłuż +Z lokalnie, start w (5, 0, −3). <paramref name="spawnPad"/> (świat, opcjonalnie): pole przeniesienia na start toru;
        /// <paramref name="returnTo"/> (świat): dokąd przenosi pole na końcu toru.
        /// </summary>
        public static void BuildObstacleCourse(Transform g, Vector3? spawnPad, Vector3 returnTo)
        {
            var concrete = MaterialLibrary.GetOrCreate("Greybox_Concrete", new Color(0.52f, 0.52f, 0.50f));
            var fence = MaterialLibrary.GetOrCreate("Greybox_Fence", new Color(0.45f, 0.48f, 0.42f));
            var crate = MaterialLibrary.GetOrCreate("Greybox_Crate", new Color(0.50f, 0.40f, 0.26f));
            var padMat = MaterialLibrary.GetOrCreate("Greybox_Pad", new Color(0.25f, 0.55f, 0.85f));
            Label(g, "ZADANIE: przejdź tor do końca razem z plecakiem (F9 zmienia plecak; ALICE i Bundeswehra to duże).\n" +
                "Spacja: skok / przeskok / wspięcie. C kucanie, Z leżenie. B przy płocie: przerzuć plecak. Leżąc B: plecak przed sobą, G: zostaw.",
                new Vector3(5f, 2.6f, -1.5f));

            // 1–2. Przeskoki: murek 0,6 m i barierka 1 m.
            GreyboxFactory.Box("LowWall_0.6m", g, new Vector3(5f, 0.3f, 3f), new Vector3(10f, 0.6f, 0.25f), concrete);
            Label(g, "Murek 0,6 m: spacja (przeskok)", new Vector3(5f, 1.3f, 2.6f));
            GreyboxFactory.Box("Rail_1.0m", g, new Vector3(5f, 0.5f, 7f), new Vector3(10f, 1.0f, 0.1f), fence);
            Label(g, "Barierka 1 m: przeskok z bronią w rękach", new Vector3(5f, 1.6f, 6.7f));

            // 3. Skrzynia 1 m (wejście) i mur 1,9 m (podciągnięcie, broń na pas).
            GreyboxFactory.Box("Crate_1.0m", g, new Vector3(2.5f, 0.5f, 11.75f), new Vector3(5f, 1.0f, 1.5f), crate);
            Label(g, "Skrzynia 1 m: wejście", new Vector3(2.5f, 1.6f, 10.9f));
            GreyboxFactory.Box("Wall_1.9m", g, new Vector3(7.5f, 0.95f, 12f), new Vector3(5f, 1.9f, 2f), concrete);
            Label(g, "Mur 1,9 m: podciągnięcie (nie z dużym plecakiem)", new Vector3(7.5f, 2.3f, 10.9f));

            // 4. Płot przez całą szerokość toru.
            GreyboxFactory.Box("Fence_2m", g, new Vector3(5f, TestGymLayout.FenceHeight / 2f, 17f), new Vector3(14f, TestGymLayout.FenceHeight, 0.08f), fence);
            Label(g, "Płot 2 m: spacja (przejście górą). B: przerzuć plecak (duży plecak albo za ciężko: trzeba)", new Vector3(5f, 2.4f, 16.8f));

            // 5. Ściana 2,4 m (za wysoka na wspinanie) z przepustem i dziurą.
            const float wallZ = 22f, wallH = 2.4f, wallT = 0.2f;
            float ch = TestGymLayout.CulvertHeight, hh = TestGymLayout.FenceHoleHeight;
            GreyboxFactory.Box("Wall_Left", g, new Vector3(-0.6f, wallH / 2f, wallZ), new Vector3(2.8f, wallH, wallT), concrete);
            GreyboxFactory.Box("Wall_Middle", g, new Vector3(4.35f, wallH / 2f, wallZ), new Vector3(4.3f, wallH, wallT), concrete);
            GreyboxFactory.Box("Wall_Right", g, new Vector3(9.7f, wallH / 2f, wallZ), new Vector3(4.6f, wallH, wallT), concrete);
            // Przepust: światło 1,0 × 0,55 m, 3 m długości.
            GreyboxFactory.Box("Culvert_Above", g, new Vector3(1.5f, (ch + 0.2f + wallH) / 2f, wallZ), new Vector3(1.4f, wallH - ch - 0.2f, wallT), concrete);
            GreyboxFactory.Box("Culvert_Roof", g, new Vector3(1.5f, ch + 0.1f, wallZ), new Vector3(1.4f, 0.2f, 3f), concrete);
            GreyboxFactory.Box("Culvert_SideL", g, new Vector3(0.9f, ch / 2f, wallZ), new Vector3(0.2f, ch, 3f), concrete);
            GreyboxFactory.Box("Culvert_SideR", g, new Vector3(2.1f, ch / 2f, wallZ), new Vector3(0.2f, ch, 3f), concrete);
            Label(g, "Przepust 0,55 m: tylko leżąc", new Vector3(1.5f, 1.5f, wallZ - 1.6f));
            // Dziura w ścianie: 0,9 × 0,8 m.
            GreyboxFactory.Box("Hole_Above", g, new Vector3(6.95f, (hh + wallH) / 2f, wallZ), new Vector3(0.9f, wallH - hh, wallT), concrete);
            Label(g, "Dziura 0,8 m: na leżąco", new Vector3(6.95f, 1.5f, wallZ - 0.2f));

            // 6. Uskoki: 2 m (podciągnięcie, zeskok) i 3,2 m (pole na górę, zeskok to twarde lądowanie).
            float drop = TestGymLayout.DropHeight;
            GreyboxFactory.Box("Ledge_2m", g, new Vector3(2.5f, 1.0f, 29f), new Vector3(5f, 2.0f, 3f), concrete);
            Label(g, "Uskok 2 m: wejdź i zeskocz (z obciążeniem boli)", new Vector3(2.5f, 2.5f, 27.4f));
            GreyboxFactory.Box("Ledge_3.2m", g, new Vector3(7.5f, drop / 2f, 29f), new Vector3(5f, drop, 3f), concrete);
            var top = Point(g, "DropTop", new Vector3(7.5f, drop + 0.05f, 29.5f));
            Pad(g, "Pad_DropTop", new Vector3(8.5f, 0.01f, 26.3f), top, padMat, $"na górę ({drop:0.0} m), zeskok to rana nogi");

            // Dojście: pole przy starcie gracza (jeśli tor jest daleko) i powrót z końca toru.
            var start = Point(g, "CourseStart", new Vector3(5f, 0.05f, -3f));
            if (spawnPad.HasValue)
                Pad(g, "Pad_FromSpawn", g.InverseTransformPoint(spawnPad.Value) + new Vector3(0f, 0.01f, 0f), start, padMat, "tor przeszkód (ruch)");
            var back = Point(g, "SpawnReturn", g.InverseTransformPoint(returnTo));
            Pad(g, "Pad_Return", new Vector3(5f, 0.01f, 35f), back, padMat, "powrót na start");
        }

        // ───────────────────────────── Zbrojownia ─────────────────────────────

        /// <summary>
        /// Zbrojownia testowa za punktem startu (obróć się): szafa z ubraniami i lustro, stojak z bronią, skrzynia ze sprzętem
        /// (zestawy oporządzenia i plecaki), skrzynka z narzędziami i przedmiotami (z magazynkami do wszystkich broni), stół MOLLE i skrzynia na zdjęte z niego rzeczy.
        /// Spojrzenie na stanowisko + F: pierścień wyboru. <paramref name="parts"/> wybiera stanowiska (każde ma stałe miejsce),
        /// <paramref name="supplyIds"/> zawartość skrzynki (domyślnie <see cref="AllSupplies"/>).
        /// </summary>
        public static void BuildArmory(ItemCatalog catalog, Vector3 origin, ArmoryParts parts, IEnumerable<string> supplyIds = null, bool allMagazines = true)
        {
            var root = new GameObject("Armory").transform;
            root.position = origin;
            root.rotation = Quaternion.Euler(0f, 180f, 0f); // front (−Z lokalnie) w stronę punktu startu
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            Label(root, "ZBROJOWNIA (test): spójrz na stanowisko, F – pierścień (E / Q obrót, F wybór, R wstecz)", new Vector3(0f, 2.7f, 0f));

            T Def<T>(string id) where T : ItemDefinition => catalog.Get<T>(id);
            // Zestaw z przedmiotami przypiętymi na zewnątrz: pary „id punktu”, „id przedmiotu”.
            ArmoryKit WithAttached(ArmoryKit kit, params string[] pointAndItem)
            {
                for (int i = 0; i + 1 < pointAndItem.Length; i += 2)
                    kit.Entry.Attached.Add(new LoadoutDefinition.Attach { PointId = pointAndItem[i], Item = Def<ItemDefinition>(pointAndItem[i + 1]) });
                return kit;
            }

            ArmoryStation wardrobe = null;
            if ((parts & ArmoryParts.Wardrobe) != 0)
            {
                wardrobe = Station(root, "Szafa", ArmoryStationKind.Wardrobe, new Vector3(-4.5f, 1.0f, 0f), new Vector3(1.2f, 2.0f, 0.6f), wood,
                    "Szafa\nubrania (załóż / zdejmij), lustro");
                foreach (var item in catalog.Items)
                    if (item is ClothingDefinition clothing) wardrobe.Clothing.Add(clothing);
            }

            if ((parts & ArmoryParts.Mirror) != 0)
            {
                // Lustro obok szafy: F – widok w lustrze (przebieranie, opisy kieszeni). Tafla +Z do gracza (front zbrojowni = −Z lokalnie).
                var mirrorStation = Station(root, "Lustro", ArmoryStationKind.Mirror, new Vector3(-6.2f, 1.05f, 0f), new Vector3(0.8f, 1.8f, 0.06f), wood,
                    "Lustro\nprzebierz się, zobacz kieszenie");
                var glassMat = MaterialLibrary.GetOrCreate("Greybox_MirrorGlass", new Color(0.62f, 0.70f, 0.74f));
                var glass = GreyboxFactory.Box("Armory_MirrorGlass", root, new Vector3(-6.2f, 1.05f, -0.035f), new Vector3(0.7f, 1.6f, 0.01f), glassMat);
                Object.DestroyImmediate(glass.GetComponent<Collider>());
                var surface = new GameObject("Armory_MirrorSurface").transform;
                surface.SetParent(root, false);
                surface.localPosition = new Vector3(-6.2f, 1.05f, -0.04f);
                surface.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var mirror = mirrorStation.gameObject.AddComponent<ArmoryMirror>();
                mirror.Surface = surface;
                mirror.Wardrobe = wardrobe;
                mirror.Tags = catalog.Tags;
                foreach (var item in catalog.Items)
                    if (!(item is WearableDefinition) && !(item is PouchDefinition)) mirror.Catalog.Add(item);
            }

            if ((parts & ArmoryParts.Weapons) != 0)
                Station(root, "Broń", ArmoryStationKind.Weapons, new Vector3(-1.5f, 0.9f, 0f), new Vector3(1.4f, 1.8f, 0.3f), metal,
                    "Stojak z bronią\nkonfiguracje (jak F4)");

            if ((parts & ArmoryParts.Kit) != 0)
            {
                // Stanowiska na wysokości wzroku (skrzynie na stołach): patrzenie stromo w dół włącza tryb kieszeni.
                GreyboxFactory.Box("Armory_KitTable", root, new Vector3(1.5f, 0.25f, 0f), new Vector3(1.5f, 0.5f, 0.8f), wood);
                var kit = Station(root, "Skrzynia ze sprzętem", ArmoryStationKind.Kit, new Vector3(1.5f, 0.95f, 0f), new Vector3(1.4f, 0.9f, 0.7f), metal,
                    "Skrzynia ze sprzętem\noporządzenie i plecaki");
                var mag = Def<ItemDefinition>("mag_stanag30");
                var loadoutCarrier = catalog.Loadout.Entries.Find(e => e.Wearable != null && e.Wearable.Id == "plate_carrier");
                if (loadoutCarrier != null) kit.Kits.Add(new ArmoryKit { Name = "Plate carrier: 3 ładownice M4, granat, bandaż", Entry = Copy(loadoutCarrier) });
                kit.Kits.Add(Kit("Chest rig: 3 magazynki", Def<WearableDefinition>("chest_rig"), mag, mag, mag));
                var loadoutPack = catalog.Loadout.Entries.Find(e => e.Wearable is BackpackDefinition);
                if (loadoutPack != null) kit.Kits.Add(new ArmoryKit { Name = $"{loadoutPack.Wearable.DisplayName}: zestaw startowy (ciężki)", Entry = Copy(loadoutPack) });
                kit.Kits.Add(WithAttached(Kit("Assault pack: woda, 2 magazynki; butelka, termos, kubek, karimata", Def<WearableDefinition>("backpack_assault"), Def<ItemDefinition>("water_bottle"), mag, mag),
                    "bottle_left", "water_bottle", "bottle_right", "thermos", "carabiner", "mug", "strap", "sleeping_pad"));
                kit.Kits.Add(WithAttached(Kit("Zipperfox 40 l: konserwy, woda; biwak na zewnątrz", Def<WearableDefinition>("backpack_zipperfox40"), Def<ItemDefinition>("food_can"), Def<ItemDefinition>("food_can"), Def<ItemDefinition>("water_bottle")),
                    "bottle_left", "thermos", "bottle_right", "water_bottle", "carabiner", "mug", "carabiner_right", "gloves_work", "strap", "sleeping_bag", "top_strap", "sleeping_pad"));
                kit.Kits.Add(WithAttached(Kit("Plecak Bundeswehry: lina 15 m, worek, pokrowiec; siekierka, karimata, śpiwór, kubek", Def<WearableDefinition>("backpack_bundeswehr"), Def<ItemDefinition>("rope_15"),
                    Def<ItemDefinition>("organizer_clothes"), Def<ItemDefinition>("organizer_cover")),
                    "tool_strap", "hatchet", "strap", "sleeping_pad", "lid_strap", "sleeping_bag", "carabiner", "mug"));
                kit.Kits.Add(WithAttached(Kit("ALICE: skrzynka amunicji, lina 30 m; karimata, śpiwór, kubek", Def<WearableDefinition>("backpack_alice_large"), Def<ItemDefinition>("ammo_can"), Def<ItemDefinition>("rope_30")),
                    "strap", "sleeping_pad", "lid_strap", "sleeping_bag", "carabiner", "mug", "carabiner_right", "gloves_work"));
            }

            if ((parts & ArmoryParts.Supplies) != 0)
            {
                GreyboxFactory.Box("Armory_SupplyTable", root, new Vector3(4.5f, 0.35f, 0f), new Vector3(1.1f, 0.7f, 0.7f), wood);
                var supplies = Station(root, "Skrzynka z narzędziami i przedmiotami", ArmoryStationKind.Supplies, new Vector3(4.5f, 1.0f, 0f), new Vector3(1.0f, 0.6f, 0.6f), wood,
                    "Skrzynka\nnarzędzia, leki, amunicja, magazynki");
                foreach (var id in supplyIds ?? AllSupplies)
                {
                    var d = Def<ItemDefinition>(id);
                    if (d != null && !supplies.Items.Contains(d)) supplies.Items.Add(d);
                }
                // Magazynki do wszystkich broni ze stojaka (kaliber i pojemność jak w konfiguracji).
                if (allMagazines)
                    foreach (var item in catalog.Items)
                        if (item is MagazineDefinition && !supplies.Items.Contains(item)) supplies.Items.Add(item);
            }

            if ((parts & ArmoryParts.Molle) != 0)
            {
                // Stół MOLLE (obok skrzynki z przedmiotami): wybór kamizelki albo plecaka z MOLLE i układanie ładownic.
                var desk = GreyboxFactory.Box("Armory_MolleTable", root, new Vector3(7.5f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.9f), wood);
                var molle = Station(root, "Stół MOLLE", ArmoryStationKind.MolleTable, new Vector3(7.5f, 1.45f, 0.38f), new Vector3(1.3f, 1.0f, 0.08f), metal,
                    "Stół MOLLE\nładownice, karabińczyki, troki");
                molle.Desk = desk.transform;
                foreach (var item in catalog.Items)
                {
                    if (item is WearableDefinition w && ((w.MolleGrids != null && w.MolleGrids.Count > 0) || Attachments.HasPoints(w))) molle.Clothing.Add(w);
                    if (item is PouchDefinition) molle.Items.Add(item);
                }
                // Przedmioty do przypięcia na karabińczyk albo troki (paleta pod ładownicami).
                foreach (var item in catalog.Items)
                    if (!(item is PouchDefinition) && !(item is WearableDefinition) && (item.Tags.Has("Attach.Carabiner") || item.Tags.Has("Attach.Strap")))
                        molle.Items.Add(item);

                // Skrzynia „Zdjęte rzeczy” obok stołu: ładownice z zawartością i odpięte przedmioty (puste ładownice wracają do puli).
                Station(root, "Zdjęte rzeczy", ArmoryStationKind.Deposit, new Vector3(9.3f, 0.3f, 0f), new Vector3(0.9f, 0.6f, 0.6f), metal,
                    "Zdjęte rzeczy\nładownice z zawartością");
            }
        }

        /// <summary>Najniższa wysokość napisu stanowiska nad podłogą (m): nad głową gracza.</summary>
        public const float StationSignHeight = 2.3f;

        /// <summary>Stanowisko zbrojowni: bryła z komponentem <see cref="ArmoryStation"/> i napisem nad frontem.</summary>
        /// <summary>
        /// Przebieralnia warstw (warstwy dynamiczne, PR „Dopasuj ubrania do warstw”): szafa z rzeczami z generatora ubrań
        /// (koszula, kurtka, kurtka rozpięta, LBV-88) i lustro. Zadanie: ubierz się warstwami i zdecyduj, gdzie nosić LBV:
        /// na wierzchu (ładownice pod ręką), pod rozpiętą kurtką (zasłonięte: szukanie 3× wolniej) czy pod zapiętą (zakryte).
        /// W lustrze „Kolejność warstw” przestawia rzeczy; wyższe wypychają się nad niższe, niższe chowają się pod wyższymi.
        /// Front (−Z lokalnie) w stronę startu, jak zbrojownia.
        /// </summary>
        public static void BuildLayerRoom(ItemCatalog catalog, Vector3 origin)
        {
            var root = new GameObject("LayerRoom").transform;
            root.position = origin;
            root.rotation = Quaternion.Euler(0f, 180f, 0f);
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            Label(root, "PRZEBIERALNIA WARSTW: załóż koszulę, kurtkę i LBV-88 (szafa, lustro). Gdzie nosisz LBV?\n" +
                "Na wierzchu: ładownice pod ręką. Pod rozpiętą kurtką: zasłonięte (3× wolniej). Pod zapiętą: zakryte.\n" +
                "Lustro → „Kolejność warstw”: przestaw. Sprawdź: nic nie przebija, kurtka leży na ładownicach.",
                new Vector3(0.85f, 2.9f, 0f), 0.08f);
            var wardrobe = Station(root, "Szafa (generator)", ArmoryStationKind.Wardrobe, new Vector3(0f, 1.0f, 0f), new Vector3(1.2f, 2.0f, 0.6f), wood,
                "Szafa: rzeczy z generatora ubrań");
            foreach (var id in Strefa.Editor.Inventory.ItemCatalogBuilder.GeneratorLayerIds)
            {
                var d = catalog.Get<ClothingDefinition>(id);
                if (d != null) wardrobe.Clothing.Add(d);
            }
            var mirrorStation = Station(root, "Lustro", ArmoryStationKind.Mirror, new Vector3(1.7f, 1.05f, 0f), new Vector3(0.8f, 1.8f, 0.06f), wood,
                "Lustro: kolejność warstw");
            var glassMat = MaterialLibrary.GetOrCreate("Greybox_MirrorGlass", new Color(0.62f, 0.70f, 0.74f));
            var glass = GreyboxFactory.Box("LayerRoom_MirrorGlass", root, new Vector3(1.7f, 1.05f, -0.035f), new Vector3(0.7f, 1.6f, 0.01f), glassMat);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            var surface = new GameObject("LayerRoom_MirrorSurface").transform;
            surface.SetParent(root, false);
            surface.localPosition = new Vector3(1.7f, 1.05f, -0.04f);
            surface.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var mirror = mirrorStation.gameObject.AddComponent<ArmoryMirror>();
            mirror.Surface = surface;
            mirror.Wardrobe = wardrobe;
            mirror.Tags = catalog.Tags;
            foreach (var item in catalog.Items)
                if (!(item is WearableDefinition) && !(item is PouchDefinition)) mirror.Catalog.Add(item);
        }

        public static ArmoryStation Station(Transform root, string label, ArmoryStationKind kind, Vector3 center, Vector3 size, Material material, string sign)
        {
            var go = GreyboxFactory.Box($"Armory_{kind}", root, center, size, material);
            var station = go.AddComponent<ArmoryStation>();
            station.Label = label;
            station.Kind = kind;
            // Napis wysoko nad stanowiskiem i mniejszy: przy stanowisku (także siedząc przy stole) nie zasłania kadru.
            Label(root, sign, new Vector3(center.x, Mathf.Max(center.y + size.y * 0.5f + 0.35f, StationSignHeight), -size.z * 0.5f - 0.05f), 0.05f);
            return station;
        }

        /// <summary>
        /// Stół z opaskami: latarka na łoże na trytytki, stalowe trytytki, opaski ślimakowe albo taśmę, i włącznik
        /// (z tyłu latarki albo pad żelowy przy dłoni). <paramref name="at"/>: środek stołu lokalnie w <paramref name="root"/>, gracz od −Z.
        /// </summary>
        public static ArmoryStation BuildStrapBench(Transform root, Vector3 at)
        {
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            GreyboxFactory.Box("StrapBench_Table", root, at + new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.9f, 0.7f), wood);
            var bench = GreyboxFactory.Box("Armory_StrapBench", root, at + new Vector3(0f, 1.2f, 0f), new Vector3(1.0f, 0.6f, 0.5f), metal);
            var station = bench.AddComponent<ArmoryStation>();
            station.Label = "Stół z opaskami";
            station.Kind = ArmoryStationKind.StrapBench;
            var light = AssetDatabase.LoadAssetAtPath<Strefa.Devices.PartDefinition>($"{Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.Folder}/light_tac90.asset");
            if (light != null) station.Items.Add(light);
            else Debug.LogWarning("[Strefa] Brak latarki light_tac90 (wygeneruj części broni)");
            Label(root, "Stół z opaskami\nlatarka na łoże: trytytki, stalowe, ślimakowe, taśma", at + new Vector3(0f, 1.9f, -0.3f));
            return station;
        }

        private static ArmoryKit Kit(string name, WearableDefinition wearable, params ItemDefinition[] contents) =>
            new ArmoryKit { Name = name, Entry = new LoadoutDefinition.Entry { Wearable = wearable, Contents = new List<ItemDefinition>(contents) } };

        private static LoadoutDefinition.Entry Copy(LoadoutDefinition.Entry e) => new LoadoutDefinition.Entry
        {
            Wearable = e.Wearable,
            Mounts = e.Mounts.ConvertAll(m => new LoadoutDefinition.Mount { SlotId = m.SlotId, Pouch = m.Pouch }),
            Contents = new List<ItemDefinition>(e.Contents),
            Attached = e.Attached.ConvertAll(a => new LoadoutDefinition.Attach { PointId = a.PointId, Item = a.Item }),
        };

        // ───────────────────────────── Gracz i broń ─────────────────────────────

        /// <summary>Gracz w (0,0,0) z bronią <paramref name="weapon"/>, zestawem startowym z katalogu, ranami i obozem (te same komponenty w każdej scenie).</summary>
        public static GameObject CreatePlayer(WeaponDefinition weapon, ItemCatalog catalog)
        {
            var player = PlayerBuilder.Build(Mannequin, weapon,
                MaterialLibrary.GetOrCreate("Greybox_Weapon", new Color(0.18f, 0.18f, 0.20f)),
                MaterialLibrary.GetOrCreate("Greybox_Sights", new Color(0.95f, 0.85f, 0.20f)),
                TestGymBuilder.GetOrCreateAvatar(), catalog,
                MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white),
                bodyModel: BodyMeshBinder.LoadBaseBody(), saveBodyMeshes: true,
                proportions: PlayerBuilder.GetOrCreateProportionsPreset());
            PlayerBuilder.AssignHandPosePresets(player);
            player.transform.position = Vector3.zero;
            var wounds = player.GetComponent<PlayerWounds>();
            if (wounds != null) wounds.Catalog = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var camp = player.GetComponent<Strefa.World.CampInteraction>();
            if (camp != null) camp.Settings = Strefa.Editor.Camp.CampSettingsBuilder.Generate();
            return player;
        }

        /// <summary>Panel strojenia broni (F1) na graczu; <paramref name="group"/>: tarcza do rozrzutu serii.</summary>
        public static WeaponTuningPanel AddTuningPanel(GameObject player, RangeTarget group, bool startOpen)
        {
            var panel = player.AddComponent<WeaponTuningPanel>();
            panel.Configure(player.GetComponent<WeaponHandler>(), player.GetComponentInChildren<ModularWeapon>(true),
                player.GetComponent<PlayerVitals>(), group, startOpen);
            return panel;
        }

        public const string M16DefinitionPath = "Assets/Strefa/Generated/Weapons/Rifle_M16_TorPrzeszkod.asset";
        public const string M16PresetId = "preset_m16a2";

        /// <summary>
        /// Karabin toru przeszkód: kopia strojenia AR-15 (<see cref="TestGymBuilder.CarbineDefinitionPath"/>) z jedną konfiguracją M16A2,
        /// więc F4 nie zmienia broni. Asset zostaje pod tą samą ścieżką (scena nie zmienia odwołań), treść jest odświeżana przy każdej budowie.
        /// </summary>
        public static WeaponDefinition GetOrCreateM16Definition()
        {
            var source = TestGymBuilder.GetOrCreateCarbineDefinition();
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(M16DefinitionPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<WeaponDefinition>();
                AssetDatabase.CreateAsset(def, M16DefinitionPath);
            }
            EditorUtility.CopySerialized(source, def);
            def.name = Path.GetFileNameWithoutExtension(M16DefinitionPath);
            var m16 = source.Builds.Find(p => p != null && p.name == M16PresetId);
            if (m16 == null) Debug.LogWarning($"[Strefa] Brak konfiguracji {M16PresetId}; tor przeszkód dostaje pierwszą konfigurację karabinu.");
            def.Builds = new List<Strefa.Devices.DevicePreset> { m16 ?? source.Builds.FirstOrDefault() };
            def.Builds.RemoveAll(p => p == null);
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
            return def;
        }
    }
}
