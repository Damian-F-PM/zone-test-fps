using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class InventoryLinesTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        [Test]
        public void LineOf_ClothingGearBackpack()
        {
            Assert.AreEqual(InventoryLine.Clothing, InventoryLines.LineOf(_c.Get<WearableDefinition>("pants_cargo")));
            Assert.AreEqual(InventoryLine.Clothing, InventoryLines.LineOf(_c.Get<WearableDefinition>("shirt")));
            Assert.AreEqual(InventoryLine.Combat, InventoryLines.LineOf(_c.Get<WearableDefinition>("plate_carrier")));
            Assert.AreEqual(InventoryLine.Combat, InventoryLines.LineOf(_c.Get<WearableDefinition>("chest_rig")));
            Assert.AreEqual(InventoryLine.Backpack, InventoryLines.LineOf(_c.Get<WearableDefinition>("backpack_small")));
        }

        [Test]
        public void Freelook_SelectsLine2_OtherwiseLine1()
        {
            Assert.AreEqual(InventoryLine.Combat, InventoryLines.LineFor(true));
            Assert.AreEqual(InventoryLine.Clothing, InventoryLines.LineFor(false));
        }

        [Test]
        public void Toggle_SwitchesBetweenLine1And2()
        {
            Assert.AreEqual(InventoryLine.Combat, InventoryLines.Toggle(InventoryLine.Clothing));
            Assert.AreEqual(InventoryLine.Clothing, InventoryLines.Toggle(InventoryLine.Combat));
        }

        [Test]
        public void ClothingPockets_AreSmall_ExceptIfak()
        {
            int ifak = 0;
            foreach (var item in _c.Items)
            {
                if (!(item is ClothingDefinition clothing)) continue;
                foreach (var spec in clothing.IntegratedPockets)
                {
                    Assert.IsTrue(InventoryLines.ClothingPocketAllowed(spec), $"{clothing.Id}: {spec.Id} {spec.Grid}");
                    if (spec.Id == InventoryLines.IfakPocketId) ifak++;
                }
            }
            Assert.Greater(ifak, 0, "Spodnie mają kieszeń IFAK");
        }

        [Test]
        public void Loadout_SurvivalAndDocumentsInClothing_CombatOnRig()
        {
            var lines = new Dictionary<string, InventoryLine>();
            foreach (var entry in _c.Loadout.Entries)
            {
                var line = InventoryLines.LineOf(entry.Wearable);
                foreach (var def in entry.Contents) if (!lines.ContainsKey(def.Id)) lines[def.Id] = line; // pierwsze wystąpienie (magazynki są też w plecaku)
            }
            Assert.AreEqual(InventoryLine.Clothing, lines["documents"]);
            Assert.AreEqual(InventoryLine.Clothing, lines["painkillers"]);
            Assert.AreEqual(InventoryLine.Clothing, lines["tourniquet"]);
            Assert.AreEqual(InventoryLine.Clothing, lines["crowbar_short"]);
            Assert.AreEqual(InventoryLine.Combat, lines["mag_stanag30"]);
            Assert.AreEqual(InventoryLine.Combat, lines["grenade_frag"]);
        }

        [Test]
        public void NumberCircle_FractionOfScreenHeight()
        {
            var screen = new Vector2(1280f, 720f);
            Assert.IsTrue(InventoryLines.InNumberCircle(new Vector2(640f, 360f + 200f), screen, 0.3f));
            Assert.IsFalse(InventoryLines.InNumberCircle(new Vector2(640f, 360f + 230f), screen, 0.3f));
        }

        [Test]
        public void Rebinding_DigitsFollowActiveLine()
        {
            var line1 = new PocketHotkeyMap();
            var line2 = new PocketHotkeyMap();
            var hip = new Pocket(new PocketSpec("hip", "Biodrowa", 2, 1));
            var mag = new Pocket(new PocketSpec("pouch", "Ładownica", 2, 1));
            line1.Refresh(new List<(Pocket, Vector3)> { (hip, Vector3.zero) });
            line2.Refresh(new List<(Pocket, Vector3)> { (mag, Vector3.zero) });
            var active = InventoryLine.Clothing;
            PocketHotkeyMap Map() => active == InventoryLine.Combat ? line2 : line1;
            Assert.AreSame(hip, Map()[0], "Linia 1: cyfra 1 = kieszeń ubrania");
            active = InventoryLines.LineFor(freelook: true);
            Assert.AreSame(mag, Map()[0], "Linia 2: cyfra 1 = ładownica");
        }
    }
}
