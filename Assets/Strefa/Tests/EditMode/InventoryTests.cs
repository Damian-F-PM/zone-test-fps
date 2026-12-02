using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class InventoryTests
    {
        private ItemCatalog _c;
        private readonly List<Object> _extra = new List<Object>();

        private MagazineDefinition Mag => _c.Get<MagazineDefinition>("mag_stanag30");
        private ItemDefinition Water => _c.Get<ItemDefinition>("water_bottle");
        private ItemDefinition Grenade => _c.Get<ItemDefinition>("grenade_frag");
        private ItemDefinition Rounds => _c.Get<ItemDefinition>("ammo_556_loose");

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
            foreach (var a in _extra) Object.DestroyImmediate(a);
            _extra.Clear();
        }

        private T Extra<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _extra.Add(o);
            return o;
        }

        // --- Tagi ---

        [Test]
        public void TagPath_IsHierarchical()
        {
            Assert.IsTrue(TagPath.IsUnder("Magazine.Rifle.STANAG", "Magazine.Rifle"));
            Assert.IsTrue(TagPath.IsUnder("Magazine.Rifle.STANAG", "Magazine"));
            Assert.IsTrue(TagPath.IsUnder("Magazine.Rifle", "Magazine.Rifle"));
            Assert.IsFalse(TagPath.IsUnder("Magazine.RifleX", "Magazine.Rifle"), "Prefiks bez kropki to inny tag");
            Assert.IsFalse(TagPath.IsUnder("Magazine", "Magazine.Rifle"), "Rodzic nie leży pod dzieckiem");
            Assert.IsTrue(TagPath.IsValid("A.B.C"));
            Assert.IsFalse(TagPath.IsValid("A..B"));
            Assert.IsFalse(TagPath.IsValid(".A"));
            Assert.IsFalse(TagPath.IsValid("A B"));
        }

        [Test]
        public void TagFilter_AnyAndNone()
        {
            var tags = new TagSet("Magazine.Rifle.STANAG", "Metal");
            Assert.IsTrue(new TagFilter().Matches(tags), "Pusty filtr przyjmuje wszystko");
            Assert.IsTrue(TagFilter.Of("Magazine.Rifle").Matches(tags));
            Assert.IsFalse(TagFilter.Of("Liquid").Matches(tags));
            Assert.IsFalse(TagFilter.Of("Magazine").Except("Metal").Matches(tags));
        }

        [Test]
        public void TagRegistry_KnowsParentsAndCatalogUsesOnlyKnownTags()
        {
            Assert.IsTrue(_c.Tags.IsKnown("Magazine.Rifle"), "Rodzic tagu z listy jest znany");
            Assert.IsFalse(_c.Tags.IsKnown("Magazine.Pistol"));
            foreach (var def in _c.Items)
                CollectionAssert.IsEmpty(_c.Tags.FindUnknown(def), def.Id);
        }

        // --- Podwójna ładownica: STANAG × 2 albo jedna rzecz 2x1 ---

        private Pocket DoublePouch() => new Pocket(ItemCatalogBuilder.DoubleMagPocket("p", "Podwójna"));

        [Test]
        public void DoublePouch_HoldsTwoMagazinesButNotThree()
        {
            var p = DoublePouch();
            Assert.IsTrue(p.TryAdd(Mag.CreateItem()));
            Assert.IsTrue(p.TryAdd(Mag.CreateItem()));
            Assert.IsFalse(p.TryAdd(Mag.CreateItem()));
            Assert.AreEqual(2, p.ItemCount);
            Assert.AreEqual(1, p.Slots.Count, "Oba magazynki w jednym miejscu siatki");
        }

        [Test]
        public void DoublePouch_HoldsOnlyOneBottle()
        {
            var p = DoublePouch();
            Assert.IsTrue(p.TryAdd(Water.CreateItem()));
            Assert.IsFalse(p.TryAdd(Water.CreateItem()));
        }

        [Test]
        public void DoublePouch_DoesNotMixBottleAndMagazine()
        {
            var a = DoublePouch();
            Assert.IsTrue(a.TryAdd(Water.CreateItem()));
            Assert.IsFalse(a.TryAdd(Mag.CreateItem()));

            var b = DoublePouch();
            Assert.IsTrue(b.TryAdd(Mag.CreateItem()));
            Assert.IsFalse(b.CanAdd(Water.CreateItem()));
            Assert.IsFalse(b.TryAdd(Water.CreateItem()));
        }

        [Test]
        public void SinglePouch_HoldsOneMagazine()
        {
            var p = new Pocket(_c.Get<PouchDefinition>("pouch_mag_single").Pocket);
            Assert.IsTrue(p.TryAdd(Mag.CreateItem()));
            Assert.IsFalse(p.TryAdd(Mag.CreateItem()), "Pojedyncza ładownica nie ma reguły upakowania");
        }

        [Test]
        public void PackedMagazines_KeepSeparateState()
        {
            var p = DoublePouch();
            var full = Mag.CreateMagazine(30);
            var partial = Mag.CreateMagazine(17);
            p.TryAdd(full);
            p.TryAdd(partial);
            var rounds = p.Items.Select(i => i.GetState<MagazineState>().Rounds).OrderBy(r => r).ToArray();
            CollectionAssert.AreEqual(new[] { 17, 30 }, rounds);
            Assert.AreNotEqual(full.Id, partial.Id);
            Assert.AreEqual(Ammo(full), ItemCatalogBuilder.Ammo556);
        }

        private static string Ammo(ItemInstance mag) => mag.GetState<MagazineState>().AmmoTag;

        [Test]
        public void Remove_FreesPackedPlace()
        {
            var p = DoublePouch();
            var a = Mag.CreateItem();
            var b = Mag.CreateItem();
            p.TryAdd(a); p.TryAdd(b);
            Assert.IsTrue(p.Remove(a));
            Assert.AreEqual(1, p.Slots.Count);
            Assert.IsTrue(p.Remove(b));
            Assert.IsTrue(p.IsEmpty);
            Assert.IsTrue(p.TryAdd(Water.CreateItem()), "Pusta ładownica znów mieści butelkę");
        }

        // --- Siatka i obrót ---

        [Test]
        public void Cargo4x4_FitsEightTwoByOne()
        {
            var p = new Pocket(new PocketSpec("cargo", "Cargo", 4, 4));
            for (int i = 0; i < 8; i++) Assert.IsTrue(p.TryAdd(Water.CreateItem()), $"butelka {i + 1}");
            Assert.IsFalse(p.TryAdd(Water.CreateItem()));
            Assert.IsFalse(p.TryAdd(Grenade.CreateItem()));
            Assert.AreEqual(0, p.FreeCells);
        }

        [Test]
        public void Rotation_UsedOnlyWhenAllowed()
        {
            var vertical = new PocketSpec("v", "Pionowa", 1, 2);
            Assert.IsTrue(new Pocket(vertical).TryAdd(Water.CreateItem()), "2x1 obrócone do 1x2");
            vertical.AllowRotation = false;
            var p = new Pocket(vertical);
            Assert.IsFalse(p.Accepts(Water.CreateItem()));
            Assert.IsFalse(p.TryAdd(Water.CreateItem()));
        }

        [Test]
        public void TryAddAt_RespectsOccupiedCells()
        {
            var p = new Pocket(new PocketSpec("c", "C", 2, 2));
            Assert.IsTrue(p.TryAddAt(Water.CreateItem(), new Vector2Int(0, 1), false));
            Assert.IsFalse(p.TryAddAt(Grenade.CreateItem(), new Vector2Int(1, 1), false));
            Assert.IsTrue(p.TryAddAt(Grenade.CreateItem(), new Vector2Int(1, 0), false));
            Assert.IsFalse(p.TryAddAt(Water.CreateItem(), new Vector2Int(1, 0), true), "Obrócona butelka weszłaby na granat");
        }

        [Test]
        public void Filter_RejectsWrongItems()
        {
            var p = new Pocket(new PocketSpec("m", "Tylko magazynki", 2, 1).WithAccepts(TagFilter.Of("Magazine")));
            Assert.IsFalse(p.TryAdd(Water.CreateItem()));
            Assert.IsTrue(p.TryAdd(Mag.CreateItem()));
        }

        // --- Stosy ---

        [Test]
        public void Stack_MergesUpToMaxAndReportsLeftover()
        {
            var p = new Pocket(new PocketSpec("s", "Mała", 1, 1));
            Assert.IsTrue(p.TryAdd(Rounds.CreateItem(40)));
            var more = Rounds.CreateItem(40);
            Assert.IsFalse(p.TryAdd(more), "Drugi stos nie mieści się w całości");
            Assert.AreEqual(20, more.Count, "Reszta zostaje poza kieszenią");
            Assert.AreEqual(60, p.Items.Single().Count);
        }

        [Test]
        public void Stack_FullyMergedItemIsNotPlacedSeparately()
        {
            var p = new Pocket(new PocketSpec("s", "Średnia", 2, 1));
            p.TryAdd(Rounds.CreateItem(10));
            Assert.IsTrue(p.TryAdd(Rounds.CreateItem(15)));
            Assert.AreEqual(1, p.ItemCount);
            Assert.AreEqual(25, p.Items.Single().Count);
        }

        [Test]
        public void ItemsWithState_NeverMerge()
        {
            var a = Mag.CreateItem();
            var b = Mag.CreateItem();
            Assert.IsFalse(a.CanMergeWith(b));
            Assert.AreEqual(1, Mag.MaxStack);
        }

        // --- Komponenty i stany ---

        [Test]
        public void Components_CreateStatePerInstance()
        {
            var a = Mag.CreateItem();
            var b = Mag.CreateItem();
            Assert.IsNotNull(a.GetState<DurabilityState>());
            a.GetState<DurabilityState>().Value = 0.3f;
            Assert.AreEqual(1f, b.GetState<DurabilityState>().Value, "Stan jest osobny dla egzemplarza");
            Assert.IsNotNull(Mag.FindComponent<DurabilityComponent>());
            Assert.IsNull(Water.FindComponent<DurabilityComponent>());
        }

        [Test]
        public void NewComponent_WorksOnAnyDefinitionWithoutNewItemClass()
        {
            var def = Extra<SimpleItemDefinition>();
            def.Components.Add(new DurabilityComponent { Initial = 0.5f });
            Assert.AreEqual(0.5f, def.CreateItem().GetState<DurabilityState>().Value);
        }

        // --- Właściwości ---

        [Test]
        public void PropertyTotals_UseAggregation()
        {
            var max = Extra<PropertyDefinition>();
            max.Aggregation = PropertyAggregation.Max;
            var totals = new PropertyTotals();
            totals.Add(Mag.Properties);
            totals.Add(Water.Properties);
            totals.Add(Rounds.Properties, 10);
            totals.Add(max, 2f); totals.Add(max, 5f); totals.Add(max, 3f);
            Assert.AreEqual(0.45f + 0.55f + 0.12f, totals.Get(_c.Mass), 1e-4f);
            Assert.AreEqual(5f, totals.Get(max));
        }

        [Test]
        public void Overalls_HaveDifferentPropertiesPerZoneAndLayer()
        {
            var o = _c.Get<ClothingDefinition>("overalls");
            var legs = o.Coverage.Single(z => z.Zone == BodyZone.LeftThigh);
            var belly = o.Coverage.Single(z => z.Zone == BodyZone.Abdomen);
            Assert.AreEqual(WearLayer.Clothing, legs.Layer);
            Assert.AreEqual(WearLayer.Outer, belly.Layer);
            Assert.AreEqual(2f, legs.Properties.Get(_c.Insulation));
            Assert.AreEqual(1f, belly.Properties.Get(_c.Insulation));
        }

        // --- Kategorie z kieszeniami ---

        [Test]
        public void Clothing_InstanceHasIntegratedPockets()
        {
            var pants = _c.Get<ClothingDefinition>("pants_cargo").CreateItem();
            Assert.AreEqual(4, InventoryQuery.PocketsOf(pants).Count());
            Assert.IsNotNull(InventoryQuery.TryStore(pants, Water.CreateItem()));
        }

        [Test]
        public void ChestRig_FixedPocketsHoldSixMagazines()
        {
            var rig = _c.Get<GearDefinition>("chest_rig").CreateItem();
            for (int i = 0; i < 6; i++) Assert.IsNotNull(InventoryQuery.TryStore(rig, Mag.CreateItem()), $"magazynek {i + 1}");
            Assert.IsNull(InventoryQuery.TryStore(rig, Mag.CreateItem()), "Kieszonki 1x1 nie zmieszczą magazynka");
            Assert.IsNotNull(InventoryQuery.TryStore(rig, Grenade.CreateItem()));
        }

        [Test]
        public void PlateCarrier_MountedPouchesAddPockets()
        {
            var carrier = _c.Get<GearDefinition>("plate_carrier").CreateItem();
            Assert.AreEqual(0, InventoryQuery.PocketsOf(carrier).Count(p => !p.Spec.IsAttachPoint), "Bez ładownic brak kieszeni");

            var pouch = _c.Get<PouchDefinition>("pouch_mag_double").CreateItem();
            Assert.IsTrue(InventoryQuery.TryMount(carrier, "front@0,0", pouch));
            Assert.IsFalse(InventoryQuery.TryMount(carrier, "front@1,0", _c.Get<PouchDefinition>("pouch_small").CreateItem()), "Miejsce zajęte (ładownica 2×1)");
            Assert.IsFalse(InventoryQuery.TryMount(carrier, "missing", _c.Get<PouchDefinition>("pouch_small").CreateItem()));
            Assert.IsFalse(InventoryQuery.TryMount(carrier, "front@3,0", Mag.CreateItem()), "Magazynek to nie ładownica");

            Assert.AreEqual(1, InventoryQuery.PocketsOf(carrier).Count(p => !p.Spec.IsAttachPoint));
            Assert.IsNotNull(InventoryQuery.TryStore(carrier, Mag.CreateItem()));
            Assert.IsNotNull(InventoryQuery.TryStore(carrier, Mag.CreateItem()));
            Assert.IsNull(InventoryQuery.TryStore(carrier, Mag.CreateItem()));

            var removed = InventoryQuery.Unmount(carrier, "front@0,0");
            Assert.AreSame(pouch, removed);
            Assert.AreEqual(2, InventoryQuery.PocketsOf(removed).Single().ItemCount, "Ładownica zabiera zawartość");
            Assert.AreEqual(0, InventoryQuery.PocketsOf(carrier).Count(p => !p.Spec.IsAttachPoint));
        }

        [Test]
        public void MountSlot_RejectsTooWidePouch()
        {
            var carrier = _c.Get<GearDefinition>("plate_carrier").CreateItem();
            var wide = Extra<PouchDefinition>();
            wide.MountWidth = 7;
            Assert.IsFalse(InventoryQuery.CanMount(carrier, "front@0,0", wide.CreateItem(), out string reason));
            StringAssert.Contains("poza panelem", reason);
        }

        [Test]
        public void Backpack_CompartmentsRequireRemoval()
        {
            var pack = _c.Get<BackpackDefinition>("backpack_small").CreateItem();
            var pockets = InventoryQuery.PocketsOf(pack).Where(p => !p.Spec.IsAttachPoint).ToList();
            Assert.AreEqual(2, pockets.Count);
            Assert.IsTrue(pockets.All(p => p.Spec.Access == PocketAccess.RequiresRemoval && p.Spec.Grid == new Vector2Int(4, 4)));
        }

        [Test]
        public void Pouch_CanBeStoredInBackpackLikeAnyItem()
        {
            var pack = _c.Get<BackpackDefinition>("backpack_small").CreateItem();
            var pouch = _c.Get<PouchDefinition>("pouch_mag_double").CreateItem();
            InventoryQuery.PocketsOf(pouch).Single().TryAdd(Mag.CreateItem());
            Assert.IsNotNull(InventoryQuery.TryStore(pack, pouch));
        }
    }
}
