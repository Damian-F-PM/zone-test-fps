using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class HandsBackpackTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var w in WorldItem.All.ToList()) w.Release();
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        [Test]
        public void TacticalPlan_NewInHandBeforeOldComesOut_OldStoredLast()
        {
            var phases = ReloadPlan.BuildTactical(chambered: true).Select(s => s.Phase).ToList();
            Assert.Less(phases.IndexOf(ReloadPhase.TakeFromPouch), phases.IndexOf(ReloadPhase.PullOldHoldingNew), "Najpierw nowy z ładownicy");
            Assert.Less(phases.IndexOf(ReloadPhase.PullOldHoldingNew), phases.IndexOf(ReloadPhase.Insert), "Z nowym w dłoni wypięcie starego");
            Assert.Less(phases.IndexOf(ReloadPhase.Insert), phases.IndexOf(ReloadPhase.StoreOld), "Stary do ładownicy po wpięciu nowego");
            Assert.AreEqual(ReloadPhase.Reshoulder, phases.Last());
            Assert.IsFalse(phases.Contains(ReloadPhase.BoltRelease), "Komora pełna: bez zwalniania zamka");
            Assert.IsFalse(phases.Contains(ReloadPhase.SwapInPouch));
        }

        [Test]
        public void TacticalPlan_EmptyChamber_BoltReleaseAfterInsert()
        {
            var phases = ReloadPlan.BuildTactical(chambered: false).Select(s => s.Phase).ToList();
            int bolt = phases.IndexOf(ReloadPhase.BoltRelease);
            Assert.Greater(bolt, phases.IndexOf(ReloadPhase.Insert));
            Assert.Less(bolt, phases.IndexOf(ReloadPhase.StoreOld));
        }

        [Test]
        public void TacticalPlan_HandEndsAtPouchBeforeStoring()
        {
            var steps = ReloadPlan.BuildTactical(true);
            var store = steps.Single(s => s.Phase == ReloadPhase.StoreOld);
            Assert.AreEqual(ReloadPoint.Pouch, store.From);
            Assert.AreEqual(1f, steps.Last().LeftHand, "Na końcu lewa dłoń wraca na łoże");
        }

        [TestCase(0f, 1f, Hand.Left, TestName = "Zegar_12_lewa")]
        [TestCase(0.10f, 0.20f, Hand.Left, TestName = "Zegar_przod_plyty_po_prawej_lewa")]
        [TestCase(0.21f, 0.2f, Hand.Right, TestName = "Zegar_1_30_prawa")]
        [TestCase(0.19f, 0.06f, Hand.Right, TestName = "Zegar_bok_prawy_prawa")]
        [TestCase(0.17f, -0.10f, Hand.Right, TestName = "Zegar_prawy_tyl_prawa")]
        [TestCase(-0.19f, 0.06f, Hand.Left, TestName = "Zegar_bok_lewy_lewa")]
        [TestCase(-0.10f, -0.20f, Hand.Left, TestName = "Zegar_lewy_tyl_lewa")]
        public void SideFor_ClockFromAbove(float x, float z, Hand expected)
        {
            Assert.AreEqual(expected, HandPoses.SideFor(new Vector3(x, 1.2f, z)));
        }

        [Test]
        public void RightHandPose_MirrorsLeft()
        {
            var l = HandPoses.PalmToBody * Vector3.forward;
            var r = HandPoses.PalmToBodyRight * Vector3.forward;
            Assert.AreEqual(-l.x, r.x, 1e-4f);
            Assert.AreEqual(l.y, r.y, 1e-4f);
        }

        [Test]
        public void Backpack_LoadoutIsHeavy_WithoutCanLight()
        {
            var go = new GameObject("eq");
            try
            {
                var equipment = go.AddComponent<Equipment>();
                equipment.Configure(null, null, null, _c.Mass);
                var pack = _c.Loadout.CreateItems().Single(i => i.Definition.Id == "backpack_small");
                float mass = equipment.MassOf(pack);
                Assert.AreEqual(1.3f + 2 * 0.55f + 2 * 0.45f + 7f + 60 * 0.012f + 1.0f + 2.0f
                    + 0.12f + 0.05f + 0.03f + 0.04f + 0.1f + 0.06f + 0.02f + 0.02f, mass, 1e-3f);
                // 2 wody, 2 magazynki, skrzynka, naboje luzem, liny 15 m i 30 m; apteczka (bandaż, leki, gaza, odkażacz) i saszetka (zapalniczka, zapałki) z zawartością
                Assert.IsTrue(BackpackHandling.IsHeavy(mass, 8f), "Ze skrzynką: na ziemię");

                var pocket = InventoryQuery.PocketsOf(pack).First(p => p.Items.Any(i => i.Definition.Id == "ammo_can"));
                pocket.Remove(pocket.Items.First(i => i.Definition.Id == "ammo_can"));
                Assert.IsFalse(BackpackHandling.IsHeavy(equipment.MassOf(pack), 8f), "Bez skrzynki: w rękach");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void WorldItem_HeldThenFree()
        {
            var parent = new GameObject("player").transform;
            try
            {
                var pack = _c.Get<BackpackDefinition>("backpack_small").CreateItem();
                var world = WorldItem.Spawn(pack, Vector3.forward, Quaternion.identity, null);
                world.SetHeld(parent);
                Assert.IsTrue(world.IsHeld);
                Assert.IsTrue(world.GetComponent<Rigidbody>().isKinematic);
                Assert.IsFalse(world.GetComponent<Collider>().enabled);
                world.SetFree();
                Assert.IsFalse(world.IsHeld);
                Assert.IsFalse(world.GetComponent<Rigidbody>().isKinematic);
                Assert.IsTrue(world.GetComponent<Collider>().enabled);
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [Test]
        public void Bezier_EndsAtPointsAndBendsTowardMid()
        {
            Vector3 a = new Vector3(0f, 1f, -0.3f), mid = new Vector3(-0.4f, 1f, 0f), b = new Vector3(0f, 1f, 0.4f);
            Assert.AreEqual(a, BackpackHandling.Bezier(a, mid, b, 0f));
            Assert.AreEqual(b, BackpackHandling.Bezier(a, mid, b, 1f));
            Assert.Less(BackpackHandling.Bezier(a, mid, b, 0.5f).x, -0.1f, "Plecak idzie lewym bokiem");
        }
    }
}
