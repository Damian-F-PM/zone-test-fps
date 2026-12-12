using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class HandReturnTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance Make(string id) => _c.Get<ItemDefinition>(id).CreateItem();
        private static Pocket Cargo(string id, int w = 4, int h = 4) => new Pocket(new PocketSpec(id, id, w, h));

        [Test]
        public void ReturnsToOriginPocket_EvenWhenEarlierPocketHasRoom()
        {
            var a = Cargo("a"); var origin = Cargo("b");
            var bottle = Make("water_bottle");
            Assert.AreSame(origin, HandReturn.Target(origin, new List<Pocket> { a, origin }, bottle));
        }

        [Test]
        public void StoreHere_BlockedEntrySaysWhy()
        {
            var tiny = Cargo("tiny", 1, 1);
            var bottle = Make("water_bottle");
            Assume.That(tiny.CanAdd(bottle), Is.False);
            StringAssert.Contains("Schowaj tutaj: ", PocketInteraction.StoreHereBlocked(tiny, bottle));
            StringAssert.Contains("za duży", PocketInteraction.StoreHereBlocked(tiny, bottle));

            var full = Cargo("full", 4, 4);
            while (full.TryAdd(Make("water_bottle"))) { }
            var another = Make("water_bottle");
            Assume.That(full.Accepts(another), Is.True);
            StringAssert.Contains("brak miejsca", PocketInteraction.StoreHereBlocked(full, another));
        }

        [Test]
        public void OriginFull_FallsBackToFirstPocketWithRoom()
        {
            var origin = Cargo("tiny", 1, 1);
            var a = Cargo("a");
            var bottle = Make("water_bottle");
            Assume.That(origin.CanAdd(bottle), Is.False);
            Assert.AreSame(a, HandReturn.Target(origin, new List<Pocket> { null, origin, a }, bottle));
        }

        [Test]
        public void NoOrigin_UsesFallback_NoRoom_ReturnsNull()
        {
            var bottle = Make("water_bottle");
            var a = Cargo("a");
            Assert.AreSame(a, HandReturn.Target(null, new List<Pocket> { a }, bottle));
            Assert.IsNull(HandReturn.Target(null, new List<Pocket> { Cargo("tiny", 1, 1) }, bottle));
            Assert.IsNull(HandReturn.Target(a, new List<Pocket> { a }, null));
        }
    }
}
