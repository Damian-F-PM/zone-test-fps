using System.Collections.Generic;
using NUnit.Framework;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    public class BoardProjectionTests
    {
        private static BoardRegion Box(float x, float y, float w, float h, float depth = 0.5f, bool behind = false) =>
            new BoardRegion(new Rect(x, y, w, h), depth, behind);

        [Test]
        public void ToSheet_BodyRightOnRight_FeetAtBottom_RegionHasMinimumSize()
        {
            var (ortho, center) = BoardProjection.Frame(1.8f);
            var feet = BoardProjection.ToSheet(Vector3.zero, ortho, center);
            var rightHip = BoardProjection.ToSheet(new Vector3(0.2f, 0.9f, 0f), ortho, center);
            Assert.AreEqual(0.5f, feet.x, 1e-4f);
            Assert.That(feet.y, Is.GreaterThan(0f).And.LessThan(0.1f), "stopy przy dolnej krawędzi");
            Assert.That(rightHip.x, Is.GreaterThan(0.5f), "prawa strona ciała po prawej (jak w lustrze)");
            Assert.AreEqual(0.5f, rightHip.y, 1e-4f);
            var r = BoardProjection.RegionOf(new List<Vector2> { new Vector2(0.70f, 0.60f), new Vector2(0.80f, 0.70f) });
            Assert.AreEqual(0.75f, r.center.x, 1e-4f);
            Assert.AreEqual(0.65f, r.center.y, 1e-4f);
            var tiny = BoardProjection.RegionOf(new List<Vector2> { new Vector2(0.5f, 0.5f), new Vector2(0.505f, 0.505f) });
            Assert.That(tiny.width, Is.GreaterThanOrEqualTo(BoardProjection.MinSize - 1e-5f), "mała kieszonka da się trafić");
        }

        [Test]
        public void Frame_ShowsWholeFigureWithMargin()
        {
            var (ortho, center) = BoardProjection.Frame(1.8f);
            Assert.AreEqual(0.9f, center, 1e-4f);
            Assert.That(ortho * 2f, Is.GreaterThan(1.8f));
            Assert.That(ortho * 2f, Is.LessThan(2.2f));
        }

        [Test]
        public void RegionAt_PicksPouchUnderHand_PouchOverPocketWins()
        {
            var regions = new List<BoardRegion>
            {
                Box(0.30f, 0.50f, 0.30f, 0.20f, depth: 0.55f), // kieszeń kurtki
                Box(0.40f, 0.55f, 0.08f, 0.10f, depth: 0.45f), // ładownica na niej, bliżej kamery
                Box(0.70f, 0.20f, 0.10f, 0.10f),
            };
            Assert.AreEqual(1, BoardProjection.RegionAt(regions, new Vector2(0.44f, 0.60f), -1), "ładownica na wierzchu");
            Assert.AreEqual(0, BoardProjection.RegionAt(regions, new Vector2(0.33f, 0.52f), -1));
            Assert.AreEqual(2, BoardProjection.RegionAt(regions, new Vector2(0.75f, 0.25f), -1));
            Assert.AreEqual(-1, BoardProjection.RegionAt(regions, new Vector2(0.10f, 0.10f), -1));
        }

        [Test]
        public void RegionAt_FrontBeatsBehind_StackedPouchesSeparate()
        {
            var regions = new List<BoardRegion>
            {
                Box(0.40f, 0.40f, 0.20f, 0.20f, depth: 0.3f, behind: true), // kieszeń na plecach, prześwituje
                Box(0.40f, 0.45f, 0.20f, 0.06f, depth: 0.6f),               // ładownica niżej
                Box(0.40f, 0.52f, 0.20f, 0.06f, depth: 0.6f),               // ładownica wyżej, ta sama kolumna
            };
            Assert.AreEqual(1, BoardProjection.RegionAt(regions, new Vector2(0.5f, 0.47f), -1));
            Assert.AreEqual(2, BoardProjection.RegionAt(regions, new Vector2(0.5f, 0.55f), -1));
            Assert.AreEqual(0, BoardProjection.RegionAt(regions, new Vector2(0.5f, 0.41f), -1), "z tyłu, gdy nic z przodu");
        }

        [Test]
        public void RegionAt_KeepsCurrentNearEdge_SwitchesWhenInsideOther()
        {
            var regions = new List<BoardRegion> { Box(0.2f, 0.2f, 0.1f, 0.1f), Box(0.32f, 0.2f, 0.1f, 0.1f) };
            var edge = new Vector2(0.31f + BoardProjection.Margin * 0.5f, 0.25f);
            Assert.AreEqual(0, BoardProjection.RegionAt(regions, new Vector2(0.305f, 0.25f), 0), "obecna z marginesem");
            Assert.AreEqual(1, BoardProjection.RegionAt(regions, new Vector2(0.35f, 0.25f), 0), "dłoń w środku drugiej");
            Assert.AreEqual(-1, BoardProjection.RegionAt(regions, new Vector2(0.6f, 0.6f), 0));
            Assert.That(BoardProjection.RegionAt(regions, edge, 1), Is.EqualTo(1));
        }

        [Test]
        public void IsBehind_PocketOpeningToTheBack()
        {
            Assert.IsFalse(BoardProjection.IsBehind(Vector3.forward), "ładownica na brzuchu");
            Assert.IsTrue(BoardProjection.IsBehind(Vector3.back), "nerka");
            Assert.IsFalse(BoardProjection.IsBehind(Vector3.right), "bok");
        }

        [Test]
        public void MoveCursor_StaysOnImage()
        {
            var c = BoardProjection.MoveCursor(BoardProjection.CursorStart, new Vector2(5f, -5f));
            Assert.AreEqual(new Vector2(1f, 0f), c);
        }
    }
}
