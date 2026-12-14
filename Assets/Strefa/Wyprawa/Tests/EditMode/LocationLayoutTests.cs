using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Strefa.Wyprawa.Tests
{
    public class LocationLayoutTests
    {
        private const float Extent = 1024f;

        private static IList<Vector2> Rect(float x0, float y0, float x1, float y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        // Główna droga mapy przykładowej (z zachodu na wschód) i lokalna w głąb osiedla.
        private static readonly IList<Vector2> MainRoad = new List<Vector2>
        {
            new Vector2(0f, 540f), new Vector2(200f, 548f), new Vector2(380f, 530f), new Vector2(520f, 512f),
            new Vector2(700f, 500f), new Vector2(860f, 470f), new Vector2(1024f, 470f),
        };
        private static readonly IList<Vector2> InnerRoad = new List<Vector2> { new Vector2(470f, 517f), new Vector2(480f, 600f), new Vector2(560f, 690f) };

        [Test]
        public void EdgeExits_CoverBorder_NotInterior()
        {
            var strips = LocationLayout.EdgeExits(Extent, 6f);
            Assert.AreEqual(4, strips.Count);
            Assert.IsTrue(LocationLayout.InsideAny(strips, new Vector2(1f, 500f)), "zachód");
            Assert.IsTrue(LocationLayout.InsideAny(strips, new Vector2(1020f, 10f)), "wschód / narożnik");
            Assert.IsTrue(LocationLayout.InsideAny(strips, new Vector2(300f, 2f)), "południe");
            Assert.IsTrue(LocationLayout.InsideAny(strips, new Vector2(300f, 1023f)), "północ");
            Assert.IsFalse(LocationLayout.InsideAny(strips, new Vector2(512f, 512f)));
            Assert.IsFalse(LocationLayout.InsideAny(strips, new Vector2(10f, 500f)), "pas ma 6 m");
        }

        [Test]
        public void EdgeRoadSpawn_OnRoadNearEdge_FacingInward_OutsideExits()
        {
            var objective = new Vector2(523f, 665f);
            Assert.IsTrue(LocationLayout.EdgeRoadSpawn(new[] { InnerRoad, MainRoad }, Extent, 40f, 6f, objective, 250f, out var spawn));
            Assert.AreEqual(40f, LocationLayout.EdgeDistance(spawn.Position, Extent), 1f, "40 m od krawędzi wzdłuż drogi");
            var toCenter = (new Vector2(Extent / 2f, Extent / 2f) - spawn.Position).normalized;
            Assert.Greater(Vector2.Dot(spawn.Facing, toCenter), 0.5f, "przodem w głąb mapy");
            Assert.AreEqual(1f, spawn.Facing.magnitude, 1e-3f);
            Assert.GreaterOrEqual(Vector2.Distance(spawn.Position, objective), 250f);
            Assert.IsFalse(LocationLayout.InsideAny(LocationLayout.EdgeExits(Extent, 6f), spawn.Position));
        }

        [Test]
        public void EdgeRoadSpawn_PicksClosestEndBeyondMinimum()
        {
            // Cel przy wschodnim końcu drogi: zachodni wjazd jest dalej niż minimum, wschodni za blisko.
            var objective = new Vector2(900f, 470f);
            Assert.IsTrue(LocationLayout.EdgeRoadSpawn(new[] { MainRoad }, Extent, 40f, 6f, objective, 250f, out var spawn));
            Assert.Less(spawn.Position.x, 100f);
            // Bez spełnienia minimum: najdalszy kandydat.
            Assert.IsTrue(LocationLayout.EdgeRoadSpawn(new[] { MainRoad }, Extent, 40f, 6f, objective, 5000f, out spawn));
            Assert.Less(spawn.Position.x, 100f);
        }

        [Test]
        public void EdgeRoadSpawn_FalseWithoutRoadAtEdge()
        {
            Assert.IsFalse(LocationLayout.EdgeRoadSpawn(new[] { InnerRoad }, Extent, 40f, 6f, Vector2.zero, 0f, out _));
        }

        [Test]
        public void ChooseCourierBuilding_FarthestBlock_IgnoresOtherPresets()
        {
            var rings = new List<IList<Vector2>>
            {
                Rect(100f, 100f, 110f, 110f), // blok blisko
                Rect(900f, 900f, 920f, 910f), // dom daleko (nie blok)
                Rect(400f, 400f, 460f, 412f), // blok dalej
            };
            var presets = new List<string> { LocationLayout.BlockPreset, "dom", LocationLayout.BlockPreset };
            Assert.AreEqual(2, LocationLayout.ChooseCourierBuilding(rings, presets, Vector2.zero));
            Assert.AreEqual(-1, LocationLayout.ChooseCourierBuilding(rings, new List<string> { "dom", "dom", "koszary" }, Vector2.zero));
        }

        [Test]
        public void BesideWall_FacesToward_OutsideBuilding()
        {
            var ring = Rect(100f, 100f, 112f, 160f);
            var place = LocationLayout.BesideWall(ring, new Vector2(0f, 130f), 1.5f, new[] { ring });
            Assert.AreEqual(98.5f, place.Position.x, 1e-3f, "zachodnia ściana, 1,5 m na zewnątrz");
            Assert.AreEqual(130f, place.Position.y, 1e-3f);
            Assert.AreEqual(-1f, place.Facing.x, 1e-3f);
            Assert.IsFalse(LocationLayout.PointInRing(ring, place.Position));

            // Odwrotna kolejność wierzchołków daje to samo miejsce.
            var reversed = new List<Vector2>(ring);
            reversed.Reverse();
            Assert.AreEqual(98.5f, LocationLayout.BesideWall(reversed, new Vector2(0f, 130f), 1.5f, null).Position.x, 1e-3f);
        }

        [Test]
        public void BesideWall_SkipsWallBlockedByNeighbour()
        {
            var ring = Rect(100f, 100f, 112f, 160f);
            var neighbour = Rect(95f, 120f, 99f, 140f); // przyklejony do zachodniej ściany
            var place = LocationLayout.BesideWall(ring, new Vector2(0f, 130f), 1.5f, new[] { ring, neighbour });
            Assert.IsFalse(LocationLayout.PointInRing(neighbour, place.Position));
            Assert.IsFalse(LocationLayout.PointInRing(ring, place.Position));
        }

        [Test]
        public void PatrolLoop_AroundBuildings_RotatesToNearest()
        {
            var rings = new List<IList<Vector2>> { Rect(400f, 600f, 460f, 612f), Rect(500f, 640f, 512f, 700f) };
            var loop = LocationLayout.PatrolLoop(rings, 15f);
            Assert.AreEqual(8, loop.Count);
            foreach (var p in loop)
            {
                foreach (var r in rings) Assert.IsFalse(LocationLayout.PointInRing(r, p));
                Assert.IsTrue(p.x <= 385.01f || p.x >= 526.99f || p.y <= 585.01f || p.y >= 714.99f, $"{p} na obwodzie");
            }
            int start = LocationLayout.NearestIndex(loop, new Vector2(0f, 0f));
            Assert.AreEqual(0, start, "narożnik południowo-zachodni");
            var rotated = LocationLayout.Rotate(loop, 3);
            Assert.AreEqual(loop[3], rotated[0]);
            Assert.AreEqual(loop[2], rotated[7]);
        }
    }
}
