using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    public class RadialMenuTests
    {
        private static RadialMenu Menu(int count, params int[] disabled)
        {
            var entries = new RadialEntry[count];
            for (int i = 0; i < count; i++) entries[i] = System.Array.IndexOf(disabled, i) >= 0 ? RadialEntry.Empty() : new RadialEntry($"p{i}", RadialIcon.Other);
            return new RadialMenu(entries) { DeadZone = 20f, MaxLength = 80f };
        }

        [Test]
        public void Angles_FirstAtTop_Clockwise()
        {
            Assert.AreEqual(0f, RadialMenu.AngleOf(0, 4), 1e-4f);
            Assert.AreEqual(90f, RadialMenu.AngleOf(1, 4), 1e-4f);
            var right = RadialMenu.DirectionOf(1, 4);
            Assert.AreEqual(1f, right.x, 1e-4f, "Pozycja 1 z 4 po prawej (zgodnie z ruchem wskazówek)");
            Assert.AreEqual(0f, right.y, 1e-4f);
            Assert.AreEqual(1f, RadialMenu.DirectionOf(0, 7).y, 1e-4f, "Pozycja 0 na górze");
        }

        [Test]
        public void Selection_FollowsPointerDirection()
        {
            var m = Menu(4);
            m.Move(new Vector2(0f, 50f));
            Assert.AreEqual(0, m.Highlighted, "W górę: pozycja 0");
            m.Reset(); m.Move(new Vector2(50f, 0f));
            Assert.AreEqual(1, m.Highlighted, "W prawo: pozycja 1");
            m.Reset(); m.Move(new Vector2(0f, -50f));
            Assert.AreEqual(2, m.Highlighted);
            m.Reset(); m.Move(new Vector2(-50f, 0f));
            Assert.AreEqual(3, m.Highlighted);
        }

        [Test]
        public void DeadZone_NothingHighlighted()
        {
            var m = Menu(4);
            m.Move(new Vector2(5f, 5f));
            Assert.AreEqual(-1, m.Highlighted);
            Assert.AreEqual(-1, m.Confirm());
        }

        [Test]
        public void Pointer_ClampedSoSelectionChangesQuickly()
        {
            var m = Menu(4);
            m.Move(new Vector2(0f, 1000f));
            Assert.AreEqual(80f, m.Pointer.magnitude, 1e-3f);
            m.Move(new Vector2(200f, -80f)); // krótki ruch w prawo po długim w górę
            Assert.AreEqual(1, m.Highlighted);
        }

        [Test]
        public void EmptySlots_HighlightedButNotConfirmable()
        {
            var m = Menu(4, 2);
            m.Move(new Vector2(0f, -50f));
            Assert.AreEqual(2, m.Highlighted);
            Assert.IsFalse(m.CanConfirm);
            Assert.AreEqual(-1, m.Confirm());
            m.Reset(); m.Move(new Vector2(0f, 50f));
            Assert.AreEqual(0, m.Confirm());
        }

        [Test]
        public void SingleEntry_AnyDirectionOutsideDeadZone()
        {
            var m = Menu(1);
            m.Move(new Vector2(-30f, -30f));
            Assert.AreEqual(0, m.Highlighted);
            Assert.AreEqual(0, m.Confirm());
        }

        [Test]
        public void ManyEntries_21_SectorsSelectNeighbours()
        {
            var m = Menu(21);
            for (int i = 0; i < 21; i++)
            {
                m.Reset();
                m.Move(RadialMenu.DirectionOf(i, 21) * 60f);
                Assert.AreEqual(i, m.Highlighted, $"pozycja {i}");
            }
        }

        [Test]
        public void Icons_ByCategory()
        {
            var c = ItemCatalogBuilder.Build();
            try
            {
                Assert.AreEqual(RadialIcon.Magazine, RadialIcons.For(c.Get<ItemDefinition>("mag_stanag30")));
                Assert.AreEqual(RadialIcon.Grenade, RadialIcons.For(c.Get<ItemDefinition>("grenade_frag")));
                Assert.AreEqual(RadialIcon.Medical, RadialIcons.For(c.Get<ItemDefinition>("bandage")));
                Assert.AreEqual(RadialIcon.Document, RadialIcons.For(c.Get<ItemDefinition>("passport")));
                Assert.AreEqual(RadialIcon.Tool, RadialIcons.For(c.Get<ItemDefinition>("crowbar_short")));
                Assert.AreEqual(RadialIcon.Survival, RadialIcons.For(c.Get<ItemDefinition>("lighter")));
                Assert.AreEqual(RadialIcon.Clothing, RadialIcons.For(c.Get<ItemDefinition>("pants_cargo")));
                Assert.AreEqual(RadialIcon.Gear, RadialIcons.For(c.Get<ItemDefinition>("plate_carrier")));
                Assert.AreEqual(RadialIcon.Backpack, RadialIcons.For(c.Get<ItemDefinition>("backpack_small")));
            }
            finally { foreach (var a in c.AllAssets()) Object.DestroyImmediate(a); }
        }
    }
}
