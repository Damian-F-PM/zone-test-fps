using System.Collections.Generic;
using System.IO;
using Strefa.Inventory;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Inventory
{
    /// <summary>Zestaw testowych definicji: rejestr tagów, właściwości, przedmioty, ładownice, ubrania, oporządzenie, plecak.</summary>
    public sealed class ItemCatalog
    {
        public TagRegistry Tags;
        public PropertyDefinition Mass;
        public PropertyDefinition Insulation;
        public readonly List<ItemDefinition> Items = new List<ItemDefinition>();

        public T Get<T>(string id) where T : ItemDefinition
        {
            foreach (var i in Items)
                if (i.Id == id && i is T t) return t;
            return null;
        }

        public IEnumerable<ScriptableObject> AllAssets()
        {
            yield return Tags;
            yield return Mass;
            yield return Insulation;
            foreach (var i in Items) yield return i;
        }
    }

    /// <summary>
    /// Buduje testowy katalog przedmiotów. <see cref="Build"/> tworzy obiekty w pamięci (testy),
    /// menu zapisuje je jako assety w <see cref="Folder"/>, aktualizując istniejące (GUID-y zostają).
    /// </summary>
    public static class ItemCatalogBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/Items";

        public const string Stanag = "Magazine.Rifle.STANAG";
        public const string Ammo556 = "Ammo.556x45.FMJ";

        private static bool _saveAssets;

        [MenuItem("Strefa/Ekwipunek/Wygeneruj przedmioty testowe", priority = 20)]
        public static void GenerateFromMenu()
        {
            var catalog = Generate();
            Debug.Log($"[Strefa] Wygenerowano {catalog.Items.Count} definicji przedmiotów w {Folder}");
        }

        [MenuItem("Strefa/Ekwipunek/Sprawdź tagi", priority = 21)]
        public static void ValidateFromMenu()
        {
            var registries = FindAssets<TagRegistry>();
            if (registries.Count == 0) { Debug.LogWarning("[Strefa] Brak rejestru tagów (TagRegistry). Wygeneruj przedmioty testowe."); return; }
            int problems = 0;
            foreach (var def in FindAssets<ItemDefinition>())
            {
                var unknown = new List<string>();
                foreach (var r in registries) unknown.AddRange(r.FindUnknown(def));
                if (unknown.Count == 0) continue;
                problems++;
                Debug.LogWarning($"[Strefa] {def.name}: nieznane tagi: {string.Join(", ", unknown)}", def);
            }
            Debug.Log(problems == 0 ? "[Strefa] Tagi w porządku." : $"[Strefa] Definicje z nieznanymi tagami: {problems}");
        }

        public static ItemCatalog Generate()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            _saveAssets = true;
            try
            {
                var catalog = Build();
                foreach (var a in catalog.AllAssets()) EditorUtility.SetDirty(a);
                AssetDatabase.SaveAssets();
                return catalog;
            }
            finally { _saveAssets = false; }
        }

        public static ItemCatalog Build()
        {
            var c = new ItemCatalog();

            c.Tags = Make<TagRegistry>("TagRegistry");
            c.Tags.Tags = new List<string>
            {
                Stanag, Ammo556,
                "Liquid.Water", "Consumable.Drink", "Consumable.Medical", "Explosive.Grenade",
                "Pouch.Magazine.Rifle", "Pouch.Small",
                "Clothing.Pants", "Clothing.Overalls", "Clothing.Shirt",
                "Gear.ChestRig", "Gear.PlateCarrier", "Backpack",
            };

            c.Mass = Property("prop_mass", "Masa", "kg", PropertyAggregation.Sum);
            c.Insulation = Property("prop_insulation", "Izolacja", "", PropertyAggregation.Sum);

            // Przedmioty
            var mag = Item<MagazineDefinition>(c, "mag_stanag30", "Magazynek STANAG 30", 2, 1, 0.45f, Stanag);
            mag.Capacity = 30;
            mag.DefaultAmmo = Ammo556;
            mag.Components.Add(new DurabilityComponent());

            Item<SimpleItemDefinition>(c, "water_bottle", "Butelka wody 0,5 l", 2, 1, 0.55f, "Liquid.Water", "Consumable.Drink");
            Item<SimpleItemDefinition>(c, "grenade_frag", "Granat odłamkowy", 1, 1, 0.4f, "Explosive.Grenade");
            Item<SimpleItemDefinition>(c, "bandage", "Bandaż", 1, 1, 0.05f, "Consumable.Medical");
            var rounds = Item<SimpleItemDefinition>(c, "ammo_556_loose", "Naboje 5,56 luzem", 1, 1, 0.012f, Ammo556);
            rounds.MaxStack = 60;

            // Ładownice (montowane w slotach)
            var doubleMag = Item<PouchDefinition>(c, "pouch_mag_double", "Ładownica podwójna M4", 2, 1, 0.12f, "Pouch.Magazine.Rifle");
            doubleMag.Pocket = DoubleMagPocket("pouch", "Ładownica podwójna M4");
            var singleMag = Item<PouchDefinition>(c, "pouch_mag_single", "Ładownica pojedyncza M4", 2, 1, 0.08f, "Pouch.Magazine.Rifle");
            singleMag.Pocket = new PocketSpec("pouch", "Ładownica pojedyncza M4", 2, 1);
            var small = Item<PouchDefinition>(c, "pouch_small", "Kieszonka mała", 1, 1, 0.05f, "Pouch.Small");
            small.Pocket = new PocketSpec("pouch", "Kieszonka mała", 1, 1);

            // Ubrania
            var pants = Item<ClothingDefinition>(c, "pants_cargo", "Spodnie bojówki", 2, 2, 0.7f, "Clothing.Pants");
            pants.Coverage = Legs(c, WearLayer.Clothing, 1f);
            pants.IntegratedPockets = new List<PocketSpec>
            {
                new PocketSpec("hip_left", "Kieszeń biodrowa lewa", 2, 1).WithZone(BodyZone.Hips),
                new PocketSpec("hip_right", "Kieszeń biodrowa prawa", 2, 1).WithZone(BodyZone.Hips),
                new PocketSpec("cargo_left", "Cargo lewe udo", 2, 1).WithZone(BodyZone.LeftThigh),
                new PocketSpec("cargo_right", "Cargo prawe udo", 2, 1).WithZone(BodyZone.RightThigh),
            };

            var overalls = Item<ClothingDefinition>(c, "overalls", "Ogrodniczki robocze", 2, 2, 1.1f, "Clothing.Overalls");
            overalls.Coverage = Legs(c, WearLayer.Clothing, 2f);
            overalls.Coverage.Add(Zone(c, BodyZone.Abdomen, WearLayer.Outer, 1f));
            overalls.Coverage.Add(Zone(c, BodyZone.Chest, WearLayer.Outer, 1f));
            overalls.IntegratedPockets = new List<PocketSpec>
            {
                new PocketSpec("hip_left", "Kieszeń biodrowa lewa", 2, 1).WithZone(BodyZone.Hips),
                new PocketSpec("hip_right", "Kieszeń biodrowa prawa", 2, 1).WithZone(BodyZone.Hips),
                new PocketSpec("bib", "Kieszeń na brzuchu", 2, 1).WithZone(BodyZone.Abdomen),
                new PocketSpec("chest", "Kieszonka na piersi", 1, 1).WithZone(BodyZone.Chest),
            };

            var shirt = Item<ClothingDefinition>(c, "shirt", "Koszula polowa", 2, 2, 0.4f, "Clothing.Shirt");
            shirt.Coverage = new List<ZoneCoverage>
            {
                Zone(c, BodyZone.Chest, WearLayer.Clothing, 1f), Zone(c, BodyZone.Abdomen, WearLayer.Clothing, 1f),
                Zone(c, BodyZone.LeftArm, WearLayer.Clothing, 1f), Zone(c, BodyZone.RightArm, WearLayer.Clothing, 1f),
            };
            shirt.IntegratedPockets = new List<PocketSpec> { new PocketSpec("chest", "Kieszeń na piersi", 1, 1).WithZone(BodyZone.Chest) };

            // Oporządzenie
            var rig = Item<GearDefinition>(c, "chest_rig", "Chest rig (3 ładownice)", 4, 2, 0.9f, "Gear.ChestRig");
            rig.Coverage = new List<ZoneCoverage> { new ZoneCoverage(BodyZone.Chest, WearLayer.Gear), new ZoneCoverage(BodyZone.Abdomen, WearLayer.Gear) };
            rig.FixedPockets = new List<PocketSpec>
            {
                DoubleMagPocket("mag_1", "Ładownica 1"), DoubleMagPocket("mag_2", "Ładownica 2"), DoubleMagPocket("mag_3", "Ładownica 3"),
                new PocketSpec("small_left", "Kieszonka lewa", 1, 1).WithZone(BodyZone.Abdomen),
                new PocketSpec("small_right", "Kieszonka prawa", 1, 1).WithZone(BodyZone.Abdomen),
            };

            var carrier = Item<GearDefinition>(c, "plate_carrier", "Plate carrier (sloty)", 4, 4, 3.2f, "Gear.PlateCarrier");
            carrier.Coverage = new List<ZoneCoverage>
            {
                new ZoneCoverage(BodyZone.Chest, WearLayer.Armor), new ZoneCoverage(BodyZone.Abdomen, WearLayer.Armor), new ZoneCoverage(BodyZone.Back, WearLayer.Armor),
            };
            carrier.MountSlots = new List<MountSlotSpec>
            {
                new MountSlotSpec("front_1", "Przód 1", 1, BodyZone.Chest), new MountSlotSpec("front_2", "Przód 2", 1, BodyZone.Chest),
                new MountSlotSpec("front_3", "Przód 3", 1, BodyZone.Chest),
                new MountSlotSpec("side_left", "Bok lewy", 1, BodyZone.Abdomen), new MountSlotSpec("side_right", "Bok prawy", 1, BodyZone.Abdomen),
            };

            // Plecak
            var pack = Item<BackpackDefinition>(c, "backpack_small", "Plecak mały", 4, 4, 1.3f, "Backpack");
            pack.Coverage = new List<ZoneCoverage> { new ZoneCoverage(BodyZone.Back, WearLayer.Back) };
            pack.Compartments = new List<PocketSpec>
            {
                new PocketSpec("main", "Komora główna", 4, 4).WithAccess(PocketAccess.RequiresRemoval).WithZone(BodyZone.Back),
                new PocketSpec("lower", "Komora dolna", 4, 4).WithAccess(PocketAccess.RequiresRemoval).WithZone(BodyZone.Back),
            };

            return c;
        }

        /// <summary>Kieszeń 2x1, w której dwa magazynki STANAG leżą w jednym miejscu, a inne 2x1 tylko pojedynczo.</summary>
        public static PocketSpec DoubleMagPocket(string id, string name) =>
            new PocketSpec(id, name, 2, 1).WithPacking(TagFilter.Of(Stanag), 2).WithZone(BodyZone.Chest);

        private static List<ZoneCoverage> Legs(ItemCatalog c, WearLayer layer, float insulation) => new List<ZoneCoverage>
        {
            Zone(c, BodyZone.Hips, layer, insulation),
            Zone(c, BodyZone.LeftThigh, layer, insulation), Zone(c, BodyZone.RightThigh, layer, insulation),
            Zone(c, BodyZone.LeftShin, layer, insulation), Zone(c, BodyZone.RightShin, layer, insulation),
        };

        private static ZoneCoverage Zone(ItemCatalog c, BodyZone zone, WearLayer layer, float insulation)
        {
            var z = new ZoneCoverage(zone, layer);
            z.Properties.Set(c.Insulation, insulation);
            return z;
        }

        private static PropertyDefinition Property(string id, string name, string unit, PropertyAggregation aggregation)
        {
            var p = Make<PropertyDefinition>(id);
            p.Id = id; p.DisplayName = name; p.Unit = unit; p.Aggregation = aggregation;
            return p;
        }

        private static T Item<T>(ItemCatalog c, string id, string name, int w, int h, float mass, params string[] tags) where T : ItemDefinition
        {
            var d = Make<T>(id);
            d.Id = id;
            d.DisplayName = name;
            d.Size = new Vector2Int(w, h);
            d.MaxStack = 1;
            d.Tags = new TagSet(tags);
            d.Properties = new PropertyBag().Set(c.Mass, mass);
            d.Components = new List<ItemComponent>();
            c.Items.Add(d);
            return d;
        }

        private static T Make<T>(string id) where T : ScriptableObject
        {
            if (!_saveAssets)
            {
                var mem = ScriptableObject.CreateInstance<T>();
                mem.name = id;
                return mem;
            }
            string path = $"{Folder}/{id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                asset.name = id;
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static List<T> FindAssets<T>() where T : Object
        {
            var list = new List<T>();
            foreach (var guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) list.Add(a);
            }
            return list;
        }
    }
}
