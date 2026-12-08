using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class StowPriorityTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        /// <summary>Spodnie bojówki + plate carrier: podwójna ładownica M4, mała, admin, granat, IFAK.</summary>
        private (WornSet worn, ItemInstance carrier) Kit()
        {
            var worn = new WornSet();
            var carrier = New("plate_carrier");
            Assert.IsTrue(InventoryQuery.TryMount(carrier, "front@0,0", New("pouch_mag_double")));
            Assert.IsTrue(InventoryQuery.TryMount(carrier, "front@2,0", New("pouch_small")));
            Assert.IsTrue(InventoryQuery.TryMount(carrier, "front@3,0", New("pouch_admin")));
            Assert.IsTrue(InventoryQuery.TryMount(carrier, "front@5,0", New("pouch_grenade")));
            Assert.IsTrue(InventoryQuery.TryMount(carrier, "front@0,1", New("pouch_ifak")));
            Assert.IsTrue(worn.TryWear(carrier));
            Assert.IsTrue(worn.TryWear(New("pants_cargo")));
            return (worn, carrier);
        }

        private static StowSlotKind KindOf(List<StowCandidate> candidates, Pocket pocket) =>
            candidates.First(c => c.Pocket == pocket).Kind;

        [Test]
        public void Candidates_ClassifyPouchesAndClothing()
        {
            var (worn, _) = Kit();
            var kinds = StowPriority.Candidates(worn).Select(c => c.Kind).ToList();
            CollectionAssert.Contains(kinds, StowSlotKind.RifleMagazinePouch);
            CollectionAssert.Contains(kinds, StowSlotKind.GeneralPouch);
            CollectionAssert.Contains(kinds, StowSlotKind.AdminPouch);
            CollectionAssert.Contains(kinds, StowSlotKind.GrenadePouch);
            CollectionAssert.Contains(kinds, StowSlotKind.MedicalPouch);
            CollectionAssert.Contains(kinds, StowSlotKind.ClothingPocket);
        }

        [Test]
        public void Candidates_ChestRigFixedPockets_AreRifleMagazinePouches()
        {
            var worn = new WornSet();
            Assert.IsTrue(worn.TryWear(New("chest_rig")));
            var candidates = StowPriority.Candidates(worn);
            Assert.AreEqual(3, candidates.Count(c => c.Kind == StowSlotKind.RifleMagazinePouch));
            Assert.AreEqual(2, candidates.Count(c => c.Kind == StowSlotKind.GeneralPouch), "Kieszonki 1x1 rigu");
        }

        [Test]
        public void Magazine_GoesToRiflePouch_ThenClothing()
        {
            var (worn, _) = Kit();
            var candidates = StowPriority.Candidates(worn);
            for (int seed = 0; seed < 20; seed++)
            {
                var target = StowPriority.Pick(candidates, New("mag_stanag30"), new System.Random(seed));
                Assert.AreEqual(StowSlotKind.RifleMagazinePouch, KindOf(candidates, target));
            }
            var pouch = candidates.First(c => c.Kind == StowSlotKind.RifleMagazinePouch).Pocket;
            Assert.IsTrue(pouch.TryAdd(New("mag_stanag30")));
            Assert.IsTrue(pouch.TryAdd(New("mag_stanag30")));
            var next = StowPriority.Pick(candidates, New("mag_stanag30"), new System.Random(1));
            Assert.AreEqual(StowSlotKind.ClothingPocket, KindOf(candidates, next), "Pełna ładownica, mała 1x1 za mała: kieszeń ubrania");
            Assert.AreNotEqual(InventoryLines.IfakPocketId, next.Spec.Id, "Kieszeń IFAK przyjmuje tylko leki");
        }

        [Test]
        public void SameTier_PicksRandomPocket()
        {
            var worn = new WornSet();
            Assert.IsTrue(worn.TryWear(New("chest_rig")));
            var candidates = StowPriority.Candidates(worn);
            var picked = new HashSet<Pocket>();
            for (int seed = 0; seed < 60; seed++) picked.Add(StowPriority.Pick(candidates, New("mag_stanag30"), new System.Random(seed)));
            Assert.AreEqual(3, picked.Count, "Wszystkie trzy ładownice rigu bywają wybierane");
        }

        [Test]
        public void DedicatedPouches_ForGrenadeMedicalAndAdminItems()
        {
            var (worn, _) = Kit();
            var candidates = StowPriority.Candidates(worn);
            var rng = new System.Random(3);
            Assert.AreEqual(StowSlotKind.GrenadePouch, KindOf(candidates, StowPriority.Pick(candidates, New("grenade_frag"), rng)));
            Assert.AreEqual(StowSlotKind.MedicalPouch, KindOf(candidates, StowPriority.Pick(candidates, New("bandage"), rng)));
            Assert.AreEqual(StowSlotKind.AdminPouch, KindOf(candidates, StowPriority.Pick(candidates, New("lockpick_set"), rng)));
            Assert.AreEqual(StowSlotKind.AdminPouch, KindOf(candidates, StowPriority.Pick(candidates, New("documents"), rng)));
        }

        [Test]
        public void NothingFits_ReturnsNull_AnyPocketAsLastResort()
        {
            var crowbar = New("crowbar_short");
            var tiny = new Pocket(new PocketSpec("tiny", "tiny", 1, 1));
            Assert.IsNull(StowPriority.Pick(new List<StowCandidate> { new StowCandidate(tiny, StowSlotKind.ClothingPocket) }, crowbar, new System.Random(0)));
            var mag = new Pocket(new PocketSpec("mag", "mag", 2, 1));
            Assert.AreSame(mag, StowPriority.Pick(new List<StowCandidate> { new StowCandidate(mag, StowSlotKind.RifleMagazinePouch) }, crowbar, new System.Random(0)),
                "Łom nie ma ładownicy karabinowej na liście, ale gdy nic innego nie ma, idzie tam, gdzie się mieści");
            Assert.IsNull(StowPriority.Pick(new List<StowCandidate>(), null, new System.Random(0)));
        }

        [Test]
        public void OrderFor_Table()
        {
            Assert.AreEqual(StowSlotKind.RifleMagazinePouch, StowPriority.OrderFor(_c.Get<ItemDefinition>("mag_stanag30"))[0]);
            Assert.AreEqual(StowSlotKind.AttachPoint, StowPriority.OrderFor(_c.Get<ItemDefinition>("crowbar_short"))[0]);
            Assert.AreEqual(StowSlotKind.GeneralPouch, StowPriority.OrderFor(_c.Get<ItemDefinition>("ammo_556_loose"))[0]);
            Assert.AreEqual(StowSlotKind.ClothingPocket, StowPriority.OrderFor(_c.Get<ItemDefinition>("food_can"))[0]);
        }

        [Test]
        public void Classify_AttachPointAndPistolPouch()
        {
            var carabiner = PocketSpec.Carabiner("c", "c", BodyZone.Chest, Vector3.zero, Vector3.forward);
            Assert.AreEqual(StowSlotKind.AttachPoint, StowPriority.Classify(carabiner, null, InventoryLine.Combat));
            Assert.AreEqual(StowSlotKind.PistolMagazinePouch,
                StowPriority.Classify(new PocketSpec("p", "p", 1, 1), new TagSet("Pouch.Magazine.Pistol"), InventoryLine.Combat));
            Assert.AreEqual(StowSlotKind.ClothingPocket, StowPriority.Classify(new PocketSpec("p", "p", 1, 1), null, InventoryLine.Clothing));
        }
    }
}
