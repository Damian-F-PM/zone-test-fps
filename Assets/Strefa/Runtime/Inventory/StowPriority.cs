using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>Rodzaj miejsca na ciele, do którego podwójne F chowa trzymany przedmiot.</summary>
    public enum StowSlotKind
    {
        /// <summary>Ładownica na magazynki karabinowe (tag ładownicy „Pouch.Magazine.Rifle” albo stała kieszeń z upakowaniem magazynków, np. chest rig).</summary>
        RifleMagazinePouch,
        /// <summary>Ładownica na magazynki pistoletowe („Pouch.Magazine.Pistol”).</summary>
        PistolMagazinePouch,
        /// <summary>Ładownica na granat (albo kieszeń przyjmująca tylko granaty).</summary>
        GrenadePouch,
        /// <summary>Apteczka (ładownica IFAK, kieszeń „ifak” na udzie, kieszeń tylko na leki).</summary>
        MedicalPouch,
        /// <summary>Panel administracyjny (dokumenty, zapalniczka, nóż, wytrychy).</summary>
        AdminPouch,
        /// <summary>Zwykła ładownica albo kieszeń oporządzenia (linia 2) bez przeznaczenia.</summary>
        GeneralPouch,
        /// <summary>Kieszeń ubrania (linia 1).</summary>
        ClothingPocket,
        /// <summary>Punkt zewnętrzny: karabińczyk, troki, kieszeń na butelkę.</summary>
        AttachPoint,
    }

    /// <summary>Kieszeń na ciele z rodzajem miejsca (wejście dla <see cref="StowPriority.Pick"/>).</summary>
    public readonly struct StowCandidate
    {
        public readonly Pocket Pocket;
        public readonly StowSlotKind Kind;
        public StowCandidate(Pocket pocket, StowSlotKind kind) { Pocket = pocket; Kind = kind; }
    }

    /// <summary>
    /// Podwójne F z przedmiotem w ręce: gdzie go schować. Przedmiot ma listę rodzajów miejsc w kolejności pierwszeństwa
    /// (np. magazynek: ładownice karabinowe → zwykłe ładownice → kieszenie ubrania); wygrywa pierwszy rodzaj, w którym
    /// jest miejsce, a w nim losowa kieszeń z miejscem. Gdy żaden rodzaj z listy nie ma miejsca, losowa dowolna kieszeń,
    /// w której przedmiot się zmieści. Czysty C#, testowalny bez sceny.
    /// </summary>
    public static class StowPriority
    {
        private static readonly StowSlotKind[] RifleMagazine = { StowSlotKind.RifleMagazinePouch, StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket };
        private static readonly StowSlotKind[] PistolMagazine = { StowSlotKind.PistolMagazinePouch, StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket, StowSlotKind.RifleMagazinePouch };
        private static readonly StowSlotKind[] Grenade = { StowSlotKind.GrenadePouch, StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket };
        private static readonly StowSlotKind[] Medical = { StowSlotKind.MedicalPouch, StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket };
        private static readonly StowSlotKind[] Admin = { StowSlotKind.AdminPouch, StowSlotKind.ClothingPocket, StowSlotKind.GeneralPouch };
        private static readonly StowSlotKind[] Ammo = { StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket };
        private static readonly StowSlotKind[] BulkyGear = { StowSlotKind.AttachPoint, StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket };
        private static readonly StowSlotKind[] Drink = { StowSlotKind.GeneralPouch, StowSlotKind.ClothingPocket, StowSlotKind.AttachPoint };
        private static readonly StowSlotKind[] Default = { StowSlotKind.ClothingPocket, StowSlotKind.GeneralPouch, StowSlotKind.AttachPoint };

        /// <summary>Kolejność rodzajów miejsc dla przedmiotu (wg tagów; pierwsza pasująca reguła wygrywa).</summary>
        public static IReadOnlyList<StowSlotKind> OrderFor(ItemDefinition definition)
        {
            var tags = definition != null ? definition.Tags : null;
            if (tags == null) return Default;
            if (tags.Has("Magazine.Pistol")) return PistolMagazine;
            if (tags.Has("Magazine")) return RifleMagazine;
            if (tags.Has("Explosive.Grenade")) return Grenade;
            if (tags.Has("Consumable.Medical")) return Medical;
            if (tags.Has("Documents") || tags.Has("Survival.Fire") || tags.Has("Survival.Knife") || tags.Has("Tool.Lockpick")) return Admin;
            if (tags.Has("Ammo")) return Ammo;
            if (tags.Has("Tool") || tags.Has("Gear.SleepingPad") || tags.Has("Gear.SleepingBag")) return BulkyGear;
            if (tags.Has("Consumable.Drink")) return Drink;
            return Default;
        }

        /// <summary>
        /// Rodzaj miejsca. <paramref name="pouchTags"/>: tagi ładownicy, gdy kieszeń należy do zamontowanej ładownicy
        /// (null dla kieszeni wbudowanej w element). <paramref name="line"/>: linia elementu, do którego kieszeń jest przypięta.
        /// </summary>
        public static StowSlotKind Classify(PocketSpec spec, TagSet pouchTags, InventoryLine line)
        {
            if (spec == null) return line == InventoryLine.Clothing ? StowSlotKind.ClothingPocket : StowSlotKind.GeneralPouch;
            if (spec.IsAttachPoint) return StowSlotKind.AttachPoint;
            if (pouchTags != null)
            {
                if (pouchTags.Has("Pouch.Magazine.Pistol")) return StowSlotKind.PistolMagazinePouch;
                if (pouchTags.Has("Pouch.Magazine")) return StowSlotKind.RifleMagazinePouch;
                if (pouchTags.Has("Pouch.Grenade")) return StowSlotKind.GrenadePouch;
                if (pouchTags.Has("Pouch.Medical")) return StowSlotKind.MedicalPouch;
                if (pouchTags.Has("Pouch.Admin")) return StowSlotKind.AdminPouch;
            }
            if (spec.Id == InventoryLines.IfakPocketId || Only(spec.Accepts, "Consumable.Medical")) return StowSlotKind.MedicalPouch;
            if (Only(spec.Accepts, "Explosive.Grenade")) return StowSlotKind.GrenadePouch;
            foreach (var rule in spec.Packing)
            {
                if (rule == null) continue;
                if (AnyUnder(rule.Filter, "Magazine.Pistol")) return StowSlotKind.PistolMagazinePouch;
                if (AnyUnder(rule.Filter, "Magazine")) return StowSlotKind.RifleMagazinePouch;
            }
            if (spec.Accepts != null && spec.Accepts.Any.Contains("Documents")) return StowSlotKind.AdminPouch;
            return line == InventoryLine.Clothing ? StowSlotKind.ClothingPocket : StowSlotKind.GeneralPouch;
        }

        /// <summary>
        /// Kieszeń docelowa: pierwszy rodzaj z <see cref="OrderFor"/>, w którym przedmiot się mieści, w nim losowa kieszeń;
        /// potem losowa z pozostałych. Null, gdy nigdzie się nie mieści.
        /// </summary>
        public static Pocket Pick(IReadOnlyList<StowCandidate> candidates, ItemInstance item, System.Random random)
        {
            if (item == null || candidates == null) return null;
            random ??= new System.Random();
            var fits = new List<Pocket>();
            foreach (var kind in OrderFor(item.Definition))
            {
                fits.Clear();
                foreach (var c in candidates)
                    if (c.Kind == kind && c.Pocket != null && !fits.Contains(c.Pocket) && c.Pocket.CanAdd(item)) fits.Add(c.Pocket);
                if (fits.Count > 0) return fits[random.Next(fits.Count)];
            }
            fits.Clear();
            foreach (var c in candidates)
                if (c.Pocket != null && !fits.Contains(c.Pocket) && c.Pocket.CanAdd(item)) fits.Add(c.Pocket);
            return fits.Count > 0 ? fits[random.Next(fits.Count)] : null;
        }

        /// <summary>
        /// Kieszenie pod ręką na ciele (bez plecaka) z rodzajem miejsca. <paramref name="reachable"/> odrzuca kieszenie,
        /// do których dłoń nie ma celu (np. bez punktu na postaci); null = wszystkie.
        /// </summary>
        public static List<StowCandidate> Candidates(WornSet worn, System.Func<Pocket, bool> reachable = null)
        {
            var list = new List<StowCandidate>();
            if (worn == null) return list;
            var pouchOf = new Dictionary<Pocket, ItemInstance>();
            foreach (var item in worn.Items)
                foreach (var m in Molle.Placements(item))
                    foreach (var p in InventoryQuery.PocketsOf(m.Pouch))
                        pouchOf[p] = m.Pouch;
            foreach (var (owner, pocket) in worn.Pockets())
            {
                var line = InventoryLines.LineOf(WornSet.WearableOf(owner));
                if (line == InventoryLine.Backpack) continue;
                if (reachable != null && !reachable(pocket)) continue;
                var pouchTags = pouchOf.TryGetValue(pocket, out var pouch) && pouch.Definition != null ? pouch.Definition.Tags : null;
                list.Add(new StowCandidate(pocket, Classify(pocket.Spec, pouchTags, line)));
            }
            return list;
        }

        private static bool Only(TagFilter filter, string tag)
        {
            if (filter == null || filter.Any.Count == 0) return false;
            foreach (var t in filter.Any) if (!TagPath.IsUnder(t, tag)) return false;
            return true;
        }

        private static bool AnyUnder(TagFilter filter, string parent)
        {
            if (filter == null) return false;
            foreach (var t in filter.Any) if (TagPath.IsUnder(t, parent)) return true;
            return false;
        }
    }
}
