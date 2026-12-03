using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class MagazineBackpackTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var w in WorldItem.All.ToList()) w.Release();
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance Mag(int rounds) => _c.Get<MagazineDefinition>("mag_stanag30").CreateMagazine(rounds);
        private static int Rounds(ItemInstance mag) => mag.GetState<MagazineState>().Rounds;

        private Pocket DoublePouch(params int[] rounds)
        {
            var p = new Pocket(ItemCatalogBuilder.DoubleMagPocket("p", "p"));
            foreach (int r in rounds) Assert.IsTrue(p.TryAdd(Mag(r)));
            return p;
        }

        [Test]
        public void WeaponAmmo_ItemMagazine_FeedsFromItemState()
        {
            var item = Mag(5);
            var ammo = new WeaponAmmo(30, 0, false, false);
            ammo.InsertMagazine(new ItemMagazine(item));
            Assert.AreEqual(5, ammo.Magazine);

            ammo.ReleaseBolt();
            Assert.IsTrue(ammo.Chambered);
            Assert.AreEqual(4, Rounds(item), "Dosłanie zmniejsza naboje w przedmiocie");
            Assert.IsTrue(ammo.TryFire());
            Assert.AreEqual(3, Rounds(item));

            Assert.AreEqual(3, ammo.RemoveMagazine());
            Assert.IsNull(ammo.InsertedMagazine);
            Assert.AreEqual(3, Rounds(item), "Wyjęty magazynek pamięta swoje naboje");
            Assert.AreEqual("brak magazynka +1", ammo.ToString());
        }

        [Test]
        public void WeaponAmmo_EachMagazineKeepsItsOwnRounds()
        {
            var a = Mag(30); var b = Mag(10);
            var ammo = new WeaponAmmo(30, 0, true, false);
            ammo.InsertMagazine(new ItemMagazine(a));
            for (int i = 0; i < 4; i++) ammo.TryFire();
            ammo.RemoveMagazine();
            ammo.InsertMagazine(new ItemMagazine(b));
            ammo.TryFire();
            Assert.AreEqual(26, Rounds(a));
            Assert.AreEqual(9, Rounds(b));
        }

        [Test]
        public void ItemMagazine_ClampsRounds()
        {
            var m = new ItemMagazine(Mag(10));
            m.Rounds = 99;
            Assert.AreEqual(30, m.Rounds);
            m.Rounds = -3;
            Assert.AreEqual(0, m.Rounds);
        }

        [Test]
        public void PickFullest_ChoosesMostRoundsAboveCurrent()
        {
            var a = DoublePouch(12, 0);
            var b = DoublePouch(30, 17);
            var (pocket, item) = MagazineRules.PickFullest(new[] { a, b }, 30, 5);
            Assert.AreSame(b, pocket);
            Assert.AreEqual(30, Rounds(item));

            Assert.IsNull(MagazineRules.PickFullest(new[] { a, b }, 30, 30).item, "Nie ma pełniejszego niż pełny");
            Assert.IsNull(MagazineRules.PickFullest(new[] { DoublePouch(0, 0) }, 30, -1).item, "Puste magazynki się nie liczą");
            Assert.IsNull(MagazineRules.PickFullest(new[] { b }, 20, -1).item, "Inna pojemność = niezgodny");
        }

        [Test]
        public void PickFullest_IgnoresNonMagazines()
        {
            var cargo = new Pocket(new PocketSpec("c", "c", 4, 4));
            cargo.TryAdd(_c.Get<ItemDefinition>("water_bottle").CreateItem());
            Assert.IsNull(MagazineRules.PickFullest(new[] { cargo }, 30, -1).item);
        }

        [Test]
        public void Store_PrefersPouchOfNewMagazine_ThenAnyOther()
        {
            var preferred = DoublePouch(30);
            var other = DoublePouch();
            var partial = Mag(14);
            Assert.AreSame(preferred, MagazineRules.Store(partial, preferred, new[] { other, preferred }));

            var full = DoublePouch(30, 30);
            var another = Mag(3);
            Assert.AreSame(other, MagazineRules.Store(another, full, new[] { full, other }));
            Assert.IsNull(MagazineRules.Store(Mag(1), full, new[] { full }), "Brak miejsca: magazynek spadnie");
        }

        [Test]
        public void Count_SumsMagazinesAndRounds()
        {
            var (n, rounds) = MagazineRules.Count(new[] { DoublePouch(30, 12), DoublePouch(0) }, 30);
            Assert.AreEqual(3, n);
            Assert.AreEqual(42, rounds);
        }

        [Test]
        public void Backpack_CompartmentsOnlyAfterTakingOff()
        {
            var worn = new WornSet();
            var pack = _c.Get<BackpackDefinition>("backpack_small").CreateItem();
            Assert.IsTrue(worn.TryWear(pack));
            Assert.IsFalse(worn.Pockets().Any(p => p.owner == pack), "Założony plecak: komory niedostępne");

            Assert.IsTrue(worn.Remove(pack));
            var world = WorldItem.Spawn(pack, Vector3.zero, Quaternion.identity, null);
            Assert.IsTrue(world.IsContainer);
            Assert.AreEqual(5, world.Pockets.Count, "Na ziemi: obie komory, karabińczyk, troki i kieszeń na butelkę");
            foreach (var p in world.Pockets) Assert.IsNotNull(world.AnchorOf(p));
            Assert.AreSame(world, WorldItem.Find(pack));
            Assert.AreSame(world, WorldItem.Owning(world.Pockets[0]));
        }

        [Test]
        public void Backpack_ContentsSurviveTakeOffAndPutOn()
        {
            var pack = _c.Get<BackpackDefinition>("backpack_small").CreateItem();
            var mag = Mag(17);
            Assert.IsNotNull(InventoryQuery.TryStore(pack, mag));

            var world = WorldItem.Spawn(pack, Vector3.zero, Quaternion.identity, null);
            var water = _c.Get<ItemDefinition>("water_bottle").CreateItem();
            Assert.IsTrue(world.Pockets[1].TryAdd(water), "Na ziemi można dokładać do komór");

            Assert.AreSame(pack, world.Release());
            Assert.IsNull(WorldItem.Find(pack));
            var carried = InventoryQuery.CarriedItems(pack).ToList();
            Assert.Contains(mag, carried);
            Assert.Contains(water, carried);
            Assert.AreEqual(17, Rounds(mag));
        }

        [Test]
        public void LooseItem_LiesInGroundPocket()
        {
            var mag = Mag(0);
            var world = WorldItem.Spawn(mag, new Vector3(0f, 0f, 1f), Quaternion.identity, null);
            Assert.IsFalse(world.IsContainer);
            Assert.AreEqual(1, world.Pockets.Count);
            Assert.IsTrue(world.Pockets[0].Contains(mag));
            Assert.IsNotNull(world.GetComponent<Rigidbody>());
            Assert.IsNotNull(world.GetComponent<BoxCollider>());
            Assert.IsTrue(world.Pockets[0].Remove(mag), "Wzięcie do ręki opróżnia kieszeń na ziemi");
        }

        [Test]
        public void PickFocus_InReachAndClosestToView()
        {
            var eye = new Vector3(0f, 1.6f, 0f);
            var down = (new Vector3(0f, 0f, 0.6f) - eye).normalized;
            var points = new List<Vector3> { new Vector3(0.5f, 0f, 0.6f), new Vector3(0f, 0f, 0.6f), new Vector3(0f, 0f, 3f) };
            Assert.AreEqual(1, WorldItem.PickFocus(eye, down, Vector3.zero, points, 1.3f, 22f));
            Assert.AreEqual(-1, WorldItem.PickFocus(eye, Vector3.up, Vector3.zero, points, 1.3f, 22f), "Patrzysz w górę: nic");
            var far = (points[2] - eye).normalized;
            Assert.AreEqual(-1, WorldItem.PickFocus(eye, far, Vector3.zero, new List<Vector3> { points[2] }, 1.3f, 22f), "Poza zasięgiem ręki");
        }

        [Test]
        public void HandPose_OnGround_PalmDownAbovePoint()
        {
            var (pos, rot) = HandPoses.OnGround(Vector3.zero, Vector3.forward);
            Assert.Greater(pos.y, 0f);
            // W układzie przy ciele wnętrze dłoni patrzy w -forward kości; na ziemi ta oś to góra, więc dłoń patrzy w dół.
            var palmAxis = rot * Quaternion.Inverse(HandPoses.PalmToBody) * Vector3.forward;
            Assert.Greater(Vector3.Dot(palmAxis, Vector3.up), 0.99f);
        }
    }
}
