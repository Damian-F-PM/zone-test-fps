using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.TopoMap;

namespace Strefa.TopoMap.Tests
{
    public class TopoMapTests
    {
        private static List<Vec2> Line(params double[] xy)
        {
            var l = new List<Vec2>();
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new Vec2(xy[i], xy[i + 1]));
            return l;
        }

        private static List<Vec2> Rect(double x0, double y0, double x1, double y1) => Line(x0, y0, x1, y0, x1, y1, x0, y1);

        private static MapFeature Feature(string layer, FeatureKind kind, List<Vec2> part, params (string key, object value)[] props)
        {
            var f = new MapFeature { Layer = layer, Kind = kind, Parts = new List<List<Vec2>> { part } };
            foreach (var (k, v) in props) f.Properties[k] = v;
            return f;
        }

        // ───────────── JSON i GeoJSON ─────────────

        [Test]
        public void MiniJson_ParsesNestedStructures()
        {
            var o = (Dictionary<string, object>)MiniJson.Parse("{\"a\":[1,2.5,-3e2],\"b\":{\"c\":\"z\\u0105b\"},\"d\":null,\"e\":true}");
            var a = (List<object>)o["a"];
            Assert.AreEqual(3, a.Count);
            Assert.AreEqual(-300.0, (double)a[2], 1e-9);
            Assert.AreEqual("ząb", ((Dictionary<string, object>)o["b"])["c"]);
            Assert.IsNull(o["d"]);
            Assert.AreEqual(true, o["e"]);
        }

        [Test]
        public void MiniJson_RejectsGarbage()
        {
            Assert.Throws<FormatException>(() => MiniJson.Parse("{\"a\":}"));
            Assert.Throws<FormatException>(() => MiniJson.Parse("[1,2] x"));
        }

