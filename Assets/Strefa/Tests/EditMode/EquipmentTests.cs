using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;
using UnityEngine.TestTools;

namespace Strefa.Tests
{
    public class EquipmentTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        [Test]
        public void Pants_And_Overalls_Conflict()
        {
            var worn = new WornSet();
            var pants = New("pants_cargo");
            Assert.IsTrue(worn.TryWear(pants));
            var overalls = New("overalls");
            Assert.IsFalse(worn.TryWear(overalls));
            CollectionAssert.AreEqual(new[] { pants }, worn.Conflicts(overalls));
        }

        [Test]
        public void Overalls_FitOverShirt_ButNotWithJacket()
        {
            var worn = new WornSet();
            Assert.IsTrue(worn.TryWear(New("shirt")));
            Assert.IsTrue(worn.TryWear(New("overalls")), "Góra ogrodniczek jest na warstwie wierzchniej, koszula pod spodem");
            Assert.IsFalse(worn.TryWear(New("jacket")), "Kurtka i góra ogrodniczek to ta sama warstwa na klatce i brzuchu");
        }

        [Test]
        public void Layers_Stack_ShirtJacketCarrierRigBackpack()
        {
            var worn = new WornSet();
            foreach (var id in new[] { "shirt", "jacket", "pants_cargo", "plate_carrier", "chest_rig", "backpack_small" })
                Assert.IsTrue(worn.TryWear(New(id)), id);
            Assert.IsFalse(worn.TryWear(New("shirt")), "Druga koszula koliduje z pierwszą");
            Assert.AreEqual("plate_carrier", worn.WornOn(BodyZone.Chest, WearLayer.Armor).Definition.Id);
        }

        [Test]
        public void ZoneTotals_SumAllLayers()
        {
            var worn = new WornSet();
            worn.TryWear(New("shirt"));
            worn.TryWear(New("jacket"));
            worn.TryWear(New("pants_cargo"));
            Assert.AreEqual(3f, worn.ZoneTotals(BodyZone.Chest).Get(_c.Insulation), 1e-4f);
            Assert.AreEqual(1f, worn.ZoneTotals(BodyZone.LeftThigh).Get(_c.Insulation), 1e-4f);
            Assert.IsFalse(worn.ZoneTotals(BodyZone.Head).Values.ContainsKey(_c.Insulation));
        }

        [Test]
        public void CarriedTotals_IncludeMountedPouchesAndContents()
        {
            var worn = new WornSet();
            var carrier = New("plate_carrier");
            InventoryQuery.TryMount(carrier, "front@0,0", New("pouch_mag_double"));
            InventoryQuery.TryStore(carrier, New("mag_stanag30"));
            InventoryQuery.TryStore(carrier, New("mag_stanag30"));
            worn.TryWear(carrier);
            var pants = New("pants_cargo");
            InventoryQuery.TryStore(pants, _c.Get<ItemDefinition>("ammo_556_loose").CreateItem(50));
            worn.TryWear(pants);
            float expected = 3.2f + 0.12f + 2 * 0.45f + 0.7f + 50 * 0.012f;
            Assert.AreEqual(expected, worn.CarriedTotals().Get(_c.Mass), 1e-4f);
        }

        [Test]
        public void Pockets_SkipBackpackUnlessAsked()
        {
            var worn = new WornSet();
            worn.TryWear(New("pants_cargo"));
            worn.TryWear(New("backpack_small"));
            Assert.AreEqual(4, worn.Pockets().Count());
            Assert.AreEqual(9, worn.Pockets(true).Count(), "4 spodnie + 2 komory + karabińczyk, troki i kieszeń na butelkę plecaka");
        }

        [Test]
        public void Loadout_CreatesWearableSetWithContents()
        {
            var items = _c.Loadout.CreateItems();
            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(4, items.Count);
            var worn = new WornSet();
            foreach (var i in items) Assert.IsTrue(worn.TryWear(i), i.Definition.Id);
            var carrier = items.Single(i => i.Definition.Id == "plate_carrier");
            int mags = InventoryQuery.CarriedItems(carrier).Count(i => i.Definition.Id == "mag_stanag30");
            Assert.AreEqual(5, mags, "2 podwójne + 1 pojedyncza ładownica");
            Assert.AreEqual(5, carrier.GetState<MountState>().All.Count);
        }

        [Test]
        public void Equipment_BuildsGreyboxOnBonesAndPocketAnchors()
        {
            var player = PlayerBuilder.Build(null);
            try
            {
                var equipment = player.GetComponent<Equipment>();
                Assert.IsNotNull(equipment);
                equipment.Configure(player.GetComponent<Animator>(), null, null, _c.Mass);

                var pants = New("pants_cargo");
                Assert.IsTrue(equipment.TryWear(pants));
                var pocket = InventoryQuery.PocketsOf(pants).First(p => p.Spec.Id == InventoryLines.IfakPocketId); // lewe udo
                var anchor = equipment.AnchorOf(pocket);
                Assert.IsNotNull(anchor);
                Assert.AreSame(MannequinBuilder.FindBone(player, HumanBodyBones.LeftUpperLeg), anchor.parent);
                Assert.Less(anchor.position.x, 0f, "Lewe udo po lewej stronie (-X)");

                Assert.IsFalse(equipment.TryWear(New("overalls")));
                Assert.IsTrue(equipment.TakeOff(pants));
                Assert.IsTrue(anchor == null, "Klocki zdjętego elementu znikają");
                Assert.IsNull(equipment.AnchorOf(pocket));
            }
            finally { Object.DestroyImmediate(player); }
        }
    }
}
