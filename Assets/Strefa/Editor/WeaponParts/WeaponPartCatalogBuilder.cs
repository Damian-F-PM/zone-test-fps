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
            receiver.Slots.Add(new PartSlotSpec("bolt", "Zamek", BoltMount, required: true).Inside().At(0f, 0.02f, 0.10f));
            receiver.Slots.Add(new PartSlotSpec("spring", "Sprężyna powrotna", SpringMount, required: true).Inside());
            Condition(receiver, 0.001f, 0.0001f, MalfunctionType.DoubleFeed, 0.004f, MalfunctionType.DoubleFeed, 0.006f);

            // ---------- Mechanizm (bez placeholdera, tylko stan) ----------
            var bolt = Part(c, "bolt_carbine", "Zamek z wyciągiem", "Zamek", BoltMount, 2, 1, 0.3f, "WeaponPart.Internal.Bolt");
            bolt.Slots.Add(new PartSlotSpec("firing_pin", "Iglica", FiringPinMount, required: true).Inside());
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
            var muzzleBrake762 = Muzzle(c, "muzzle_brake_762", "Hamulec wylotowy 7,62", Thread762, 0.07f, 0.026f, 0.12f, ergonomics: -1f, recoil: 0.85f);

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

            // Modele z Blendera dla części wspólnych z rodziną AR-15 (bez modelu zostają klocki).
            Model(suppressor, "Suppressor_556");
            suppressor.Description = "Ciszej i bez błysku, mniejszy odrzut. Długi, ciężki z przodu, broń szybciej się brudzi.";
            Model(foregrip, "AR15_Foregrip");
            foregrip.Description = "Pewniejszy chwyt lewej dłoni, trochę mniejszy odrzut.";
            Model(muzzleBrake762, "Muzzle_Brake");
            muzzleBrake762.Description = "Na gwint 7,62: na lufy 5,56 nie wejdzie.";
            Ar15.Build(c, bolt, pin, spring, brake, suppressor, foregrip);
            return c;
        }

        // ---------- Rodzina AR-15 (CAR-15, M16A2, M4A1): komponenty z Blendera ----------

        public const string ModelFolder = "Assets/Strefa/Art/Gear/Weapons/";
        public const string Ar15Upper = "Connector.AR15.Upper";
        public const string Ar15Grip = "Connector.AR15.Grip";
        public const string Ar15Charging = "Connector.AR15.Charging";
        public const string Ar15Barrel = "Connector.AR15.Barrel";
        public const string Ar15GasBlock = "Connector.AR15.GasBlock";
        public const string Ar15Handguard = "Connector.AR15.Handguard";
        public const string Ar15HandguardCarbine = "Connector.AR15.Handguard.Carbine";
        public const string Ar15HandguardRifle = "Connector.AR15.Handguard.Rifle";
        public const string Ar15BufferTube = "Connector.AR15.BufferTube";
        public const string Ar15Stock = "Connector.AR15.Stock";
        public const string Ar15StockCarbine = "Connector.AR15.Stock.Carbine";
        public const string Ar15StockRifle = "Connector.AR15.Stock.Rifle";

        /// <summary>
        /// AR-15 z komponentów jak prawdziwa broń. Wymiary jak w ArtSource/Tools/make_weapons.py (każdy komponent to osobny
        /// model): korzeń = komora dolna, początek = tył komory górnej na osi lufy (rura bufora i kolba w osi lufy).
        /// Drzewo: komora dolna → komora górna (→ lufa → podstawa muszki, łoże, urządzenie wylotowe; rączka przeładowania;
        /// szyna), chwyt, rura bufora (→ kolba). Dwie „twarde” niezgodności: łoże krótkie/długie według systemu gazowego lufy
        /// i kolba na rurę karabinka albo karabinu.
        /// </summary>
        public static class Ar15
        {
            public const float UpperLength = 0.180f;
            public const float RailTop = 0.031f, RailZ = 0.09f;
            public const float HandguardAt = 0.022f;
            /// <summary>Linia celowania (przyrządy, kolimator) nad osią lufy.</summary>
            public const float SightLine = 0.066f;
            public static readonly Color Metal = new Color(0.20f, 0.20f, 0.21f);
            public static readonly Color Black = new Color(0.07f, 0.07f, 0.07f);
            public static readonly Color Steel = new Color(0.42f, 0.41f, 0.38f);

            public static void Build(WeaponPartCatalog c, PartDefinition bolt, PartDefinition pin, PartDefinition spring,
                PartDefinition brake, PartDefinition suppressor, PartDefinition foregrip)
            {
                c.Tags.Tags.AddRange(new[]
                {
                    "Connector.AR15", Ar15Upper, Ar15Grip, Ar15Charging, Ar15Barrel, Ar15GasBlock, Ar15Handguard, Ar15HandguardCarbine,
                    Ar15HandguardRifle, Ar15BufferTube, Ar15Stock, Ar15StockCarbine, Ar15StockRifle,
                    "WeaponPart.Upper", "WeaponPart.Charging", "WeaponPart.GasBlock", "WeaponPart.BufferTube",
                });
                Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);
                Vector3 leftPalm = new Vector3(0f, 0f, 180f);

                // ---------- Komora dolna (korzeń) ----------
                var lower = Part(c, "ar15_lower", "Komora dolna AR-15", "Komora dolna", "", 3, 1, 0.33f, "WeaponPart.Receiver");
                Stats(c, lower, ergonomics: 30f);
                Look(lower, "AR15_Lower", new Vector3(0f, -0.05f, 0.1f), new Vector3(0.022f, 0.08f, 0.19f));
                lower.Description = "Serce broni: spust, przełącznik, gniazdo magazynka. Na niej buduje się resztę.";
                lower.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, -0.015f, 0f)));
                lower.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.05f, -0.04f, 0.27f), leftPalm));
                lower.Anchors.Add(new PartAnchor(WeaponAnchors.Magazine, new Vector3(0f, -0.095f, 0.141f)));
                lower.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineGrip, new Vector3(-0.035f, -0.085f, 0.141f), palmRightFingersDown.eulerAngles));
                lower.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineOut, new Vector3(-0.035f, -0.245f, 0.141f), palmRightFingersDown.eulerAngles));
                lower.Anchors.Add(new PartAnchor(WeaponAnchors.BoltCatch, new Vector3(-0.04f, -0.024f, 0.112f),
                    Quaternion.LookRotation(Vector3.up, Vector3.left).eulerAngles));
                lower.Slots.Add(new PartSlotSpec("upper", "Komora górna", Ar15Upper, required: true));
                lower.Slots.Add(new PartSlotSpec("grip", "Chwyt pistoletowy", Ar15Grip, required: true).At(0f, -0.048f, 0.040f));
                lower.Slots.Add(new PartSlotSpec("buffer", "Rura bufora", Ar15BufferTube, required: true));
                lower.Slots.Add(new PartSlotSpec("spring", "Sprężyna powrotna", SpringMount, required: true).Inside());
                Condition(lower, 0.001f, 0.0001f, MalfunctionType.DoubleFeed, 0.004f, MalfunctionType.DoubleFeed, 0.006f);

                // ---------- Komory górne ----------
                PartDefinition Upper(string id, string name, string model, float mass, float ergo, bool flat, string description)
                {
                    var u = Part(c, id, name, name, Ar15Upper, 2, 1, mass, "WeaponPart.Upper");
                    Stats(c, u, ergonomics: ergo);
                    Look(u, model, new Vector3(0f, flat ? 0.008f : 0.02f, 0.09f), new Vector3(0.024f, flat ? 0.04f : 0.075f, UpperLength));
                    u.Description = description;
                    u.Slots.Add(new PartSlotSpec("barrel", "Lufa", Ar15Barrel, required: true).At(0f, 0f, UpperLength));
                    u.Slots.Add(new PartSlotSpec("charging", "Rączka przeładowania", Ar15Charging, required: true).At(0f, 0.013f, 0f));
                    u.Slots.Add(new PartSlotSpec("bolt", "Zamek", BoltMount, required: true).Inside().At(0f, 0f, 0.08f));
                    if (flat)
                    {
                        u.Slots.Add(new PartSlotSpec("top", "Szyna górna (celownik)", Picatinny).Only(Sight).At(0f, RailTop, RailZ));
                        // Bez celownika: oko nisko nad szyną (strzelanie „na wyczucie”).
                        u.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.04f, -0.08f)));
                    }
                    else u.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, SightLine, 0.021f - 0.13f)));
                    return u;
                }
                var upperA1 = Upper("ar15_upper_a1", "Komora górna z rączką (A1)", "AR15_Upper_A1", 0.30f, 4f, false,
                    "Rączka transportowa z prostym przeziernikiem, jak w CAR-15. Celownika nie zmienisz.");
                var upperA2 = Upper("ar15_upper_a2", "Komora górna z rączką (A2)", "AR15_Upper_A2", 0.33f, 4f, false,
                    "Rączka z przeziernikiem z bębnami i odbijacz łusek, jak w M16A2. Celownika nie zmienisz.");
                var upperFlat = Upper("ar15_upper_flattop", "Komora górna płaska (szyna)", "AR15_Upper_Flattop", 0.25f, 5f, true,
                    "Szyna zamiast rączki, jak w M4A1: załóż kolimator, rączkę albo przeziernik składany.");

                // ---------- Rączki przeładowania ----------
                PartDefinition Charging(string id, string name, string model, float mass, float ergo, string description)
                {
                    var h = Part(c, id, name, name, Ar15Charging, 1, 1, mass, "WeaponPart.Charging");
                    Stats(c, h, ergonomics: ergo);
                    Look(h, model, new Vector3(0f, 0f, -0.012f), new Vector3(0.05f, 0.008f, 0.02f));
                    h.Description = description;
                    return h;
                }
                var chStd = Charging("ar15_ch_std", "Rączka przeładowania", "AR15_ChargingHandle", 0.035f, 0f,
                    "Zwykła rączka: dwa palce na zaczep z lewej. Bez niej broni nie przeładujesz.");
                var chExt = Charging("ar15_ch_ext", "Rączka przeładowania z dużym zaczepem", "AR15_ChargingHandle_Ext", 0.040f, 2f,
                    "Duży zaczep: łatwiej przeładować w rękawicach i bez odrywania oka od celownika.");

                // ---------- Lufy (z nakrętką i pierścieniem łoża; na lufie podstawa muszki, łoże i urządzenie wylotowe) ----------
                PartDefinition Barrel(string id, string name, string model, float length, float gas, string hgConnector, float mass, float ergo, float recoil, string description)
                {
                    var b = Part(c, id, name, name, Ar15Barrel, Mathf.CeilToInt((length + 0.1f) / 0.1f), 1, mass, "WeaponPart.Barrel");
                    Stats(c, b, ergonomics: ergo, recoil: recoil);
                    Look(b, model, new Vector3(0f, 0f, length * 0.5f), new Vector3(0.019f, 0.019f, length));
                    b.Description = description;
                    b.Anchors.Add(new PartAnchor(WeaponAnchors.Muzzle, new Vector3(0f, 0f, length)));
                    // Bez łoża lewa dłoń na lufie (gorącej), przed pierścieniem.
                    b.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.045f, -0.03f, gas * 0.55f), leftPalm));
                    b.Slots.Add(new PartSlotSpec("gas", "Podstawa muszki (blok gazowy)", Ar15GasBlock, required: true).At(0f, 0f, gas));
                    b.Slots.Add(new PartSlotSpec("handguard", "Łoże", hgConnector).At(0f, 0f, HandguardAt));
                    b.Slots.Add(new PartSlotSpec("muzzle", "Urządzenie wylotowe", Thread556).Only(MuzzleDevice).At(0f, 0f, length));
                    Condition(b, 0.003f, 0.0002f, MalfunctionType.FailureToExtract, 0.012f, MalfunctionType.FailureToExtract, 0.004f);
                    return b;
                }
                var barrel115 = Barrel("ar15_barrel_115", "Lufa 11,5\" (292 mm)", "AR15_Barrel_115", 0.258f, 0.188f, Ar15HandguardCarbine, 0.55f, 6f, 1.12f,
                    "Najkrótsza: broń poręczna w ciasnych miejscach, ale głośna i mocniej podbija. Gaz karabinka: krótkie łoże.");
                var barrel145 = Barrel("ar15_barrel_145", "Lufa 14,5\" (368 mm)", "AR15_Barrel_145", 0.334f, 0.188f, Ar15HandguardCarbine, 0.68f, 3f, 1.00f,
                    "Środek: karabinek do wszystkiego. Gaz karabinka: krótkie łoże.");
                var barrel20 = Barrel("ar15_barrel_20", "Lufa 20\" (508 mm)", "AR15_Barrel_20", 0.472f, 0.335f, Ar15HandguardRifle, 1.00f, -4f, 0.92f,
                    "Długa i ciężka: spokojnie trzyma się celu, ale zahacza w korytarzach. Gaz karabinu: tylko długie łoże.");

                // ---------- Podstawa muszki z blokiem gazowym ----------
                var fsb = Part(c, "ar15_fsb", "Podstawa muszki A2 (blok gazowy)", "Podstawa muszki", Ar15GasBlock, 1, 1, 0.11f, "WeaponPart.GasBlock");
                Look(fsb, "AR15_FrontSightBase", new Vector3(0f, 0.02f, 0f), new Vector3(0.02f, 0.07f, 0.04f));
                fsb.Description = "Muszka i blok gazowy w jednym: bez niej broń nie przeładuje się po strzale.";

                // ---------- Łoża ----------
                PartDefinition Handguard(string id, string name, string model, string connector, float length, float mass, float ergo, string description)
                {
                    var h = Part(c, id, name, name, connector, Mathf.CeilToInt(length / 0.1f), 1, mass, "WeaponPart.Handguard");
                    Stats(c, h, ergonomics: ergo);
                    Look(h, model, new Vector3(0f, 0f, length * 0.5f), new Vector3(0.042f, 0.042f, length));
                    h.Description = description;
                    h.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.05f, -0.04f, Mathf.Min(0.1f, length * 0.6f)), leftPalm));
                    return h;
                }
                Handguard("ar15_hg_carbine", "Łoże krótkie okrągłe", "AR15_Handguard_Carbine", Ar15HandguardCarbine, 0.153f, 0.20f, 5f,
                    "Lekkie, okrągłe, jak w M4. Do luf z gazem karabinka.");
                var hgTri = Handguard("ar15_hg_triangle", "Łoże krótkie trójkątne", "AR15_Handguard_Triangle", Ar15HandguardCarbine, 0.153f, 0.16f, 5f,
                    "Stare łoże z CAR-15. Do luf z gazem karabinka.");
                var hgRifle = Handguard("ar15_hg_rifle", "Łoże długie (M16A2)", "AR15_Handguard_Rifle", Ar15HandguardRifle, 0.299f, 0.33f, 2f,
                    "Długie, żebrowane, do lufy 20\".");
                var hgRis = Handguard("ar15_hg_ris", "Łoże z szynami (RIS)", "AR15_Handguard_RIS", Ar15HandguardCarbine, 0.153f, 0.38f, 3f,
                    "Cztery szyny: od spodu chwyt przedni. Cięższe. Do luf z gazem karabinka.");
                hgRis.Slots.Add(new PartSlotSpec("rail_bottom", "Szyna dolna (chwyt przedni)", Picatinny).Only(Foregrip).At(0f, -0.026f, 0.085f));

                // ---------- Urządzenia wylotowe (gwint 5,56) ----------
                var flashA2 = Muzzle(c, "ar15_flash_a2", "Tłumik płomieni A2", Thread556, 0.042f, 0.022f, 0.05f, ergonomics: 0f, recoil: 0.97f);
                Model(flashA2, "AR15_Muzzle_A2");
                flashA2.Description = "Gasi błysk, zamknięty spód nie wzbija kurzu i trochę trzyma lufę w miejscu.";
                var moderator = Muzzle(c, "ar15_moderator", "Tłumik płomieni CAR-15 (długi)", Thread556, 0.094f, 0.03f, 0.09f, ergonomics: -1f, recoil: 0.95f);
                Model(moderator, "AR15_Muzzle_Moderator");
                moderator.Description = "Długi tłumik płomieni z krótkich CAR-15: mniej błysku i huku z krótkiej lufy.";
                Model(brake, "Muzzle_Brake");
                brake.Description = "Mniejszy odrzut, ale głośniej na boki.";

                // ---------- Rury bufora i kolby (w osi lufy, idą do tyłu) ----------
                PartDefinition Buffer(string id, string name, string model, float length, string stockConnector, float mass, string description)
                {
                    var t = Part(c, id, name, name, Ar15BufferTube, Mathf.CeilToInt(length / 0.1f), 1, mass, "WeaponPart.BufferTube");
                    Look(t, model, new Vector3(0f, 0f, -length * 0.5f), new Vector3(0.03f, 0.03f, length));
                    t.Description = description;
                    // Bez kolby: w ramię opiera się koniec rury.
                    t.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0f, -length)));
                    t.Slots.Add(new PartSlotSpec("stock", "Kolba", stockConnector));
                    return t;
                }
                var bufCarbine = Buffer("ar15_buffer_carbine", "Rura bufora karabinka", "AR15_BufferTube_Carbine", 0.185f, Ar15StockCarbine, 0.16f,
                    "Krótka rura z prowadnicą: pod kolby wysuwane (CAR-15, M4).");
                var bufRifle = Buffer("ar15_buffer_rifle", "Rura bufora karabinu", "AR15_BufferTube_Rifle", 0.250f, Ar15StockRifle, 0.25f,
                    "Długa rura z ciężkim buforem: pod kolbę stałą A2, broń pracuje miękko.");

                PartDefinition Stock(string id, string name, string model, string connector, float length, float mass, float ergo, float recoil, string description)
                {
                    var s = Part(c, id, name, name, connector, Mathf.CeilToInt(length / 0.1f), 1, mass, "WeaponPart.Stock");
                    Stats(c, s, ergonomics: ergo, recoil: recoil);
                    Look(s, model, new Vector3(0f, -0.03f, -length * 0.6f), new Vector3(0.036f, 0.1f, length * 0.8f));
                    s.Description = description;
                    s.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, -0.015f, -length)));
                    return s;
                }
                var stockA2 = Stock("ar15_stock_a2", "Kolba stała A2", "AR15_Stock_A2", Ar15StockRifle, 0.292f, 0.30f, 8f, 0.80f,
                    "Długa i stała: broń najspokojniej leży w ramieniu. Tylko na rurę karabinu.");
                var stockCar = Stock("ar15_stock_car15", "Kolba wysuwana CAR-15", "AR15_Stock_CAR15", Ar15StockCarbine, 0.214f, 0.20f, 12f, 0.90f,
                    "Lekka, aluminiowa: krótka broń, ale słabsze oparcie. Na rurę karabinka.");
                var stockM4 = Stock("ar15_stock_m4", "Kolba teleskopowa M4", "AR15_Stock_M4", Ar15StockCarbine, 0.232f, 0.25f, 14f, 0.85f,
                    "Złoty środek: krótka i wygodna. Na rurę karabinka.");

                // ---------- Chwyty pistoletowe ----------
                PartDefinition Grip(string id, string name, string model, float mass, float ergo, string description)
                {
                    var g = Part(c, id, name, name, Ar15Grip, 1, 1, mass, "WeaponPart.Grip");
                    Stats(c, g, ergonomics: ergo);
                    Look(g, model, new Vector3(0f, -0.05f, -0.015f), new Vector3(0.027f, 0.1f, 0.045f), new Vector3(20f, 0f, 0f));
                    g.Description = description;
                    g.Anchors.Add(new PartAnchor(WeaponAnchors.RightGrip, new Vector3(0.03f, 0.006f, -0.015f), new Vector3(0f, 0f, -90f)));
                    return g;
                }
                var gripA1 = Grip("ar15_grip_a1", "Chwyt A1", "AR15_Grip_A1", 0.06f, 6f, "Gładki, stary chwyt.");
                var gripA2 = Grip("ar15_grip_a2", "Chwyt A2", "AR15_Grip_A2", 0.07f, 7f, "Z wypustką pod palec: dłoń sama trafia na miejsce.");

                // ---------- Celowniki (szyna górna komory płaskiej; linia celowania jak przy rączce stałej) ----------
                float los = SightLine - RailTop;
                PartDefinition SightPart(string id, string name, string model, float mass, float ergo, Vector3 eye, string description)
                {
                    var s = Part(c, id, name, name, Picatinny, 1, 1, mass, Sight);
                    if (ergo != 0f) Stats(c, s, ergonomics: ergo);
                    Look(s, model, new Vector3(0f, 0.02f, 0f), new Vector3(0.024f, 0.04f, 0.12f));
                    s.Description = description;
                    s.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, eye));
                    return s;
                }
                SightPart("ar15_sight_handle", "Rączka z przeziernikiem", "AR15_Sight_CarryHandle", 0.20f, 0f,
                    new Vector3(0f, los, -0.067f - 0.13f), "Klasyczny przeziernik na odczepianej rączce. Przy okazji wygodnie się nosi.");
                var redDot = SightPart("ar15_sight_reddot", "Kolimator (tuba)", "AR15_Sight_RedDot", 0.25f, -2f,
                    new Vector3(0f, los, -0.18f), "Czerwona kropka: szybkie celowanie, oboje oczu otwarte. Ciężki.");
                SightPart("ar15_sight_buis", "Przeziernik składany", "AR15_Sight_BUIS", 0.06f, 0f,
                    new Vector3(0f, los, -0.074f - 0.13f), "Mały, lekki przeziernik z tyłu szyny.");

                // ---------- Konfiguracje ----------
                DevicePreset Rifle(string id, string name, PartDefinition upper, PartDefinition charging, PartDefinition barrel, PartDefinition buffer) =>
                    Preset(id, name, lower).Add("upper", upper).Add("upper/charging", charging).Add("upper/bolt", bolt)
                        .Add("upper/bolt/firing_pin", pin).Add("spring", spring).Add("upper/barrel", barrel).Add("upper/barrel/gas", fsb)
                        .Add("buffer", buffer);
                c.Presets.Add(Rifle("preset_ar15_car15", "CAR-15", upperA1, chStd, barrel115, bufCarbine)
                    .Add("upper/barrel/handguard", hgTri).Add("upper/barrel/muzzle", moderator).Add("buffer/stock", stockCar).Add("grip", gripA1));
                c.Presets.Add(Rifle("preset_ar15_m16a2", "M16A2", upperA2, chStd, barrel20, bufRifle)
                    .Add("upper/barrel/handguard", hgRifle).Add("upper/barrel/muzzle", flashA2).Add("buffer/stock", stockA2).Add("grip", gripA2));
                c.Presets.Add(Rifle("preset_ar15_m4a1", "M4A1", upperFlat, chExt, barrel145, bufCarbine)
                    .Add("upper/barrel/handguard", hgRis).Add("upper/barrel/handguard/rail_bottom", foregrip)
                    .Add("upper/barrel/muzzle", flashA2).Add("upper/top", redDot).Add("buffer/stock", stockM4).Add("grip", gripA2));
            }

            /// <summary>Model z Blendera i klocek zastępczy (gdy brak FBX; klocek liczy też środek masy).</summary>
            private static void Look(PartDefinition p, string model, Vector3 center, Vector3 size, Vector3 euler = default)
            {
                p.Visuals.Add(new PartVisualBox(center, size, euler));
                Model(p, model);
            }
        }

        /// <summary>Id części rodziny AR-15 (na stół broni i do testów).</summary>
        public static IEnumerable<PartDefinition> Ar15Parts(WeaponPartCatalog c)
        {
            foreach (var p in c.Parts)
                if (p.Id.StartsWith("ar15_")) yield return p;
        }

        /// <summary>Model z <see cref="ModelFolder"/> (sloty: metal, czerń, stal). Brak pliku = część zostaje klockiem.</summary>
        private static void Model(PartDefinition p, string model)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + model + ".fbx");
            if (go == null) return;
            p.Components.RemoveAll(x => x is ItemModelComponent);
            p.Components.Add(new ItemModelComponent { Model = go, SlotColors = SlotColorsOf(model) });
        }

        /// <summary>
        /// Kolory podsiatek modelu: Unity pomija nieużyte sloty materiałów, więc kolejne podsiatki to kolejne użyte sloty
        /// (metal, czerń, stal) z <c>AR15_Slots.txt</c> (zapisuje make_weapons.py). Brak wpisu = wszystkie trzy.
        /// </summary>
        public static List<Color> SlotColorsOf(string model)
        {
            var palette = new[] { Ar15.Metal, Ar15.Black, Ar15.Steel };
            var colors = new List<Color>();
            string map = ModelFolder + "AR15_Slots.txt";
            if (File.Exists(map))
                foreach (var line in File.ReadAllLines(map))
                {
                    int colon = line.IndexOf(':');
                    if (colon <= 0 || line.Substring(0, colon).Trim() != model) continue;
                    foreach (var token in line.Substring(colon + 1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                        if (int.TryParse(token, out int slot) && slot >= 0 && slot < palette.Length) colors.Add(palette[slot]);
                }
            if (colors.Count == 0) colors.AddRange(palette);
            return colors;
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
