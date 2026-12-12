using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class HandRulesTests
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
        public void ŁomWytrychyLina_NaDwieRęce()
        {
            Assert.IsTrue(HandRules.NeedsBothHands(Make("crowbar_short")));
            Assert.IsTrue(HandRules.NeedsBothHands(Make("lockpick_set")));
            Assert.IsTrue(HandRules.NeedsBothHands(Make("rope_15")));
            Assert.IsTrue(HandRules.NeedsBothHands(Make("rope_30")));
        }

        [Test]
        public void KluczSiekierkaButelkaBandaż_WJednejRęce()
        {
            Assert.IsFalse(HandRules.NeedsBothHands(Make("key_shed")));
            Assert.IsFalse(HandRules.NeedsBothHands(Make("hatchet")));
            Assert.IsFalse(HandRules.NeedsBothHands(Make("water_bottle")));
            Assert.IsFalse(HandRules.NeedsBothHands(Make("bandage")));
            Assert.IsFalse(HandRules.NeedsBothHands((ItemInstance)null));
            // Klucz i siekierka zostają narzędziami (szybki dostęp Y), choć są jednoręczne.
            Assert.IsTrue(ToolRules.IsTool(Make("key_shed")));
        }

        [Test]
        public void ZamianaPrzedmiotu_WracaGdyJestGdzie_InaczejOdmowa()
        {
            var held = Make("bandage");
            Assert.AreEqual(HeldSwap.Take, HeldSwapRules.Decide(null, null));
            Assert.AreEqual(HeldSwap.ReturnThenTake, HeldSwapRules.Decide(held, Cargo("a")));
            Assert.AreEqual(HeldSwap.Refuse, HeldSwapRules.Decide(held, null));
        }

        [Test]
        public void ZamianaPrzedmiotu_CelPowrotuToKieszeńPochodzenia()
        {
            var held = Make("bandage");
            var origin = Cargo("origin");
            var other = Cargo("other");
            var target = HandReturn.Target(origin, new[] { other, origin }, held);
            Assert.AreSame(origin, target);
            Assert.AreEqual(HeldSwap.ReturnThenTake, HeldSwapRules.Decide(held, target));
        }

        [Test]
        public void CyfraZPrzedmiotemWDłoni_PustaKieszeńChowa_PełnaOtwieraPierścień()
        {
            var held = Make("bandage");
            var empty = Cargo("empty");
            var full = Cargo("full");
            Assert.IsTrue(full.TryAdd(Make("gauze")));
            Assert.IsTrue(HeldSwapRules.StoreDirectly(held, empty));
            Assert.IsFalse(HeldSwapRules.StoreDirectly(held, full));
            Assert.IsFalse(HeldSwapRules.StoreDirectly(null, empty));
        }
    }
}
