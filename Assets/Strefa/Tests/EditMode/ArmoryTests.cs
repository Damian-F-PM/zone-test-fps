using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class ArmoryTests
    {
        private ItemCatalog _c;
        private GameObject _go;
        private Equipment _eq;

        [SetUp]
        public void SetUp()
        {
            _c = ItemCatalogBuilder.Build();
            _go = new GameObject("eq");
            _eq = _go.AddComponent<Equipment>();
            _eq.Configure(null, null, null, _c.Mass);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        [Test]
        public void Wear_ReplacesConflicting_AndReturnsIt()
        {
            var pants = New("pants_cargo");
            Assert.IsTrue(_eq.TryWear(pants));
            var removed = new List<ItemInstance>();
            Assert.IsTrue(Armory.Wear(_eq, New("overalls"), removed));
            Assert.AreSame(pants, removed.Single(), "Spodnie zdjęte i oddane (wracają do szafy)");
            Assert.IsTrue(_eq.Items.Any(i => i.Definition.Id == "overalls"));
            Assert.IsFalse(_eq.Items.Contains(pants));
        }

        [Test]
        public void Kit_PlateCarrierFromLoadout_HasPouchesAndMagazines()
        {
            var entry = _c.Loadout.Entries.First(e => e.Wearable.Id == "plate_carrier");
            var kit = Armory.CreateKit(new ArmoryKit { Name = "PC", Entry = entry });
            var items = InventoryQuery.CarriedItems(kit).ToList();
            Assert.AreEqual(5, items.Count(i => i.Definition.Id == "mag_stanag30"));
            Assert.IsTrue(items.Any(i => i.Definition.Id == "grenade_frag"));
        }

        [Test]
        public void TakeOffLine_RemovesOnlyThatLine()
        {
            Assert.IsTrue(_eq.TryWear(New("pants_cargo")));
            Assert.IsTrue(_eq.TryWear(New("plate_carrier")));
            Assert.IsTrue(_eq.TryWear(New("backpack_small")));
            var removed = new List<ItemInstance>();
            Assert.AreEqual(1, Armory.TakeOffLine(_eq, InventoryLine.Combat, removed));
            Assert.AreEqual("plate_carrier", removed.Single().Definition.Id);
            Assert.AreEqual(2, _eq.Items.Count);
        }

        [Test]
        public void StoreOnBody_ClothingFirst_ThenRig_ThenBackpack()
        {
            Assert.IsTrue(_eq.TryWear(New("backpack_small")));
            Assert.IsTrue(_eq.TryWear(New("chest_rig")));
            Assert.IsTrue(_eq.TryWear(New("pants_cargo")));
            var pants = _eq.Items.First(i => i.Definition.Id == "pants_cargo");
            var rig = _eq.Items.First(i => i.Definition.Id == "chest_rig");
            var pack = _eq.Items.First(i => i.Definition.Id == "backpack_small");

            var first = Armory.StoreOnBody(_eq, New("passport"));
            Assert.IsTrue(InventoryQuery.PocketsOf(pants).Contains(first), "Mały przedmiot: najpierw kieszeń ubrania");

            var mag = Armory.StoreOnBody(_eq, New("mag_stanag30"));
            Assert.IsNotNull(mag);
            Assert.IsTrue(InventoryQuery.PocketsOf(pants).Contains(mag) || InventoryQuery.PocketsOf(rig).Contains(mag));

            var can = Armory.StoreOnBody(_eq, New("ammo_can"));
            Assert.IsTrue(InventoryQuery.PocketsOf(pack).Contains(can), "Duży: dopiero plecak");
        }

        [Test]
        public void StoreOnBody_BodyAttachPointsBeforeBackpack_AndSaysBackpack()
        {
            var carrier = New("plate_carrier");
            Assert.IsTrue(_eq.TryWear(carrier));
            Assert.IsTrue(_eq.TryWear(New("backpack_small")));
            var p = Armory.StoreOnBody(_eq, New("gloves_work"), out var line);
            Assert.IsNotNull(p);
            Assert.AreNotEqual(InventoryLine.Backpack, line, "Na ciele jest wolny karabińczyk: plecak dopiero na końcu");
            Assert.IsTrue(p.Spec.IsAttachPoint);
            StringAssert.DoesNotContain("plecak", Armory.Describe(p, line));

            Pocket last; InventoryLine lastLine; int guard = 0;
            do { last = Armory.StoreOnBody(_eq, New("gloves_work"), out lastLine); guard++; }
            while (last != null && lastLine != InventoryLine.Backpack && guard < 50);
            Assert.IsNotNull(last, "Ciało pełne: plecak");
            Assert.AreEqual(InventoryLine.Backpack, lastLine);
            StringAssert.StartsWith("plecak: ", Armory.Describe(last, lastLine));
        }

        [Test]
        public void StoreOnBody_NothingFits_ReturnsNull()
        {
            Assert.IsTrue(_eq.TryWear(New("shirt")));
            Assert.IsNull(Armory.StoreOnBody(_eq, New("rope_30")));
        }

        [Test]
        public void Catalog_HasPlaceholderItems()
        {
            foreach (var id in new[] { "tourniquet", "gauze", "antiseptic", "passport", "map_local", "notes", "matches", "food_can", "knife_folding" })
                Assert.IsNotNull(_c.Get<ItemDefinition>(id), id);
        }
    }
}
