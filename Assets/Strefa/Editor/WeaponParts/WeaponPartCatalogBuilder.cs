using System.Collections.Generic;
using System.IO;
using Strefa.Devices;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Mounting;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.WeaponParts
{
    /// <summary>Podzespoły broni (AR-15), właściwości broni i gotowe konfiguracje.</summary>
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
    /// Części AR-15 (M16A2, M16A1, M4A1) z modelami z rzutów (Kreator assetów FreeCAD → <see cref="ArtFolder"/>).
    /// <see cref="Build"/> tworzy obiekty w pamięci (testy), <see cref="Generate"/> zapisuje je jako assety w <see cref="Folder"/>.
    /// Układ części: wspólny układ AR (x prawo, y góra, +Z wylot, metry, początek = środek komory spustowej),
    /// w nim leżą bez przesunięcia komory, chwyty, rury kolby, kolby, lufy, łoża i rączki. Muszka z blokiem gazowym
    /// i urządzenia wylotowe zależą od długości lufy, więc mają własny początek (środek, tył) i slot na lufie.
    /// Liczby z <c>ArtSource/Weapons/ar15_parts.json</c> (skrypt <c>ArtSource/Tools/ar15_parts.py</c>).
    /// </summary>
    public static class WeaponPartCatalogBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/WeaponParts";
        public const string ArtFolder = "Assets/Strefa/Art/Weapons/AR15";

        // Złącza (twarda kompatybilność) i rodzaje części.
        public const string UpperMount = "Connector.Upper.AR15";
        public const string GripMount = "Connector.Grip.AR15";
        public const string BufferTubeMount = "Connector.BufferTube.AR15";
        public const string StockMount = "Connector.Stock.AR15";
        public const string StockRifle = "Connector.Stock.AR15.Rifle";
        public const string StockCarbine = "Connector.Stock.AR15.Carbine";
        public const string BarrelMount = "Connector.Barrel.AR15";
        public const string GasBlockMount = "Connector.GasBlock.AR15";
        public const string HandguardMount = "Connector.Handguard.AR15";
        public const string HandguardRifle = "Connector.Handguard.AR15.Rifle";
        public const string HandguardCarbine = "Connector.Handguard.AR15.Carbine";
        public const string ChargingHandleMount = "Connector.ChargingHandle.AR15";
        public const string CarryHandleMount = "Connector.Rail.CarryHandle";
        public const string Thread556 = "Connector.Thread.556";
        public const string Thread545 = "Connector.Thread.545";
        public const string BoltMount = "Connector.Bolt.AR15";
        public const string FiringPinMount = "Connector.FiringPin.AR15";
        public const string SpringMount = "Connector.Spring.Buffer";

        public const string Sight = "WeaponPart.Sight";
        public const string MuzzleDevice = "WeaponPart.Muzzle";
        public const string LightPart = "WeaponPart.Light";
        /// <summary>Wysokość osi lufy w układzie AR (y), wokół niej leżą opaski na łożu.</summary>
        public const float BoreY = 0.033f;

        private static bool _saveAssets;

        [MenuItem("Strefa/Broń/Wygeneruj części broni", priority = 30)]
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

        /// <summary>Siatka modelu części z <see cref="ArtFolder"/> (null, gdy brak pliku).</summary>
        public static Mesh LoadMesh(string id)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{ArtFolder}/{id}.obj"))
                if (o is Mesh m) return m;
            return null;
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
                UpperMount, GripMount, BufferTubeMount, StockMount, StockRifle, StockCarbine, BarrelMount, GasBlockMount,
                HandguardMount, HandguardRifle, HandguardCarbine, ChargingHandleMount, CarryHandleMount, Thread556, Thread545,
                BoltMount, FiringPinMount, SpringMount,
                "WeaponPart.Lower", "WeaponPart.Upper", "WeaponPart.Stock", "WeaponPart.BufferTube", "WeaponPart.Grip",
                "WeaponPart.Barrel", "WeaponPart.GasBlock", "WeaponPart.Handguard", "WeaponPart.ChargingHandle",
                Sight, MuzzleDevice, LightPart, "WeaponPart.Internal.Bolt", "WeaponPart.Internal.FiringPin", "WeaponPart.Internal.Spring",
            };

            Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);
            var leftHand = new Vector3(0f, 0f, 180f);
            var rightHand = new Vector3(0f, 0f, -90f);

            // ---------- Komora spustowa (korzeń): chwyt, rura kolby, komora zamkowa; gniazdo magazynka ----------
            var lower = Part(c, "ar_lower", "Komora spustowa AR-15", "Kom. spustowa", "", 3, 2, 0.55f, "WeaponPart.Lower");
            Stats(c, lower, ergonomics: 20f);
            Models(lower, "ar_lower");
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0f, -0.0996f)));
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.045f, -0.03f, 0.0f), leftHand));
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.Magazine, new Vector3(0f, 0.0251f, 0.0641f)));
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineGrip, new Vector3(-0.035f, -0.04f, 0.064f), palmRightFingersDown.eulerAngles));
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineOut, new Vector3(-0.035f, -0.20f, 0.064f), palmRightFingersDown.eulerAngles));
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.BoltCatch, new Vector3(-0.03f, 0.03f, 0.015f),
                Quaternion.LookRotation(Vector3.up, Vector3.left).eulerAngles));
            lower.Slots.Add(new PartSlotSpec("upper", "Komora zamkowa", UpperMount, required: true));
            lower.Slots.Add(new PartSlotSpec("grip", "Chwyt pistoletowy", GripMount, required: true));
            lower.Slots.Add(new PartSlotSpec("buffer", "Rura kolby (bufor)", BufferTubeMount, required: true));

            // ---------- Komory zamkowe (zamek, rączka, lufa; M4A1: szyna na rączkę z celownikiem) ----------
            var upperA2 = Upper(c, "ar_upper_m16a2", "Komora zamkowa M16A2", 0.75f, ergonomics: 15f);
            upperA2.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.094f, -0.24f)));
            var upperA1 = Upper(c, "ar_upper_m16a1", "Komora zamkowa M16A1", 0.72f, ergonomics: 14f);
            upperA1.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.094f, -0.24f)));
            var upperM4 = Upper(c, "ar_upper_m4a1", "Komora zamkowa M4A1 (płaska)", 0.55f, ergonomics: 16f);
            upperM4.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.075f, -0.24f)));
            upperM4.Slots.Add(new PartSlotSpec("top", "Szyna górna (celownik)", CarryHandleMount).Only(Sight));

            var carryHandle = Part(c, "ar_carry_handle", "Rączka transportowa z przeziernikiem", "Rączka", CarryHandleMount, 2, 1, 0.17f, Sight);
            Stats(c, carryHandle, ergonomics: -1f);
            Models(carryHandle, "ar_carry_handle");
            carryHandle.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.094f, -0.24f)));

            var chargeEarly = Part(c, "ar_charge_early", "Rączka zamka (wczesna)", "Rączka zamka", ChargingHandleMount, 2, 1, 0.05f, "WeaponPart.ChargingHandle");
            Models(chargeEarly, "ar_charge_early");
            var chargeM4 = Part(c, "ar_charge_m4", "Rączka zamka M4", "Rączka zamka", ChargingHandleMount, 2, 1, 0.05f, "WeaponPart.ChargingHandle");
            Stats(c, chargeM4, ergonomics: 1f);
            Models(chargeM4, "ar_charge_m4");

            // ---------- Mechanizm (bez modelu, tylko stan) ----------
            var bolt = Part(c, "ar_bolt", "Zamek z suwadłem", "Zamek", BoltMount, 2, 1, 0.3f, "WeaponPart.Internal.Bolt");
            bolt.Slots.Add(new PartSlotSpec("firing_pin", "Iglica", FiringPinMount, required: true));
            Condition(bolt, 0.004f, 0.0004f, MalfunctionType.FailureToExtract, 0.02f, MalfunctionType.FailureToExtract, 0.03f);
            var pin = Part(c, "ar_firing_pin", "Iglica", "Iglica", FiringPinMount, 1, 1, 0.01f, "WeaponPart.Internal.FiringPin");
            Condition(pin, 0.002f, 0.0005f, MalfunctionType.FailureToFire, 0.006f, MalfunctionType.FailureToFire, 0.02f);
            var spring = Part(c, "ar_buffer_spring", "Sprężyna powrotna z buforem", "Sprężyna", SpringMount, 2, 1, 0.1f, "WeaponPart.Internal.Spring");
            Condition(spring, 0.003f, 0.0003f, MalfunctionType.FailureToFeed, 0.015f, MalfunctionType.FailureToEject, 0.02f);

            // ---------- Chwyty pistoletowe ----------
            var gripA2 = Grip(c, "ar_grip_a2", "Chwyt A2", 0.07f, ergonomics: 6f);
            var gripA1 = Grip(c, "ar_grip_a1", "Chwyt A1", 0.07f, ergonomics: 5f);

            // ---------- Rury kolby (karabinowa / karabinkowa) i kolby ----------
            var tubeRifle = Tube(c, "ar_tube_rifle", "Rura kolby karabinowa", 0.15f, StockRifle);
            var tubeCarbine = Tube(c, "ar_tube_carbine", "Rura kolby karabinkowa", 0.12f, StockCarbine);
            var stockA2 = Stock(c, "ar_stock_a2", "Kolba A2", StockRifle, 0.45f, -0.3685f, ergonomics: 12f, recoil: 0.80f);
            var stockA1 = Stock(c, "ar_stock_a1", "Kolba A1", StockRifle, 0.40f, -0.3504f, ergonomics: 11f, recoil: 0.82f);
            var stockM4 = Stock(c, "ar_stock_m4", "Kolba M4 (składana)", StockCarbine, 0.30f, -0.2832f, ergonomics: 16f, recoil: 0.90f);

            // ---------- Lufy (muszka z blokiem gazowym, łoże, urządzenie wylotowe) ----------
            var barrel508 = Barrel(c, "ar_barrel_508", "Lufa 508 mm (20\")", 0.90f, HandguardRifle,
                gasBlock: new Vector3(0.0007f, 0.0511f, 0.4489f), muzzle: new Vector3(0.0004f, 0.0297f, 0.5941f), front: 0.6109f,
                ergonomics: 0f, recoil: 1f);
            var barrel370 = Barrel(c, "ar_barrel_370", "Lufa 370 mm (14,5\")", 0.70f, HandguardCarbine,
                gasBlock: new Vector3(0.0007f, 0.0511f, 0.3127f), muzzle: new Vector3(0.0004f, 0.0297f, 0.4498f), front: 0.4654f,
                ergonomics: 4f, recoil: 1.08f);

            var frontSight = Part(c, "ar_front_sight", "Muszka z blokiem gazowym", "Muszka", GasBlockMount, 1, 1, 0.20f, "WeaponPart.GasBlock");
            Models(frontSight, "ar_front_sight");

            // ---------- Łoża (karabinowe na lufę 508, karabinkowe na 370) ----------
            // Odcinek na opaski: całe łoże (z, metry) bez krańców przy pierścieniu i przy muszce.
            var hgA2 = Handguard(c, "ar_hg_a2", "Łoże A2 (okrągłe)", HandguardRifle, 0.30f, 0.11f, ergonomics: 3f, 0.115f, 0.41f, "ar_hg_a2_top", "ar_hg_a2_bottom");
            var hgA1 = Handguard(c, "ar_hg_a1", "Łoże A1 (trójkątne)", HandguardRifle, 0.25f, 0.11f, ergonomics: 2f, 0.115f, 0.41f, "ar_hg_a1");
            var hgM4 = Handguard(c, "ar_hg_m4", "Łoże M4", HandguardCarbine, 0.22f, 0.15f, ergonomics: 6f, 0.115f, 0.275f, "ar_hg_m4_top", "ar_hg_m4_bottom");

            // ---------- Dodatki przypinane opaskami (stół z opaskami) ----------
            var light = Part(c, "light_tac90", "Latarka taktyczna (lata 90.)", "Latarka", "", 1, 1, 0.12f, LightPart);
            light.Components.Add(FlashlightComponent.Tactical90s());

            // ---------- Urządzenia wylotowe (nadpisują wylot lufy) ----------
            var muzzleA2 = Muzzle(c, "ar_muzzle_a2", "Tłumik płomienia A2", Thread556, 0.0443f, 0.05f, ergonomics: -1f, recoil: 0.90f);
            var muzzleA1 = Muzzle(c, "ar_muzzle_a1", "Tłumik płomienia A1 (trójzębny)", Thread556, 0.0445f, 0.05f, ergonomics: -1f, recoil: 0.95f);
            Muzzle(c, "ak74_muzzle", "Hamulec wylotowy AK-74", Thread545, 0.0812f, 0.08f, ergonomics: -1f, recoil: 0.80f);

            // ---------- Konfiguracje ----------
            DevicePreset Rifle(string id, string name, PartDefinition upper, PartDefinition charge) =>
                Preset(id, name, lower).Add("upper", upper).Add("upper/bolt", bolt).Add("upper/bolt/firing_pin", pin)
                    .Add("upper/charge", charge);
            c.Presets.Add(Rifle("preset_m16a2", "M16A2", upperA2, chargeEarly)
                .Add("grip", gripA2).Add("buffer", tubeRifle).Add("buffer/spring", spring).Add("buffer/stock", stockA2)
                .Add("upper/barrel", barrel508).Add("upper/barrel/gas_block", frontSight).Add("upper/barrel/handguard", hgA2)
                .Add("upper/barrel/muzzle", muzzleA2));
            c.Presets.Add(Rifle("preset_m4a1", "M4A1", upperM4, chargeM4)
                .Add("upper/top", carryHandle)
                .Add("grip", gripA2).Add("buffer", tubeCarbine).Add("buffer/spring", spring).Add("buffer/stock", stockM4)
                .Add("upper/barrel", barrel370).Add("upper/barrel/gas_block", frontSight).Add("upper/barrel/handguard", hgM4)
                .Add("upper/barrel/muzzle", muzzleA2));
            c.Presets.Add(Rifle("preset_m16a1", "M16A1", upperA1, chargeEarly)
                .Add("grip", gripA1).Add("buffer", tubeRifle).Add("buffer/spring", spring).Add("buffer/stock", stockA1)
                .Add("upper/barrel", barrel508).Add("upper/barrel/gas_block", frontSight).Add("upper/barrel/handguard", hgA1)
                .Add("upper/barrel/muzzle", muzzleA1));
            return c;
        }

        // ---------- Pomocnicze ----------

        private static void Models(PartDefinition p, params string[] meshIds)
        {
            foreach (var id in meshIds)
            {
                var mesh = LoadMesh(id);
                if (mesh != null) p.Models.Add(new PartModel(mesh));
                else Debug.LogWarning($"[Strefa] Brak modelu {ArtFolder}/{id}.obj");
            }
        }

        private static PartDefinition Upper(WeaponPartCatalog c, string id, string name, float mass, float ergonomics)
        {
            var u = Part(c, id, name, "Kom. zamkowa", UpperMount, 3, 1, mass, "WeaponPart.Upper");
            Stats(c, u, ergonomics: ergonomics);
            Models(u, id);
            u.Slots.Add(new PartSlotSpec("barrel", "Lufa", BarrelMount, required: true));
            u.Slots.Add(new PartSlotSpec("bolt", "Zamek", BoltMount, required: true));
            u.Slots.Add(new PartSlotSpec("charge", "Rączka zamka", ChargingHandleMount, required: true));
            Condition(u, 0.001f, 0.0001f, MalfunctionType.DoubleFeed, 0.004f, MalfunctionType.DoubleFeed, 0.006f);
            return u;
        }

        private static PartDefinition Grip(WeaponPartCatalog c, string id, string name, float mass, float ergonomics)
        {
            var g = Part(c, id, name, name, GripMount, 1, 1, mass, "WeaponPart.Grip");
            Stats(c, g, ergonomics: ergonomics);
            Models(g, id);
            // Nadgarstek z prawej, nad środkiem chwytu (chwyt pochylony do tyłu).
            g.Anchors.Add(new PartAnchor(WeaponAnchors.RightGrip, new Vector3(0.03f, -0.024f, -0.10f), new Vector3(0f, 0f, -90f)));
            return g;
        }

        private static PartDefinition Tube(WeaponPartCatalog c, string id, string name, float mass, string stockConnector)
        {
            var t = Part(c, id, name, "Rura kolby", BufferTubeMount, 3, 1, mass, "WeaponPart.BufferTube");
            Models(t, id);
            t.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0.03f, id == "ar_tube_rifle" ? -0.3389f : -0.2804f)));
            t.Slots.Add(new PartSlotSpec("stock", "Kolba", stockConnector));
            t.Slots.Add(new PartSlotSpec("spring", "Sprężyna powrotna", SpringMount, required: true));
            return t;
        }

        private static PartDefinition Stock(WeaponPartCatalog c, string id, string name, string connector, float mass, float buttZ,
            float ergonomics, float recoil)
        {
            var s = Part(c, id, name, name, connector, 3, 1, mass, "WeaponPart.Stock");
            Stats(c, s, ergonomics: ergonomics, recoil: recoil);
            Models(s, id);
            s.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0f, buttZ)));
            return s;
        }

        private static PartDefinition Barrel(WeaponPartCatalog c, string id, string name, float mass, string handguardConnector,
            Vector3 gasBlock, Vector3 muzzle, float front, float ergonomics, float recoil)
        {
            var b = Part(c, id, name, name, BarrelMount, Mathf.CeilToInt(front / 0.1f), 1, mass, "WeaponPart.Barrel");
            Stats(c, b, ergonomics: ergonomics, recoil: recoil);
            Models(b, id);
            b.Anchors.Add(new PartAnchor(WeaponAnchors.Muzzle, new Vector3(0f, 0.0333f, front)));
            b.Slots.Add(new PartSlotSpec("gas_block", "Muszka z blokiem gazowym", GasBlockMount, required: true).At(gasBlock.x, gasBlock.y, gasBlock.z));
            b.Slots.Add(new PartSlotSpec("handguard", "Łoże", handguardConnector));
            b.Slots.Add(new PartSlotSpec("muzzle", "Urządzenie wylotowe", Thread556).Only(MuzzleDevice).At(muzzle.x, muzzle.y, muzzle.z));
            Condition(b, 0.003f, 0.0002f, MalfunctionType.FailureToExtract, 0.012f, MalfunctionType.FailureToExtract, 0.004f);
            return b;
        }

        private static PartDefinition Handguard(WeaponPartCatalog c, string id, string name, string connector, float mass, float handZ,
            float ergonomics, float zoneStart, float zoneEnd, params string[] meshes)
        {
            var h = Part(c, id, name, name, connector, 3, 1, mass, "WeaponPart.Handguard");
            Stats(c, h, ergonomics: ergonomics);
            Models(h, meshes);
            // Bez górnych 90° (przyrządy celownicze), reszta dookoła łoża.
            h.StrapZones = new List<StrapZone>
            {
                new StrapZone("handguard", "Łoże", new Vector3(0f, BoreY, zoneStart), new Vector3(0f, BoreY, zoneEnd), 45f, 315f),
            };
            h.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, new Vector3(-0.055f, -0.025f, handZ), new Vector3(0f, 0f, 180f)));
            return h;
        }

        private static PartDefinition Muzzle(WeaponPartCatalog c, string id, string name, string thread, float length, float mass,
            float ergonomics, float recoil)
        {
            var m = Part(c, id, name, name, thread, 1, 1, mass, MuzzleDevice);
            Stats(c, m, ergonomics: ergonomics, recoil: recoil);
            Models(m, id);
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
            d.Models = new List<PartModel>();
            d.StrapZones = new List<StrapZone>();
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
