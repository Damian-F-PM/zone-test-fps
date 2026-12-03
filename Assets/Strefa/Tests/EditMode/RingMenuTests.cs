using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Pierścień wyboru: wycinki proporcjonalne do miejsca, kolejność, krok obrotu, wybór po N krokach, kolejka wciśnięć.</summary>
    public class RingMenuTests
    {
        private static RingMenu Ring(float stepTime, float free, params float[] weights)
        {
            var entries = weights.Select((w, i) => new RadialEntry($"p{i}", RadialIcon.Other, true, w)).ToArray();
            return new RingMenu(entries, free) { StepTime = stepTime };
        }

        private static void Run(RingMenu m, float seconds, float dt = 0.02f)
        {
            for (float t = 0f; t < seconds; t += dt) m.Tick(dt);
        }

        [Test]
        public void Arcs_ProportionalToSpace_WithFreeGap()
        {
            var m = Ring(1f, 2f, 1f, 2f, 1f); // 1 + 2 + 1 kratki zajęte, 2 wolne = 6
            Assert.AreEqual(60f, m.Arcs[0].y, 1e-3f);
            Assert.AreEqual(120f, m.Arcs[1].y, 1e-3f);
            Assert.AreEqual(60f, m.Arcs[2].y, 1e-3f);
            float used = m.Arcs.Sum(a => a.y);
            Assert.AreEqual(240f, used, 1e-3f, "wolne miejsce = 120° pustego łuku");
            // Pierwsza pozycja wyśrodkowana na przodzie, kolejne zgodnie z ruchem wskazówek, łuki ciągiem.
            Assert.AreEqual(0f, m.CenterOf(0), 1e-3f);
            Assert.AreEqual(m.Arcs[0].x + m.Arcs[0].y, m.Arcs[1].x, 1e-3f);
            Assert.AreEqual(m.Arcs[1].x + m.Arcs[1].y, m.Arcs[2].x, 1e-3f);
            Assert.AreEqual(0, m.FrontIndex);
        }

        [Test]
        public void Layout_EqualWeights_EvenSplit()
        {
            var arcs = RingMenu.Layout(new[] { 1f, 1f, 1f, 1f }, 0f);
            Assert.IsTrue(arcs.All(a => Mathf.Abs(a.y - 90f) < 1e-3f));
            Assert.AreEqual(-45f, arcs[0].x, 1e-3f);
        }

        [Test]
        public void Step_TakesStepTime_ThenNextIsSelected()
        {
            var m = Ring(1f, 0f, 1f, 1f, 1f, 1f);
            Assert.IsTrue(m.Step(1));
            Assert.IsTrue(m.IsTurning);
            Run(m, 0.5f);
            Assert.IsTrue(m.IsTurning, "po pół sekundy wciąż się obraca");
            Assert.Greater(m.Rotation, 0f);
            Assert.Less(m.Rotation, 90f);
            Run(m, 0.55f);
            Assert.IsFalse(m.IsTurning);
            Assert.AreEqual(90f, m.Rotation, 1e-3f);
            Assert.AreEqual(1, m.Selected);
            Assert.AreEqual(1, m.FrontIndex);
        }

        [Test]
        public void StepAngle_FollowsArcSizes_AndWrapsOverFreeGap()
        {
            var m = Ring(0f, 2f, 1f, 2f, 1f);
            Assert.AreEqual(90f, m.StepAngle(0, 1), 1e-3f, "od środka 60° łuku do środka 120° łuku");
            Assert.AreEqual(90f, m.StepAngle(1, 1), 1e-3f);
            Assert.AreEqual(180f, m.StepAngle(2, 1), 1e-3f, "z ostatniej do pierwszej przez wolny łuk");
            Assert.AreEqual(-180f, m.StepAngle(0, -1), 1e-3f, "wstecz z pierwszej na ostatnią");
        }

        [Test]
        public void AfterNSteps_SelectionWraps()
        {
            var m = Ring(0f, 0f, 1f, 1f, 1f, 1f, 1f);
            for (int i = 0; i < 7; i++) m.Step(1);
            Assert.AreEqual(2, m.Selected);
            m.Step(-1); m.Step(-1); m.Step(-1);
            Assert.AreEqual(4, m.Selected);
            Assert.AreEqual(4, m.FrontIndex);
            Assert.AreEqual(m.CenterOf(4), Mathf.Repeat(m.Rotation, 360f), 1e-3f);
        }

        [Test]
        public void PressesDuringTurn_Queue_UpToLimit()
        {
            var m = Ring(1f, 0f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f);
            m.MaxQueued = 3;
            m.Step(1);
            for (int i = 0; i < 6; i++) m.Step(1);
            Assert.AreEqual(3, m.Queued, "kolejka ograniczona");
            Run(m, 2.5f);
            Assert.IsTrue(m.IsTurning, "kolejne kroki trwają, każdy swój czas");
            Run(m, 2f);
            Assert.IsFalse(m.IsTurning);
            Assert.AreEqual(4, m.Selected, "1 + 3 z kolejki");
            // Przeciwne wciśnięcie w trakcie obrotu kasuje krok z kolejki.
            m.Step(1); m.Step(1); m.Step(-1);
            Assert.AreEqual(0, m.Queued);
            Run(m, 1.1f);
            Assert.AreEqual(5, m.Selected);
        }

        [Test]
        public void TimeToReachLast_GrowsWithItemCount()
        {
            float TimeToLast(int n)
            {
                var m = Ring(1f, 0f, Enumerable.Repeat(1f, n).ToArray());
                float t = 0f;
                while (m.Selected != n - 1 && t < 60f)
                {
                    if (!m.IsTurning) m.Step(1);
                    m.Tick(0.02f); t += 0.02f;
                }
                while (m.IsTurning) { m.Tick(0.02f); t += 0.02f; }
                return t;
            }
            Assert.AreEqual(1f, TimeToLast(2), 0.05f);
            Assert.AreEqual(5f, TimeToLast(6), 0.15f);
        }

        [Test]
        public void ConfirmDuringTurn_WaitsForEnd()
        {
            var m = Ring(1f, 0f, 1f, 1f, 1f);
            Assert.AreEqual(0, m.Confirm(), "bez obrotu: od razu");
            m.Step(1);
            Assert.AreEqual(-1, m.Confirm());
            Assert.IsTrue(m.ConfirmQueued);
            int fired = -1;
            for (int i = 0; i < 100 && fired < 0; i++) fired = m.Tick(0.02f);
            Assert.AreEqual(1, fired);
            Assert.IsFalse(m.ConfirmQueued);
        }

        [Test]
        public void DisabledEntry_SelectableButNotConfirmable()
        {
            var m = new RingMenu(new[] { new RadialEntry("a", RadialIcon.Other), new RadialEntry("b", RadialIcon.Other, false) }) { StepTime = 0f };
            m.Step(1);
            Assert.AreEqual(1, m.Selected);
            Assert.IsFalse(m.CanConfirm);
            Assert.AreEqual(-1, m.Confirm());
        }

        [Test]
        public void SingleEntry_NoTurning()
        {
            var m = Ring(1f, 3f, 1f);
            Assert.IsFalse(m.Step(1));
            Assert.AreEqual(0, m.Confirm());
            Assert.AreEqual(90f, m.Arcs[0].y, 1e-3f);
        }

        [Test]
        public void Select_JumpsWithoutAnimation()
        {
            var m = Ring(1f, 0f, 1f, 1f, 1f, 1f);
            m.Select(2);
            Assert.IsFalse(m.IsTurning);
            Assert.AreEqual(2, m.FrontIndex);
        }

        [Test]
        public void CombinedPockets_LineOneAsOnePouch()
        {
            var c = ItemCatalogBuilder.Build();
            try
            {
                var a = new Pocket(new PocketSpec("a", "A", 2, 1));
                var b = new Pocket(new PocketSpec("b", "B", 2, 2));
                var empty = new Pocket(new PocketSpec("e", "E", 1, 1));
                var mag = c.Get<ItemDefinition>("mag_stanag30").CreateItem();      // 2×1
                var bandage = c.Get<ItemDefinition>("bandage").CreateItem();       // 1×1
                var lighter = c.Get<ItemDefinition>("lighter").CreateItem();       // 1×1
                Assert.IsTrue(a.TryAdd(mag));
                Assert.IsTrue(b.TryAdd(bandage));
                Assert.IsTrue(b.TryAdd(lighter));
                var pockets = new[] { a, empty, b, a }; // powtórzona kieszeń liczy się raz
                var slots = CombinedPockets.Items(pockets);
                CollectionAssert.AreEqual(new[] { mag, bandage, lighter }, slots.Select(s => s.Item).ToArray(), "kieszeń po kieszeni");
                CollectionAssert.AreEqual(new[] { 2, 1, 1 }, slots.Select(s => s.Cells).ToArray());
                Assert.AreSame(b, slots[2].Pocket);
                Assert.AreEqual(0 + 1 + 2, CombinedPockets.FreeCells(pockets), "wolne miejsce zsumowane");

                // Pierścień z połączonej ładownicy: wycinki wg kratek, wolne miejsce jako pusty łuk (2 + 1 + 1 zajęte, 3 wolne = 7).
                var ring = new RingMenu(slots.Select(s => new RadialEntry(s.Item.ToString(), RadialIcon.Other, true, s.Cells, s.Item)), CombinedPockets.FreeCells(pockets));
                Assert.AreEqual(360f * 2f / 7f, ring.Arcs[0].y, 1e-3f);
                Assert.AreEqual(360f / 7f, ring.Arcs[1].y, 1e-3f);
                Assert.AreEqual(360f * 4f / 7f, ring.Arcs.Sum(x => x.y), 1e-3f);
            }
            finally { foreach (var x in c.AllAssets()) Object.DestroyImmediate(x); }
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
