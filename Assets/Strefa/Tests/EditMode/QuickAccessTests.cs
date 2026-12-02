using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class QuickAccessTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance Make(string id) => _c.Get<ItemDefinition>(id).CreateItem();
        private static Pocket Cargo(string id) => new Pocket(new PocketSpec(id, id, 4, 4));

        [Test]
        public void Tools_AreTaggedTool_OthersNot()
        {
            Assert.IsTrue(ToolRules.IsTool(Make("crowbar_short")));
            Assert.IsTrue(ToolRules.IsTool(Make("lockpick_set")));
            Assert.IsTrue(ToolRules.IsTool(Make("rope_15")));
            Assert.IsFalse(ToolRules.IsTool(Make("water_bottle")));
            Assert.IsFalse(ToolRules.IsTool(Make("gloves_work")));
        }

        [Test]
        public void NothingRemembered_PicksFirstPocketWithTool()
        {
            var a = Cargo("a"); var b = Cargo("b");
            a.TryAdd(Make("water_bottle"));
            var crowbar = Make("crowbar_short");
            b.TryAdd(crowbar);
            var qa = new QuickAccess();
            Assert.AreEqual(1, qa.FindSource(new List<Pocket> { a, b }, out var item));
            Assert.AreSame(crowbar, item);
        }

        [Test]
        public void Remembered_WinsOverEarlierTool()
        {
            var a = Cargo("a"); var b = Cargo("b");
            a.TryAdd(Make("lockpick_set"));
            var crowbar = Make("crowbar_short");
            b.TryAdd(crowbar);
            var qa = new QuickAccess();
            qa.Remember(crowbar, b);
            Assert.AreEqual(1, qa.FindSource(new List<Pocket> { a, b }, out var item));
            Assert.AreSame(crowbar, item);
        }

        [Test]
        public void RememberIgnoresNonTools()
        {
            var qa = new QuickAccess();
            qa.Remember(Make("water_bottle"), Cargo("a"));
            Assert.IsNull(qa.Tool);
        }

        [Test]
        public void FindHome_PrefersOriginPocket_ThenFirstThatFits()
        {
            var a = Cargo("a"); var b = Cargo("b");
            var crowbar = Make("crowbar_short");
            var qa = new QuickAccess();
            qa.Remember(crowbar, b);
            var list = new List<Pocket> { a, b };
            Assert.AreEqual(1, qa.FindHome(list, crowbar));
            qa.Forget();
            Assert.AreEqual(0, qa.FindHome(list, crowbar));
        }

        [Test]
        public void NoToolAnywhere_ReturnsMinusOne()
        {
            var a = Cargo("a");
            a.TryAdd(Make("water_bottle"));
            Assert.AreEqual(-1, new QuickAccess().FindSource(new List<Pocket> { a }, out var item));
            Assert.IsNull(item);
        }
    }
}
