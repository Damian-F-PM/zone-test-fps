using System;
using System.Collections.Generic;
using System.Linq;

namespace Strefa.Editor.TopoMap
{
    /// <summary>Warstwy powierzchni terenu (kolejność = kolejność TerrainLayer w Unity).</summary>
    public enum SurfaceLayer { Grass = 0, ForestFloor = 1, Asphalt = 2, Dirt = 3, Rock = 4 }

    public sealed class TreeSpot
    {
        public Vec2 Position;
        /// <summary>0 iglaste, 1 liściaste.</summary>
        public int Kind;
        public float Scale;
    }

    public sealed class BuildingSpec
    {
        public List<Vec2> Footprint;
        /// <summary>Spód bryły (trochę pod wypłaszczeniem, żeby nie było szpary).</summary>
        public double BaseHeight;
        public double Height;
        public int Floors;
        public string Preset;
    }

    public sealed class LakeSpec
    {
        public List<List<Vec2>> Rings;
        public double Level;
    }

    public sealed class RiverSpec
    {
        public List<Vec2> Points = new List<Vec2>();
        public List<double> Levels = new List<double>();
        public double Width;
    }

    /// <summary>Wynik planowania terenu: wszystko, czego potrzebuje budowniczy sceny, bez typów Unity.</summary>
    public sealed class TopoTerrainResult
    {
        public HeightField Heights;
        public float MinHeight, MaxHeight;
        /// <summary>Wagi warstw powierzchni: [y, x, warstwa], rozmiar <see cref="SplatSize"/>, suma wag w pikselu = 1.</summary>
        public float[,,] Splat;
        public int SplatSize;
        public readonly List<TreeSpot> Trees = new List<TreeSpot>();
        public readonly List<BuildingSpec> Buildings = new List<BuildingSpec>();
        public readonly List<LakeSpec> Lakes = new List<LakeSpec>();
        public readonly List<RiverSpec> Rivers = new List<RiverSpec>();
        public Vec2 Spawn;
        public readonly List<string> Warnings = new List<string>();
        public double Extent => Heights.Extent;
    }

    /// <summary>
    /// Składa teren z mapy w ustalonej kolejności: poziomice → wypłaszczenia i skały → wąwozy, skarpy, rzeki → erozja
    /// → jeziora, ponowne pogłębienie rzek → nasypy, wały, wykopy, rowy → drogi → podkłady pod budynki → powierzchnia i las.
    /// Formy naturalne idą przed erozją (dostają jej ślady), budowle po niej (zostają równe).
    /// </summary>
    public static class TopoTerrainPlanner
    {
        public const int MaxResolution = 2049;
        public const int SurfaceLayerCount = 5;

        public sealed class Options
        {
            /// <summary>Rozmiar komórki heightmapy w metrach (pole obszaru <c>rozdzielczosc</c>).</summary>
            public double CellSize = 1;
            /// <summary>Siła erozji całej mapy 0..1+ (pole obszaru <c>erozja</c>).</summary>
            public double Erosion = 0.6;
            public int SmoothPasses = 6;
            public int Seed = 1;
            /// <summary>Wyłącza erozję (testy, szybki podgląd).</summary>
            public bool SkipErosion;
            public int MaxSplatSize = 1024;
        }

        public static Options OptionsFrom(TopoMapSource map)
        {
            var o = new Options();
            var area = map.AreaFeature;
            if (area == null) return o;
            o.CellSize = Math.Max(0.25, area.GetNumber(TopoLayers.Resolution, o.CellSize));
            o.Erosion = Math.Max(0, area.GetNumber(TopoLayers.Erosion, o.Erosion));
            o.SmoothPasses = (int)Math.Max(0, area.GetNumber(TopoLayers.Smoothing, o.SmoothPasses));
            o.Seed = (int)area.GetNumber(TopoLayers.Seed, o.Seed);
            return o;
        }

