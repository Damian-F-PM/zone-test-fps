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
        /// <summary>Szyna na zaciskach śrubowych: regulowane obejmy, pasują na łoże i lufę.</summary>
        public const string ClampMount = "Connector.Clamp";
        public const string Picatinny = "Connector.Rail.Picatinny";
        /// <summary>Kaliber AR-15 (tag amunicji bez rodzaju pocisku).</summary>
        public const string Caliber556 = "Ammo.556x45";

        public const string Sight = "WeaponPart.Sight";
        public const string MuzzleDevice = "WeaponPart.Muzzle";
        public const string LightPart = "WeaponPart.Light";
        public const string RailPart = "WeaponPart.Rail";
        public const string ForegripPart = "WeaponPart.Foregrip";
        public const string LaserPart = "WeaponPart.Laser";
        /// <summary>Wierzch szyny na płaskiej komorze M4 (y) i jej zakres (z), z modelu.</summary>
        public const float UpperRailTop = 0.0603f, UpperRailStart = -0.04f, UpperRailLength = 0.14f;
        /// <summary>Oś optyczna kolimatora i lunety nad wierzchem szyny.</summary>
        public const float RedDotAxis = 0.03f, ScopeAxis = 0.038f;
        public const string MeshFolder = Folder + "/Meshes";
        /// <summary>Wysokość wierzchu szyny Picatinny (placeholder) nad jej podstawą.</summary>
        public const float RailTop = 0.0095f;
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
                BoltMount, FiringPinMount, SpringMount, ClampMount, Picatinny, RailPart, ForegripPart,
                "WeaponPart.Lower", "WeaponPart.Upper", "WeaponPart.Stock", "WeaponPart.BufferTube", "WeaponPart.Grip",
                "WeaponPart.Barrel", "WeaponPart.GasBlock", "WeaponPart.Handguard", "WeaponPart.ChargingHandle",
                Sight, MuzzleDevice, LightPart, LaserPart, "WeaponPart.Internal.Bolt", "WeaponPart.Internal.FiringPin", "WeaponPart.Internal.Spring",
            };
            foreach (var t in WeaponArsenalCatalog.PartTags())
                if (!c.Tags.Tags.Contains(t)) c.Tags.Tags.Add(t);

            Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);

            // ---------- Komora spustowa (korzeń): chwyt, rura kolby, komora zamkowa; gniazdo magazynka ----------
            var lower = Part(c, "ar_lower", "Komora spustowa AR-15", "Kom. spustowa", "", 3, 2, 0.55f, "WeaponPart.Lower");
            Stats(c, lower, ergonomics: 20f);
            Models(lower, "ar_lower");
            lower.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0f, -0.0996f)));
            // Bez łoża lewa dłoń obejmuje gniazdo magazynka od spodu (wskazujący przy przedniej krawędzi).
            lower.Anchors.Add(PartAnchor.Grip(WeaponAnchors.LeftGrip, new Vector3(0f, -0.005f, 0.10f), Vector3.back, HandguardPalm, 0.02f));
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
            // Płaska komora: szyna Picatinny na wierzchu (rączka z przeziernikiem albo kolimator / luneta, przesuwane po ząbkach).
            upperM4.Slots.Add(new PartSlotSpec("top", "Szyna górna (celownik)", Picatinny).Only(Sight)
                .At(0f, UpperRailTop, UpperRailStart).Rail(UpperRailLength));

            var carryHandle = Part(c, "ar_carry_handle", "Rączka transportowa z przeziernikiem", "Rączka", Picatinny, 2, 1, 0.17f, Sight);
            Stats(c, carryHandle, ergonomics: -1f);
            // Model w układzie komory; początek rączki = początek szyny (cała długość szyny).
            var onRail = new Vector3(0f, -UpperRailTop, -UpperRailStart);
            carryHandle.Models.Add(new PartModel(LoadMesh("ar_carry_handle"), onRail));
            carryHandle.RailFootprint = UpperRailLength;
            carryHandle.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, 0.094f, -0.24f) + onRail));

            var redDot = Part(c, "sight_reddot", "Kolimator (placeholder)", "Kolimator", Picatinny, 1, 1, 0.20f, Sight);
            Stats(c, redDot, ergonomics: -1f);
            redDot.RailFootprint = 0.05f;
            redDot.Models.Add(new PartModel(GeneratedMesh("sight_reddot", RedDotMesh())));
            redDot.Components.Add(new ReflexSightComponent { DotSize = 0.0014f });
            redDot.Anchors.Add(new PartAnchor(OpticsAnchors.Reticle, new Vector3(0f, RedDotAxis, 0.044f)));
            redDot.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, RedDotAxis, -0.20f)));

            var scope = Part(c, "sight_scope_4x", "Luneta 4× (placeholder)", "Luneta", Picatinny, 3, 1, 0.55f, Sight);
            Stats(c, scope, ergonomics: -4f);
            scope.RailFootprint = 0.12f;
            scope.Models.Add(new PartModel(GeneratedMesh("sight_scope_4x", ScopeMesh())));
            scope.Components.Add(new ScopeComponent { Magnification = 4f, EyepieceRadius = 0.016f });
            scope.Anchors.Add(new PartAnchor(OpticsAnchors.ScopeEyepiece, new Vector3(0f, ScopeAxis, ScopeEyepieceZ - 0.0005f)));
            scope.Anchors.Add(new PartAnchor(OpticsAnchors.ScopeObjective, new Vector3(0f, ScopeAxis, ScopeObjectiveZ + 0.002f)));
            // Odległość oka od okularu (ok. 7,5 cm).
            scope.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, new Vector3(0f, ScopeAxis, ScopeEyepieceZ - 0.075f)));

            var chargeEarly = Part(c, "ar_charge_early", "Rączka zamka (wczesna)", "Rączka zamka", ChargingHandleMount, 2, 1, 0.05f, "WeaponPart.ChargingHandle");
            Models(chargeEarly, "ar_charge_early");
            var chargeM4 = Part(c, "ar_charge_m4", "Rączka zamka M4", "Rączka zamka", ChargingHandleMount, 2, 1, 0.05f, "WeaponPart.ChargingHandle");
            Stats(c, chargeM4, ergonomics: 1f);
            Models(chargeM4, "ar_charge_m4");

            // ---------- Mechanizm (bez modelu, tylko stan) ----------
            var bolt = Part(c, "ar_bolt", "Zamek z suwadłem", "Zamek", BoltMount, 2, 1, 0.3f, "WeaponPart.Internal.Bolt");
            bolt.Slots.Add(new PartSlotSpec("firing_pin", "Iglica", FiringPinMount, required: true).Inside());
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
            RailZoneOn(barrel508, "barrel", "Lufa", 0.484f, 0.586f, 2, BarrelFasteners);
            var barrel370 = Barrel(c, "ar_barrel_370", "Lufa 370 mm (14,5\")", 0.70f, HandguardCarbine,
                gasBlock: new Vector3(0.0007f, 0.0511f, 0.3127f), muzzle: new Vector3(0.0004f, 0.0297f, 0.4498f), front: 0.4654f,
                ergonomics: 4f, recoil: 1.08f);
            RailZoneOn(barrel370, "barrel", "Lufa", 0.348f, 0.442f, 2, BarrelFasteners);

            var frontSight = Part(c, "ar_front_sight", "Muszka z blokiem gazowym", "Muszka", GasBlockMount, 1, 1, 0.20f, "WeaponPart.GasBlock");
            Models(frontSight, "ar_front_sight");

            // ---------- Łoża (karabinowe na lufę 508, karabinkowe na 370) ----------
            // Odcinek na opaski: całe łoże (z, metry) bez krańców przy pierścieniu i przy muszce.
            var hgA2 = Handguard(c, "ar_hg_a2", "Łoże A2 (okrągłe)", HandguardRifle, 0.30f, 0.11f, ergonomics: 3f, 0.115f, 0.41f, "ar_hg_a2_top", "ar_hg_a2_bottom");
            var hgA1 = Handguard(c, "ar_hg_a1", "Łoże A1 (trójkątne)", HandguardRifle, 0.25f, 0.11f, ergonomics: 2f, 0.115f, 0.41f, "ar_hg_a1");
            var hgM4 = Handguard(c, "ar_hg_m4", "Łoże M4", HandguardCarbine, 0.22f, 0.15f, ergonomics: 6f, 0.115f, 0.275f, "ar_hg_m4_top", "ar_hg_m4_bottom");
            // Szyny na łożu: kilka, ustawiane wzdłuż i co 30° wokół osi; wierzch zostaje na przyrządy.
            HandguardRails(hgA2, 0.115f, 0.41f);
            HandguardRails(hgA1, 0.115f, 0.41f);
            HandguardRails(hgM4, 0.115f, 0.275f);

            // ---------- Szyny na zaciskach (interfejs montażowy, placeholder Picatinny) i dodatki na szynę ----------
            RailOnClamps(c, "rail_clamp_50", "Szyna 5 cm (Picatinny)", 0.05f, 0.06f, ergonomics: -1f);
            RailOnClamps(c, "rail_clamp_100", "Szyna 10 cm (Picatinny)", 0.10f, 0.10f, ergonomics: -2f);
            var foregrip = Part(c, "foregrip_vertical", "Chwyt przedni pionowy", "Chwyt przedni", Picatinny, 1, 2, 0.09f, ForegripPart);
            Stats(c, foregrip, ergonomics: 4f, recoil: 0.93f);
            foregrip.RailFootprint = 0.03f;
            foregrip.UniqueKind = "foregrip";
            foregrip.Models.Add(new PartModel(GeneratedMesh("foregrip_vertical", ForegripMesh())));
            // Walec chwytu wzdłuż bryły (oś +Y chwytu = od szyny na zewnątrz), wskazujący tuż przy szynie; wnętrze dłoni z boku
            // i z tyłu (na szynie od spodu: lewy bok broni). Promień jak bryła obrotowa.
            foregrip.Anchors.Add(PartAnchor.Grip(WeaponAnchors.LeftGrip, new Vector3(0f, 0.022f, 0.015f), Vector3.up, new Vector3(-1f, 0f, 0.35f), 0.013f));
            var railLight = Part(c, "light_rail", "Latarka na szynę", "Latarka", Picatinny, 1, 1, 0.14f, LightPart);
            Stats(c, railLight, ergonomics: -1f);
            railLight.RailFootprint = 0.02f;
            railLight.Components.Add(FlashlightComponent.Tactical90s());
            railLight.Models.Add(new PartModel(GeneratedMesh("light_rail", RailLightMesh(railLight.FindComponent<FlashlightComponent>().Profile))));
            railLight.Anchors.Add(new PartAnchor(RailLights.Emitter, new Vector3(0f, RailLightAxis, RailLightTail + 0.136f)));
            railLight.Anchors.Add(new PartAnchor(RailLights.Switch, new Vector3(0f, RailLightAxis, RailLightTail - 0.004f)));

            Laser(c, "laser_visible", "Laser widzialny (placeholder)", infrared: false, new Color(1f, 0.08f, 0.04f));
            Laser(c, "laser_ir", "Laser podczerwieni IR (placeholder)", infrared: true, new Color(0.75f, 1f, 0.75f));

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
                .Add("upper/barrel/muzzle", muzzleA2).Ammo(Caliber556, "5,56×45", 30, LoadMesh("ar_mag_30"))
                .Fire(800f, FireMode.Semi, FireMode.Burst));
            c.Presets.Add(Rifle("preset_m4a1", "M4A1", upperM4, chargeM4)
                .Add("upper/top", carryHandle)
                .Add("grip", gripA2).Add("buffer", tubeCarbine).Add("buffer/spring", spring).Add("buffer/stock", stockM4)
                .Add("upper/barrel", barrel370).Add("upper/barrel/gas_block", frontSight).Add("upper/barrel/handguard", hgM4)
                .Add("upper/barrel/muzzle", muzzleA2).Ammo(Caliber556, "5,56×45", 30, LoadMesh("ar_mag_30"))
                .Fire(800f, FireMode.Semi, FireMode.Auto));
            c.Presets.Add(Rifle("preset_m16a1", "M16A1", upperA1, chargeEarly)
                .Add("grip", gripA1).Add("buffer", tubeRifle).Add("buffer/spring", spring).Add("buffer/stock", stockA1)
                .Add("upper/barrel", barrel508).Add("upper/barrel/gas_block", frontSight).Add("upper/barrel/handguard", hgA1)
                .Add("upper/barrel/muzzle", muzzleA1).Ammo(Caliber556, "5,56×45", 20, LoadMesh("ar_mag_20"))
                .Fire(750f, FireMode.Semi, FireMode.Auto));

            // ---------- Arsenał: pozostałe bronie z rzutów (po jednej konfiguracji) ----------
            WeaponArsenalCatalog.AddTo(c, (id, name, shortName, connector, w, h, mass, tags) => Part(c, id, name, shortName, connector, w, h, mass, tags), Preset);
            Describe(c);
            GripCalibration.ApplyTo(c.Parts);
            return c;
        }

        // ---------- Opisy u rusznikarza (słowami, bez tabel) ----------

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            { "ar_upper_m16a2", "Rączka transportowa z przeziernikiem A2 (regulacja na wiatr i odległość)." },
            { "ar_upper_m16a1", "Wczesna komora z prostszym przeziernikiem A1." },
            { "ar_upper_m4a1", "Płaska, z szyną na wierzchu: celownik albo rączka transportowa do wyboru. Lżejsza." },
            { "ar_carry_handle", "Rączka z przeziernikiem na płaską komorę M4." },
            { "ar_charge_early", "Zwykła rączka zamka." },
            { "ar_charge_m4", "Rączka M4, łatwiej złapać." },
            { "ar_grip_a2", "Chwyt z podpórką pod palec." },
            { "ar_grip_a1", "Gładki chwyt, trochę gorzej leży w dłoni." },
            { "ar_tube_rifle", "Długa rura: tylko kolby karabinowe (A1, A2)." },
            { "ar_tube_carbine", "Krótka rura: kolba M4." },
            { "ar_stock_a2", "Długa, stała, najlepiej tłumi odrzut, ale broń jest długa." },
            { "ar_stock_a1", "Krótsza od A2, podobnie tłumi odrzut." },
            { "ar_stock_m4", "Krótka i lekka, broń zwrotna w ciasnych miejscach; odrzut trochę mocniej." },
            { "ar_barrel_508", "Długa lufa: łoże karabinowe, broń dłuższa i cięższa, ale spokojna." },
            { "ar_barrel_370", "Krótka lufa: łoże karabinkowe, broń zwrotna, mocniej podbija." },
            { "ar_front_sight", "Muszka i blok gazowy: bez nich broń nie działa." },
            { "ar_hg_a2", "Okrągłe łoże z dwóch połówek." },
            { "ar_hg_a1", "Trójkątne łoże, lżejsze." },
            { "ar_hg_m4", "Krótkie łoże karabinka." },
            { "ar_muzzle_a2", "Tłumik płomienia, trochę zmniejsza podrzut." },
            { "ar_muzzle_a1", "Trójzębny tłumik płomienia." },
            { "ak74_muzzle", "Hamulec z AK-74: inny gwint (5,45), na AR-15 nie wejdzie." },
            { "rail_clamp_50", "Krótki odcinek szyny: na łoże albo lufę, w dowolnym miejscu i pod kątem; przykręcony, na obejmach, trytytkach albo taśmie." },
            { "rail_clamp_100", "Długi odcinek szyny: zmieści chwyt i dodatek albo przesunie się dalej." },
            { "foregrip_vertical", "Pionowy chwyt: lewa dłoń trzyma go zamiast łoża (szyna od dołu do lewego boku, w zasięgu ręki), mniejszy odrzut. Tylko jeden w broni." },
            { "light_rail", "Latarka na szynę (L włącza, ręka sięga do włącznika z tyłu)." },
            { "laser_visible", "Czerwona kropka tam, gdzie celuje laser (J włącza)." },
            { "laser_ir", "Laser podczerwieni: kropkę i wiązkę widać tylko w podglądzie IR (N), J włącza." },
            { "sight_reddot", "Kolimator na szynę górną: kropka na osi, cel widać przez otwarty tubus." },
            { "sight_scope_4x", "Luneta 4×: w celowaniu powiększa tylko to, co widać w okularze." },
        };

        private static void Describe(WeaponPartCatalog c)
        {
            foreach (var p in c.Parts)
                if (Descriptions.TryGetValue(p.Id, out var d)) p.Description = d;
        }

        // ---------- Odcinki na szyny ----------

        public const string RailSlotPrefix = "rail_";
        private static readonly FastenerKind[] HandguardFasteners =
            { FastenerKind.ScrewClamp, FastenerKind.Screws, FastenerKind.ZipTie, FastenerKind.SteelZipTie, FastenerKind.HoseClamp, FastenerKind.Tape };
        /// <summary>W lufę się nie wkręca.</summary>
        private static readonly FastenerKind[] BarrelFasteners =
            { FastenerKind.ScrewClamp, FastenerKind.ZipTie, FastenerKind.SteelZipTie, FastenerKind.HoseClamp, FastenerKind.Tape };

        /// <summary>
        /// Odcinek na <paramref name="slots"/> szyn wzdłuż osi lufy (z od <paramref name="z0"/> do <paramref name="z1"/>)
        /// z tablicą odległości powierzchni od osi (przekroje siatek części co 5 mm, 12 godzin).
        /// </summary>
        private static void RailZoneOn(PartDefinition host, string id, string name, float z0, float z1, int slots, FastenerKind[] fasteners)
        {
            var zone = new RailZone(id, name, new Vector3(0f, BoreY, z0), new Vector3(0f, BoreY, z1), fasteners);
            ComputeSupport(zone, host);
            host.RailZones.Add(zone);
            for (int i = 1; i <= slots; i++)
                host.Slots.Add(new PartSlotSpec($"{RailSlotPrefix}{id}_{i}", $"Szyna na odcinku: {name.ToLowerInvariant()} ({i})", ClampMount)
                    .Only(RailPart).InZone(id));
        }

        public const string HandguardZone = "handguard";
        public const int HandguardRailSlots = 3;

        /// <summary>
        /// Szyny na łożu (każde łoże w grze, także w broniach arsenału): odcinek wzdłuż osi lufy od <paramref name="z0"/>
        /// do <paramref name="z1"/>, trzy sloty na szyny na zaciskach, wszystkie mocowania.
        /// </summary>
        public static void HandguardRails(PartDefinition handguard, float z0, float z1) =>
            RailZoneOn(handguard, HandguardZone, "Łoże", z0, z1, HandguardRailSlots, HandguardFasteners);

        /// <summary>Tablica <see cref="RailZone.Support"/> z modeli części (przekrój płaszczyzną, otoczka, najdalszy punkt w kierunku godziny).</summary>
        public static void ComputeSupport(RailZone zone, PartDefinition host)
        {
            var soup = new MeshSoup();
            foreach (var m in host.Models)
                soup.Add(m.Mesh, Matrix4x4.TRS(m.Position, m.Rotation, Vector3.one));
            int n = Mathf.FloorToInt(zone.Length / zone.SampleStep) + 1;
            zone.Support = new float[n * RailZone.Clocks];
            var frame = zone.Frame;
            for (int i = 0; i < n; i++)
            {
                var hull = soup.Hull(frame.At(i * zone.SampleStep), zone.SampleStep * 0.5f);
                for (int c = 0; c < RailZone.Clocks; c++)
                {
                    var dir = SectionFrame.AngleDirection(RailZone.ClockAngle(c));
                    zone.Support[i * RailZone.Clocks + c] = hull.Count > 0 ? Mathf.Max(0.004f, Hull2D.Support(hull, dir)) : zone.Fallback;
                }
            }
        }

        private static PartDefinition RailOnClamps(WeaponPartCatalog c, string id, string name, float length, float mass, float ergonomics)
        {
            var r = Part(c, id, name, "Szyna", ClampMount, Mathf.CeilToInt(length / 0.1f), 1, mass, RailPart);
            Stats(c, r, ergonomics: ergonomics);
            r.RailFootprint = length;
            r.Models.Add(new PartModel(GeneratedMesh(id, RailMesh(length))));
            r.Slots.Add(new PartSlotSpec("rail", "Na szynie", Picatinny).At(0f, RailTop, 0f).Rail(length));
            return r;
        }

        /// <summary>Szyna Picatinny (placeholder): podstawa, szyjka i poprzeczki co 10 mm. Początek = środek tyłu podstawy, +Y na zewnątrz.</summary>
        public static MeshData RailMesh(float length)
        {
            var d = new MeshData();
            Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
            d.Box(new Vector3(0f, 0.002f, length * 0.5f), X * 0.0105f, Y * 0.002f, Z * length * 0.5f);
            d.Box(new Vector3(0f, 0.0055f, length * 0.5f), X * 0.0078f, Y * 0.0015f, Z * length * 0.5f);
            int n = Mathf.RoundToInt(length / 0.01f);
            for (int i = 0; i < n; i++)
                d.Box(new Vector3(0f, RailTop - 0.0015f, (i + 0.5f) * 0.01f), X * 0.0106f, Y * 0.0015f, Z * 0.0024f);
            return d;
        }

        /// <summary>Chwyt przedni: zatrzask na szynę i walec 9 cm od szyny na zewnątrz (+Y).</summary>
        public static MeshData ForegripMesh()
        {
            var d = new MeshData();
            d.Box(new Vector3(0f, 0.004f, 0.015f), Vector3.right * 0.011f, Vector3.up * 0.004f, Vector3.forward * 0.015f);
            var body = StrapMeshBuilder.Lathe(new List<Vector2> { new Vector2(0f, 0.0125f), new Vector2(0.08f, 0.0135f), new Vector2(0.09f, 0.011f) }, 10);
            // Oś bryły obrotowej (+Z) obrócona na +Y chwytu.
            Append(d, body, Matrix4x4.TRS(new Vector3(0f, 0.007f, 0.015f), Quaternion.FromToRotation(Vector3.forward, Vector3.up), Vector3.one));
            return d;
        }

        public const float RailLightAxis = 0.0245f, RailLightTail = -0.05f;
        /// <summary>Lewa dłoń pod łożem: od wnętrza dłoni (pod spodem z lewej) do osi łoża; palce owijają prawy bok, kciuk wzdłuż lewego.</summary>
        public static readonly Vector3 HandguardPalm = new Vector3(0.1f, 1f, 0f);
        public const float ScopeEyepieceZ = -0.09f, ScopeObjectiveZ = 0.17f;

        private static void Laser(WeaponPartCatalog c, string id, string name, bool infrared, Color color)
        {
            var l = Part(c, id, name, infrared ? "Laser IR" : "Laser", Picatinny, 1, 1, 0.08f, LaserPart);
            Stats(c, l, ergonomics: -1f);
            l.RailFootprint = 0.03f;
            l.Components.Add(new LaserComponent { Infrared = infrared, Color = color });
            l.Models.Add(new PartModel(GeneratedMesh(id, LaserMesh(infrared))));
            l.Anchors.Add(new PartAnchor(OpticsAnchors.LaserEmitter, new Vector3(0f, 0.013f, 0.034f)));
        }

        /// <summary>Laser: zatrzask i prostopadłościenna obudowa z soczewką z przodu (IR z dwiema soczewkami).</summary>
        public static MeshData LaserMesh(bool infrared)
        {
            var d = new MeshData();
            d.Box(new Vector3(0f, 0.004f, 0.015f), Vector3.right * 0.011f, Vector3.up * 0.004f, Vector3.forward * 0.015f);
            d.Box(new Vector3(0f, 0.0135f, 0.016f), Vector3.right * 0.009f, Vector3.up * 0.0055f, Vector3.forward * 0.017f);
            d.Box(new Vector3(infrared ? -0.004f : 0f, 0.013f, 0.0335f), Vector3.right * 0.0028f, Vector3.up * 0.0028f, Vector3.forward * 0.0008f);
            if (infrared) d.Box(new Vector3(0.004f, 0.013f, 0.0335f), Vector3.right * 0.0028f, Vector3.up * 0.0028f, Vector3.forward * 0.0008f);
            return d;
        }

        /// <summary>Kolimator: zatrzask, podstawa i otwarty tubus na osi <see cref="RedDotAxis"/> (przez tubus widać cel).</summary>
        public static MeshData RedDotMesh()
        {
            var d = new MeshData();
            d.Box(new Vector3(0f, 0.004f, 0.025f), Vector3.right * 0.011f, Vector3.up * 0.004f, Vector3.forward * 0.025f);
            d.Box(new Vector3(0f, 0.0105f, 0.025f), Vector3.right * 0.007f, Vector3.up * 0.0035f, Vector3.forward * 0.014f);
            Append(d, StrapMeshBuilder.OpenTube(0.004f, 0.046f, 0.0165f, 0.0145f), Matrix4x4.Translate(new Vector3(0f, RedDotAxis, 0f)));
            return d;
        }

        /// <summary>Luneta: obejmy na szynie, tubus z szerszym okularem i obiektywem (zaślepione: obraz na okularze z kamery).</summary>
        public static MeshData ScopeMesh()
        {
            var d = new MeshData();
            foreach (float z in new[] { 0.025f, 0.095f })
            {
                d.Box(new Vector3(0f, 0.004f, z), Vector3.right * 0.011f, Vector3.up * 0.004f, Vector3.forward * 0.009f);
                d.Box(new Vector3(0f, ScopeAxis * 0.5f + 0.004f, z), Vector3.right * 0.006f, Vector3.up * (ScopeAxis * 0.5f - 0.004f), Vector3.forward * 0.007f);
            }
            var body = StrapMeshBuilder.Lathe(new List<Vector2>
            {
                new Vector2(ScopeEyepieceZ, 0.019f), new Vector2(-0.05f, 0.019f), new Vector2(-0.035f, 0.0127f), new Vector2(0.10f, 0.0127f),
                new Vector2(0.125f, 0.021f), new Vector2(ScopeObjectiveZ, 0.021f),
            }, 20);
            Append(d, body, Matrix4x4.Translate(new Vector3(0f, ScopeAxis, 0f)));
            return d;
        }

        /// <summary>Latarka na szynę: zatrzask i korpus latarki wzdłuż +Z (oś 2,5 cm nad szyną).</summary>
        public static MeshData RailLightMesh(List<Vector2> profile)
        {
            var d = new MeshData();
            d.Box(new Vector3(0f, 0.004f, 0.01f), Vector3.right * 0.011f, Vector3.up * 0.004f, Vector3.forward * 0.01f);
            d.Box(new Vector3(0f, 0.012f, 0.01f), Vector3.right * 0.004f, Vector3.up * 0.005f, Vector3.forward * 0.008f);
            float z0 = profile[0].x;
            var rel = new List<Vector2>();
            foreach (var p in profile) rel.Add(new Vector2(p.x - z0, p.y));
            Append(d, StrapMeshBuilder.Lathe(rel), Matrix4x4.Translate(new Vector3(0f, RailLightAxis, RailLightTail)));
            return d;
        }

        private static void Append(MeshData into, MeshData part, Matrix4x4 m)
        {
            var moved = new MeshData();
            foreach (var v in part.Vertices) moved.Vertices.Add(m.MultiplyPoint3x4(v));
            foreach (var n in part.Normals) moved.Normals.Add(m.MultiplyVector(n).normalized);
            moved.Triangles.AddRange(part.Triangles);
            into.Append(moved);
        }

        /// <summary>Siatka z kodu: w pamięci (testy) albo jako asset w <see cref="MeshFolder"/> (ten sam GUID przy przebudowie).</summary>
        private static Mesh GeneratedMesh(string id, MeshData data)
        {
            if (!_saveAssets) return data.ToMesh(id);
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(Folder, "Meshes");
            string path = $"{MeshFolder}/{id}.asset";
            var fresh = data.ToMesh(id);
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            asset.Clear();
            asset.SetVertices(data.Vertices);
            asset.SetNormals(data.Normals);
            asset.SetTriangles(data.Triangles, 0);
            asset.RecalculateBounds();
            EditorUtility.SetDirty(asset);
            Object.DestroyImmediate(fresh);
            return asset;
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
            u.Slots.Add(new PartSlotSpec("bolt", "Zamek", BoltMount, required: true).Inside());
            u.Slots.Add(new PartSlotSpec("charge", "Rączka zamka", ChargingHandleMount, required: true));
            Condition(u, 0.001f, 0.0001f, MalfunctionType.DoubleFeed, 0.004f, MalfunctionType.DoubleFeed, 0.006f);
            return u;
        }

        private static PartDefinition Grip(WeaponPartCatalog c, string id, string name, float mass, float ergonomics)
        {
            var g = Part(c, id, name, name, GripMount, 1, 1, mass, "WeaponPart.Grip");
            Stats(c, g, ergonomics: ergonomics);
            Models(g, id);
            // Walec chwytu z przekrojów modelu (ArtSource/Tools/arsenal_grips.py, vertical_grip): pochylenie 33°, przekrój 2,8 × 4,3 cm;
            // punkt = knykieć wskazującego 1,5 cm pod górą chwytu.
            g.Anchors.Add(PartAnchor.Grip(WeaponAnchors.RightGrip, new Vector3(0f, -0.0209f, -0.0460f), new Vector3(0f, -0.839f, -0.544f),
                new Vector3(-1f, 0f, 0.35f), 0.0176f));
            return g;
        }

        private static PartDefinition Tube(WeaponPartCatalog c, string id, string name, float mass, string stockConnector)
        {
            var t = Part(c, id, name, "Rura kolby", BufferTubeMount, 3, 1, mass, "WeaponPart.BufferTube");
            Models(t, id);
            t.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, new Vector3(0f, 0.03f, id == "ar_tube_rifle" ? -0.3389f : -0.2804f)));
            t.Slots.Add(new PartSlotSpec("stock", "Kolba", stockConnector));
            t.Slots.Add(new PartSlotSpec("spring", "Sprężyna powrotna", SpringMount, required: true).Inside());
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

        /// <summary>Knykieć wskazującego lewej dłoni tyle za przednią krawędzią łoża, gdy dłoń trzyma przód łoża (m).</summary>
        public const float HandguardFrontBack = 0.03f;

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
            // Dłoń pod łożem: knykieć wskazującego 6 cm przed dawnym punktem nadgarstka, oś łoża (środek przekroju ok. 2,9 cm nad osią
            // układu), przekrój ok. 6 cm, palce owijają do 2,8 cm.
            h.Anchors.Add(PartAnchor.Grip(WeaponAnchors.LeftGrip, new Vector3(0f, 0.029f, handZ + 0.06f), Vector3.back, HandguardPalm, 0.028f));
            // Wypoczęta dłoń trzyma przód łoża (jak strzelec z M16): knykieć wskazującego 3 cm za przednią krawędzią.
            h.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGripFront, new Vector3(0f, 0.029f, zoneEnd - HandguardFrontBack)));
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
            d.RailZones = new List<RailZone>();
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