        [Test]
        public void GeoJson_ReadsLayersPolygonsWithHolesAndMultiParts()
        {
            string json = @"{""type"":""FeatureCollection"",""features"":[
              {""type"":""Feature"",""properties"":{""wys"":120},""geometry"":{""type"":""LineString"",""coordinates"":[[0,0],[10,0]]}},
              {""type"":""Feature"",""properties"":{""warstwa"":""las""},""geometry"":{""type"":""Polygon"",""coordinates"":[[[0,0],[10,0],[10,10],[0,10],[0,0]],[[2,2],[4,2],[4,4],[2,2]]]}},
              {""type"":""Feature"",""properties"":{},""geometry"":{""type"":""MultiPolygon"",""coordinates"":[[[[0,0],[1,0],[1,1],[0,0]]],[[[5,5],[6,5],[6,6],[5,5]]]]}}
            ]}";
            var features = GeoJsonReader.Read(json, "poziomice");
            Assert.AreEqual(4, features.Count);
            Assert.AreEqual("poziomice", features[0].Layer);
            Assert.AreEqual(120, features[0].GetNumber("wys", 0));
            Assert.AreEqual("las", features[1].Layer, "pole 'warstwa' wygrywa z nazwą pliku");
            Assert.AreEqual(2, features[1].Parts.Count, "obrys i dziura");
            Assert.AreEqual(4, features[1].Parts[0].Count, "pierścień bez powtórzonego punktu");
            Assert.AreEqual(FeatureKind.Polygon, features[3].Kind);
        }

        [Test]
        public void Feature_NumbersFromTextWithComma()
        {
            var f = new MapFeature();
            f.Properties["wys"] = "12,5";
            Assert.AreEqual(12.5, f.GetNumber("WYS", 0), 1e-9, "pola bez względu na wielkość liter");
            Assert.AreEqual(7, f.GetNumber("brak", 7));
        }

        [Test]
        public void Source_ShiftsToAreaOrigin()
        {
            var map = TopoMapSource.Build(new[]
            {
                Feature(TopoLayers.Area, FeatureKind.Polygon, Rect(500100, 600200, 501100, 600700)),
                Feature(TopoLayers.Roads, FeatureKind.Line, Line(500100, 600200, 500600, 600450)),
            });
            Assert.AreEqual(1000, map.Width, 1e-9);
            Assert.AreEqual(500, map.Depth, 1e-9);
            var road = map.Layer(TopoLayers.Roads).Single();
            Assert.AreEqual(0, road.Outer[0].X, 1e-9);
            Assert.AreEqual(250, road.Outer[1].Y, 1e-9);
        }

        [Test]
        public void Source_ConvertsDegreesToMetres()
        {
            var map = TopoMapSource.Build(new[] { Feature(TopoLayers.Area, FeatureKind.Polygon, Rect(14.50, 53.40, 14.51, 53.41)) });
            Assert.IsTrue(map.ConvertedFromDegrees);
            Assert.AreEqual(111320 * Math.Cos(53.405 * Math.PI / 180) * 0.01, map.Width, 2);
            Assert.AreEqual(1105.4, map.Depth, 1);
        }

        // ───────────── Geometria ─────────────

        [Test]
        public void Triangulate_ConcaveLShape()
        {
            var l = Line(0, 0, 20, 0, 20, 10, 10, 10, 10, 20, 0, 20);
            var tris = Geometry2D.Triangulate(l);
            Assert.AreEqual(3 * 4, tris.Count);
            double area = 0;
            for (int i = 0; i < tris.Count; i += 3)
                area += Geometry2D.SignedArea(new[] { l[tris[i]], l[tris[i + 1]], l[tris[i + 2]] });
            Assert.AreEqual(300, area, 1e-6, "trójkąty pokrywają L dokładnie i są przeciwnie do wskazówek zegara");
        }

        [Test]
        public void Triangulate_ClockwiseInputGivesCounterClockwiseTriangles()
        {
            var cw = Line(0, 0, 0, 10, 10, 10, 10, 0);
            var tris = Geometry2D.Triangulate(cw);
            for (int i = 0; i < tris.Count; i += 3)
                Assert.Greater(Geometry2D.SignedArea(new[] { cw[tris[i]], cw[tris[i + 1]], cw[tris[i + 2]] }), 0);
        }

        [Test]
        public void PointInPolygon_RespectsHoles()
        {
            var rings = new List<List<Vec2>> { Rect(0, 0, 10, 10), Rect(4, 4, 6, 6) };
            Assert.IsTrue(Geometry2D.PointInPolygon(rings, new Vec2(1, 1)));
            Assert.IsFalse(Geometry2D.PointInPolygon(rings, new Vec2(5, 5)));
            Assert.IsFalse(Geometry2D.PointInPolygon(rings, new Vec2(11, 5)));
        }

        // ───────────── Rzeźba z poziomic ─────────────

        [Test]
        public void Contours_InterpolateBetweenLevels()
        {
            var f = new HeightField(65, 1);
            ContourSolver.Solve(f, new[]
            {
                new ContourSolver.HeightLine(Line(0, 16, 64, 16), 100),
                new ContourSolver.HeightLine(Line(0, 48, 64, 48), 120),
            });
            Assert.AreEqual(100, f[32, 16], 0.5);
            Assert.AreEqual(120, f[32, 48], 0.5);
            Assert.AreEqual(110, f[32, 32], 1.0, "w połowie między poziomicami");
            Assert.Less(f[32, 24], f[32, 40], "teren rośnie w stronę wyższej poziomicy");
        }

        [Test]
        public void Contours_HillFromRingAndSpotHeight()
        {
            var f = new HeightField(65, 2);
            var ring = new List<Vec2>();
            for (int i = 0; i <= 32; i++)
            {
                double a = i / 32.0 * Math.PI * 2;
                ring.Add(new Vec2(64 + Math.Cos(a) * 40, 64 + Math.Sin(a) * 40));
            }
            ContourSolver.Solve(f, new[]
            {
                new ContourSolver.HeightLine(ring, 10),
                new ContourSolver.HeightLine(new[] { new Vec2(64, 64) }, 30),
            });
            Assert.Greater(f[32, 32], 20, "szczyt");
            Assert.AreEqual(10, f.Sample(new Vec2(104, 64)), 1.5, "na poziomicy");
            Assert.Greater(f[32, 32], f[32, 24]);
        }

        [Test]
        public void Contours_NoDataGivesFlatZero()
        {
            var f = new HeightField(33, 1);
            ContourSolver.Solve(f, Array.Empty<ContourSolver.HeightLine>());
            Assert.IsTrue(f.H.All(h => h == 0));
        }

        // ───────────── Formy terenu ─────────────

        private static HeightField Flat(int size, double cell, float h)
        {
            var f = new HeightField(size, cell);
            for (int i = 0; i < f.H.Length; i++) f.H[i] = h;
            return f;
        }

        private static HeightField Slope(int size, double cell, double perMetreX)
        {
            var f = new HeightField(size, cell);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) f[x, y] = (float)(x * cell * perMetreX);
            return f;
        }

        [Test]
        public void Ravine_CutsDownOnlyAlongLine()
        {
            var f = Flat(65, 1, 50);
            TerrainSculptor.CutChannel(f, Line(0, 32, 64, 32), 20, 6, 0.15, monotonic: true, profileWindow: 10);
            Assert.AreEqual(44, f[32, 32], 0.2, "dno na głębokości");
            Assert.Greater(f[32, 38], 44f);
            Assert.Less(f[32, 38], 50f, "zbocze");
            Assert.AreEqual(50, f[32, 50], 1e-4, "poza wąwozem bez zmian");
        }

        [Test]
        public void River_BedNeverRisesDownstream()
        {
            var f = Slope(65, 1, 0.2);
            for (int x = 30; x < 36; x++) for (int y = 0; y < 65; y++) f[x, y] += 3; // garb w poprzek
            TerrainSculptor.CutChannel(f, Line(64, 32, 0, 32), 6, 1, 0.55, monotonic: true, profileWindow: 4);
            for (int x = 63; x > 0; x--) Assert.LessOrEqual(f[x - 1, 32], f[x, 32] + 1e-3, $"x={x}");
        }

        [Test]
        public void Embankment_RaisesCrownWithSideSlopes()
        {
            var f = Flat(65, 1, 10);
            TerrainSculptor.Embankment(f, Line(0, 32, 64, 32), 6, 3, 1.5);
            Assert.AreEqual(13, f[32, 32], 0.05);
            Assert.AreEqual(13, f[32, 35], 0.05, "korona 6 m");
            Assert.AreEqual(13 - 3 / 1.5, f[32, 38], 0.05, "skarpa 1:1,5");
            Assert.AreEqual(10, f[32, 45], 1e-4);
        }

        [Test]
        public void Cutting_LowersBottomWithWalls()
        {
            var f = Flat(65, 1, 10);
            TerrainSculptor.Cutting(f, Line(0, 32, 64, 32), 8, 4, 1);
            Assert.AreEqual(6, f[32, 32], 0.05);
            Assert.AreEqual(8, f[32, 38], 0.05, "ściana 1:1");
            Assert.AreEqual(10, f[32, 45], 1e-4);
        }

        [Test]
        public void Escarpment_SharpensStepAndKeepsSides()
        {
            var f = Slope(65, 1, 0.1); // łagodnie w górę na wschód
            // Linia z południa na północ: lewa strona to zachód (niżej), prawa wschód. Wymuszony uskok 5 m.
            TerrainSculptor.Escarpment(f, Line(32, 0, 32, 64), 10, 5);
            double west = f[27, 32], east = f[37, 32];
            Assert.Greater(Math.Abs(east - west), 4.9);
            double mid = Math.Abs(f[33, 32] - f[31, 32]);
            Assert.Greater(mid, 2.0, "stromo w środku pasa");
            Assert.AreEqual(1.0, f[10, 32], 1e-4, "daleko od skarpy bez zmian");
        }

        [Test]
        public void Road_FlattensAcrossAndLimitsGrade()
        {
            var f = Slope(65, 1, 0);
            for (int y = 0; y < 65; y++) for (int x = 0; x < 65; x++) f[x, y] = (float)(y * 0.5); // stok w poprzek drogi
            TerrainSculptor.FlattenRoad(f, Line(0, 32, 64, 32), 6, 4);
            Assert.AreEqual(f[32, 30], f[32, 34], 0.05, "jezdnia pozioma w poprzek");
            Assert.AreEqual(16, f[32, 32], 0.2);
            Assert.AreEqual(25, f[32, 50], 1e-4, "daleko bez zmian");
        }

        [Test]
        public void Lake_LevelAtLowestShoreAndBottomBelow()
        {
            var f = Slope(65, 1, 0.1);
            double level = TerrainSculptor.Lake(f, new List<List<Vec2>> { Rect(20, 20, 44, 44) }, 3);
            Assert.AreEqual(2.0 - 0.3, level, 0.05, "najniższy punkt brzegu (x=20) minus 0,3 m");
            Assert.Less(f[32, 32], level - 2.5);
        }

        [Test]
        public void FlattenPolygon_LevelsInsideAndBlendsOutside()
        {
            var f = Slope(65, 1, 0.5);
            TerrainSculptor.FlattenPolygon(f, new List<List<Vec2>> { Rect(24, 24, 40, 40) }, 15, 6);
            Assert.AreEqual(15, f[26, 30], 1e-4);
            Assert.AreEqual(15, f[38, 30], 1e-4);
            Assert.AreEqual(5, f[10, 30], 1e-4, "poza przejściem bez zmian");
        }

        [Test]
        public void Erosion_CarvesWithoutExploding()
        {
            var f = new HeightField(65, 1);
            for (int y = 0; y < 65; y++)
                for (int x = 0; x < 65; x++)
                    f[x, y] = (float)(40 - Math.Sqrt((x - 32) * (x - 32) + (y - 32) * (y - 32)) * 0.8 + TerrainSculptor.ValueNoise(x * 0.3, y * 0.3, 3));
            var before = f.Clone();
            HydraulicErosion.Erode(f, null, 1, new HydraulicErosion.Settings { Seed = 5 });
            f.MinMax(out float min, out float max);
            before.MinMax(out float bmin, out float bmax);
            Assert.LessOrEqual(max, bmax + 0.5f);
            Assert.GreaterOrEqual(min, bmin - 2f);
            double changed = f.H.Select((h, i) => Math.Abs(h - before.H[i])).Sum();
            Assert.Greater(changed, 1.0, "erozja coś zmieniła");
        }

        [Test]
        public void Erosion_ZeroStrengthMaskLeavesTerrain()
        {
            var f = Slope(33, 1, 0.5);
            var before = f.Clone();
            HydraulicErosion.Erode(f, new float[33 * 33], 1);
            CollectionAssert.AreEqual(before.H, f.H);
        }

        // ───────────── Cały plan ─────────────

        private static TopoMapSource SampleMap()
        {
            var features = new List<MapFeature>
            {
                Feature(TopoLayers.Area, FeatureKind.Polygon, Rect(0, 0, 256, 256), (TopoLayers.Resolution, 2.0), (TopoLayers.Erosion, 0.3)),
                Feature(TopoLayers.Contours, FeatureKind.Line, Line(0, 60, 256, 60), (TopoLayers.Height, 100.0)),
                Feature(TopoLayers.Contours, FeatureKind.Line, Line(0, 200, 256, 200), (TopoLayers.Height, 130.0)),
                Feature(TopoLayers.Roads, FeatureKind.Line, Line(20, 0, 20, 256), (TopoLayers.RoadClass, "glowna")),
                Feature(TopoLayers.Roads, FeatureKind.Line, Line(20, 130, 240, 130), (TopoLayers.RoadClass, "gruntowa")),
                Feature(TopoLayers.Buildings, FeatureKind.Polygon, Rect(60, 100, 90, 112), (TopoLayers.Floors, 5.0)),
                Feature(TopoLayers.Forest, FeatureKind.Polygon, Rect(150, 150, 250, 250), (TopoLayers.Spacing, 6.0), (TopoLayers.Type, "iglasty")),
                Feature(TopoLayers.Lakes, FeatureKind.Polygon, Rect(150, 20, 200, 50)),
                Feature(TopoLayers.Rivers, FeatureKind.Line, Line(240, 250, 230, 140, 200, 40)),
                Feature(TopoLayers.LineForms, FeatureKind.Line, Line(100, 250, 110, 160), (TopoLayers.Type, "wawoz")),
                Feature(TopoLayers.LineForms, FeatureKind.Line, Line(40, 20, 120, 20), (TopoLayers.Type, "nasyp"), (TopoLayers.Height, 4.0)),
                Feature(TopoLayers.AreaForms, FeatureKind.Polygon, Rect(100, 150, 140, 250), (TopoLayers.Type, "erozja"), (TopoLayers.Strength, 2.0)),
            };
            return TopoMapSource.Build(features);
        }

        [Test]
        public void Plan_ResolutionFollowsAreaFields()
        {
            var map = SampleMap();
            var opt = TopoTerrainPlanner.OptionsFrom(map);
            Assert.AreEqual(2.0, opt.CellSize);
            Assert.AreEqual(0.3, opt.Erosion, 1e-9);
            Assert.AreEqual(129, TopoTerrainPlanner.ResolutionFor(256, 2));
            Assert.AreEqual(257, TopoTerrainPlanner.ResolutionFor(256, 1));
            Assert.AreEqual(TopoTerrainPlanner.MaxResolution, TopoTerrainPlanner.ResolutionFor(100000, 1), "limit");
        }

        [Test]
        public void Plan_BuildsWholeTerrain()
        {
            var r = TopoTerrainPlanner.Plan(SampleMap());
            Assert.AreEqual(129, r.Heights.Size);
            Assert.Greater(r.MaxHeight, r.MinHeight);
            Assert.AreEqual(1, r.Buildings.Count);
            Assert.AreEqual(5, r.Buildings[0].Floors);
            Assert.AreEqual(1, r.Lakes.Count);
            Assert.AreEqual(1, r.Rivers.Count);
            Assert.Greater(r.Trees.Count, 100);
            Assert.IsTrue(r.Trees.All(t => t.Kind == 0), "las iglasty");
            Assert.IsFalse(r.Trees.Any(t => Math.Abs(t.Position.Y - 130) < 2.5 && t.Position.X < 240), "brak drzew na drodze");
            Assert.AreEqual(20, r.Spawn.X, 1e-6, "start na pierwszej drodze");

            // Splat sumuje się do 1, droga główna jest asfaltem, gruntowa ziemią.
            int a = r.SplatSize;
            double pix = r.Extent / (a - 1);
            for (int y = 0; y < a; y += 7)
                for (int x = 0; x < a; x += 7)
                {
                    double s = 0;
                    for (int k = 0; k < TopoTerrainPlanner.SurfaceLayerCount; k++) s += r.Splat[y, x, k];
                    Assert.AreEqual(1, s, 1e-3);
                }
            Assert.Greater(r.Splat[(int)(200 / pix), (int)(20 / pix), (int)SurfaceLayer.Asphalt], 0.9f);
            Assert.Greater(r.Splat[(int)(130 / pix), (int)(100 / pix), (int)SurfaceLayer.Dirt], 0.9f);
        }

        [Test]
        public void Plan_RiverWaterAboveBedAlongWholeRibbon()
        {
            var r = TopoTerrainPlanner.Plan(SampleMap());
            var river = r.Rivers.Single();
            for (int i = 1; i < river.Points.Count - 1; i++)
            {
                Vec2 p = river.Points[i], d = river.Points[i + 1] - river.Points[i - 1];
                var n = new Vec2(-d.Y, d.X) * (river.Width * 0.5 / d.Length);
                if (Math.Abs(p.Y - 130) < 8) continue; // przejazd drogi gruntowej: bez mostów droga zasypuje koryto
                foreach (var q in new[] { p, p + n * 0.95, p - n * 0.95 })
                    Assert.Greater(river.Levels[i], r.Heights.Sample(q) + 0.05, $"punkt {i} {q}: woda nad dnem");
            }
        }

        [Test]
        public void Plan_IsDeterministic()
        {
            var a = TopoTerrainPlanner.Plan(SampleMap());
            var b = TopoTerrainPlanner.Plan(SampleMap());
            CollectionAssert.AreEqual(a.Heights.H, b.Heights.H);
            Assert.AreEqual(a.Trees.Count, b.Trees.Count);
        }

        [Test]
        public void Plan_WarnsAboutUnknownTypesAndMissingHeights()
        {
            var map = TopoMapSource.Build(new[]
            {
                Feature(TopoLayers.Area, FeatureKind.Polygon, Rect(0, 0, 64, 64)),
                Feature(TopoLayers.Contours, FeatureKind.Line, Line(0, 10, 64, 10)),
                Feature(TopoLayers.LineForms, FeatureKind.Line, Line(0, 30, 64, 30), (TopoLayers.Type, "kanion")),
            });
            var r = TopoTerrainPlanner.Plan(map, new TopoTerrainPlanner.Options { SkipErosion = true });
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("wys")));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("kanion")));
        }
    }
}