        /// <summary>Rozdzielczość heightmapy (2^k+1) dla boku <paramref name="extent"/> i komórki <paramref name="cell"/>.</summary>
        public static int ResolutionFor(double extent, double cell)
        {
            int res = 33;
            while (res < MaxResolution && extent / (res - 1) > cell) res = (res - 1) * 2 + 1;
            return res;
        }

        public static double RoadWidth(string klasa)
        {
            switch ((klasa ?? "").ToLowerInvariant())
            {
                case "glowna": case "główna": return 7;
                case "gruntowa": return 3.5;
                case "sciezka": case "ścieżka": return 1.5;
                default: return 5; // lokalna
            }
        }

        public static bool IsPaved(string klasa)
        {
            string k = (klasa ?? "").ToLowerInvariant();
            return k != "gruntowa" && k != "sciezka" && k != "ścieżka";
        }

        public static TopoTerrainResult Plan(TopoMapSource map, Options options = null)
        {
            options = options ?? OptionsFrom(map);
            var result = new TopoTerrainResult();
            result.Warnings.AddRange(map.Warnings);
            double extent = Math.Max(1, Math.Max(map.Width, map.Depth));
            int res = ResolutionFor(extent, options.CellSize);
            if (extent / (res - 1) > options.CellSize * 1.01)
                result.Warnings.Add($"Obszar {extent:0} m przy komórce {options.CellSize} m przekracza {MaxResolution} px: komórka {extent / (res - 1):0.##} m.");
            var f = new HeightField(res, extent / (res - 1));
            result.Heights = f;

            // 1. Poziomice i punkty wysokościowe.
            var heightLines = new List<ContourSolver.HeightLine>();
            foreach (var c in map.Layer(TopoLayers.Contours))
            {
                if (!c.HasNumber(TopoLayers.Height)) { result.Warnings.Add("Poziomica bez pola 'wys' pominięta."); continue; }
                double h = c.GetNumber(TopoLayers.Height, 0);
                foreach (var part in c.Parts) heightLines.Add(new ContourSolver.HeightLine(c.Kind == FeatureKind.Polygon ? Closed(part) : part, h));
            }
            foreach (var p in map.Layer(TopoLayers.SpotHeights))
                if (p.HasNumber(TopoLayers.Height)) heightLines.Add(new ContourSolver.HeightLine(new[] { p.Outer[0] }, p.GetNumber(TopoLayers.Height, 0)));
            if (heightLines.Count == 0) result.Warnings.Add("Brak poziomic i punktów wysokościowych: teren płaski.");
            ContourSolver.Solve(f, heightLines, new ContourSolver.Settings { SmoothPasses = options.SmoothPasses });

            // 2. Formy obszarowe: płaskowyże, skały; mapa siły erozji.
            var erosionStrength = new float[res * res];
            for (int i = 0; i < erosionStrength.Length; i++) erosionStrength[i] = 1;
            var rockAreas = new List<List<List<Vec2>>>();
            int noiseSeed = options.Seed * 7919;
            foreach (var a in map.Layer(TopoLayers.AreaForms).Where(x => x.Kind == FeatureKind.Polygon))
            {
                string typ = a.GetText(TopoLayers.Type).ToLowerInvariant();
                double sila = a.GetNumber(TopoLayers.Strength, 1);
                switch (typ)
                {
                    case "plaskowyz": case "płaskowyż": case "wyplaszczenie": case "wypłaszczenie":
                        TerrainSculptor.FlattenPolygon(f, a.Parts, a.HasNumber(TopoLayers.Height) ? a.GetNumber(TopoLayers.Height, 0) : TerrainSculptor.MeanInside(f, a.Parts), 15);
                        break;
                    case "skaly": case "skały":
                        TerrainSculptor.AddNoise(f, a.Parts, 1.5 * sila, noiseSeed++);
                        rockAreas.Add(a.Parts);
                        break;
                    case "erozja":
                        foreach (var (x, y, signed) in TerrainSculptor.CellsNearPolygon(f, a.Parts, 12))
                        {
                            double w = signed <= 0 ? 1 : Geometry2D.Smoothstep(1 - signed / 12);
                            int i = y * res + x;
                            erosionStrength[i] = (float)Math.Max(erosionStrength[i], 1 + (sila * 4 - 1) * w);
                        }
                        break;
                    default:
                        result.Warnings.Add($"Nieznany typ formy obszarowej '{typ}' (erozja, plaskowyz, skaly).");
                        break;
                }
            }

            // 3. Formy naturalne przed erozją: wąwozy, skarpy, rzeki.
            var lineForms = map.Layer(TopoLayers.LineForms).Where(x => x.Kind == FeatureKind.Line).ToList();
            var builtForms = new List<MapFeature>();
            var gullyLines = new List<(List<Vec2> line, double width)>();
            foreach (var lf in lineForms)
            {
                string typ = lf.GetText(TopoLayers.Type).ToLowerInvariant();
                foreach (var part in lf.Parts)
                {
                    switch (typ)
                    {
                        case "wawoz": case "wąwóz":
                        {
                            double w = lf.GetNumber(TopoLayers.Width, 20), d = lf.GetNumber(TopoLayers.Depth, 6);
                            TerrainSculptor.CutChannel(f, part, w, d, 0.15, monotonic: true, profileWindow: 20, natural: true, seed: noiseSeed++);
                            gullyLines.Add((part, w * 0.3));
                            break;
                        }
                        case "skarpa":
                            TerrainSculptor.Escarpment(f, part, lf.GetNumber(TopoLayers.Width, 10), lf.GetNumber(TopoLayers.Height, 0));
                            break;
                        case "nasyp": case "wal": case "wał": case "wykop": case "row": case "rów":
                            builtForms.Add(lf);
                            goto nextFeature;
                        default:
                            result.Warnings.Add($"Nieznany typ formy liniowej '{typ}' (wawoz, row, skarpa, nasyp, wal, wykop).");
                            goto nextFeature;
                    }
                }
                nextFeature:;
            }
            var rivers = map.Layer(TopoLayers.Rivers).Where(x => x.Kind == FeatureKind.Line).ToList();
            var riverProfiles = new Dictionary<List<Vec2>, TerrainSculptor.Profile>();
            foreach (var r in rivers)
                foreach (var part in r.Parts)
                    riverProfiles[part] = TerrainSculptor.CutChannel(f, part, r.GetNumber(TopoLayers.Width, 8), r.GetNumber(TopoLayers.Depth, 1.5), 0.55, monotonic: true, profileWindow: 40);

            // 4. Erozja.
            if (!options.SkipErosion && options.Erosion > 0)
                HydraulicErosion.Erode(f, erosionStrength, options.Erosion, new HydraulicErosion.Settings { Seed = options.Seed });

            // 5. Jeziora i ponowne pogłębienie rzek (erozja mogła je zamulić); lustro wody rzek.
            foreach (var l in map.Layer(TopoLayers.Lakes).Where(x => x.Kind == FeatureKind.Polygon))
                result.Lakes.Add(new LakeSpec { Rings = l.Parts, Level = TerrainSculptor.Lake(f, l.Parts, l.GetNumber(TopoLayers.Depth, 2.5)) });
            foreach (var r in rivers)
            {
                double w = r.GetNumber(TopoLayers.Width, 8), d = r.GetNumber(TopoLayers.Depth, 1.5);
                foreach (var part in r.Parts)
                {
                    riverProfiles.TryGetValue(part, out var first);
                    var prof = TerrainSculptor.CutChannel(f, part, w, d, 0.55, monotonic: true, profileWindow: 40, reuse: first);
                    if (prof == null) continue;
                    // Lustro 0,35 głębokości pod brzegiem; wstęga 0,7 szerokości, żeby brzeg koryta przykrył jej krawędź.
                    var spec = new RiverSpec { Width = w * 0.7 };
                    double[] cum = Geometry2D.CumulativeLengths(part);
                    int steps = Math.Max(1, (int)Math.Ceiling(prof.Length / 4));
                    for (int s = 0; s <= steps; s++)
                    {
                        double along = prof.Length * s / steps;
                        spec.Points.Add(Geometry2D.PointAt(part, cum, along));
                        spec.Levels.Add(prof.At(along) - d * 0.35);
                    }
                    result.Rivers.Add(spec);
                }
            }

            // 6. Budowle ziemne.
            foreach (var bf in builtForms)
            {
                string typ = bf.GetText(TopoLayers.Type).ToLowerInvariant();
                foreach (var part in bf.Parts)
                {
                    switch (typ)
                    {
                        case "nasyp": TerrainSculptor.Embankment(f, part, bf.GetNumber(TopoLayers.Width, 6), bf.GetNumber(TopoLayers.Height, 3), 1.5); break;
                        case "wal": case "wał": TerrainSculptor.Embankment(f, part, bf.GetNumber(TopoLayers.Width, 1.5), bf.GetNumber(TopoLayers.Height, 2), 1.2, 25); break;
                        case "wykop": TerrainSculptor.Cutting(f, part, bf.GetNumber(TopoLayers.Width, 8), bf.GetNumber(TopoLayers.Depth, 4), 1.2); break;
                        default: // rów
                            TerrainSculptor.CutChannel(f, part, bf.GetNumber(TopoLayers.Width, 2.5), bf.GetNumber(TopoLayers.Depth, 1), 0.2, monotonic: false, profileWindow: 15);
                            gullyLines.Add((part, 1.5));
                            break;
                    }
                }
            }

            // 7. Drogi.
            var roads = map.Layer(TopoLayers.Roads).Where(x => x.Kind == FeatureKind.Line).ToList();
            foreach (var road in roads)
            {
                string klasa = road.GetText(TopoLayers.RoadClass, "lokalna");
                double w = road.GetNumber(TopoLayers.Width, RoadWidth(klasa));
                foreach (var part in road.Parts) TerrainSculptor.FlattenRoad(f, part, w, Math.Max(3, w * 0.8));
            }

            // 8. Budynki: wypłaszczenie pod obrysem, bryła od średniej wysokości.
            foreach (var b in map.Layer(TopoLayers.Buildings).Where(x => x.Kind == FeatureKind.Polygon))
            {
                double level = TerrainSculptor.MeanInside(f, b.Parts);
                TerrainSculptor.FlattenPolygon(f, b.Parts, level, 5);
                int floors = (int)Math.Max(1, Math.Round(b.GetNumber(TopoLayers.Floors, 4)));
                double fh = b.GetNumber(TopoLayers.FloorHeight, 2.8);
                result.Buildings.Add(new BuildingSpec
                {
                    Footprint = b.Outer, BaseHeight = level - 0.5, Height = floors * fh + 0.5 + 0.6, Floors = floors,
                    Preset = b.GetText(TopoLayers.Preset),
                });
            }

            f.MinMax(out result.MinHeight, out result.MaxHeight);

            // 9. Powierzchnia i las.
            result.SplatSize = Math.Min(options.MaxSplatSize, Math.Max(16, res - 1));
            var roadMask = BuildSplat(result, map, roads, rockAreas, gullyLines);
            ScatterTrees(result, map, roadMask, options.Seed);

            result.Spawn = SpawnPoint(roads, extent);
            return result;
        }

