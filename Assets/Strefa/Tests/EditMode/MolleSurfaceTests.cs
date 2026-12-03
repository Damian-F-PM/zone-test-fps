using System.Linq;
using NUnit.Framework;
using Strefa.Debugging;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Stół MOLLE 3D: trafienie kursora w slot na modelu, widoczność paneli z danej strony, układ ekranu przy modelu.</summary>
    public class MolleSurfaceTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();
        [TearDown] public void TearDown() { foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a); }

        /// <summary>Panel 6×4 na przodzie (normalna +Z), środek 1 m nad ziemią, komórki 4 × 5 cm.</summary>
        private static MolleGridSpec Front() =>
            new MolleGridSpec("front", "Przód", 6, 4, BodyZone.Chest).At(0f, 1f, 0.1f).Facing(Vector3.left).Spaced(0.04f, 0.05f);

        [Test]
        public void Normal_PointsOutward_ColumnsRightSeenFromOutside()
        {
            var s = Front();
            Assert.AreEqual(Vector3.forward, s.Normal, "Right = −X widziane od przodu (+Z): normalna +Z");
            var m = Matrix4x4.identity;
            Vector3 c0 = MolleSurface.AreaCenter(s, m, new Vector2Int(0, 0), Vector2Int.one), c5 = MolleSurface.AreaCenter(s, m, new Vector2Int(5, 0), Vector2Int.one);
            Assert.Greater(Vector3.Dot(c5 - c0, Vector3.left), 0f, "kolumny rosną w prawo patrząc na panel z zewnątrz");
            Assert.Greater(MolleSurface.AreaCenter(s, m, new Vector2Int(0, 0), Vector2Int.one).y, MolleSurface.AreaCenter(s, m, new Vector2Int(0, 3), Vector2Int.one).y, "rzędy w dół");
        }

        [Test]
        public void Raycast_FromFront_HitsCellUnderCursor()
        {
            var s = Front();
            var m = Matrix4x4.identity;
            foreach (var cell in new[] { new Vector2Int(0, 0), new Vector2Int(5, 3), new Vector2Int(2, 1) })
            {
                Vector3 target = MolleSurface.AreaCenter(s, m, cell, Vector2Int.one);
                var eye = target + new Vector3(0.1f, 0.2f, 0.8f);
                Assert.IsTrue(MolleSurface.Raycast(new Ray(eye, (target - eye).normalized), s, m, out var hit), $"komórka {cell}");
                Assert.AreEqual(cell, hit.Cell);
                Assert.AreEqual("front", hit.Panel);
                Assert.AreEqual((target - eye).magnitude, hit.Distance, 1e-4f);
            }
            var outside = MolleSurface.AreaCenter(s, m, new Vector2Int(6, 0), Vector2Int.one);
            Assert.IsFalse(MolleSurface.Raycast(new Ray(outside + Vector3.forward, Vector3.back), s, m, out _), "poza panelem");
        }

        [Test]
        public void Raycast_FromBehindOrAway_Misses_AndFacingFollowsSide()
        {
            var s = Front();
            var m = Matrix4x4.identity;
            Vector3 c = MolleSurface.Center(s, m);
            Assert.IsFalse(MolleSurface.Raycast(new Ray(c + Vector3.back, Vector3.forward), s, m, out _), "od tyłu (przez kamizelkę) nie trafia");
            Assert.IsFalse(MolleSurface.Raycast(new Ray(c + Vector3.forward, Vector3.forward), s, m, out _), "promień od panelu");
            Assert.IsTrue(MolleSurface.Facing(s, m, c + Vector3.forward));
            Assert.IsFalse(MolleSurface.Facing(s, m, c + Vector3.back), "panel z tyłu niewidoczny");
            Assert.IsFalse(MolleSurface.Facing(s, m, c + Vector3.right), "z boku, w płaszczyźnie: niewidoczny");
        }

        [Test]
        public void Raycast_FollowsRotatedModel()
        {
            var s = Front();
            // Model obrócony o 90°: przód patrzy w +X, przesunięty na stół.
            var m = Matrix4x4.TRS(new Vector3(2f, 0.9f, -1f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            Vector3 target = MolleSurface.AreaCenter(s, m, new Vector2Int(4, 2), Vector2Int.one);
            Assert.Greater(MolleSurface.Normal(s, m).x, 0.99f);
            Assert.IsTrue(MolleSurface.Raycast(new Ray(target + Vector3.right * 0.7f, Vector3.left), s, m, out var hit));
            Assert.AreEqual(new Vector2Int(4, 2), hit.Cell);
            Assert.IsFalse(MolleSurface.Facing(s, m, target + Vector3.forward * 0.7f), "obrócony: z dawnego przodu go nie widać");
        }

        [Test]
        public void Pick_NearestFrontPanel_OnPlateCarrier()
        {
            var gear = _c.Get<ItemDefinition>("plate_carrier").CreateItem();
            var grids = Molle.GridsOf(gear);
            var m = Matrix4x4.identity;
            var poses = grids.Select(g => new MollePanelPose(g, m)).ToList();
            foreach (var g in grids)
            {
                var cell = new Vector2Int(g.Columns - 1, g.Rows - 1);
                Vector3 target = MolleSurface.AreaCenter(g, m, cell, Vector2Int.one);
                Vector3 eye = target + MolleSurface.Normal(g, m) * 0.6f;
                Assert.IsTrue(MolleSurface.Pick(new Ray(eye, (target - eye).normalized), poses, out var hit), g.Id);
                Assert.AreEqual(g.Id, hit.Panel, "od strony panelu trafia ten panel");
                Assert.AreEqual(cell, hit.Cell);
                Assert.IsTrue(MolleSurface.Facing(g, m, eye));
            }
        }

        [Test]
        public void Fits_ByPanelTags()
        {
            var carrier = _c.Get<WearableDefinition>("plate_carrier");
            Assert.IsTrue(MolleSurface.Fits(carrier, _c.Get<PouchDefinition>("pouch_mag_double")));
            Assert.IsFalse(MolleSurface.Fits(_c.Get<WearableDefinition>("plate_carrier"), null));
            Assert.IsFalse(MolleSurface.Fits(null, _c.Get<PouchDefinition>("pouch_mag_double")));
        }

        [Test]
        public void ViewYaw_QuarterTurns()
        {
            Assert.AreEqual(0f, MolleBench3D.ViewYaw(0));
            Assert.AreEqual(90f, MolleBench3D.ViewYaw(1));
            Assert.AreEqual(270f, MolleBench3D.ViewYaw(-1), "Q z przodu: 270°");
            Assert.AreEqual(0f, MolleBench3D.ViewYaw(4));
        }

        [Test]
        public void Layout_ModelView_NoPanels_ControlsAtBottom_TurnArrows()
        {
            var l = MolleBenchLayout.ComputeModelView(new Vector2(1920, 1080), 7, 3, 2, 4);
            Assert.IsTrue(l.ModelView);
            Assert.AreEqual(0, l.Panels.Count, "siatki rysuje model 3D");
            Assert.AreEqual(MolleHitKind.Background, l.HitTest(l.ModelArea.center).Kind, "środek: kursor idzie na model");
            Assert.AreEqual(MolleHitKind.TurnLeft, l.HitTest(l.TurnLeft.center).Kind);
            Assert.AreEqual(MolleHitKind.TurnRight, l.HitTest(l.TurnRight.center).Kind);
            Assert.AreEqual(MolleHitKind.Take, l.HitTest(l.TakeButton.center).Kind);
            Assert.AreEqual(MolleHitKind.Point, l.HitTest(l.Points[1].center).Kind);
            Assert.AreEqual(MolleHitKind.Palette, l.HitTest(l.Tiles[6].center).Kind);
            Assert.Greater(l.SaveButton.y, l.ModelArea.yMax, "przyciski pod modelem");
            Assert.LessOrEqual(l.SaveButton.yMax, l.Footer.y, "nad stopką");
            Assert.Greater(l.ModelArea.height, 1080f * 0.35f, "model ma dużo miejsca");
            Assert.Less(l.ModelArea.xMax, l.Palette.x, "model nie pod paletą");
        }
    }
}
