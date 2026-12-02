using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class PocketUiTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();
        private static Pocket P(string id) => new Pocket(new PocketSpec(id, id, 2, 1));

        [Test]
        public void Hotkeys_LabelsAreOneToNineThenZero()
        {
            Assert.AreEqual("1", PocketHotkeyMap.Label(0));
            Assert.AreEqual("9", PocketHotkeyMap.Label(8));
            Assert.AreEqual("0", PocketHotkeyMap.Label(9));
        }

        [Test]
        public void Hotkeys_RowsTopToBottomThenLeftToRight()
        {
            Pocket a = P("a"), b = P("b"), c = P("c"), d = P("d");
            var map = new PocketHotkeyMap();
            map.Refresh(new List<(Pocket, Vector3)>
            {
                (d, new Vector3(0.1f, 1.0f, 0f)), (b, new Vector3(0.1f, 1.3f, 0f)),
                (c, new Vector3(-0.2f, 1.0f, 0f)), (a, new Vector3(-0.1f, 1.31f, 0f)),
            });
            Assert.AreSame(a, map[0]);
            Assert.AreSame(b, map[1]);
            Assert.AreSame(c, map[2]);
            Assert.AreSame(d, map[3]);
        }

        [Test]
        public void Hotkeys_StayStableWhenPocketsComeAndGo()
        {
            Pocket a = P("a"), b = P("b"), c = P("c"), top = P("top");
            var map = new PocketHotkeyMap();
            map.Refresh(new List<(Pocket, Vector3)> { (a, new Vector3(-0.1f, 1f, 0f)), (b, new Vector3(0f, 1f, 0f)), (c, new Vector3(0.1f, 1f, 0f)) });
            // b znika (np. zdjęta ładownica), nowa kieszeń wyżej dostaje wolny numer, a i c zostają przy swoich.
            map.Refresh(new List<(Pocket, Vector3)> { (a, new Vector3(-0.1f, 1f, 0f)), (c, new Vector3(0.1f, 1f, 0f)), (top, new Vector3(0f, 1.5f, 0f)) });
            Assert.AreEqual(0, map.IndexOf(a));
            Assert.AreEqual(1, map.IndexOf(top));
            Assert.AreEqual(2, map.IndexOf(c));
            Assert.AreEqual(-1, map.IndexOf(b));
        }

        [Test]
        public void Hotkeys_AtMostTen()
        {
            var list = Enumerable.Range(0, 12).Select(i => (P($"p{i}"), new Vector3(i * 0.1f, 1f, 0f))).ToList();
            var map = new PocketHotkeyMap();
            map.Refresh(list);
            Assert.AreEqual(9, map.IndexOf(list[9].Item1));
            Assert.AreEqual(-1, map.IndexOf(list[10].Item1));
        }

        [Test]
        public void Summary_DescribesContents()
        {
            var p = new Pocket(ItemCatalogBuilder.DoubleMagPocket("p", "p"));
            Assert.AreEqual("pusta", PocketHotkeyMap.Summary(p));
            p.TryAdd(New("mag_stanag30"));
            Assert.AreEqual("STANAG 30/30", PocketHotkeyMap.Summary(p));
            p.TryAdd(New("mag_stanag30"));
            Assert.AreEqual("2× STANAG 30/30, 30/30", PocketHotkeyMap.Summary(p));

            var cargo = new Pocket(new PocketSpec("c", "c", 4, 4));
            cargo.TryAdd(_c.Get<ItemDefinition>("ammo_556_loose").CreateItem(40));
            Assert.AreEqual("5,56 ×40", PocketHotkeyMap.Summary(cargo));
            cargo.TryAdd(New("grenade_frag"));
            Assert.AreEqual("2 przedm.", PocketHotkeyMap.Summary(cargo));
        }

        [Test]
        public void DefaultAction_FromFirstActionComponentOrTakeToHand()
        {
            Assert.AreEqual("Pij", ItemActions.DefaultFor(New("water_bottle")).Label);
            Assert.AreEqual(ActionMotion.ConsumeAtMouth, ItemActions.DefaultFor(New("water_bottle")).Motion);
            Assert.AreEqual(ActionMotion.ConsumeInHand, ItemActions.DefaultFor(New("bandage")).Motion);
            Assert.AreSame(TakeToHandAction.Instance, ItemActions.DefaultFor(New("grenade_frag")));
            Assert.AreSame(TakeToHandAction.Instance, ItemActions.DefaultFor(New("mag_stanag30")));
        }

        [Test]
        public void Consume_RemovesSingleItemOrOneFromStack()
        {
            var pocket = new Pocket(new PocketSpec("c", "c", 4, 4));
            var water = New("water_bottle");
            pocket.TryAdd(water);
            StringAssert.Contains("Pij", ItemActions.DefaultFor(water).Apply(water, pocket));
            Assert.IsFalse(pocket.Contains(water));

            var pills = ScriptableObject.CreateInstance<SimpleItemDefinition>();
            try
            {
                pills.MaxStack = 10;
                var consume = new ConsumeAction { Verb = "Połknij" };
                var stack = pills.CreateItem(3);
                pocket.TryAdd(stack);
                consume.Apply(stack, pocket);
                Assert.AreEqual(2, stack.Count);
                Assert.IsTrue(pocket.Contains(stack));
            }
            finally { Object.DestroyImmediate(pills); }
        }

        [Test]
        public void Pockets_UnderOuterLayerAreCovered()
        {
            var worn = new WornSet();
            var shirt = New("shirt");
            worn.TryWear(shirt);
            worn.TryWear(New("pants_cargo"));
            Assert.AreEqual(5, worn.Pockets().Count());
            worn.TryWear(New("plate_carrier"));
            Assert.IsTrue(worn.IsCovered(shirt, BodyZone.Chest));
            Assert.IsFalse(worn.Pockets().Any(p => p.owner == shirt), "Kieszeń koszuli pod plate carrierem");
            Assert.AreEqual(6, worn.Pockets().Count(), "Spodnie dalej pod ręką (+ karabińczyk i troki kamizelki)");
            Assert.AreEqual(7, worn.Pockets(false, true).Count());
        }

        [Test]
        public void Player_HotkeysForLoadoutPouches()
        {
            var player = PlayerBuilder.Build(null);
            try
            {
                var equipment = player.GetComponent<Equipment>();
                var interaction = player.GetComponent<PocketInteraction>();
                Assert.IsNotNull(interaction);
                equipment.Configure(player.GetComponent<Animator>(), null, null, _c.Mass);
                foreach (var item in _c.Loadout.CreateItems()) Assert.IsTrue(equipment.TryWear(item));
                interaction.RefreshHotkeys();

                var carrier = equipment.Items.Single(i => i.Definition.Id == "plate_carrier");
                var front = new[] { "front@4,0", "front@2,0", "front@0,0" } // od lewej do prawej noszącego
                    .Select(id => InventoryQuery.PocketsOf(carrier.GetState<MountState>().InSlot(id)).Single()).ToArray();
                var combat = interaction.HotkeysOf(InventoryLine.Combat); // ładownice: linia 2
                int k1 = combat.IndexOf(front[0]), k2 = combat.IndexOf(front[1]), k3 = combat.IndexOf(front[2]);
                Assert.That(new[] { front[0], front[1], front[2] }.Select(p => interaction.HotkeysOf(InventoryLine.Clothing).IndexOf(p)), Has.All.EqualTo(-1), "Ładownice nie są w linii 1");
                Assert.That(new[] { k1, k2, k3 }, Has.All.GreaterThanOrEqualTo(0), "Ładownice z przodu mają numery");
                Assert.Less(k1, k2, "Od lewej do prawej");
                Assert.Less(k2, k3);

                var shirt = equipment.Items.Single(i => i.Definition.Id == "shirt");
                var shirtPocket = InventoryQuery.PocketsOf(shirt).Single();
                Assert.AreEqual(-1, interaction.Hotkeys.IndexOf(shirtPocket), "Zakryta kieszeń nie dostaje numeru");
                var pack = equipment.Items.Single(i => i.Definition.Id == "backpack_small");
                foreach (var p in InventoryQuery.PocketsOf(pack))
                    Assert.AreEqual(-1, interaction.Hotkeys.IndexOf(p), "Plecak wymaga zdjęcia");
            }
            finally { Object.DestroyImmediate(player); }
        }
    }
}