        private static List<Vec2> Closed(List<Vec2> ring)
        {
            var l = new List<Vec2>(ring);
            if (l.Count > 2) l.Add(l[0]);
            return l;
        }

        private static Vec2 SpawnPoint(List<MapFeature> roads, double extent)
        {
            var first = roads.SelectMany(r => r.Parts).FirstOrDefault(p => p.Count >= 2);
            if (first == null) return new Vec2(extent * 0.5, extent * 0.5);
            double[] cum = Geometry2D.CumulativeLengths(first);
            return Geometry2D.PointAt(first, cum, cum[cum.Length - 1] * 0.5);
        }

        /// <summary>Wagi powierzchni; zwraca maskę dróg (0..1) w pikselach splatu, potrzebną przy sadzeniu lasu.</summary>
        private static float[] BuildSplat(TopoTerrainResult result, TopoMapSource map, List<MapFeature> roads,
            List<List<List<Vec2>>> rockAreas, List<(List<Vec2> line, double width)> gullyLines)
        {
            int a = result.SplatSize;
            var hf = result.Heights;
            var grid = new HeightField(a, hf.Extent / (a - 1)); // tylko geometria pikseli splatu
            var w = new float[a, a, SurfaceLayerCount];
            var roadMask = new float[a * a];
            for (int y = 0; y < a; y++) for (int x = 0; x < a; x++) w[y, x, (int)SurfaceLayer.Grass] = 1;

            void Paint(int x, int y, SurfaceLayer layer, double alpha)
            {
                if (alpha <= 0) return;
                alpha = Math.Min(1, alpha);
                for (int k = 0; k < SurfaceLayerCount; k++) w[y, x, k] *= (float)(1 - alpha);
                w[y, x, (int)layer] += (float)alpha;
            }

            foreach (var forest in map.Layer(TopoLayers.Forest).Where(x => x.Kind == FeatureKind.Polygon))
                foreach (var (x, y, signed) in TerrainSculptor.CellsNearPolygon(grid, forest.Parts, 4))
                    Paint(x, y, SurfaceLayer.ForestFloor, signed <= 0 ? 1 : 1 - signed / 4);

            foreach (var r in map.Layer(TopoLayers.Rivers).Where(x => x.Kind == FeatureKind.Line))
            {
                double hw = r.GetNumber(TopoLayers.Width, 8) * 0.5 + 3;
                foreach (var part in r.Parts)
                    foreach (var hit in TerrainSculptor.CellsNearLine(grid, part, hw)) Paint(hit.X, hit.Y, SurfaceLayer.Dirt, 1 - hit.Distance / hw * 0.5);
            }
            foreach (var l in result.Lakes)
                foreach (var (x, y, signed) in TerrainSculptor.CellsNearPolygon(grid, l.Rings, 4))
                    Paint(x, y, SurfaceLayer.Dirt, signed <= 0 ? 1 : 1 - signed / 4);
            foreach (var (line, width) in gullyLines)
                foreach (var hit in TerrainSculptor.CellsNearLine(grid, line, width)) Paint(hit.X, hit.Y, SurfaceLayer.Dirt, 0.8 * (1 - hit.Distance / width));

            // Skały: strome stoki i obszary skał.
            for (int y = 0; y < a; y++)
                for (int x = 0; x < a; x++)
                {
                    Vec2 p = grid.PositionOf(x, y);
                    int hx = (int)Math.Round(p.X / hf.Cell), hy = (int)Math.Round(p.Y / hf.Cell);
                    double slope = hf.SlopeDegrees(Math.Min(hf.Size - 1, hx), Math.Min(hf.Size - 1, hy));
                    Paint(x, y, SurfaceLayer.Rock, (slope - 30) / 10);
                }
            foreach (var rings in rockAreas)
                foreach (var (x, y, signed) in TerrainSculptor.CellsNearPolygon(grid, rings, 3))
                    Paint(x, y, SurfaceLayer.Rock, signed <= 0 ? 0.85 : 0.85 * (1 - signed / 3));

            foreach (var road in roads)
            {
                string klasa = road.GetText(TopoLayers.RoadClass, "lokalna");
                double hw = road.GetNumber(TopoLayers.Width, RoadWidth(klasa)) * 0.5;
                var layer = IsPaved(klasa) ? SurfaceLayer.Asphalt : SurfaceLayer.Dirt;
                foreach (var part in road.Parts)
                    foreach (var hit in TerrainSculptor.CellsNearLine(grid, part, hw + 1))
                    {
                        double alpha = hit.Distance <= hw ? 1 : 1 - (hit.Distance - hw);
                        Paint(hit.X, hit.Y, layer, alpha);
                        int i = hit.Y * a + hit.X;
                        roadMask[i] = (float)Math.Max(roadMask[i], alpha);
                    }
            }

            // Normalizacja (zaokrąglenia).
            for (int y = 0; y < a; y++)
                for (int x = 0; x < a; x++)
                {
                    double s = 0;
                    for (int k = 0; k < SurfaceLayerCount; k++) s += w[y, x, k];
                    if (s <= 1e-6) { w[y, x, 0] = 1; continue; }
                    for (int k = 0; k < SurfaceLayerCount; k++) w[y, x, k] = (float)(w[y, x, k] / s);
                }
            result.Splat = w;
            return roadMask;
        }

