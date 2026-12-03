using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Karabińczyki i troki: dane punktów, dopasowanie, przypinanie, kolejność chowania, hałas, odpadanie, stół MOLLE.</summary>
    public class AttachmentTests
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
        private static Pocket Point(ItemInstance owner, MountKind kind) => Attachments.PointsOf(owner).First(p => p.Spec.Mount == kind);

        [Test]
        public void Points_FromData()
        {
            var carrier = New("plate_carrier");
            var points = Attachments.PointsOf(carrier).ToList();
            Assert.AreEqual(2, points.Count, "Plate carrier: karabińczyk i troki");
            Assert.IsTrue(points.All(p => p.Spec.Access == PocketAccess.Always && p.Spec.MaxSlots == 1));
            Assert.AreEqual(1, Attachments.PointsOf(New("chest_rig")).Count());
            var pack = Attachments.PointsOf(New("backpack_small")).ToList();
            Assert.AreEqual(3, pack.Count, "karabińczyk, troki, kieszeń na butelkę");
            Assert.IsTrue(pack.All(p => p.Spec.Access == PocketAccess.RequiresRemoval), "Na plecaku: linia 3, po zdjęciu");
            Assert.IsTrue(Attachments.HasPoints(_c.Get<WearableDefinition>("backpack_alice_large")));
            Assert.IsFalse(Attachments.HasPoints(_c.Get<WearableDefinition>("pants_cargo")));
            Assert.Less(Point(carrier, MountKind.Strap).Spec.AttachDropChance, Point(carrier, MountKind.Carabiner).Spec.AttachDropChance,
                "Troki pewniejsze niż karabińczyk");
        }

        [Test]
        public void Fit_ByTagAndSize_OneItemPerPoint()
        {
            var carrier = New("plate_carrier");
            var carabiner = Point(carrier, MountKind.Carabiner);
            var strap = Point(carrier, MountKind.Strap);
            Assert.IsTrue(Attachments.CanAttach(carabiner, New("gloves_work"), out _));
            Assert.IsTrue(Attachments.CanAttach(carabiner, New("water_bottle"), out _));
            Assert.IsTrue(Attachments.CanAttach(carabiner, New("rope_15"), out _));
            Assert.IsFalse(Attachments.CanAttach(carabiner, New("crowbar_short"), out string reason), "Łom nie na karabińczyk");
            StringAssert.Contains("karabińczyk", reason);
            Assert.IsFalse(Attachments.CanAttach(carabiner, New("rope_30"), out _), "Długa lina tylko w troki");
            Assert.IsTrue(Attachments.CanAttach(strap, New("crowbar_short"), out _));
            Assert.IsTrue(Attachments.CanAttach(strap, New("rope_30"), out _));
            Assert.IsFalse(Attachments.CanAttach(strap, New("lockpick_set"), out _));

            Assert.IsTrue(carabiner.TryAdd(New("gloves_work")));
            Assert.IsFalse(Attachments.CanAttach(carabiner, New("gloves_work"), out reason), "Jeden przedmiot na punkt");
            StringAssert.Contains("zajęte", reason);
            Assert.IsFalse(carabiner.TryAdd(New("water_bottle")));
        }

        [Test]
        public void AttachAndDetach_AndWornAccess()
        {
            var carrier = New("plate_carrier");
            var pack = New("backpack_small");
            Assert.IsTrue(_eq.TryWear(carrier));
            Assert.IsTrue(_eq.TryWear(pack));
            var gloves = New("gloves_work");
            var point = Attachments.TryAttach(new[] { carrier }, gloves);
            Assert.AreEqual(MountKind.Carabiner, point.Spec.Mount);
            Assert.IsTrue(point.Contains(gloves));

            var worn = _eq.Worn.Pockets().Select(x => x.pocket).ToList();
            Assert.Contains(point, worn, "Karabińczyk kamizelki dostępny bez zdejmowania (linia 2)");
            Assert.AreEqual(InventoryLine.Combat, InventoryLines.LineOf(WornSet.WearableOf(carrier)));
            var packPoint = Point(pack, MountKind.Carabiner);
            Assert.IsFalse(worn.Contains(packPoint), "Karabińczyk plecaka dopiero po zdjęciu (linia 3)");
            Assert.IsTrue(_eq.Worn.Pockets(includeRemovalRequired: true).Any(x => x.pocket == packPoint));

            Assert.IsTrue(point.Remove(gloves), "Odpięcie");
            Assert.IsTrue(point.IsEmpty);
        }

        [Test]
        public void Store_PocketsFirst_ThenAttachPoints()
        {
            var carrier = New("plate_carrier");
            Assert.IsTrue(_eq.TryWear(carrier));
            var pants = New("pants_cargo");
            Assert.IsTrue(_eq.TryWear(pants));
            Assert.IsNull(InventoryQuery.TryStore(carrier, New("rope_30")), "Zwykłe chowanie nie zajmuje troków");

            var rope = New("rope_30");
            var pocket = Armory.StoreOnBody(_eq, rope);
            Assert.IsNotNull(pocket, "Długa lina nie mieści się w kieszeniach: idzie w troki");
            Assert.AreEqual(MountKind.Strap, pocket.Spec.Mount);

            var gloves = New("gloves_work");
            var where = Armory.StoreOnBody(_eq, gloves);
            Assert.IsFalse(where.Spec.IsAttachPoint, "Rękawice mieszczą się w kieszeni: najpierw kieszeń");

            // Kieszenie pełne → wolny karabińczyk.
            int guard = 0;
            ItemInstance last;
            Pocket p;
            do { last = New("gloves_work"); p = Armory.StoreOnBody(_eq, last); guard++; }
            while (p != null && !p.Spec.IsAttachPoint && guard < 50);
            Assert.IsNotNull(p);
            Assert.AreEqual(MountKind.Carabiner, p.Spec.Mount, "Po zapełnieniu kieszeni rękawice na karabińczyk");
            Assert.IsNull(Armory.StoreOnBody(_eq, New("gloves_work")), "Wszystko zajęte: do ręki (null)");
        }

        [Test]
        public void Noise_FromOccupiedPoints()
        {
            var carrier = New("plate_carrier");
            var worn = new[] { carrier };
            Assert.AreEqual(1f, Attachments.NoiseScale(worn), 1e-5f, "Puste punkty nie hałasują");
            Point(carrier, MountKind.Carabiner).TryAdd(New("gloves_work"));
            Assert.AreEqual(1f + Attachments.CarabinerNoise, Attachments.NoiseScale(worn), 1e-5f);
            Point(carrier, MountKind.Strap).TryAdd(New("crowbar_short"));
            Assert.AreEqual(1f + Attachments.CarabinerNoise + Attachments.StrapNoise, Attachments.NoiseScale(worn), 1e-5f);
        }

        private List<AttachDrop> ShakeFresh(int seed, AttachShock shock, out ItemInstance carrier)
        {
            carrier = New("plate_carrier");
            Point(carrier, MountKind.Carabiner).TryAdd(New("gloves_work"));
            Point(carrier, MountKind.Strap).TryAdd(New("crowbar_short"));
            return Attachments.Shake(new[] { carrier }, shock, new System.Random(seed));
        }

        [Test]
        public void Drop_DeterministicWithSeed_AndRemovesFromPoint()
        {
            for (int seed = 1; seed < 40; seed++)
            {
                var a = ShakeFresh(seed, AttachShock.Fall, out var c1).Select(d => d.Item.Definition.Id).ToList();
                var b = ShakeFresh(seed, AttachShock.Fall, out _).Select(d => d.Item.Definition.Id).ToList();
                CollectionAssert.AreEqual(a, b, $"Ziarno {seed}: ten sam wynik");
                foreach (var d in ShakeFresh(seed, AttachShock.Fall, out var c3))
                    Assert.IsFalse(d.Point.Contains(d.Item), "Odpadnięty przedmiot wyjęty z punktu");
            }
        }

        [Test]
        public void Drop_OnlyOnDamagingFall_StrapSaferThanCarabiner()
        {
            int carabinerFall = 0, strapFall = 0;
            for (int seed = 1; seed <= 2000; seed++)
                foreach (var d in ShakeFresh(seed, AttachShock.Fall, out _))
                    if (d.Point.Spec.Mount == MountKind.Carabiner) carabinerFall++; else strapFall++;
            Assert.Greater(carabinerFall, strapFall * 2, "Karabińczyk odpada wyraźnie częściej niż troki");
            Assert.AreEqual(Attachments.CarabinerDropChance, carabinerFall / 2000f, 0.05f);
            // Jedyne zdarzenie zrywające rzeczy to upadek z obrażeniami (zjazd na linie i lądowania nic nie robią).
            CollectionAssert.AreEqual(new[] { AttachShock.Fall }, (AttachShock[])System.Enum.GetValues(typeof(AttachShock)));
            Assert.AreEqual(0f, Attachments.DropChance(null, AttachShock.Fall));
            Assert.IsEmpty(Attachments.Shake(new[] { New("plate_carrier") }, AttachShock.Fall, new System.Random(1)), "Puste punkty: nic");
        }

        [Test]
        public void Noise_SmallAndCapped()
        {
            var pack = _c.Get<BackpackDefinition>("backpack_zipperfox40").CreateItem();
            var carrier = New("plate_carrier");
            Point(carrier, MountKind.Carabiner).TryAdd(New("gloves_work"));
            Point(carrier, MountKind.Strap).TryAdd(New("crowbar_short"));
            foreach (var p in Attachments.PointsOf(pack).Where(p => p.Spec.Mount == MountKind.Carabiner)) p.TryAdd(New("mug"));
            float scale = Attachments.NoiseScale(new[] { carrier, pack });
            Assert.Greater(scale, 1f);
            Assert.LessOrEqual(scale, Attachments.MaxNoiseScale + 1e-5f, "wkład do hałasu kroków drobny, z górną granicą");
        }

        [Test]
        public void Editor_DragItemToPoint_RejectsAndRemoves()
        {
            var carrier = New("plate_carrier");
            var items = new List<ItemDefinition> { _c.Get<ItemDefinition>("gloves_work"), _c.Get<ItemDefinition>("crowbar_short"), _c.Get<PouchDefinition>("pouch_small") };
            var e = new MolleEditor(carrier, new[] { _c.Get<PouchDefinition>("pouch_small") }, items);
            Assert.AreEqual(2, e.Items.Count, "Ładownice nie trafiają do palety przedmiotów");
            Assert.AreEqual(2, e.Points.Count);
            int carabiner = e.Points.ToList().FindIndex(p => p.Spec.Mount == MountKind.Carabiner);
            int strap = e.Points.ToList().FindIndex(p => p.Spec.Mount == MountKind.Strap);

            Assert.IsTrue(e.BeginItemFromPalette(1)); // łom
            Assert.IsFalse(e.CanDropOnPoint(carabiner, out _));
            Assert.AreEqual(MolleDrop.Rejected, e.DropItem(carabiner));
            Assert.IsTrue(e.BeginItemFromPalette(1));
            Assert.IsTrue(e.CanDropOnPoint(strap, out _));
            Assert.AreEqual(MolleDrop.Placed, e.DropItem(strap));
            Assert.AreEqual("crowbar_short", MolleEditor.ItemIn(e.Points[strap]).Definition.Id);

            Assert.IsTrue(e.BeginItemFromPalette(0)); // rękawice
            Assert.AreEqual(MolleDrop.Placed, e.DropItem(carabiner));
            Assert.IsFalse(e.BeginFromPoint(-1));
            Assert.IsTrue(e.BeginFromPoint(carabiner));
            Assert.AreEqual(MolleDrop.Removed, e.DropItem(-1), "Poza punkt: odpięcie");
            Assert.IsTrue(e.Points[carabiner].IsEmpty);
            Assert.AreEqual(1, e.RemovedItems.Count);

            Assert.IsTrue(e.RemoveFromPoint(strap), "PPM odpina");
            Assert.IsFalse(e.RemoveFromPoint(strap));
            Assert.IsTrue(e.BeginItemFromPalette(0));
            Assert.AreEqual(MolleDrop.Cancelled, e.DropItem(-1), "Z palety poza punkt: nic");
        }

        [Test]
        public void Layout_PointsAndItemTiles()
        {
            var grids = Molle.GridsOf(New("plate_carrier"));
            var l = MolleBenchLayout.Compute(new Vector2(1920, 1080), grids, 7, 2, 2, 4);
            Assert.AreEqual(2, l.Points.Count);
            Assert.AreEqual(4, l.ItemTiles.Count);
            var hit = l.HitTest(l.Points[1].center);
            Assert.AreEqual(MolleHitKind.Point, hit.Kind);
            Assert.AreEqual(1, hit.Index);
            hit = l.HitTest(l.ItemTiles[3].center);
            Assert.AreEqual(MolleHitKind.ItemTile, hit.Kind);
            Assert.AreEqual(3, hit.Index);
            Assert.Greater(l.Points[0].y, l.Panels[0].Area.yMax, "Punkty pod panelami");
            Assert.Greater(l.SaveButton.y, l.Points[0].yMax, "Przyciski pod punktami");
            Assert.Greater(l.ItemTiles[0].y, l.Tiles[6].yMax, "Przedmioty pod ładownicami");
            foreach (var t in l.ItemTiles) Assert.LessOrEqual(t.yMax, l.Palette.yMax + 1f);
        }
    }
}
