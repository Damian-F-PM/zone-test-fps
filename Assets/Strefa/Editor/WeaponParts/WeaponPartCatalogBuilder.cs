using System.Collections.Generic;
using System.IO;
using Strefa.Devices;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.WeaponParts
{
    /// <summary>Testowe podzespoły broni, właściwości broni i gotowe konfiguracje.</summary>
    public sealed class WeaponPartCatalog
    {
        public TagRegistry Tags;
        public PropertyDefinition Mass, Ergonomics, Recoil, Reliability, DirtRate;
        public readonly List<PartDefinition> Parts = new List<PartDefinition>();
        public readonly List<DevicePreset> Presets = new List<DevicePreset>();

        public PartDefinition Get(string id)
        {
            foreach (var p in Parts)
                if (p.Id == id) return p;
            return null;
        }

        public IEnumerable<ScriptableObject> AllAssets()
        {
            yield return Tags;
            yield return Ergonomics; yield return Recoil; yield return Reliability; yield return DirtRate;
            foreach (var p in Parts) yield return p;
            foreach (var p in Presets) yield return p;
        }
    }

    /// <summary>
    /// Buduje testowy zestaw części karabinka (placeholdery z klocków). <see cref="Build"/> tworzy obiekty w pamięci (testy),
    /// <see cref="Generate"/> zapisuje je jako assety w <see cref="Folder"/>, aktualizując istniejące.
    /// Układ części: początek komory zamkowej = jej tył (złącze kolby), +Z = lufa, wymiary jak w dawnym karabinku greybox.
    /// </summary>
    public static class WeaponPartCatalogBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/WeaponParts";

        // Złącza (twarda kompatybilność) i rodzaje części.
        public const string StockMount = "Connector.Stock.Buffer";
        public const string GripMount = "Connector.Grip.Carbine";
        public const string BarrelMount = "Connector.Barrel.Carbine";
        public const string HandguardMount = "Connector.Handguard.Carbine";
        public const string Picatinny = "Connector.Rail.Picatinny";
        public const string Thread556 = "Connector.Thread.556";
        public const string Thread762 = "Connector.Thread.762";
        public const string BoltMount = "Connector.Bolt.Carbine";
        public const string FiringPinMount = "Connector.FiringPin.Carbine";
        public const string SpringMount = "Connector.Spring.Buffer";

        public const string Sight = "WeaponPart.Sight";
        public const string Foregrip = "WeaponPart.Foregrip";
        public const string MuzzleDevice = "WeaponPart.Muzzle";

        private static bool _saveAssets;

        [MenuItem("Strefa/Broń/Wygeneruj części testowe", priority = 30)]
        public static void GenerateFromMenu()
        {
            var c = Generate();
            Debug.Log($"[Strefa] Wygenerowano {c.Parts.Count} części i {c.Presets.Count} konfiguracji w {Folder}");
        }

        public static WeaponPartCatalog Generate()
        {
            var mass = AssetDatabase.LoadAssetAtPath<PropertyDefinition>($"{ItemCatalogBuilder.Folder}/prop_mass.asset");
            if (mass == null) mass = ItemCatalogBuilder.Generate().Mass;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            _saveAssets = true;
            try
            {
                var catalog = Build(mass);
                foreach (var a in catalog.AllAssets()) EditorUtility.SetDirty(a);
                AssetDatabase.SaveAssets();
                return catalog;
            }
            finally { _saveAssets = false; }
        }

        /// <param name="mass">Właściwość masy wspólna z ekwipunkiem; null = nowa (tylko w pamięci, do testów).</param>
        public static WeaponPartCatalog Build(PropertyDefinition mass = null)
        {
            var c = new WeaponPartCatalog();
            c.Mass = mass != null ? mass : Property("prop_mass", "Masa", "kg", PropertyAggregation.Sum);
            c.Ergonomics = Property(WeaponStatIds.Ergonomics, "Ergonomia", "", PropertyAggregation.Sum);
            c.Recoil = Property(WeaponStatIds.Recoil, "Odrzut", "×", PropertyAggregation.Product);
            c.Reliability = Property(WeaponStatIds.Reliability, "Niezawodność", "×", PropertyAggregation.Product);
            c.DirtRate = Property(WeaponStatIds.DirtRate, "Brudzenie", "×", PropertyAggregation.Product);

            c.Tags = Make<TagRegistry>("WeaponPartTags");
            c.Tags.Tags = new List<string>
            {
                StockMount, GripMount, BarrelMount, HandguardMount, Picatinny, Thread556, Thread762, BoltMount, FiringPinMount, SpringMount,
                "WeaponPart.Receiver", "WeaponPart.Stock", "WeaponPart.Grip", "WeaponPart.Barrel", "WeaponPart.Handguard",
                Sight, Foregrip, MuzzleDevice, "WeaponPart.Internal.Bolt", "WeaponPart.Internal.FiringPin", "WeaponPart.Internal.Spring",
            };

            // ---------- Komora zamkowa (korzeń) ----------
            var receiver = Part(c, "rcv_carbine", "Komora zamkowa karabinka", "Komora", "", 4, 2, 1.4f, "WeaponPart.Receiver");
            Stats(c, receiver, ergonomics: 35f);
            receiver.Visuals.Add(new PartVisualBox(new Vector3(0f, 0.02f, 0.12f), new Vector3(0.05f, 0.07f, 0.24f)));
            Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);
            receiver.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, Vector3.zero));
            receiver.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.05f, -0.035f, 0.22f), new Vector3(0f, 0f, 180f)));
            receiver.Anchors.Add(new PartAnchor(WeaponAnchors.Magazine, new Vector3(0f, -0.07f, 0.16f)));
            receiver.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineGrip, new Vector3(-0.035f, -0.06f, 0.16f), palmRightFingersDown.eulerAngles));
            receiver.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineOut, new Vector3(-0.035f, -0.22f, 0.16f), palmRightFingersDown.eulerAngles));
            receiver.Anchors.Add(new PartAnchor(WeaponAnchors.BoltCatch, new Vector3(-0.04f, 0.01f, 0.03f),
                Quaternion.LookRotation(Vector3.up, Vector3.left).eulerAngles));
            receiver.Slots.Add(new PartSlotSpec("stock", "Kolba", StockMount));
            receiver.Slots.Add(new PartSlotSpec("grip", "Chwyt pistoletowy", GripMount, required: true).At(0f, -0.06f, 0.06f));
            receiver.Slots.Add(new PartSlotSpec("barrel", "Lufa", BarrelMount, required: true).At(0f, 0.03f, 0.24f));
            receiver.Slots.Add(new PartSlotSpec("handguard", "Łoże", HandguardMount).At(0f, 0.02f, 0.23f));
            receiver.Slots.Add(new PartSlotSpec("top", "Szyna górna (celownik)", Picatinny).Only(Sight).At(0f, 0.055f, 0.06f));
            receiver.Slots.Add(new PartSlotSpec("bolt", "Zamek", BoltMount, required: true).At(0f, 0.02f, 0.10f));
            receiver.Slots.Add(new PartSlotSpec("spring", "Sprężyna powrotna", SpringMount, required: true));
            Condition(receiver, 0.001f, 0.0001f, MalfunctionType.DoubleFeed, 0.004f, MalfunctionType.DoubleFeed, 0.006f);

            // ---------- Mechanizm (bez placeholdera, tylko stan) ----------
            var bolt = Part(c, "bolt_carbine", "Zamek z wyciągiem", "Zamek", BoltMount, 2, 1, 0.3f, "WeaponPart.Internal.Bolt");
            bolt.Slots.Add(new PartSlotSpec("firing_pin", "Iglica", FiringPinMount, required: true));
            Condition(bolt, 0.004f, 0.0004f, MalfunctionType.FailureToExtract, 0.02f, MalfunctionType.FailureToExtract, 0.03f);
            var pin = Part(c, "firing_pin", "Iglica", "Iglica", FiringPinMount, 1, 1, 0.01f, "WeaponPart.Internal.FiringPin");
            Condition(pin, 0.002f, 0.0005f, MalfunctionType.FailureToFire, 0.006f, MalfunctionType.FailureToFire, 0.02f);
            var spring = Part(c, "spring_buffer", "Sprężyna powrotna", "Sprężyna", SpringMount, 2, 1, 0.05f, "WeaponPart.Internal.Spring");
            Condition(spring, 0.003f, 0.0003f, MalfunctionType.FailureToFeed, 0.015f, MalfunctionType.FailureToEject, 0.02f);

            // ---------- Kolby ----------
            var stock = Part(c, "stock_fixed", "Kolba stała", "Kolba", StockMount, 3, 1, 0.35f, "WeaponPart.Stock");
            Stats(c, stock, ergonomics: 12f, recoil: 0.80f);
            stock.Visuals.Add(new PartVisualBox(new Vector3(0f, -0.01f, -0.12f), new Vector3(0.04f, 0.09f, 0.24f)));
            stock.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0f, -0.24f)));
            var stockShort = Part(c, "stock_short", "Kolba krótka", "Kolba kr.", StockMount, 2, 1, 0.22f, "WeaponPart.Stock");
            Stats(c, stockShort, ergonomics: 16f, recoil: 0.90f);
            stockShort.Visuals.Add(new PartVisualBox(new Vector3(0f, -0.01f, -0.08f), new Vector3(0.04f, 0.08f, 0.16f)));
            stockShort.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0f, -0.16f)));

            // ---------- Chwyty pistoletowe ----------
            var grip = Part(c, "grip_standard", "Chwyt pistoletowy", "Chwyt", GripMount, 1, 1, 0.08f, "WeaponPart.Grip");
            Stats(c, grip, ergonomics: 6f);
            grip.Visuals.Add(new PartVisualBox(Vector3.zero, new Vector3(0.03f, 0.10f, 0.04f), new Vector3(15f, 0f, 0f)));
            grip.Anchors.Add(new PartAnchor(WeaponAnchors.RightGrip, new Vector3(0.03f, 0.045f, -0.02f), new Vector3(0f, 0f, -90f)));
            var gripErgo = Part(c, "grip_ergo", "Chwyt ergonomiczny", "Chwyt erg.", GripMount, 1, 1, 0.11f, "WeaponPart.Grip");
            Stats(c, gripErgo, ergonomics: 10f);
            gripErgo.Visuals.Add(new PartVisualBox(new Vector3(0f, -0.005f, 0f), new Vector3(0.035f, 0.11f, 0.05f), new Vector3(18f, 0f, 0f)));
            gripErgo.Anchors.Add(new PartAnchor(WeaponAnchors.RightGrip, new Vector3(0.033f, 0.045f, -0.02f), new Vector3(0f, 0f, -90f)));

            // ---------- Lufy (wylot na końcu, gwint na urządzenie wylotowe) ----------
            var barrel = Barrel(c, "barrel_370", "Lufa 370 mm", 0.37f, 0.75f, ergonomics: 0f, recoil: 1f);
            var barrelShort = Barrel(c, "barrel_260", "Lufa 260 mm", 0.26f, 0.55f, ergonomics: 4f, recoil: 1.08f);

            // ---------- Łoża (szyna dolna na chwyt przedni) ----------
            var hgShort = Handguard(c, "hg_short", "Łoże krótkie", 0.22f, 0.25f, ergonomics: 6f);
            var hgLong = Handguard(c, "hg_long", "Łoże długie", 0.30f, 0.38f, ergonomics: 3f);

            var foregrip = Part(c, "foregrip_vertical", "Chwyt przedni", "Chwyt przedni", Picatinny, 1, 1, 0.08f, Foregrip);
            Stats(c, foregrip, ergonomics: 4f, recoil: 0.95f);
            foregrip.Visuals.Add(new PartVisualBox(new Vector3(0f, -0.03f, 0f), new Vector3(0.025f, 0.06f, 0.025f)));
            foregrip.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.045f, -0.04f, -0.01f), new Vector3(0f, 0f, 180f)));

            // ---------- Celowniki (oko za celownikiem) ----------
            var rearSight = Part(c, "sight_iron_rear", "Przeziernik", "Przeziernik", Picatinny, 1, 1, 0.04f, Sight);
            rearSight.Visuals.Add(new PartVisualBox(new Vector3(0f, 0.0075f, 0f), new Vector3(0.02f, 0.025f, 0.02f), default, accent: true));
            rearSight.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.02f, -0.18f)));
            var redDot = Part(c, "sight_reddot", "Celownik kolimatorowy", "Kolimator", Picatinny, 1, 1, 0.22f, Sight);
            Stats(c, redDot, ergonomics: -3f);
            redDot.Visuals.Add(new PartVisualBox(new Vector3(0f, 0.025f, 0f), new Vector3(0.035f, 0.035f, 0.06f)));
            redDot.Visuals.Add(new PartVisualBox(new Vector3(0f, 0.03f, 0.031f), new Vector3(0.02f, 0.02f, 0.004f), default, accent: true));
            redDot.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.03f, -0.18f)));

            // ---------- Urządzenia wylotowe (nadpisują wylot lufy) ----------
            var brake = Muzzle(c, "muzzle_brake", "Hamulec wylotowy", Thread556, 0.06f, 0.022f, 0.09f, ergonomics: -1f, recoil: 0.85f);
            var suppressor = Muzzle(c, "suppressor_556", "Tłumik", Thread556, 0.15f, 0.035f, 0.5f, ergonomics: -6f, recoil: 0.90f);
            Stats(c, suppressor, dirtRate: 2f);
            Muzzle(c, "muzzle_brake_762", "Hamulec wylotowy 7,62", Thread762, 0.07f, 0.026f, 0.12f, ergonomics: -1f, recoil: 0.85f);

            // ---------- Konfiguracje ----------
            DevicePreset Carbine(string id, string name) =>
                Preset(id, name, receiver).Add("bolt", bolt).Add("bolt/firing_pin", pin).Add("spring", spring);
            c.Presets.Add(Carbine("preset_carbine_standard", "Karabinek standard")
                .Add("stock", stock).Add("grip", grip).Add("barrel", barrel).Add("handguard", hgShort).Add("top", rearSight));
            c.Presets.Add(Carbine("preset_carbine_short", "Krótki: kolimator, hamulec, chwyt przedni")
                .Add("stock", stockShort).Add("grip", gripErgo).Add("barrel", barrelShort).Add("barrel/muzzle", brake)
                .Add("handguard", hgShort).Add("handguard/rail_bottom", foregrip).Add("top", redDot));
            c.Presets.Add(Carbine("preset_carbine_suppressed", "Z tłumikiem i długim łożem")
                .Add("stock", stock).Add("grip", grip).Add("barrel", barrel).Add("barrel/muzzle", suppressor)
                .Add("handguard", hgLong).Add("handguard/rail_bottom", foregrip).Add("top", redDot));
            return c;
        }

        // ---------- Pomocnicze ----------

        private static PartDefinition Barrel(WeaponPartCatalog c, string id, string name, float length, float mass, float ergonomics, float recoil)
        {
            var b = Part(c, id, name, name, BarrelMount, Mathf.CeilToInt(length / 0.1f), 1, mass, "WeaponPart.Barrel");
            Stats(c, b, ergonomics: ergonomics, recoil: recoil);
            b.Visuals.Add(new PartVisualBox(new Vector3(0f, 0f, length * 0.5f), new Vector3(0.015f, 0.015f, length)));
            // Muszka na lufie (kolor przyrządów).
            b.Visuals.Add(new PartVisualBox(new Vector3(0f, 0.03f, length - 0.19f), new Vector3(0.008f, 0.03f, 0.01f), default, accent: true));
            b.Anchors.Add(new PartAnchor(WeaponAnchors.Muzzle, new Vector3(0f, 0f, length)));
            b.Slots.Add(new PartSlotSpec("muzzle", "Urządzenie wylotowe", Thread556).Only(MuzzleDevice).At(0f, 0f, length));
            Condition(b, 0.003f, 0.0002f, MalfunctionType.FailureToExtract, 0.012f, MalfunctionType.FailureToExtract, 0.004f);
            return b;
        }

        private static PartDefinition Handguard(WeaponPartCatalog c, string id, string name, float length, float mass, float ergonomics)
        {
            var h = Part(c, id, name, name, HandguardMount, Mathf.CeilToInt(length / 0.1f), 1, mass, "WeaponPart.Handguard");
            Stats(c, h, ergonomics: ergonomics);
            float side = length > 0.25f ? 0.052f : 0.05f;
            h.Visuals.Add(new PartVisualBox(new Vector3(0f, 0f, length * 0.5f), new Vector3(side, side, length)));
            h.Slots.Add(new PartSlotSpec("rail_bottom", "Szyna dolna", Picatinny).Only(Foregrip).At(0f, -side * 0.5f, 0.12f));
            return h;
        }

        private static PartDefinition Muzzle(WeaponPartCatalog c, string id, string name, string thread, float length, float diameter, float mass,
            float ergonomics, float recoil)
        {
            var m = Part(c, id, name, name, thread, Mathf.Max(1, Mathf.CeilToInt(length / 0.1f)), 1, mass, MuzzleDevice);
            Stats(c, m, ergonomics: ergonomics, recoil: recoil);
            m.Visuals.Add(new PartVisualBox(new Vector3(0f, 0f, length * 0.5f), new Vector3(diameter, diameter, length)));
            m.Anchors.Add(new PartAnchor(WeaponAnchors.Muzzle, new Vector3(0f, 0f, length)));
            return m;
        }

        private static void Stats(WeaponPartCatalog c, PartDefinition p, float? ergonomics = null, float? recoil = null, float? dirtRate = null)
        {
            if (ergonomics.HasValue) p.Properties.Set(c.Ergonomics, ergonomics.Value);
            if (recoil.HasValue) p.Properties.Set(c.Recoil, recoil.Value);
            if (dirtRate.HasValue) p.Properties.Set(c.DirtRate, dirtRate.Value);
        }

        private static void Condition(PartDefinition p, float dirtPerShot, float wearPerShot,
            MalfunctionType dirtType, float dirtChance, MalfunctionType wearType, float wearChance)
        {
            p.Components.Add(new ConditionComponent { DirtPerUse = dirtPerShot, WearPerUse = wearPerShot });
            p.Components.Add(new FirearmPartComponent
            {
                DirtMalfunction = dirtType, DirtChance = dirtChance, WearMalfunction = wearType, WearChance = wearChance,
            });
        }

        private static DevicePreset Preset(string id, string name, PartDefinition root)
        {
            var p = Make<DevicePreset>(id);
            p.DisplayName = name;
            p.Root = root;
            p.Parts = new List<DevicePreset.Entry>();
            return p;
        }

        private static PartDefinition Part(WeaponPartCatalog c, string id, string name, string shortName, string connector,
            int w, int h, float mass, params string[] tags)
        {
            var d = Make<PartDefinition>(id);
            d.Id = id;
            d.DisplayName = name;
            d.ShortName = shortName;
            d.Connector = connector;
            d.Size = new Vector2Int(w, h);
            d.MaxStack = 1;
            d.Tags = new TagSet(tags);
            d.Properties = new PropertyBag().Set(c.Mass, mass);
            d.Components = new List<ItemComponent>();
            d.Slots = new List<PartSlotSpec>();
            d.Anchors = new List<PartAnchor>();
            d.Visuals = new List<PartVisualBox>();
            c.Parts.Add(d);
            return d;
        }

        private static PropertyDefinition Property(string id, string name, string unit, PropertyAggregation aggregation)
        {
            var p = Make<PropertyDefinition>(id);
            p.Id = id; p.DisplayName = name; p.Unit = unit; p.Aggregation = aggregation;
            return p;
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
    }
}
