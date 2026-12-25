using System.Linq;
using System.Collections.Generic;
using System.IO;
using Strefa.Inventory;
using Strefa.Vitals;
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
        /// <summary>Ochrona balistyczna strefy (J, max): pocisk o energii nie większej zatrzymuje się na pancerzu.</summary>
        public PropertyDefinition BallisticProtection;
        public LoadoutDefinition Loadout;
        /// <summary>Zestawy przeciwników (manekiny na podwórku): bandyta, żołnierz, z plecakiem.</summary>
        public readonly List<LoadoutDefinition> EnemyLoadouts = new List<LoadoutDefinition>();

        /// <summary>Komplety z wtyczki kroju dla manekinów sceny Ubrania, w kolejności <see cref="ItemCatalogBuilder.Outfits"/>.</summary>
        public readonly List<LoadoutDefinition> OutfitLoadouts = new List<LoadoutDefinition>();

        public LoadoutDefinition EnemyLoadout(string id) => EnemyLoadouts.Find(l => l != null && l.name == id);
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
            yield return BallisticProtection;
            if (Loadout != null) yield return Loadout;
            foreach (var l in EnemyLoadouts) yield return l;
            foreach (var l in OutfitLoadouts) yield return l;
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

        /// <summary>Ochrona balistyczna (J): płyta zatrzymuje pistolety i większość karabinów (5,45, 5,56, 7,62×39),
        /// przebija ją 7,62×51 i 7,62×54R; wkład miękki (i hełm) tylko pistolety.</summary>
        public const float PlateProtection = 3000f, SoftProtection = 800f;
        /// <summary>Id klucza do szopy na podwórku (DoorSpec.KeyId).</summary>
        public const string ShedKeyId = "shed";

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
                // Tag jest nieznany, gdy nie zna go żaden rejestr (ekwipunek i części broni mają osobne).
                var unknown = new List<string>();
                foreach (var tag in def.ReferencedTags())
                    if (!registries.Exists(r => r.IsKnown(tag)) && !unknown.Contains(tag)) unknown.Add(tag);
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
                "Pouch.Magazine.Rifle", "Pouch.Small", "Pouch.Grenade", "Pouch.Medical", "Pouch.Admin",
                "Clothing.Boots", "Clothing.Pants", "Clothing.Overalls", "Clothing.Shirt", "Clothing.Jacket",
                "Gear.ChestRig", "Gear.PlateCarrier", "Backpack",
                "Tool.Lockpick", "Tool.Crowbar", "Tool.Rope", "Clothing.Gloves",
                "Documents", "Survival.Fire", "Survival.Food", "Survival.Knife",
                "Attach.Carabiner", "Attach.Strap", "Organizer",
                "Attach.Bottle", "Gear.SleepingPad", "Gear.SleepingBag", "Tool.Hatchet", "Container.Thermos", "Container.Mug",
                "Device.Wrist", "Device.Wrist.Watch", "Device.Wrist.Compass",
                "Clothing.Head", "Clothing.Face", "Clothing.Overcoat",
                "Gear.Belt", "Tool.Key",
                // Ile rąk zabiera przedmiot w dłoni (HandRules): dwuręczne idą z bronią na pasie.
                "Hands.Two",
            };

            // Nazwy tagów dla gracza (opisy kieszeni w lustrze); tag bez wpisu dziedziczy nazwę rodzica.
            c.Tags.Labels = new List<TagRegistry.TagLabel>();
            foreach (var (tag, label) in new[]
            {
                ("Magazine", "magazynek"), ("Ammo", "amunicja luzem"), ("Liquid.Water", "woda"), ("Consumable.Medical", "leki i opatrunki"),
                ("Explosive.Grenade", "granat"), ("Documents", "dokumenty"), ("Survival.Fire", "zapalniczka, zapałki"), ("Survival.Food", "konserwa"),
                ("Survival.Knife", "nóż"), ("Tool.Lockpick", "wytrychy"), ("Tool.Key", "klucz"), ("Tool.Crowbar", "łom"), ("Tool.Rope", "lina"), ("Clothing.Gloves", "rękawice"), ("Organizer", "organizer"),
                ("Attach.Bottle", "butelka, termos"), ("Gear.SleepingPad", "karimata"), ("Gear.SleepingBag", "śpiwór"), ("Tool.Hatchet", "siekierka"),
                ("Device.Wrist", "urządzenie naręczne"), ("Device.Wrist.Watch", "zegarek"), ("Device.Wrist.Compass", "kompas"),
            })
                c.Tags.Labels.Add(new TagRegistry.TagLabel { Tag = tag, Label = label });

            c.Mass = Property("prop_mass", "Masa", "kg", PropertyAggregation.Sum);
            c.Insulation = Property("prop_insulation", "Izolacja", "", PropertyAggregation.Sum);
            c.BallisticProtection = Property("prop_ballistic", "Ochrona balistyczna", "J", PropertyAggregation.Max);

            // Przedmioty
            var mag = Item<MagazineDefinition>(c, "mag_stanag30", "Magazynek STANAG 30", 2, 1, 0.45f, Stanag);
            mag.Capacity = 30;
            mag.DefaultAmmo = Ammo556;
            mag.Components.Add(new DurabilityComponent());
            mag.ShortName = "STANAG";
            ArsenalMagazines(c);

            var water = Item<SimpleItemDefinition>(c, "water_bottle", "Butelka wody 0,5 l", 2, 1, 0.55f, "Liquid.Water", "Consumable.Drink", "Attach.Carabiner", "Attach.Bottle");
            water.ShortName = "Woda";
            water.Components.Add(new ConsumeAction { Verb = "Pij", Seconds = 2f, AtMouth = true });
            var grenade = Item<SimpleItemDefinition>(c, "grenade_frag", "Granat odłamkowy", 1, 1, 0.4f, "Explosive.Grenade");
            grenade.ShortName = "Granat";
            var bandage = Item<SimpleItemDefinition>(c, "bandage", "Bandaż", 1, 1, 0.05f, "Consumable.Medical");
            bandage.Components.Add(Treatment("Opatrz", new TreatmentSpec { Kind = TreatmentKind.Dressing, Seconds = 6f, StopsBleedUpTo = 0.05f, ResidualBleed = 0.6f }));
            // Linia 1 (ubranie): przetrwanie i dokumenty, leki w kieszeni IFAK.
            var documents = Item<SimpleItemDefinition>(c, "documents", "Dokumenty", 1, 1, 0.05f, "Documents");
            var painkillers = Item<SimpleItemDefinition>(c, "painkillers", "Leki przeciwbólowe", 1, 1, 0.03f, "Consumable.Medical");
            painkillers.ShortName = "Leki";
            painkillers.Components.Add(Treatment("Połknij", new TreatmentSpec { Kind = TreatmentKind.Painkiller, Seconds = 2f, PainSlowdown = 0f, PainRelief = 0.7f, ReliefSeconds = 600f }));
            var lighter = Item<SimpleItemDefinition>(c, "lighter", "Zapalniczka", 1, 1, 0.02f, "Survival.Fire");
            // Leczenie w terenie: opaska (szybko, kończyna drętwieje), gaza (wolno, zatrzyma nawet krwotok), szyna.
            var tourniquet = Item<SimpleItemDefinition>(c, "tourniquet", "Opaska uciskowa (staza)", 1, 1, 0.08f, "Consumable.Medical");
            tourniquet.ShortName = "Staza";
            tourniquet.Components.Add(Treatment("Załóż opaskę", new TreatmentSpec { Kind = TreatmentKind.Tourniquet, Seconds = 4f, PainSlowdown = 0.3f, ConditionId = "tourniquet" }));
            var gauze = Item<SimpleItemDefinition>(c, "gauze", "Gaza hemostatyczna", 1, 1, 0.04f, "Consumable.Medical");
            gauze.ShortName = "Gaza";
            gauze.Components.Add(Treatment("Upchnij gazę", new TreatmentSpec { Kind = TreatmentKind.Dressing, Seconds = 12f, StopsBleedUpTo = 0.2f, ResidualBleed = 0.3f }));
            var splint = Item<SimpleItemDefinition>(c, "splint", "Szyna (zwijana)", 1, 2, 0.12f, "Consumable.Medical");
            splint.ShortName = "Szyna";
            splint.Components.Add(Treatment("Usztywnij", new TreatmentSpec { Kind = TreatmentKind.Splint, Seconds = 15f, SplintEffectScale = 0.45f, SplintPainScale = 0.6f }));
            Item<SimpleItemDefinition>(c, "antiseptic", "Środek odkażający", 1, 1, 0.1f, "Consumable.Medical").ShortName = "Odkażacz";
            Item<SimpleItemDefinition>(c, "passport", "Paszport", 1, 1, 0.04f, "Documents");
            Item<SimpleItemDefinition>(c, "map_local", "Mapa okolicy", 1, 1, 0.05f, "Documents").ShortName = "Mapa";
            Item<SimpleItemDefinition>(c, "notes", "Notatki", 1, 1, 0.03f, "Documents");
            // Cel kontraktu wyprawy (MvpContent.ObjectiveItemId): notatnik przy ciele kuriera w lokacji.
            Item<SimpleItemDefinition>(c, "courier_notebook", "Notatnik kuriera", 1, 1, 0.1f, "Documents").ShortName = "Notatnik";
            Item<SimpleItemDefinition>(c, "matches", "Zapałki", 1, 1, 0.02f, "Survival.Fire");
            Item<SimpleItemDefinition>(c, "food_can", "Konserwa", 1, 1, 0.35f, "Survival.Food");
            Item<SimpleItemDefinition>(c, "knife_folding", "Nóż składany", 1, 1, 0.12f, "Survival.Knife").ShortName = "Nóż";
            var lockpick = Item<SimpleItemDefinition>(c, "lockpick_set", "Wytrychy w etui", 1, 1, 0.08f, "Tool.Lockpick", "Hands.Two");
            lockpick.ShortName = "Wytrych";
            lockpick.Components.Add(new Strefa.World.DoorToolComponent { Kind = Strefa.World.DoorToolKind.Lockpick, Quality = 1f });
            var crowbar = Item<SimpleItemDefinition>(c, "crowbar_short", "Łom krótki 45 cm", 2, 1, 1.1f, "Tool.Crowbar", "Attach.Strap", "Hands.Two");
            crowbar.ShortName = "Łom";
            crowbar.Components.Add(new Strefa.World.DoorToolComponent { Kind = Strefa.World.DoorToolKind.Crowbar, Quality = 1f });
            ToolModel(crowbar, "Tool_Crowbar", new Color(0.55f, 0.08f, 0.06f), new Color(0.12f, 0.12f, 0.12f), new Color(0.45f, 0.46f, 0.48f));
            var rope15 = Item<SimpleItemDefinition>(c, "rope_15", "Lina statyczna 15 m", 2, 2, 1.0f, "Tool.Rope", "Attach.Carabiner", "Attach.Strap", "Hands.Two");
            rope15.ShortName = "Lina 15 m";
            rope15.Components.Add(new Strefa.World.RopeGearComponent { Kind = Strefa.World.RopeGearKind.Rope, Length = 15f });
            var rope30 = Item<SimpleItemDefinition>(c, "rope_30", "Lina statyczna 30 m", 2, 3, 2.0f, "Tool.Rope", "Attach.Strap", "Hands.Two");
            rope30.ShortName = "Lina 30 m";
            rope30.Components.Add(new Strefa.World.RopeGearComponent { Kind = Strefa.World.RopeGearKind.Rope, Length = 30f });
            var gloves = Item<SimpleItemDefinition>(c, "gloves_work", "Rękawice robocze", 1, 1, 0.15f, "Clothing.Gloves", "Attach.Carabiner");
            gloves.ShortName = "Rękawice";
            gloves.Components.Add(new Strefa.World.RopeGearComponent { Kind = Strefa.World.RopeGearKind.Gloves });
            var rounds = Item<SimpleItemDefinition>(c, "ammo_556_loose", "Naboje 5,56 luzem", 1, 1, 0.012f, Ammo556);
            rounds.MaxStack = 60;
            rounds.ShortName = "5,56";
            // Ciężki przedmiot do sprawdzenia progu masy plecaka (z nim plecak > 8 kg i ląduje na ziemi).
            var can = Item<SimpleItemDefinition>(c, "ammo_can", "Skrzynka amunicyjna", 2, 2, 7f, Ammo556);
            can.ShortName = "Skrzynka";

            // Biwak (placeholdery do mocowań zewnętrznych plecaków: troki, kieszenie na butelkę, karabińczyki).
            var thermos = Item<SimpleItemDefinition>(c, "thermos", "Termos 0,75 l", 1, 2, 0.6f, "Container.Thermos", "Consumable.Drink", "Attach.Bottle", "Attach.Strap");
            thermos.ShortName = "Termos";
            thermos.Components.Add(new ConsumeAction { Verb = "Pij", Seconds = 3f, AtMouth = true });
            Item<SimpleItemDefinition>(c, "mug", "Kubek blaszany", 1, 1, 0.15f, "Container.Mug", "Attach.Carabiner").ShortName = "Kubek";
            Item<SimpleItemDefinition>(c, "hatchet", "Siekierka", 1, 2, 0.7f, "Tool.Hatchet", "Attach.Strap").ShortName = "Siekierka";
            Item<SimpleItemDefinition>(c, "sleeping_pad", "Karimata (rulon)", 2, 3, 0.4f, "Gear.SleepingPad", "Attach.Strap").ShortName = "Karimata";
            Item<SimpleItemDefinition>(c, "sleeping_bag", "Śpiwór w worku", 2, 3, 1.3f, "Gear.SleepingBag", "Attach.Strap").ShortName = "Śpiwór";

            // Urządzenia naręczne (sloty lewego przedramienia, Tab: przedramię przed oczy).
            WristItem(c, "wrist_watch", "Zegarek naręczny", "Zegarek", 0.05f, WristDeviceKind.Watch, "Device.Wrist.Watch");
            WristItem(c, "wrist_compass", "Kompas naręczny", "Kompas", 0.04f, WristDeviceKind.Compass, "Device.Wrist.Compass");

            // Organizery: małe ładownice wkładane do komór plecaka (na pierścieniu jedna pozycja, wybór otwiera ich zawartość).
            Organizer(c, "organizer_pouch", "Saszetka na drobiazgi", "Saszetka", 2, 1, 0.06f,
                new[] { new PocketSpec("left", "Przegródka lewa", 1, 1), new PocketSpec("right", "Przegródka prawa", 1, 1) },
                lighter, c.Get<ItemDefinition>("matches"));
            Organizer(c, "organizer_medkit", "Kosmetyczka-apteczka", "Apteczka", 2, 2, 0.12f,
                new[] { new PocketSpec("main", "Wnętrze", 2, 2).WithAccepts(TagFilter.Of("Consumable.Medical")) },
                bandage, painkillers, c.Get<ItemDefinition>("gauze"), c.Get<ItemDefinition>("antiseptic"));
            Organizer(c, "organizer_clothes", "Worek na ubrania", "Worek", 2, 2, 0.1f,
                new[] { new PocketSpec("main", "Wnętrze", 2, 2) }, gloves);
            Organizer(c, "organizer_cover", "Pokrowiec na dokumenty", "Pokrowiec", 1, 2, 0.05f,
                new[] { new PocketSpec("main", "Wnętrze", 1, 2).WithAccepts(TagFilter.Of("Documents")) },
                c.Get<ItemDefinition>("passport"), c.Get<ItemDefinition>("map_local"));

            // Ładownice (montowane na MOLLE: MountWidth kolumn × MountHeight rzędów siatki)
            var doubleMag = Pouch(c, "pouch_mag_double", "Ładownica podwójna M4", "2× M4", 2, 1, 0.12f, "Pouch.Magazine.Rifle", 2, 1, DoubleMagPocket("pouch", "Ładownica podwójna M4"));
            var singleMag = Pouch(c, "pouch_mag_single", "Ładownica pojedyncza M4", "M4", 2, 1, 0.08f, "Pouch.Magazine.Rifle", 1, 1, new PocketSpec("pouch", "Ładownica pojedyncza M4", 2, 1));
            Pouch(c, "pouch_mag_triple", "Ładownica potrójna M4", "3× M4", 3, 1, 0.16f, "Pouch.Magazine.Rifle", 3, 1,
                new PocketSpec("pouch", "Ładownica potrójna M4", 2, 1).WithPacking(TagFilter.Of(Stanag), 3).WithZone(BodyZone.Chest));
            var small = Pouch(c, "pouch_small", "Kieszonka mała", "Mała", 1, 1, 0.05f, "Pouch.Small", 1, 1, new PocketSpec("pouch", "Kieszonka mała", 1, 1));
            Pouch(c, "pouch_grenade", "Ładownica na granat", "Granat", 1, 1, 0.05f, "Pouch.Grenade", 1, 1,
                new PocketSpec("pouch", "Ładownica na granat", 1, 1).WithAccepts(TagFilter.Of("Explosive.Grenade")));
            Pouch(c, "pouch_ifak", "Apteczka IFAK (ładownica)", "IFAK", 2, 2, 0.15f, "Pouch.Medical", 2, 2,
                new PocketSpec("pouch", "Apteczka IFAK", 2, 2).WithAccepts(TagFilter.Of("Consumable.Medical")));
            Pouch(c, "pouch_admin", "Panel administracyjny", "Admin", 2, 1, 0.1f, "Pouch.Admin", 2, 1,
                new PocketSpec("pouch", "Panel administracyjny", 2, 1).WithAccepts(TagFilter.Of("Documents", "Survival.Fire", "Survival.Knife", "Tool.Lockpick")));

            // Ubrania. Położenia kieszeni są względem głównej kości strefy (BodyZoneMap.PrimaryBone), wymiary manekina.
            var pants = Item<ClothingDefinition>(c, "pants_cargo", "Spodnie bojówki", 2, 2, 0.7f, "Clothing.Pants");
            pants.Category = "Spodnie";
            pants.GreyboxColor = new Color(0.33f, 0.36f, 0.27f);
            pants.Coverage = Legs(c, WearLayer.Clothing, 1f);
            // Bojówki z generatora ubrań (16.12: stara powłoka Clothing_PantsCargo nie chowała nóg, skóra przebijała w ruchu):
            // maska ciała chowa nogi pod spodniami, mapa zmarszczek kolana.
            UseGeneratorModel(pants, "Gen_Spodnie", pants.GreyboxColor);
            pants.IntegratedPockets = new List<PocketSpec>
            {
                new PocketSpec("hip_left", "Kieszeń biodrowa lewa", 2, 1).At(BodyZone.Hips, -0.17f, 0.03f, 0.04f),
                new PocketSpec("hip_right", "Kieszeń biodrowa prawa", 2, 1).At(BodyZone.Hips, 0.17f, 0.03f, 0.04f),
                // Wyjątek od małych kieszeni ubrania: apteczka IFAK na lewym udzie (2×2).
                new PocketSpec(InventoryLines.IfakPocketId, "Cargo lewe udo (IFAK)", 2, 2).WithAccepts(TagFilter.Of("Consumable.Medical")).At(BodyZone.LeftThigh, -0.10f, -0.20f, 0.02f),
                new PocketSpec("cargo_right", "Cargo prawe udo", 2, 1).At(BodyZone.RightThigh, 0.10f, -0.20f, 0.02f),
            };

            var overalls = Item<ClothingDefinition>(c, "overalls", "Ogrodniczki robocze", 2, 2, 1.1f, "Clothing.Overalls");
            overalls.Category = "Spodnie";
            overalls.GreyboxColor = new Color(0.22f, 0.30f, 0.45f);
            overalls.Coverage = Legs(c, WearLayer.Clothing, 2f);
            overalls.Model = WearableModel("Clothing_Overalls");
            overalls.Coverage.Add(Zone(c, BodyZone.Abdomen, WearLayer.Outer, 1f));
            overalls.Coverage.Add(Zone(c, BodyZone.Chest, WearLayer.Outer, 1f));
            overalls.IntegratedPockets = new List<PocketSpec>
            {
                new PocketSpec("hip_left", "Kieszeń biodrowa lewa", 2, 1).At(BodyZone.Hips, -0.17f, 0.03f, 0.04f),
                new PocketSpec("hip_right", "Kieszeń biodrowa prawa", 2, 1).At(BodyZone.Hips, 0.17f, 0.03f, 0.04f),
                new PocketSpec("bib", "Kieszeń na brzuchu", 2, 1).At(BodyZone.Abdomen, 0f, 0.07f, 0.13f),
                new PocketSpec("chest", "Kieszonka na piersi", 1, 1).At(BodyZone.Chest, -0.08f, 0.18f, 0.15f),
            };

            var shirt = Item<ClothingDefinition>(c, "shirt", "Koszula polowa", 2, 2, 0.4f, "Clothing.Shirt");
            shirt.Category = "Góra";
            shirt.GreyboxColor = new Color(0.55f, 0.52f, 0.42f);
            shirt.Model = WearableModel("Clothing_Shirt");
            shirt.Coverage = new List<ZoneCoverage>
            {
                Zone(c, BodyZone.Chest, WearLayer.Clothing, 1f), Zone(c, BodyZone.Abdomen, WearLayer.Clothing, 1f), Zone(c, BodyZone.Back, WearLayer.Clothing, 1f),
                Zone(c, BodyZone.LeftArm, WearLayer.Clothing, 1f), Zone(c, BodyZone.RightArm, WearLayer.Clothing, 1f),
            };
            shirt.IntegratedPockets = new List<PocketSpec> { new PocketSpec("chest", "Kieszeń na piersi", 1, 1).At(BodyZone.Chest, -0.08f, 0.12f, 0.14f) };

            var jacket = Item<ClothingDefinition>(c, "jacket", "Kurtka polowa", 2, 2, 1.2f, "Clothing.Jacket");
            jacket.Category = "Kurtka";
            jacket.GreyboxColor = new Color(0.30f, 0.33f, 0.24f);
            jacket.Model = WearableModel("Clothing_Jacket");
            jacket.Coverage = new List<ZoneCoverage>
            {
                Zone(c, BodyZone.Chest, WearLayer.Outer, 2f), Zone(c, BodyZone.Abdomen, WearLayer.Outer, 2f), Zone(c, BodyZone.Back, WearLayer.Outer, 2f),
                Zone(c, BodyZone.LeftArm, WearLayer.Outer, 2f), Zone(c, BodyZone.RightArm, WearLayer.Outer, 2f),
            };
            jacket.IntegratedPockets = new List<PocketSpec>
            {
                new PocketSpec("belly_left", "Kieszeń lewa", 2, 1).At(BodyZone.Abdomen, -0.09f, 0.04f, 0.14f),
                new PocketSpec("belly_right", "Kieszeń prawa", 2, 1).At(BodyZone.Abdomen, 0.09f, 0.04f, 0.14f),
                new PocketSpec("chest", "Kieszeń na piersi", 1, 1).At(BodyZone.Chest, 0.08f, 0.18f, 0.16f),
            };

            HeadAndFace(c);
            // Hełm zatrzymuje pistolet, karabin go przebija.
            c.Get<ClothingDefinition>("helmet").Coverage[0].Properties.Set(c.BallisticProtection, SoftProtection);
            Overcoats(c);
            GeneratorLayers(c);

            // Oporządzenie
            var rig = Item<GearDefinition>(c, "chest_rig", "Chest rig (3 ładownice)", 4, 2, 0.9f, "Gear.ChestRig");
            rig.GreyboxColor = new Color(0.40f, 0.36f, 0.26f);
            rig.Model = WearableModel("Gear_ChestRig");
            rig.Coverage = new List<ZoneCoverage> { new ZoneCoverage(BodyZone.Chest, WearLayer.Gear), new ZoneCoverage(BodyZone.Abdomen, WearLayer.Gear) };
            rig.FixedPockets = new List<PocketSpec>
            {
                DoubleMagPocket("mag_1", "Ładownica 1").At(BodyZone.Chest, -0.10f, 0.07f, 0.19f),
                DoubleMagPocket("mag_2", "Ładownica 2").At(BodyZone.Chest, 0f, 0.07f, 0.19f),
                DoubleMagPocket("mag_3", "Ładownica 3").At(BodyZone.Chest, 0.10f, 0.07f, 0.19f),
                new PocketSpec("small_left", "Kieszonka lewa", 1, 1).At(BodyZone.Abdomen, -0.09f, 0.06f, 0.16f),
                new PocketSpec("small_right", "Kieszonka prawa", 1, 1).At(BodyZone.Abdomen, 0.09f, 0.06f, 0.16f),
            };
            rig.AttachPoints = new List<PocketSpec>
            {
                PocketSpec.Carabiner("carabiner", "Karabińczyk", BodyZone.Chest, new Vector3(0.17f, -0.02f, 0.16f), Vector3.forward),
            };

            var carrier = Item<GearDefinition>(c, "plate_carrier", "Plate carrier (MOLLE)", 4, 4, 3.2f, "Gear.PlateCarrier");
            carrier.GreyboxColor = new Color(0.26f, 0.28f, 0.22f);
            carrier.Model = WearableModel("Gear_PlateCarrier");
            // Płyty z przodu i z tyłu, na brzuchu tylko wkład miękki (pas).
            carrier.Coverage = new List<ZoneCoverage>
            {
                Armor(c, BodyZone.Chest, PlateProtection), Armor(c, BodyZone.Abdomen, SoftProtection), Armor(c, BodyZone.Back, PlateProtection),
            };
            // Panele MOLLE w kolejności, w jakiej widać je z przodu (bok prawy noszącego po lewej). Kolumny rosną w prawo patrząc z zewnątrz.
            carrier.MountSlots = new List<MountSlotSpec>();
            carrier.MolleGrids = new List<MolleGridSpec>
            {
                new MolleGridSpec("side_right", "Bok prawy", 2, 3, BodyZone.Chest).At(0.19f, CarrierSideY, 0.02f).Facing(Vector3.forward).Spaced(MolleColumn, MolleRow),
                new MolleGridSpec("front", "Przód", 6, 4, BodyZone.Chest).At(0f, CarrierFrontY, 0.20f).Facing(Vector3.left).Spaced(MolleColumn, MolleRow),
                new MolleGridSpec("side_left", "Bok lewy", 2, 3, BodyZone.Chest).At(-0.19f, CarrierSideY, 0.02f).Facing(Vector3.back).Spaced(MolleColumn, MolleRow),
            };
            // Karabińczyk na pasie pod przednim panelem (prawa strona), troki na lewym boku pod panelem (łom, lina wzdłuż boku).
            carrier.AttachPoints = new List<PocketSpec>
            {
                PocketSpec.Carabiner("carabiner", "Karabińczyk", BodyZone.Chest, new Vector3(0.13f, CarrierFrontY - 0.13f, 0.19f), Vector3.forward),
                PocketSpec.Strap("strap", "Troki na boku", BodyZone.Chest, new Vector3(-0.20f, CarrierSideY - 0.12f, 0.0f), Vector3.left),
            };

            // Plecak
            var pack = Item<BackpackDefinition>(c, "backpack_small", "Plecak mały", 4, 4, 1.3f, "Backpack");
            pack.GreyboxColor = new Color(0.36f, 0.30f, 0.22f);
            pack.Coverage = new List<ZoneCoverage> { new ZoneCoverage(BodyZone.Back, WearLayer.Back) };
            pack.Compartments = new List<PocketSpec>
            {
                new PocketSpec("main", "Komora główna", 4, 4).WithAccess(PocketAccess.RequiresRemoval).At(BodyZone.Back, 0f, 0.20f, -0.37f)
                    .WithEntry("top", "z góry", EntrySide.Top).WithEntry("side", "boczny zamek", EntrySide.Side, 1),
                new PocketSpec("lower", "Komora dolna", 4, 4).WithAccess(PocketAccess.RequiresRemoval).At(BodyZone.Back, 0f, 0.00f, -0.37f)
                    .WithEntry("front", "z przodu", EntrySide.Front).WithEntry("bottom", "dolny zamek", EntrySide.Bottom),
            };
            pack.AttachPoints = BackpackPoints(new Vector3(0.17f, 0.20f, -0.25f), Vector3.right, new Vector3(0f, -0.10f, -0.25f));
            pack.AttachPoints.Add(PocketSpec.BottleHolder("bottle_left", "Kieszeń na butelkę (lewa)", BodyZone.Back, new Vector3(-0.17f, 0.05f, -0.30f), Vector3.left)
                .WithAccess(PocketAccess.RequiresRemoval));

            // Plecaki z modelami (placeholdery bez tekstur, ArtSource/Tools/make_backpacks.py). Kieszenie na zewnętrznej ściance.
            Backpack(c, "backpack_alice_large", "Plecak ALICE duży (stelaż)", 3.6f, new Color(0.33f, 0.34f, 0.24f), "Backpack_AliceLarge",
                Compartment("main", "Komora główna", 6, 6, 0f, 0.14f, -0.45f)
                    .WithEntry("top", "z góry", EntrySide.Top).WithEntry("side", "boczny zamek", EntrySide.Side, -1),
                Compartment("pocket_left", "Kieszeń lewa", 2, 3, -0.15f, -0.02f, -0.50f),
                Compartment("pocket_center", "Kieszeń środkowa", 2, 3, 0f, -0.02f, -0.50f),
                Compartment("pocket_right", "Kieszeń prawa", 2, 3, 0.15f, -0.02f, -0.50f),
                Compartment("side_left", "Kieszeń boczna lewa", 1, 2, -0.25f, 0.10f, -0.33f),
                Compartment("side_right", "Kieszeń boczna prawa", 1, 2, 0.25f, 0.10f, -0.33f));
            Backpack(c, "backpack_bundeswehr", "Plecak Bundeswehry", 2.0f, new Color(0.30f, 0.32f, 0.24f), "Backpack_Bundeswehr",
                Compartment("main", "Komora główna", 5, 6, 0f, 0.12f, -0.39f)
                    .WithEntry("top", "spod klapy", EntrySide.Top).WithEntry("side", "boczny zamek", EntrySide.Side, 1),
                Compartment("lid", "Klapa", 3, 1, 0f, 0.35f, -0.41f),
                Compartment("front", "Kieszeń przednia", 3, 2, 0f, -0.08f, -0.45f),
                Compartment("side_left", "Kieszeń boczna lewa", 1, 3, -0.20f, -0.08f, -0.28f),
                Compartment("side_right", "Kieszeń boczna prawa", 1, 3, 0.20f, -0.08f, -0.28f),
                Compartment("bottom", "Komora dolna (od spodu)", 4, 2, 0f, -0.90f, -0.38f));
            // Plecaki z MOLLE: panel na zewnętrznej ściance (patrząc od tyłu postaci kolumny rosną w prawo = +X), Zipperfox także boki.
            // Punkty zewnętrzne: każdy plecak ma własny zestaw, zgodny z taśmami i pętlami modelu (make_backpacks.py).
            // ALICE: dwa D-ringi nad kieszeniami, troki pod klapą, troki pod spodem (na karimatę/śpiwór).
            var alicePoints = BackpackPoints(new Vector3(-0.16f, 0.135f, -0.45f), Vector3.back, new Vector3(0f, -0.25f, -0.32f));
            alicePoints[0].DisplayName = "D-ring lewy";
            alicePoints.Add(Point(PocketSpec.Carabiner("carabiner_right", "D-ring prawy", BodyZone.Back, new Vector3(0.16f, 0.135f, -0.45f), Vector3.back)));
            alicePoints.Add(Point(PocketSpec.Strap("lid_strap", "Troki pod klapą", BodyZone.Back, new Vector3(0f, 0.30f, -0.47f), Vector3.back)));
            c.Get<BackpackDefinition>("backpack_alice_large").AttachPoints = alicePoints;
            // Bundeswehra: pętla na dole, troki pod spodem, troki pod klapą, troki na przodzie (narzędzie na taśmach kompresyjnych).
            var bwPoints = BackpackPoints(new Vector3(0f, -0.22f, -0.42f), Vector3.back, new Vector3(0f, -0.24f, -0.31f));
            bwPoints[0].DisplayName = "Pętla na dole";
            bwPoints.Add(Point(PocketSpec.Strap("lid_strap", "Troki pod klapą", BodyZone.Back, new Vector3(0f, 0.34f, -0.40f), Vector3.back)));
            bwPoints.Add(Point(PocketSpec.Strap("tool_strap", "Troki z przodu (narzędzie)", BodyZone.Back, new Vector3(0f, 0.12f, -0.43f), Vector3.back)));
            c.Get<BackpackDefinition>("backpack_bundeswehr").AttachPoints = bwPoints;
            var assault = Backpack(c, "backpack_assault", "Assault pack z MOLLE", 1.2f, new Color(0.36f, 0.33f, 0.24f), "Backpack_AssaultPack",
                Compartment("main", "Komora główna", 4, 5, 0f, 0.04f, -0.36f)
                    .WithEntry("top", "z góry", EntrySide.Top).WithEntry("front", "panel przedni", EntrySide.Front),
                Compartment("admin", "Kieszeń organizacyjna", 3, 1, 0f, 0.20f, -0.39f));
            // Panele jak taśmy PALS modelu (make_backpacks.py): przód x −0.12…0.12, rzędy co 5 cm; boki wzdłuż głębokości plecaka.
            assault.MolleGrids = new List<MolleGridSpec>
            {
                new MolleGridSpec("side_left", "Bok lewy", 3, 3, BodyZone.Back).At(-0.143f, 0.075f, -0.288f).Facing(Vector3.back).Spaced(0.043f, MolleRow),
                new MolleGridSpec("front", "Tył plecaka", 6, 5, BodyZone.Back).At(0f, -0.005f, -0.379f).Facing(Vector3.right).Spaced(MolleColumn, MolleRow),
                new MolleGridSpec("side_right", "Bok prawy", 3, 3, BodyZone.Back).At(0.143f, 0.075f, -0.288f).Facing(Vector3.forward).Spaced(0.043f, MolleRow),
            };
            // Assault: karabińczyk, troki pod spodem, po bokach gumy na butelkę (pod bocznymi taśmami).
            assault.AttachPoints = BackpackPoints(new Vector3(0.10f, -0.15f, -0.385f), Vector3.back, new Vector3(0f, -0.18f, -0.30f));
            assault.AttachPoints.Add(Point(PocketSpec.BottleHolder("bottle_left", "Kieszeń na butelkę (lewa)", BodyZone.Back, new Vector3(-0.16f, -0.06f, -0.26f), Vector3.left)));
            assault.AttachPoints.Add(Point(PocketSpec.BottleHolder("bottle_right", "Kieszeń na butelkę (prawa)", BodyZone.Back, new Vector3(0.16f, -0.06f, -0.26f), Vector3.right)));
            var zipperfox = Backpack(c, "backpack_zipperfox40", "Zipperfox 40 l z MOLLE", 1.9f, new Color(0.31f, 0.31f, 0.27f), "Backpack_Zipperfox40",
                Compartment("main", "Komora główna", 5, 6, 0f, 0.12f, -0.38f)
                    .WithEntry("top", "z góry", EntrySide.Top).WithEntry("side", "boczny zamek", EntrySide.Side, 1).WithEntry("bottom", "dolny zamek", EntrySide.Bottom),
                Compartment("front", "Kieszeń przednia", 4, 4, 0f, -0.02f, -0.45f));
            zipperfox.MolleGrids = new List<MolleGridSpec>
            {
                new MolleGridSpec("side_left", "Bok lewy", 4, 5, BodyZone.Back).At(-0.158f, 0.095f, -0.292f).Facing(Vector3.back).Spaced(0.045f, MolleRow),
                new MolleGridSpec("front", "Tył plecaka", 6, 7, BodyZone.Back).At(0f, -0.015f, -0.432f).Facing(Vector3.right).Spaced(MolleColumn, MolleRow),
                new MolleGridSpec("side_right", "Bok prawy", 4, 5, BodyZone.Back).At(0.158f, 0.095f, -0.292f).Facing(Vector3.forward).Spaced(0.045f, MolleRow),
            };
            // Zipperfox: dwie pętle na dole, troki pod spodem i na górze, boczne kieszenie na butelkę/termos pod taśmami kompresyjnymi.
            zipperfox.AttachPoints = BackpackPoints(new Vector3(-0.08f, -0.225f, -0.43f), Vector3.back, new Vector3(0f, -0.24f, -0.32f));
            zipperfox.AttachPoints[0].DisplayName = "Pętla lewa";
            zipperfox.AttachPoints.Add(Point(PocketSpec.Carabiner("carabiner_right", "Pętla prawa", BodyZone.Back, new Vector3(0.08f, -0.225f, -0.43f), Vector3.back)));
            zipperfox.AttachPoints.Add(Point(PocketSpec.Strap("top_strap", "Troki na górze", BodyZone.Back, new Vector3(0f, 0.34f, -0.29f), Vector3.up)));
            zipperfox.AttachPoints.Add(Point(PocketSpec.BottleHolder("bottle_left", "Kieszeń na butelkę (lewa)", BodyZone.Back, new Vector3(-0.175f, -0.05f, -0.28f), Vector3.left)));
            zipperfox.AttachPoints.Add(Point(PocketSpec.BottleHolder("bottle_right", "Kieszeń na butelkę (prawa)", BodyZone.Back, new Vector3(0.175f, -0.05f, -0.28f), Vector3.right)));

            // Obrys na ciele (GearEnvelope): o ile element wystaje poza sylwetkę. Plecaki z odległości ścianek od pleców w modelach,
            // ALICE ze stelażem wystaje ponad barki (niski strop na stojąco), Bundeswehra klapą trochę mniej.
            rig.Bulk = new GearBulk(0f, 0.10f);
            carrier.Bulk = new GearBulk(0.06f, 0.12f, 0.03f);
            pack.Bulk = new GearBulk(0.22f, 0f);
            assault.Bulk = new GearBulk(0.24f, 0f);
            zipperfox.Bulk = new GearBulk(0.29f, 0f, 0.04f, 0.05f);
            c.Get<BackpackDefinition>("backpack_bundeswehr").Bulk = new GearBulk(0.30f, 0f, 0.06f, 0.2f);
            c.Get<BackpackDefinition>("backpack_alice_large").Bulk = new GearBulk(0.36f, 0f, 0.10f, 0.35f);

            // Zestaw startowy sceny testowej
            c.Loadout = Make<LoadoutDefinition>("loadout_test");
            c.Loadout.Entries = new List<LoadoutDefinition.Entry>
            {
                // Linia 1 (ubranie): dokumenty, przetrwanie, narzędzia, leki w IFAK. Linia 2 (oporządzenie): walka. Linia 3: plecak.
                // Kieszeń koszuli jest pod kamizelką (zakryta), więc linia 1 to kieszenie spodni.
                Entry(shirt),
                Entry(pants, c.Get<ItemDefinition>("lockpick_set"), c.Get<ItemDefinition>("documents"), c.Get<ItemDefinition>("gloves_work"), c.Get<ItemDefinition>("lighter"),
                    c.Get<ItemDefinition>("crowbar_short"), c.Get<ItemDefinition>("bandage"), c.Get<ItemDefinition>("painkillers")),
                Entry(carrier, mag, mag, mag, mag, mag, c.Get<ItemDefinition>("grenade_frag"), c.Get<ItemDefinition>("bandage")),
                Entry(pack, Water(c), mag, mag, c.Get<ItemDefinition>("ammo_can"), c.Get<ItemDefinition>("ammo_556_loose"), Water(c), c.Get<ItemDefinition>("rope_15"), c.Get<ItemDefinition>("rope_30"),
                    c.Get<ItemDefinition>("organizer_medkit"), c.Get<ItemDefinition>("organizer_pouch")),
            };
            // Adresy MOLLE „panel@kolumna,rząd” (lewy górny róg ładownicy).
            var mounts = c.Loadout.Entries[2].Mounts;
            mounts.Add(new LoadoutDefinition.Mount { SlotId = "front@0,0", Pouch = doubleMag });
            mounts.Add(new LoadoutDefinition.Mount { SlotId = "front@2,0", Pouch = doubleMag });
            mounts.Add(new LoadoutDefinition.Mount { SlotId = "front@4,0", Pouch = singleMag });
            mounts.Add(new LoadoutDefinition.Mount { SlotId = "side_left@0,0", Pouch = small });
            mounts.Add(new LoadoutDefinition.Mount { SlotId = "side_right@0,0", Pouch = small });

            EnemyGear(c);
            CutOutfits(c);
            return c;
        }

        /// <summary>
        /// Przeciwnicy na podwórku: pas z ładownicą na plecach (przy ciele na plecach leży pod spodem), klucz do szopy
        /// i trzy zestawy: bandyta (bez pancerza, drobiazgi cywila), żołnierz (płyta, hełm, magazynki, klucz w tylnej ładownicy),
        /// tragarz (duży plecak pełen rzeczy).
        /// </summary>
        private static void EnemyGear(ItemCatalog c)
        {
            var belt = Item<GearDefinition>(c, "belt_rear_pouch", "Pas z ładownicą na plecach", 2, 1, 0.35f, "Gear.Belt");
            belt.ShortName = "Pas";
            belt.GreyboxColor = new Color(0.30f, 0.27f, 0.20f);
            // Warstwa „plecy”: pas nie zakrywa kieszeni spodni (jak plecak nie zakrywa kurtki) i nie koliduje z kamizelką ani plecakiem.
            belt.Coverage = new List<ZoneCoverage> { new ZoneCoverage(BodyZone.Hips, WearLayer.Back) };
            // Kieszeń liczy się do strefy pleców (kość Chest), choć siedzi nisko, nad pośladkami.
            belt.FixedPockets = new List<PocketSpec> { new PocketSpec("rear", "Ładownica na plecach", 2, 1).At(BodyZone.Back, 0f, -0.20f, -0.14f) };

            var key = Item<SimpleItemDefinition>(c, "key_shed", "Klucz do szopy", 1, 1, 0.03f, "Tool.Key");
            key.ShortName = "Klucz";
            key.Components.Add(new Strefa.World.DoorToolComponent { Kind = Strefa.World.DoorToolKind.Key, KeyId = ShedKeyId });

            ItemDefinition I(string id) => c.Get<ItemDefinition>(id);
            WearableDefinition W(string id) => c.Get<WearableDefinition>(id);

            var bandit = Make<LoadoutDefinition>("loadout_enemy_bandit");
            bandit.Entries = new List<LoadoutDefinition.Entry>
            {
                Entry(W("cap")),
                Entry(W("jacket"), I("food_can"), I("matches"), I("notes")),
                Entry(W("pants_cargo"), I("knife_folding"), I("lighter"), I("bandage"), I("water_bottle")),
            };

            // Bandyta z AKM (pole starcia, etap 4): dwa magazynki w kurtce, więc ma czym przeładować, a łup się zgadza.
            var akMag = I(MagazineId("Ammo.762x39", 30));
            var gunman = Make<LoadoutDefinition>("loadout_enemy_bandit_gunman");
            gunman.Entries = new List<LoadoutDefinition.Entry>
            {
                Entry(W("cap")),
                Entry(W("jacket"), akMag, akMag, I("matches")),
                Entry(W("pants_cargo"), I("knife_folding"), I("bandage"), I("lighter")),
            };

            var soldier = Make<LoadoutDefinition>("loadout_enemy_soldier");
            var mag = I("mag_stanag30");
            soldier.Entries = new List<LoadoutDefinition.Entry>
            {
                Entry(W("helmet")),
                Entry(W("shirt")),
                Entry(W("pants_cargo"), I("documents"), I("bandage")),
                Entry(W("plate_carrier"), mag, mag, mag, I("grenade_frag")),
                Entry(belt, key, I("matches")), // zapałki na wierzchu, klucz pod nimi
            };
            var doubleMag = c.Get<PouchDefinition>("pouch_mag_double");
            soldier.Entries[3].Mounts.Add(new LoadoutDefinition.Mount { SlotId = "front@0,0", Pouch = doubleMag });
            soldier.Entries[3].Mounts.Add(new LoadoutDefinition.Mount { SlotId = "front@2,0", Pouch = doubleMag });
            soldier.Entries[3].Mounts.Add(new LoadoutDefinition.Mount { SlotId = "side_left@0,0", Pouch = c.Get<PouchDefinition>("pouch_small") });

            var packer = Make<LoadoutDefinition>("loadout_enemy_packer");
            packer.Entries = new List<LoadoutDefinition.Entry>
            {
                Entry(W("shirt")),
                Entry(W("overalls"), I("passport"), I("map_local")),
                Entry(W("backpack_bundeswehr"), I("water_bottle"), I("food_can"), I("food_can"), I("rope_15"), I("sleeping_bag"),
                    I("organizer_medkit"), I("thermos"), I("hatchet")),
            };

            c.EnemyLoadouts.Clear();
            c.EnemyLoadouts.AddRange(new[] { bandit, gunman, soldier, packer });
        }

        private static ZoneCoverage Armor(ItemCatalog c, BodyZone zone, float protection)
        {
            var z = new ZoneCoverage(zone, WearLayer.Armor);
            z.Properties.Set(c.BallisticProtection, protection);
            return z;
        }

        /// <summary>Id magazynka-przedmiotu dla kalibru i pojemności (STANAG 30 ma swój dawny id).</summary>
        public static string MagazineId(string caliber, int capacity)
        {
            if (caliber == "Ammo.556x45") return capacity == 30 ? "mag_stanag30" : $"mag_stanag{capacity}";
            string cal = caliber.StartsWith("Ammo.") ? caliber.Substring(5) : caliber;
            return $"mag_{cal.ToLowerInvariant()}_{capacity}";
        }

        /// <summary>
        /// Magazynki do broni z arsenału (po jednym rodzaju na kaliber i pojemność) i STANAG 20 (M16A1). Amunicja: tag kalibru + „.Std”.
        /// Przewody, bębny rewolweru i rury strzelb na razie też są magazynkami (wymiana całego ładunku).
        /// </summary>
        private static void ArsenalMagazines(ItemCatalog c)
        {
            var stanag20 = Item<MagazineDefinition>(c, "mag_stanag20", "Magazynek STANAG 20", 2, 1, 0.33f, Stanag);
            stanag20.Capacity = 20;
            stanag20.DefaultAmmo = Ammo556;
            stanag20.Components.Add(new DurabilityComponent());
            stanag20.ShortName = "STANAG 20";
            foreach (var w in Strefa.Editor.WeaponParts.WeaponArsenalCatalog.Load().weapons)
            {
                string id = MagazineId(w.caliber, w.capacity);
                if (c.Get<ItemDefinition>(id) != null) continue;
                string family = w.kind == "pistolet" && w.capacity < 30 ? "Pistol" : w.caliber == "Ammo.12ga" || w.caliber == "Ammo.23x75" ? "Shotgun"
                    : w.capacity >= 100 ? "Box" : "Rifle";
                string cal = w.caliber.Substring(5);
                string tag = $"Magazine.{family}.{cal}", ammo = $"{w.caliber}.Std";
                if (!c.Tags.Tags.Contains(tag)) c.Tags.Tags.Add(tag);
                if (!c.Tags.Tags.Contains(ammo)) c.Tags.Tags.Add(ammo);
                int width = family == "Pistol" || w.capacity <= 10 ? 1 : 2, height = w.capacity >= 100 ? 2 : 1;
                var m = Item<MagazineDefinition>(c, id, $"Magazynek {w.caliberName}, {w.capacity} nab.", width, height,
                    0.08f + w.capacity * 0.015f, tag);
                m.Capacity = w.capacity;
                m.DefaultAmmo = ammo;
                m.Components.Add(new DurabilityComponent());
                m.ShortName = $"{w.caliberName} ×{w.capacity}";
            }
        }

        /// <summary>Kieszeń 2x1, w której dwa magazynki STANAG leżą w jednym miejscu, a inne 2x1 tylko pojedynczo.</summary>
        public static PocketSpec DoubleMagPocket(string id, string name) =>
            new PocketSpec(id, name, 2, 1).WithPacking(TagFilter.Of(Stanag), 2).WithZone(BodyZone.Chest);

        private static ItemDefinition Water(ItemCatalog c) => c.Get<ItemDefinition>("water_bottle");

        private static LoadoutDefinition.Entry Entry(WearableDefinition wearable, params ItemDefinition[] contents) =>
            new LoadoutDefinition.Entry { Wearable = wearable, Contents = new List<ItemDefinition>(contents) };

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

        // Panele MOLLE plecaków (układ noszenia: kość Chest, plecak na −Z), dopasowane do zewnętrznych ścianek modeli.
        // Siatka MOLLE (PALS): kolumna ok. 4 cm (przeszycia co 38 mm), rząd 5 cm (taśma 25 mm co 50 mm), jak w modelach z ArtSource.
        private const float MolleColumn = 0.04f, MolleRow = 0.05f;
        // Plate carrier (make_wearables.py): przód 4 rzędy od 1,30 m w dół, pas boczny 3 rzędy wokół 1,19 m; w układzie kości Chest.
        private const float CarrierFrontY = -0.05f, CarrierSideY = -0.06f;

        public const string BackpackModelFolder = "Assets/Strefa/Art/Gear/Backpacks/";
        public const string ToolModelFolder = "Assets/Strefa/Art/Gear/Tools/";

        /// <summary>
        /// Skórowany model ubrania albo kamizelki (ArtSource/Tools/make_wearables.py). Przy zapisie assetów prefab jest przebudowywany
        /// z FBX (WearableModelBinder), w katalogu w pamięci (testy) brany gotowy. Null = powłoka z kształtu ciała (ClothingShell).
        /// </summary>
        private static GameObject WearableModel(string name) =>
            _saveAssets ? Strefa.Editor.Building.WearableModelBinder.BuildPrefab(name) : Strefa.Editor.Building.WearableModelBinder.Load(name);

        /// <summary>Model narzędzia (ArtSource/Tools/make_tools.py) na ziemi i w dłoni; bez FBX przedmiot zostaje klockiem.</summary>
        private static void ToolModel(ItemDefinition def, string model, params Color[] slotColors)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(ToolModelFolder + model + ".fbx");
            if (go == null) { Debug.LogWarning($"[Strefa] Brak modelu {model}.fbx, {def.Id} będzie klockiem."); return; }
            def.Components.Add(new ItemModelComponent { Model = go, SlotColors = new List<Color>(slotColors) });
        }
        /// <summary>Plecaki z modelami, do przełączania F9 w scenie testowej.</summary>
        public static readonly string[] ModelBackpackIds = { "backpack_assault", "backpack_zipperfox40", "backpack_bundeswehr", "backpack_alice_large" };
        /// <summary>Duże plecaki: po zdjęciu zawsze na ziemię (oglądanie na kolanach), małe w rękę do progu masy.</summary>
        public static readonly string[] LargeBackpackIds = { "backpack_bundeswehr", "backpack_alice_large" };

        private static BackpackDefinition Backpack(ItemCatalog c, string id, string name, float mass, Color color, string model,
            params PocketSpec[] compartments)
        {
            var pack = Item<BackpackDefinition>(c, id, name, 4, 4, mass, "Backpack");
            pack.GreyboxColor = color;
            pack.Coverage = new List<ZoneCoverage> { new ZoneCoverage(BodyZone.Back, WearLayer.Back) };
            pack.Compartments = new List<PocketSpec>(compartments);
            pack.Model = AssetDatabase.LoadAssetAtPath<GameObject>(BackpackModelFolder + model + ".fbx");
            pack.Large = System.Array.IndexOf(LargeBackpackIds, id) >= 0;
            if (pack.Model == null) Debug.LogWarning($"[Strefa] Brak modelu {model}.fbx, plecak {id} będzie klockiem.");
            return pack;
        }

        private static OrganizerDefinition Organizer(ItemCatalog c, string id, string name, string shortName, int w, int h, float mass,
            PocketSpec[] pockets, params ItemDefinition[] contents)
        {
            var o = Item<OrganizerDefinition>(c, id, name, w, h, mass, "Organizer");
            o.ShortName = shortName;
            o.Pockets = new List<PocketSpec>(pockets);
            o.StartContents = new List<ItemDefinition>(contents);
            return o;
        }

        private static PouchDefinition Pouch(ItemCatalog c, string id, string name, string shortName, int w, int h, float mass, string tag,
            int mountWidth, int mountHeight, PocketSpec pocket)
        {
            var p = Item<PouchDefinition>(c, id, name, w, h, mass, tag);
            p.ShortName = shortName;
            p.MountWidth = mountWidth;
            p.MountHeight = mountHeight;
            p.Pocket = pocket;
            return p;
        }

        /// <summary>
        /// Punkty zewnętrzne plecaka (linia 3: dostęp po zdjęciu): karabińczyk na pętli i troki pod spodem (przedmiot leży w poprzek).
        /// Układ jak kieszenie plecaka: kość Chest, plecak za plecami (−Z).
        /// </summary>
        private static List<PocketSpec> BackpackPoints(Vector3 carabiner, Vector3 carabinerOutward, Vector3? strap)
        {
            var list = new List<PocketSpec>
            {
                PocketSpec.Carabiner("carabiner", "Karabińczyk", BodyZone.Back, carabiner, carabinerOutward).WithAccess(PocketAccess.RequiresRemoval),
            };
            if (strap.HasValue)
                list.Add(PocketSpec.Strap("strap", "Troki pod spodem", BodyZone.Back, strap.Value, Vector3.down).WithAccess(PocketAccess.RequiresRemoval));
            return list;
        }

        /// <summary>Punkt zewnętrzny plecaka: dostępny po zdjęciu (linia 3).</summary>
        private static PocketSpec Point(PocketSpec spec) => spec.WithAccess(PocketAccess.RequiresRemoval);

        private static PocketSpec Compartment(string id, string name, int w, int h, float x, float y, float z) =>
            new PocketSpec(id, name, w, h).WithAccess(PocketAccess.RequiresRemoval).At(BodyZone.Back, x, y, z);

        // --- Nakrycia głowy i twarzy, okrycia wierzchnie (placeholdery z brył na kościach) ---

        private static ClothingDefinition Worn(ItemCatalog c, string id, string name, string category, float mass, string tag, Color color,
            IEnumerable<ZoneCoverage> coverage, params WornPart[] parts)
        {
            var d = Item<ClothingDefinition>(c, id, name, 1, 1, mass, tag);
            d.Category = category;
            d.GreyboxColor = color;
            d.Coverage = new List<ZoneCoverage>(coverage);
            d.Parts = new List<WornPart>(parts);
            return d;
        }

        /// <summary>Wymiary części głowy poniżej liczone od dawnego stawu głowy (1,65 m na osi tułowia). Staw z MPFB jest
        /// 6,5 cm wyżej i 4,8 cm z przodu; przesunięcie do przodu zostaje, bo czaszka MPFB też jest wysunięta.</summary>
        private static readonly Vector3 HeadPartShift = new Vector3(0f, -0.065f, 0f);

        private static WornPart HeadPart(PrimitiveType shape, Vector3 at, Vector3 size, Vector3 euler = default, Color color = default) =>
            new WornPart(HumanBodyBones.Head, shape, at + HeadPartShift, size, euler, color);

        /// <summary>Głowa (wymiary od dawnego stawu na 1,65 m: oczy ok. 9 cm wyżej, czubek ok. 22 cm, patrz HeadPartShift) i twarz.</summary>
        private static void HeadAndFace(ItemCatalog c)
        {
            var dark = new Color(0.1f, 0.1f, 0.1f);
            Worn(c, "cap", "Czapka z daszkiem", "Głowa", 0.1f, "Clothing.Head", new Color(0.32f, 0.35f, 0.26f),
                new[] { Zone(c, BodyZone.Head, WearLayer.Outer, 0.5f) },
                HeadPart(PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0f), new Vector3(0.215f, 0.15f, 0.235f)),
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.16f, 0.15f), new Vector3(0.17f, 0.012f, 0.09f), new Vector3(-8f, 0f, 0f)));
            Worn(c, "beanie", "Czapka zimowa (beanie)", "Głowa", 0.08f, "Clothing.Head", new Color(0.18f, 0.2f, 0.18f),
                new[] { Zone(c, BodyZone.Head, WearLayer.Clothing, 1.5f) },
                HeadPart(PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0f), new Vector3(0.22f, 0.19f, 0.24f)));
            Worn(c, "balaclava", "Kominiarka", "Głowa", 0.08f, "Clothing.Head", new Color(0.12f, 0.12f, 0.12f),
                new[] { Zone(c, BodyZone.Head, WearLayer.Underwear, 1f), Zone(c, BodyZone.Face, WearLayer.Underwear, 1f), Zone(c, BodyZone.Neck, WearLayer.Underwear, 0.5f) },
                HeadPart(PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.025f), new Vector3(0.25f, 0.31f, 0.27f)),
                // Otwór na oczy (jasny pas = skóra).
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.095f, 0.145f), new Vector3(0.13f, 0.035f, 0.02f), default, new Color(0.75f, 0.6f, 0.5f)));
            Worn(c, "helmet", "Hełm (placeholder)", "Głowa", 1.3f, "Clothing.Head", new Color(0.26f, 0.29f, 0.22f),
                new[] { Zone(c, BodyZone.Head, WearLayer.Outer, 0.5f) },
                HeadPart(PrimitiveType.Sphere, new Vector3(0f, 0.17f, -0.005f), new Vector3(0.26f, 0.2f, 0.28f)),
                HeadPart(PrimitiveType.Cylinder, new Vector3(0f, 0.12f, -0.005f), new Vector3(0.27f, 0.008f, 0.29f)),
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.2f, 0.135f), new Vector3(0.05f, 0.04f, 0.025f), default, dark));

            Worn(c, "bandana", "Chusta na twarz", "Twarz", 0.05f, "Clothing.Face", new Color(0.45f, 0.38f, 0.28f),
                new[] { Zone(c, BodyZone.Face, WearLayer.Outer, 0.5f), Zone(c, BodyZone.Neck, WearLayer.Outer, 0.5f) },
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.125f), new Vector3(0.22f, 0.09f, 0.05f)),
                HeadPart(PrimitiveType.Cube, new Vector3(0f, -0.01f, 0.135f), new Vector3(0.09f, 0.09f, 0.03f), new Vector3(0f, 0f, 45f)));
            Worn(c, "dust_mask", "Maska przeciwpyłowa", "Twarz", 0.15f, "Clothing.Face", new Color(0.7f, 0.7f, 0.68f),
                new[] { Zone(c, BodyZone.Face, WearLayer.Clothing, 0f) },
                HeadPart(PrimitiveType.Sphere, new Vector3(0f, 0.045f, 0.14f), new Vector3(0.1f, 0.09f, 0.08f)),
                HeadPart(PrimitiveType.Cylinder, new Vector3(0.04f, 0.035f, 0.165f), new Vector3(0.035f, 0.012f, 0.035f), new Vector3(90f, 0f, 0f), new Color(0.75f, 0.55f, 0.15f)),
                HeadPart(PrimitiveType.Cylinder, new Vector3(-0.04f, 0.035f, 0.165f), new Vector3(0.035f, 0.012f, 0.035f), new Vector3(90f, 0f, 0f), new Color(0.75f, 0.55f, 0.15f)));
            Worn(c, "goggles", "Gogle", "Twarz", 0.12f, "Clothing.Face", new Color(0.15f, 0.15f, 0.15f),
                new[] { Zone(c, BodyZone.Face, WearLayer.Armor, 0f) },
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.1f, 0.135f), new Vector3(0.18f, 0.05f, 0.035f), default, new Color(0.2f, 0.32f, 0.36f)),
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.1f, 0.125f), new Vector3(0.22f, 0.06f, 0.02f)),
                HeadPart(PrimitiveType.Cube, new Vector3(0f, 0.1f, 0.01f), new Vector3(0.235f, 0.025f, 0.22f)));
        }

        private static WornPart ChestPart(Vector3 at, Vector3 size, Vector3 euler = default) =>
            new WornPart(HumanBodyBones.Chest, PrimitiveType.Cube, at, size, euler);

        /// <summary>
        /// Okrycia wierzchnie na oporządzeniu (warstwa Overcoat): ładownice pod nimi są zasłonięte, nie zablokowane
        /// (pierścień w nich obraca się 3× wolniej, na schemacie H kreskowanie). Dobrze izolują (właściwość izolacji per strefa).
        /// </summary>
        private static void Overcoats(ItemCatalog c)
        {
            var torso = new[] { BodyZone.Chest, BodyZone.Abdomen, BodyZone.Back, BodyZone.LeftArm, BodyZone.RightArm };
            var cape = Worn(c, "poncho_cape", "Płaszcz z pałatki", "Okrycie", 1.6f, "Clothing.Overcoat", new Color(0.29f, 0.31f, 0.2f),
                torso.Select(z => Zone(c, z, WearLayer.Overcoat, 3f)).Append(Zone(c, BodyZone.Hips, WearLayer.Overcoat, 2f)),
                // Pałatka z kości Chest (oś Z do przodu): przód nad ładownicami, tył, boki; do kolan. Bez daszków na ramionach (z oczu zasłaniałyby pół kadru).
                ChestPart(new Vector3(0f, -0.25f, 0.3f), new Vector3(0.64f, 1.05f, 0.02f), new Vector3(-6f, 0f, 0f)),
                ChestPart(new Vector3(0f, -0.25f, -0.29f), new Vector3(0.64f, 1.05f, 0.02f), new Vector3(6f, 0f, 0f)),
                ChestPart(new Vector3(-0.33f, -0.25f, 0f), new Vector3(0.02f, 1.05f, 0.6f)),
                ChestPart(new Vector3(0.33f, -0.25f, 0f), new Vector3(0.02f, 1.05f, 0.6f)));
            cape.Drapes = new List<DrapeRegion>
            {
                new DrapeRegion(BodyZone.Chest), new DrapeRegion(BodyZone.Abdomen), new DrapeRegion(BodyZone.Back), new DrapeRegion(BodyZone.Hips),
                new DrapeRegion(BodyZone.LeftArm), new DrapeRegion(BodyZone.RightArm), new DrapeRegion(BodyZone.LeftThigh), new DrapeRegion(BodyZone.RightThigh),
            };

            var open = Worn(c, "jacket_open", "Kurtka rozpięta (na oporządzenie)", "Okrycie", 1.4f, "Clothing.Overcoat", new Color(0.36f, 0.33f, 0.25f),
                torso.Select(z => Zone(c, z, WearLayer.Overcoat, 2f)),
                // Poły po bokach (środek klatki odkryty), tył, boki.
                ChestPart(new Vector3(-0.22f, -0.04f, 0.27f), new Vector3(0.2f, 0.62f, 0.02f), new Vector3(-4f, 12f, 0f)),
                ChestPart(new Vector3(0.22f, -0.04f, 0.27f), new Vector3(0.2f, 0.62f, 0.02f), new Vector3(-4f, -12f, 0f)),
                ChestPart(new Vector3(0f, -0.04f, -0.26f), new Vector3(0.6f, 0.62f, 0.02f)),
                ChestPart(new Vector3(-0.31f, -0.04f, 0f), new Vector3(0.02f, 0.62f, 0.54f)),
                ChestPart(new Vector3(0.31f, -0.04f, 0f), new Vector3(0.02f, 0.62f, 0.54f)));
            open.Drapes = new List<DrapeRegion>
            {
                // Rozpięta: zasłania boki klatki i brzucha (|x| ≥ 7 cm), tył i ramiona; środek z przodu odkryty.
                new DrapeRegion(BodyZone.Chest, -1f, -0.07f), new DrapeRegion(BodyZone.Chest, 0.07f, 1f),
                new DrapeRegion(BodyZone.Abdomen, -1f, -0.07f), new DrapeRegion(BodyZone.Abdomen, 0.07f, 1f),
                new DrapeRegion(BodyZone.Back), new DrapeRegion(BodyZone.LeftArm), new DrapeRegion(BodyZone.RightArm),
            };
        }

        /// <summary>Kategoria w lustrze rzeczy z generatora ubrań (warstwy dynamiczne: wypychanie i maska warstw).</summary>
        public const string GeneratorCategory = "Warstwy (generator)";
        /// <summary>Rzeczy z generatora ubrań w przebieralni warstw (Id, model w Art/Characters/Wearables).</summary>
        public static readonly string[] GeneratorLayerIds = { "gen_shirt", "gen_jacket", "gen_lbv88", "gen_jacket_open", "gen_greatcoat" };

        /// <summary>
        /// Rzeczy z generatora ubrań (repo generator-ubran, eksport z mapą wysokości i maską ciała): koszula, kurtka, LBV-88,
        /// kurtka rozpięta. Na postaci każda wypycha się nad to, co pod nią, i chowa niższe warstwy pod sobą (Equipment.RefitLayers).
        /// LBV-88 jest tu ubraniem (lustro zakłada tylko ubrania), z dwiema małymi ładownicami.
        /// </summary>
        private static void GeneratorLayers(ItemCatalog c)
        {
            var torso = new[] { BodyZone.Chest, BodyZone.Abdomen, BodyZone.Back, BodyZone.LeftArm, BodyZone.RightArm };
            ClothingDefinition Gen(string id, string name, string model, float mass, string tag, Color color, WearLayer layer, float insulation, params BodyZone[] zones)
            {
                var d = Item<ClothingDefinition>(c, id, name, 2, 2, mass, tag);
                d.Category = GeneratorCategory;
                d.GreyboxColor = color;
                d.Coverage = zones.Select(z => Zone(c, z, layer, insulation)).ToList();
                UseGeneratorModel(d, model, color);
                return d;
            }
            Gen("gen_shirt", "Koszula (generator)", "Gen_Koszula", 0.4f, "Clothing.Shirt", new Color(0.58f, 0.55f, 0.44f), WearLayer.Clothing, 1f, torso);
            Gen("gen_jacket", "Kurtka (generator)", "Gen_Kurtka", 1.2f, "Clothing.Jacket", new Color(0.30f, 0.34f, 0.24f), WearLayer.Outer, 2f, torso);
            // Szynel: długie okrycie z kluczami korekcyjnymi rąk (generator 0.7.x, korekty), okrycie wierzchnie.
            Gen("gen_greatcoat", "Szynel (generator)", "Gen_Szynel", 2.5f, "Clothing.Overcoat", new Color(0.33f, 0.31f, 0.27f), WearLayer.Overcoat, 3f, torso);
            var lbv = Gen("gen_lbv88", "LBV-88 (generator)", "Gen_LBV88", 0.8f, "Gear.ChestRig", new Color(0.40f, 0.37f, 0.27f), WearLayer.Gear, 0.3f,
                BodyZone.Chest, BodyZone.Abdomen, BodyZone.Back);
            lbv.IntegratedPockets = new List<PocketSpec>
            {
                new PocketSpec("pouch_left", "Ładownica lewa", 2, 1).At(BodyZone.Abdomen, -0.12f, 0.05f, 0.16f),
                new PocketSpec("pouch_right", "Ładownica prawa", 2, 1).At(BodyZone.Abdomen, 0.12f, 0.05f, 0.16f),
            };
            // Rozpięta: okrycie wierzchnie (domyślnie na oporządzeniu, zasłania boki), jak jacket_open, ale z modelu.
            var open = Gen("gen_jacket_open", "Kurtka rozpięta (generator)", "Gen_KurtkaRozpieta", 1.2f, "Clothing.Overcoat", new Color(0.34f, 0.32f, 0.24f),
                WearLayer.Overcoat, 2f, torso);
            open.Drapes = new List<DrapeRegion>
            {
                new DrapeRegion(BodyZone.Chest, -1f, -0.07f), new DrapeRegion(BodyZone.Chest, 0.07f, 1f),
                new DrapeRegion(BodyZone.Abdomen, -1f, -0.07f), new DrapeRegion(BodyZone.Abdomen, 0.07f, 1f),
                new DrapeRegion(BodyZone.Back), new DrapeRegion(BodyZone.LeftArm), new DrapeRegion(BodyZone.RightArm),
            };
        }

        /// <summary>Kategoria w lustrze ubrań z wtyczki kroju do Blendera.</summary>
        public const string CutCategory = "Nowy krój";

        /// <summary>Komplet z wtyczki kroju: przedrostek plików w Art/Characters/Wearables, nazwa i co nosi manekin.</summary>
        public readonly struct Outfit
        {
            public readonly string Key, Name;
            public readonly bool WearsJacket;

            public Outfit(string key, string name, bool wearsJacket) { Key = key; Name = name; WearsJacket = wearsJacket; }

            public string Id(string piece) => $"kroj_{Key.ToLowerInvariant()}_{piece}";
            public string Loadout => $"loadout_kroj_{Key.ToLowerInvariant()}";
        }

        public static readonly Outfit[] Outfits =
        {
            new Outfit("Lekki", "dopasowany", false),
            new Outfit("Mundur", "mundur polowy", true),
            new Outfit("Zimowy", "zimowy", true),
        };

        /// <summary>
        /// Spodnie, sweter i kurtka z wtyczki kroju (repo nowy_generator_ubran, „Eksportuj do gry”): FBX z kluczami korekcyjnymi
        /// i maska (R chowa skórę, G ubrania pod spodem). Bez mapy wysokości: szpej nie podnosi się na kurtkę.
        /// </summary>
        private static void CutOutfits(ItemCatalog c)
        {
            var torso = new[] { BodyZone.Chest, BodyZone.Abdomen, BodyZone.Back, BodyZone.LeftArm, BodyZone.RightArm };
            ClothingDefinition Piece(string id, string name, string model, float mass, string tag)
            {
                var d = Item<ClothingDefinition>(c, id, name, 2, 2, mass, tag);
                d.Category = CutCategory;
                d.PieceColors = ReadPieceColors($"{Strefa.Editor.Building.WearableModelBinder.SourceFolder}{model}.ubranie.json");
                if (d.PieceColors.Count > 0 && d.PieceColors[0].Slots.Count > 0) d.GreyboxColor = d.PieceColors[0].Slots[0];
                d.ClothMaterial = _saveAssets ? Strefa.Editor.Building.MaterialLibrary.GetOrCreateCloth(true) : null;
                d.DetailMaterial = _saveAssets ? Strefa.Editor.Building.MaterialLibrary.GetOrCreateCloth(false) : null;
                UseGeneratorModel(d, model, d.GreyboxColor);
                d.LayerData.Cloth = true;
                return d;
            }
            var gloves = Piece("kroj_rekawiczki", "Rękawiczki taktyczne", "Rekawiczki", .15f, "Clothing.Gloves");
            gloves.Coverage = new List<ZoneCoverage> { Zone(c, BodyZone.Hands, WearLayer.Clothing, 1f) };
            var boots = Piece("kroj_buty", "Buty terenowe", "Buty", 1.2f, "Clothing.Boots");
            boots.Coverage = new List<ZoneCoverage> { Zone(c, BodyZone.Feet, WearLayer.Clothing, 1f) };
            c.OutfitLoadouts.Clear();
            foreach (var o in Outfits)
            {
                var trousers = Piece(o.Id("spodnie"), $"Bojówki ({o.Name})", $"{o.Key}_BDU", 0.7f, "Clothing.Pants");
                trousers.LayerRank = 1.4f; // pod swetrem także wtedy, gdy zakładane po nim (inaczej maska spodni wycina ściągacz)
                trousers.Coverage = Legs(c, WearLayer.Clothing, 1f);
                trousers.IntegratedPockets = new List<PocketSpec>
                {
                    new PocketSpec("hip_left", "Kieszeń biodrowa lewa", 2, 1).At(BodyZone.Hips, -0.17f, 0.03f, 0.04f),
                    new PocketSpec("hip_right", "Kieszeń biodrowa prawa", 2, 1).At(BodyZone.Hips, 0.17f, 0.03f, 0.04f),
                    new PocketSpec(InventoryLines.IfakPocketId, "Cargo lewe udo (IFAK)", 2, 2).WithAccepts(TagFilter.Of("Consumable.Medical")).At(BodyZone.LeftThigh, -0.12f, -0.24f, 0.02f),
                    new PocketSpec("cargo_right", "Cargo prawe udo", 2, 1).At(BodyZone.RightThigh, 0.12f, -0.24f, 0.02f),
                };
                var sweater = Piece(o.Id("sweter"), $"Sweter ({o.Name})", $"{o.Key}_Sweter", 0.6f, "Clothing.Shirt");
                sweater.Coverage = torso.Select(z => Zone(c, z, WearLayer.Clothing, 2f)).ToList();
                sweater.IntegratedPockets = new List<PocketSpec>();
                var jacket = Piece(o.Id("kurtka"), $"Kurtka polowa ({o.Name})", $"{o.Key}_Kurtka", 1.2f, "Clothing.Jacket");
                jacket.Coverage = torso.Select(z => Zone(c, z, WearLayer.Outer, 2f)).ToList();
                jacket.IntegratedPockets = new List<PocketSpec>
                {
                    new PocketSpec("lower_left", "Kieszeń dolna lewa", 2, 1).At(BodyZone.Abdomen, -0.12f, -0.08f, 0.17f),
                    new PocketSpec("lower_right", "Kieszeń dolna prawa", 2, 1).At(BodyZone.Abdomen, 0.12f, -0.08f, 0.17f),
                    new PocketSpec("chest_left", "Kieszeń na piersi lewa", 1, 1).At(BodyZone.Chest, -0.09f, 0.08f, 0.16f),
                    new PocketSpec("chest_right", "Kieszeń na piersi prawa", 1, 1).At(BodyZone.Chest, 0.09f, 0.08f, 0.16f),
                };
                var set = Make<LoadoutDefinition>(o.Loadout);
                set.Entries = new List<LoadoutDefinition.Entry> { Entry(trousers), Entry(sweater) };
                if (o.WearsJacket) set.Entries.Add(Entry(jacket));
                set.Entries.Add(Entry(gloves));
                set.Entries.Add(Entry(boots));
                c.OutfitLoadouts.Add(set);
            }
        }

        /// <summary>
        /// Model z generatora ubrań (Art/Characters/Wearables/&lt;model&gt;.*): FBX, mapy warstw (wysokość, maska ciała: gra chowa
        /// pod rzeczą ciało i niższe warstwy), rozwarcie, klucze korekcyjne rąk i mapy zmarszczek (sekcje opisu .ubranie.json).
        /// </summary>
        private static void UseGeneratorModel(ClothingDefinition d, string model, Color color)
        {
            d.Model = WearableModel(model);
            string folder = Strefa.Editor.Building.WearableModelBinder.SourceFolder;
            d.LayerData = new WearableLayerData
            {
                HeightMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{model}.wysokosc.png"),
                BodyMask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{model}.maska.png"),
                BodyUvChannel = 2,
                // Rozwarcie nad oporządzeniem (generator 0.7.1: maska_ciala.warianty.rozwarcie), gdy rzecz je eksportuje.
                Open = new WearableLayerVariant
                {
                    HeightMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{model}.rozwarcie.wysokosc.png"),
                    BodyMask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{model}.rozwarcie.maska.png"),
                    BodyUvChannel = VariantUvChannel($"{folder}{model}.ubranie.json", "rozwarcie", 3),
                },
            };
            d.Correctives = Correctives($"{folder}{model}.ubranie.json");
            d.Wrinkles = ReadWrinkleMaps($"{folder}{model}.ubranie.json", folder, model, color);
        }

        [System.Serializable] private class KoloryOpisJson { public List<KolorJson> kolory; }
        [System.Serializable] private class KolorJson { public string siatka; public float[] sloty; }

        /// <summary>Kolory slotów każdej siatki z opisu wtyczki kroju (liniowe trójki RGB jak w Blenderze → kolory Unity).</summary>
        private static List<PieceColors> ReadPieceColors(string jsonPath)
        {
            var result = new List<PieceColors>();
            if (!File.Exists(jsonPath)) return result;
            var opis = JsonUtility.FromJson<KoloryOpisJson>(File.ReadAllText(jsonPath));
            if (opis?.kolory == null) return result;
            foreach (var k in opis.kolory)
            {
                var piece = new PieceColors { Mesh = k.siatka };
                for (int i = 0; k.sloty != null && i + 2 < k.sloty.Length; i += 3)
                    piece.Slots.Add(new Color(k.sloty[i], k.sloty[i + 1], k.sloty[i + 2]).gamma);
                result.Add(piece);
            }
            return result;
        }

        [System.Serializable] private class OpisJson { public KorektyJson korekty; }
        [System.Serializable] private class KorektyJson { public float wykladnik = 2f; public List<RekaJson> rece; }
        [System.Serializable] private class RekaJson { public string kosc; public List<PunktJson> punkty; }
        [System.Serializable] private class PunktJson { public string ksztalt; public float[] kierunek; }

        /// <summary>Klucze korekcyjne rąk z opisu generatora (sekcja korekty); pusta lista, gdy brak.</summary>
        private static List<CorrectiveSet> Correctives(string jsonPath)
        {
            var result = new List<CorrectiveSet>();
            if (!System.IO.File.Exists(jsonPath)) return result;
            var opis = JsonUtility.FromJson<OpisJson>(System.IO.File.ReadAllText(jsonPath));
            if (opis?.korekty?.rece == null) return result;
            foreach (var r in opis.korekty.rece)
            {
                if (r?.punkty == null || !System.Enum.TryParse<HumanBodyBones>(r.kosc, out var bone)) continue;
                var set = new CorrectiveSet { Bone = bone, Exponent = opis.korekty.wykladnik };
                foreach (var p in r.punkty)
                    if (p?.kierunek != null && p.kierunek.Length == 3)
                        set.Points.Add(new CorrectivePoint { Shape = p.ksztalt ?? "", Direction = new Vector3(p.kierunek[0], p.kierunek[1], p.kierunek[2]) });
                if (set.Points.Count > 0) result.Add(set);
            }
            return result;
        }

        [System.Serializable] private class NormalneOpisJson { public NormalneJson normalne; }
        [System.Serializable] private class NormalneJson { public int wersja; public string uv; public string baza; public string maska; public List<ZmarszczkaJson> zmarszczki; }
        [System.Serializable] private class ZmarszczkaJson { public string id; public string plik; public KanalyJson kanaly; public string rodzaj; public KosciJson kosci; public float kat_0; public float kat_1 = 90f; }
        [System.Serializable] private class KanalyJson { public string L; public string P; }
        [System.Serializable] private class KosciJson { public string[] L; public string[] P; }

        /// <summary>Shader ubrań z mapami zmarszczek (Assets/Strefa/Runtime/Shaders/Ubranie.shader).</summary>
        public const string ClothShader = "Strefa/Ubranie";
        /// <summary>Materiały ubrań z normal mapami (jeden na rzecz, tekstury rzeczy; kolor i wagi z gry przez MaterialPropertyBlock).</summary>
        public const string ClothMaterialFolder = Strefa.Editor.Building.MaterialLibrary.Folder + "/Ubrania";

        /// <summary>
        /// Mapy zmarszczek z opisu generatora (sekcja normalne: baza, maska, do 3 map pozy) i materiał Strefa/Ubranie z ich
        /// teksturami. Puste dane (rzecz jak dotąd, greybox), gdy sekcji nie ma albo brak normal mapy bazowej.
        /// </summary>
        private static WrinkleMaps ReadWrinkleMaps(string jsonPath, string folder, string model, Color color)
        {
            var maps = new WrinkleMaps();
            if (!System.IO.File.Exists(jsonPath)) return maps;
            var n = JsonUtility.FromJson<NormalneOpisJson>(System.IO.File.ReadAllText(jsonPath))?.normalne;
            // JsonUtility nie zostawia null w polu klasy: brak sekcji = pusty obiekt bez pliku bazy.
            if (n == null || string.IsNullOrEmpty(n.baza)) return maps;
            if (n.wersja > 1) Debug.LogWarning($"[Strefa] {model}: normalne w wersji {n.wersja}, gra zna 1; wczytuję pola wersji 1.");
            maps.NormalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + n.baza);
            if (maps.NormalMap == null) { Debug.LogWarning($"[Strefa] {model}: brak normal mapy {folder}{n.baza}, rzecz bez fałd."); return new WrinkleMaps(); }
            if (!string.IsNullOrEmpty(n.maska)) maps.Mask = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + n.maska);
            maps.FabricMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{model}_Fabric.png");
            if (n.zmarszczki != null)
                foreach (var z in n.zmarszczki)
                {
                    if (z == null || string.IsNullOrEmpty(z.plik)) continue;
                    if (maps.Entries.Count >= ClothWrinkles.Slots)
                    {
                        Debug.LogWarning($"[Strefa] {model}: shader ma {ClothWrinkles.Slots} sloty zmarszczek, pomijam {z.id}.");
                        continue;
                    }
                    var map = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + z.plik);
                    if (map == null) { Debug.LogWarning($"[Strefa] {model}: brak mapy zmarszczek {folder}{z.plik}."); continue; }
                    WrinkleKind kind;
                    if (z.rodzaj == "zgiecie") kind = WrinkleKind.Bend;
                    else if (z.rodzaj == "uniesienie") kind = WrinkleKind.Raise;
                    else { Debug.LogWarning($"[Strefa] {model}: nieznany rodzaj zmarszczek {z.rodzaj} ({z.id})."); continue; }
                    maps.Entries.Add(new WrinkleEntry
                    {
                        Id = z.id, Map = map, Kind = kind,
                        ChannelLeft = ClothWrinkles.ChannelIndex(z.kanaly?.L), ChannelRight = ClothWrinkles.ChannelIndex(z.kanaly?.P),
                        BonesLeft = HumanBones(z.kosci?.L), BonesRight = HumanBones(z.kosci?.P),
                        Angle0 = z.kat_0, Angle1 = z.kat_1,
                    });
                }
            if (maps.Entries.Count > 0 && maps.Mask == null)
                Debug.LogWarning($"[Strefa] {model}: mapy zmarszczek bez maski stref ({n.maska}): zostaną same fałdy stałe.");
            maps.Material = ClothMaterial(model, maps, color);
            return maps;
        }

        /// <summary>Kości z nazw HumanBodyBones; nieznana nazwa = strona bez kości (waga 0).</summary>
        private static HumanBodyBones[] HumanBones(string[] names)
        {
            if (names == null) return new HumanBodyBones[0];
            var result = new HumanBodyBones[names.Length];
            for (int i = 0; i < names.Length; i++)
                if (!System.Enum.TryParse(names[i], out result[i])) return new HumanBodyBones[0];
            return result;
        }

        /// <summary>
        /// Materiał Strefa/Ubranie rzeczy (asset w <see cref="ClothMaterialFolder"/>, w pamięci przy budowie bez zapisu):
        /// tekstury bazy, maski i map pozy (puste sloty = baza, wagi i tak 0), kolor greybox jako wartość domyślna.
        /// Asset trzyma shader w buildzie (bez Shader.Find w grze).
        /// </summary>
        private static Material ClothMaterial(string model, WrinkleMaps maps, Color color)
        {
            var shader = Shader.Find(ClothShader);
            if (shader == null) { Debug.LogWarning($"[Strefa] Brak shadera {ClothShader}: {model} bez fałd."); return null; }
            Material material;
            if (_saveAssets)
            {
                string path = $"{ClothMaterialFolder}/{model}_Ubranie.mat";
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    Directory.CreateDirectory(ClothMaterialFolder);
                    material = new Material(shader) { name = $"{model}_Ubranie" };
                    AssetDatabase.CreateAsset(material, path);
                }
            }
            else material = new Material(shader) { name = $"{model}_Ubranie" };
            material.shader = shader;
            material.SetTexture("_BaseMap", maps.FabricMap);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_NormalMap", maps.NormalMap);
            material.SetFloat("_NormalStrength", 1f);
            material.SetTexture("_WrinkleMask", maps.Mask);
            for (int i = 0; i < ClothWrinkles.Slots; i++)
            {
                var map = i < maps.Entries.Count ? maps.Entries[i].Map : null;
                material.SetTexture($"_WrinkleMap{i}", map != null ? map : maps.NormalMap);
                material.SetVector($"_WrinkleWeights{i}", Vector4.zero);
            }
            if (_saveAssets) EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Kanał UV ciała wariantu z opisu generatora (maska_ciala.warianty.&lt;nazwa&gt;.kanal); domyślny, gdy brak.</summary>
        private static int VariantUvChannel(string jsonPath, string variant, int fallback)
        {
            if (!System.IO.File.Exists(jsonPath)) return fallback;
            var m = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(jsonPath),
                "\"" + variant + "\"\\s*:\\s*\\{[^}]*?\"kanal\"\\s*:\\s*(\\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : fallback;
        }

        private static SimpleItemDefinition WristItem(ItemCatalog c, string id, string name, string shortName, float mass, WristDeviceKind kind, string tag)
        {
            var d = Item<SimpleItemDefinition>(c, id, name, 1, 1, mass, "Device.Wrist", tag);
            d.ShortName = shortName;
            d.Components.Add(new WearOnForearmAction());
            d.Components.Add(new WristDevice { Kind = kind });
            return d;
        }

        private static TreatmentAction Treatment(string verb, TreatmentSpec spec) => new TreatmentAction { Verb = verb, Spec = spec };

        private static T Item<T>(ItemCatalog c, string id, string name, int w, int h, float mass, params string[] tags) where T : ItemDefinition
        {
            var d = Make<T>(id);
            d.Id = id;
            d.DisplayName = name;
            d.ShortName = "";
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