        private static void ScatterTrees(TopoTerrainResult result, TopoMapSource map, float[] roadMask, int seed)
        {
            int a = result.SplatSize;
            double pix = result.Extent / (a - 1);
            var hf = result.Heights;
            var rng = new Random(seed * 31 + 7);
            var rivers = result.Rivers;
            foreach (var forest in map.Layer(TopoLayers.Forest).Where(x => x.Kind == FeatureKind.Polygon))
            {
                double spacing = Math.Max(1.5, forest.GetNumber(TopoLayers.Spacing, 5));
                string typ = forest.GetText(TopoLayers.Type, "mieszany").ToLowerInvariant();
                Geometry2D.Bounds(forest.Outer, out double minX, out double minY, out double maxX, out double maxY);
                for (double gy = minY; gy <= maxY; gy += spacing)
                    for (double gx = minX; gx <= maxX; gx += spacing)
                    {
                        var p = new Vec2(gx + (rng.NextDouble() - 0.5) * spacing * 0.9, gy + (rng.NextDouble() - 0.5) * spacing * 0.9);
                        int kind = typ.StartsWith("igl") ? 0 : typ.StartsWith("li") ? 1 : rng.Next(2);
                        float scale = (float)(0.8 + rng.NextDouble() * 0.45);
                        if (p.X < 0 || p.Y < 0 || p.X > result.Extent || p.Y > result.Extent) continue;
                        if (!Geometry2D.PointInPolygon(forest.Parts, p)) continue;
                        int px = (int)Math.Round(p.X / pix), py = (int)Math.Round(p.Y / pix);
                        if (roadMask[py * a + px] > 0.05) continue;
                        int hx = (int)Math.Round(p.X / hf.Cell), hy = (int)Math.Round(p.Y / hf.Cell);
                        if (hf.SlopeDegrees(hx, hy) > 40) continue;
                        if (result.Lakes.Any(l => Geometry2D.PointInPolygon(l.Rings, p))) continue;
                        if (rivers.Any(r => NearPolyline(r.Points, p, r.Width * 0.5 + 2))) continue;
                        if (result.Buildings.Any(b => Geometry2D.PointInRing(b.Footprint, p) || Geometry2D.DistanceToBoundary(new[] { b.Footprint }, p) < 2.5)) continue;
                        result.Trees.Add(new TreeSpot { Position = p, Kind = kind, Scale = scale });
                    }
            }
        }

        private static bool NearPolyline(List<Vec2> line, Vec2 p, double radius)
        {
            for (int i = 1; i < line.Count; i++)
                if (Geometry2D.DistanceToSegment(p, line[i - 1], line[i], out _) <= radius) return true;
            return false;
        }
    }
}
