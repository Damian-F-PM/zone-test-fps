using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Mocowania zewnętrzne plecaków: każdy plecak ma własny zestaw punktów, biwak (termos, kubek, siekierka, karimata, śpiwór) pasuje tam, gdzie powinien.</summary>
    public class BackpackMountTests
    {
        private ItemCatalog _c;
        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();
        private BackpackDefinition Pack(string id) => _c.Get<BackpackDefinition>(id);
        private static Pocket Point(ItemInstance pack, string id) => Attachments.PointsOf(pack).First(p => p.Spec.Id == id);

        [Test]
        public void ModelBackpacks_HaveDistinctSetsOfSeveralPoints()
        {
            var sets = ItemCatalogBuilder.ModelBackpackIds.Select(id =>
            {
                var points = Pack(id).AttachPoints;
                Assert.GreaterOrEqual(points.Count, 4, id);
                Assert.IsTrue(points.All(p => p.IsAttachPoint && p.Access == PocketAccess.RequiresRemoval), id + ": dostęp po zdjęciu");
                Assert.AreEqual(points.Count, points.Select(p => p.Id).Distinct().Count(), id + ": id punktów");
                for (int i = 0; i < points.Count; i++)
                    for (int j = i + 1; j < points.Count; j++)
                        Assert.Greater(Vector3.Distance(points[i].LocalOffset, points[j].LocalOffset), 0.05f, $"{id}: {points[i].Id} i {points[j].Id} w jednym miejscu");
                return string.Join(",", points.Select(p => p.Id).OrderBy(x => x));
            }).ToList();
            Assert.AreEqual(sets.Count, sets.Distinct().Count(), "każdy plecak ma inny zestaw punktów");
            Assert.IsTrue(ItemCatalogBuilder.ModelBackpackIds.Any(id => Pack(id).AttachPoints.Any(p => p.AttachUpright)), "są kieszenie na butelkę");
        }

        [Test]
        public void BivouacItems_FitTheirPoints()
        {
            var pack = Pack("backpack_zipperfox40").CreateItem();
            string why;
            Assert.IsTrue(Attachments.CanAttach(Point(pack, "strap"), New("sleeping_bag"), out why), why);
            Assert.IsTrue(Attachments.CanAttach(Point(pack, "top_strap"), New("sleeping_pad"), out why), why);
            Assert.IsTrue(Attachments.CanAttach(Point(pack, "bottle_left"), New("thermos"), out why), why);
            Assert.IsTrue(Attachments.CanAttach(Point(pack, "bottle_right"), New("water_bottle"), out why), why);
            Assert.IsTrue(Attachments.CanAttach(Point(pack, "carabiner"), New("mug"), out why), why);

            Assert.IsFalse(Attachments.CanAttach(Point(pack, "carabiner"), New("sleeping_pad"), out why), "karimata nie na karabińczyk");
            Assert.IsFalse(Attachments.CanAttach(Point(pack, "bottle_left"), New("sleeping_bag"), out why), "śpiwór nie do kieszeni na butelkę");
            Assert.IsFalse(Attachments.CanAttach(Point(pack, "bottle_left"), New("mug"), out why), "kubek wisi na karabińczyku");

            var bw = Pack("backpack_bundeswehr").CreateItem();
            Assert.IsTrue(Attachments.CanAttach(Point(bw, "tool_strap"), New("hatchet"), out why), why);
            Assert.IsFalse(Attachments.CanAttach(Point(bw, "carabiner"), New("hatchet"), out why), "siekierka w trokach, nie na karabińczyku");
        }

        [Test]
        public void Entry_AttachesItemsToNamedPoints_AndStoresNotOnPoints()
        {
            var e = new LoadoutDefinition.Entry { Wearable = Pack("backpack_alice_large") };
            e.Contents.Add(_c.Get<ItemDefinition>("thermos"));
            foreach (var (point, item) in new[] { ("strap", "sleeping_pad"), ("lid_strap", "sleeping_bag"), ("carabiner", "mug"), ("carabiner_right", "gloves_work") })
                e.Attached.Add(new LoadoutDefinition.Attach { PointId = point, Item = _c.Get<ItemDefinition>(item) });
            var pack = LoadoutDefinition.CreateItem(e);
            Assert.AreEqual("sleeping_pad", Point(pack, "strap").Items.Single().Definition.Id);
            Assert.AreEqual("sleeping_bag", Point(pack, "lid_strap").Items.Single().Definition.Id);
            Assert.AreEqual("mug", Point(pack, "carabiner").Items.Single().Definition.Id);
            Assert.AreEqual("gloves_work", Point(pack, "carabiner_right").Items.Single().Definition.Id);
            var thermosAt = InventoryQuery.PocketsOf(pack).First(p => p.Items.Any(i => i.Definition.Id == "thermos"));
            Assert.IsFalse(thermosAt.Spec.IsAttachPoint, "zwykłe chowanie nie zajmuje punktów zewnętrznych");
        }

        [Test]
        public void FullyLoadedPack_RattlesMoreThanEmpty()
        {
            var empty = Pack("backpack_zipperfox40").CreateItem();
            var full = Pack("backpack_zipperfox40").CreateItem();
            foreach (var (point, item) in new[] { ("carabiner", "mug"), ("carabiner_right", "gloves_work"), ("bottle_left", "thermos"), ("strap", "sleeping_bag") })
                Assert.IsNotNull(Point(full, point).TryAdd(New(item)) ? Point(full, point) : null, item);
            Assert.AreEqual(1f, Attachments.NoiseScale(new[] { empty }), 1e-4f);
            Assert.Greater(Attachments.NoiseScale(new[] { full }), 1f);
        }
    }
}
