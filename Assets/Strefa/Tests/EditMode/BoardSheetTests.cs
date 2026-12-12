using System.Collections.Generic;
using NUnit.Framework;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    public class BoardSheetTests
    {
        /// <summary>Prostokąt z dwóch trójkątów w obrazie 0..1.</summary>
        private static (List<Vector2> pts, List<int> tris) Quad(float x0, float y0, float x1, float y1) =>
            (new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) }, new List<int> { 0, 1, 2, 0, 2, 3 });

        [Test]
        public void Silhouette_FillsShape_AndContourRunsAlongItsEdge()
        {
            var (pts, tris) = Quad(0.25f, 0.25f, 0.75f, 0.75f);
            var grid = SilhouetteMath.Rasterize(pts, tris, 20, 20);
            Assert.IsTrue(grid[10, 10], "środek");
            Assert.IsFalse(grid[1, 1], "poza kształtem");
            var contour = SilhouetteMath.Contour(grid);
            Assert.That(contour.Count, Is.GreaterThan(30));
            foreach (var s in contour)
            {
                var m = (s.A + s.B) * 0.5f;
                float edge = Mathf.Min(Mathf.Min(Mathf.Abs(m.x - 0.25f), Mathf.Abs(m.x - 0.75f)), Mathf.Min(Mathf.Abs(m.y - 0.25f), Mathf.Abs(m.y - 0.75f)));
                Assert.That(edge, Is.LessThan(0.08f), "odcinek konturu przy brzegu kształtu");
            }
        }

        [Test]
        public void Silhouette_EmptyAndFull_NoInnerLines()
        {
            Assert.AreEqual(0, SilhouetteMath.Contour(new bool[8, 8]).Count);
            var full = new bool[4, 4];
            for (int x = 0; x < 4; x++) for (int y = 0; y < 4; y++) full[x, y] = true;
            Assert.AreEqual(16, SilhouetteMath.Contour(full).Count, "tylko obwód 4×4");
        }

        [Test]
        public void Sheet_OutlineFromBodyPoints_InFrame()
        {
            var sheet = new BoardSheet();
            sheet.SetFrame(1.8f);
            // „Tułów”: prostopadłościan od pasa do barków, rzut od przodu.
            var pts = new List<Vector3> { new Vector3(-0.2f, 0.9f, 0f), new Vector3(0.2f, 0.9f, 0f), new Vector3(0.2f, 1.5f, 0f), new Vector3(-0.2f, 1.5f, 0f) };
            sheet.BuildOutline(pts, new List<int> { 0, 1, 2, 0, 2, 3 });
            Assert.That(sheet.Outline.Count, Is.GreaterThan(20));
            foreach (var s in sheet.Outline)
            {
                Assert.That(s.A.y, Is.InRange(0.45f, 0.85f));
                Assert.That(s.A.x, Is.InRange(0.3f, 0.7f));
            }
        }

        [Test]
        public void Sheet_HoverFollowsCursor_KeepsPocketAcrossRebuild_DetailUpdates()
        {
            var sheet = new BoardSheet();
            object pocketA = "A", pocketB = "B";
            BoardItem Item(object payload, float x) => new BoardItem
                { Region = new BoardRegion(new Rect(x, 0.5f, 0.1f, 0.1f), 0.5f, false), Key = payload.ToString(), Title = "kieszeń", Payload = payload };
            sheet.SetItems(new[] { Item(pocketA, 0.2f), Item(pocketB, 0.6f) });
            sheet.Point(new Vector2(0.65f, 0.55f));
            Assert.AreEqual(pocketB, sheet.HoverItem.Value.Payload);
            sheet.SetItems(new[] { Item(pocketB, 0.6f), Item(pocketA, 0.2f) });
            Assert.AreEqual(pocketB, sheet.HoverItem.Value.Payload, "po zmianie ekwipunku dłoń zostaje na tej samej kieszeni");
            sheet.SetDetail(0, "2× magazynek");
            Assert.AreEqual("2× magazynek", sheet.HoverItem.Value.Detail);
            sheet.Move(new Vector2(-0.4f, 0f));
            Assert.AreEqual(pocketA, sheet.HoverItem.Value.Payload);
            sheet.Move(new Vector2(0f, 0.4f));
            Assert.IsNull(sheet.HoverItem);
        }
    }
}
