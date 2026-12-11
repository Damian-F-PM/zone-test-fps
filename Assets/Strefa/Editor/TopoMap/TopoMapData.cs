using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Strefa.Editor.TopoMap
{
    /// <summary>Punkt na mapie w metrach: X na wschód, Y na północ (w Unity: X i Z).</summary>
    public readonly struct Vec2
    {
        public readonly double X, Y;
        public Vec2(double x, double y) { X = x; Y = y; }
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, double k) => new Vec2(a.X * k, a.Y * k);
        public double Length => Math.Sqrt(X * X + Y * Y);
        public static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
        public static double Cross(Vec2 a, Vec2 b) => a.X * b.Y - a.Y * b.X;
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##})", X, Y);
    }

    public enum FeatureKind { Point, Line, Polygon }

    /// <summary>
    /// Nazwy warstw i pól szablonu mapy (QGIS → GeoJSON). Warstwa to nazwa pliku GeoJSON (albo pole <see cref="LayerField"/>).
    /// Pola liczbowe są opcjonalne, brak = wartość domyślna z <see cref="TopoTerrainPlanner"/>.
    /// </summary>
    public static class TopoLayers
    {
        public const string LayerField = "warstwa";

        public const string Area = "obszar";            // poligon: zasięg terenu; pola: rozdzielczosc, erozja, wygladzanie, ziarno
        public const string Contours = "poziomice";     // linie: wys
        public const string SpotHeights = "punkty_wysokosci"; // punkty: wys
        public const string Rivers = "rzeki";           // linie: szer, gleb (kierunek dowolny, nurt liczony ze spadku)
        public const string Lakes = "wody";             // poligony: gleb
        public const string Roads = "drogi";            // linie: klasa (glowna, lokalna, gruntowa, sciezka), szer
        public const string Buildings = "budynki";      // poligony: pietra, wys_pietra, preset
        public const string Forest = "las";             // poligony: rozstaw, typ (iglasty, lisciasty, mieszany)
        public const string LineForms = "formy_liniowe";    // linie: typ (wawoz, row, skarpa, nasyp, wal, wykop), szer, gleb, wys
        public const string AreaForms = "formy_obszarowe";  // poligony: typ (erozja, plaskowyz, skaly), sila, wys

        public const string Height = "wys";
        public const string Width = "szer";
        public const string Depth = "gleb";
        public const string Type = "typ";
        public const string RoadClass = "klasa";
        public const string Floors = "pietra";
        public const string FloorHeight = "wys_pietra";
        public const string Preset = "preset";
        public const string Spacing = "rozstaw";
        public const string Strength = "sila";
        public const string Resolution = "rozdzielczosc";
        public const string Erosion = "erozja";
        public const string Smoothing = "wygladzanie";
        public const string Seed = "ziarno";
    }

    /// <summary>Jeden obiekt mapy. Linia: każda część to osobna linia. Poligon: pierwsza część to obrys, kolejne to dziury.</summary>
    public sealed class MapFeature
    {
        public string Layer;
        public FeatureKind Kind;
        public List<List<Vec2>> Parts = new List<List<Vec2>>();
        public Dictionary<string, object> Properties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public List<Vec2> Outer => Parts.Count > 0 ? Parts[0] : new List<Vec2>();

        public double GetNumber(string field, double fallback)
        {
            if (!Properties.TryGetValue(field, out object v) || v == null) return fallback;
            switch (v)
            {
                case double d: return double.IsNaN(d) ? fallback : d;
                case bool b: return b ? 1 : 0;
                case string s:
                    s = s.Trim().Replace(',', '.');
                    return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : fallback;
                default: return fallback;
            }
        }

        public bool HasNumber(string field) => !double.IsNaN(GetNumber(field, double.NaN));

        public string GetText(string field, string fallback = "")
        {
            if (!Properties.TryGetValue(field, out object v) || v == null) return fallback;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim();
            return string.IsNullOrEmpty(s) ? fallback : s;
        }
    }

    /// <summary>Mapa: obiekty wszystkich warstw w lokalnym układzie (lewy dolny róg obszaru = (0, 0)).</summary>
    public sealed class TopoMapSource
    {
        public readonly List<MapFeature> Features = new List<MapFeature>();
        /// <summary>Rozmiar obszaru w metrach (od (0,0)).</summary>
        public double Width, Depth;
        /// <summary>Przesunięcie odjęte od współrzędnych pliku (lewy dolny róg obszaru w układzie mapy).</summary>
        public Vec2 Origin;
        /// <summary>Czy współrzędne były w stopniach (eksport GeoJSON w WGS84) i zostały przeliczone na metry.</summary>
        public bool ConvertedFromDegrees;
        public readonly List<string> Warnings = new List<string>();

        public IEnumerable<MapFeature> Layer(string name) =>
            Features.Where(f => string.Equals(f.Layer, name, StringComparison.OrdinalIgnoreCase));

        public MapFeature AreaFeature => Layer(TopoLayers.Area).FirstOrDefault(f => f.Kind == FeatureKind.Polygon);

        /// <summary>
        /// Składa mapę z obiektów wczytanych z plików. Zasięg: poligon warstwy <see cref="TopoLayers.Area"/>, a bez niego
        /// obrys wszystkich obiektów. Współrzędne w stopniach (|x| ≤ 180, |y| ≤ 90, zasięg poniżej stopnia) przelicza na metry.
        /// </summary>
        public static TopoMapSource Build(IEnumerable<MapFeature> features)
        {
            var map = new TopoMapSource();
            map.Features.AddRange(features.Where(f => f.Parts.Count > 0 && f.Parts.All(p => p.Count > 0)));
            if (map.Features.Count == 0) { map.Warnings.Add("Mapa jest pusta."); return map; }

            var all = map.Features.SelectMany(f => f.Parts).SelectMany(p => p).ToList();
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            if (minX >= -180 && maxX <= 180 && minY >= -90 && maxY <= 90 && maxX - minX < 1 && maxY - minY < 1)
            {
                // Mały zasięg w stopniach: rzut równoodległościowy wokół środka (błąd poniżej 0,5% na kilku kilometrach).
                double lon0 = (minX + maxX) * 0.5, lat0 = (minY + maxY) * 0.5;
                double kx = 111320.0 * Math.Cos(lat0 * Math.PI / 180.0), ky = 110540.0;
                foreach (var f in map.Features)
                    for (int i = 0; i < f.Parts.Count; i++)
                        f.Parts[i] = f.Parts[i].Select(p => new Vec2((p.X - lon0) * kx, (p.Y - lat0) * ky)).ToList();
                map.ConvertedFromDegrees = true;
                map.Warnings.Add("Współrzędne w stopniach przeliczone na metry. Lepiej eksportować w układzie projektu (metry).");
            }

            var area = map.AreaFeature;
            IEnumerable<Vec2> extentPoints = area != null ? area.Outer : map.Features.SelectMany(f => f.Parts).SelectMany(p => p);
            if (area == null) map.Warnings.Add("Brak poligonu w warstwie 'obszar': zasięg z obrysu wszystkich obiektów.");
            var ext = extentPoints.ToList();
            double x0 = ext.Min(p => p.X), y0 = ext.Min(p => p.Y);
            map.Width = ext.Max(p => p.X) - x0;
            map.Depth = ext.Max(p => p.Y) - y0;
            map.Origin = new Vec2(x0, y0);
            foreach (var f in map.Features)
                for (int i = 0; i < f.Parts.Count; i++)
                    f.Parts[i] = f.Parts[i].Select(p => p - map.Origin).ToList();
            return map;
        }
    }

    /// <summary>Czyta GeoJSON (FeatureCollection, Feature albo sama geometria) na obiekty mapy.</summary>
    public static class GeoJsonReader
    {
        /// <param name="layerName">Warstwa dla obiektów bez pola <see cref="TopoLayers.LayerField"/> (zwykle nazwa pliku).</param>
        public static List<MapFeature> Read(string json, string layerName)
        {
            var result = new List<MapFeature>();
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) throw new FormatException("GeoJSON: korzeń nie jest obiektem");
            string type = root.TryGetValue("type", out object t) ? t as string : null;
            if (type == "FeatureCollection")
            {
                if (root.TryGetValue("features", out object fs) && fs is List<object> list)
                    foreach (var item in list)
                        if (item is Dictionary<string, object> feature) ReadFeature(feature, layerName, result);
            }
            else if (type == "Feature") ReadFeature(root, layerName, result);
            else ReadGeometry(root, new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase), layerName, result);
            return result;
        }

        private static void ReadFeature(Dictionary<string, object> feature, string layerName, List<MapFeature> result)
        {
            var props = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (feature.TryGetValue("properties", out object p) && p is Dictionary<string, object> pd)
                foreach (var kv in pd) props[kv.Key] = kv.Value;
            string layer = props.TryGetValue(TopoLayers.LayerField, out object l) && l is string ls && ls.Length > 0 ? ls : layerName;
            if (feature.TryGetValue("geometry", out object g) && g is Dictionary<string, object> geometry)
                ReadGeometry(geometry, props, layer, result);
        }

        private static void ReadGeometry(Dictionary<string, object> geometry, Dictionary<string, object> props, string layer, List<MapFeature> result)
        {
            string type = geometry.TryGetValue("type", out object t) ? t as string : null;
            geometry.TryGetValue("coordinates", out object c);
            switch (type)
            {
                case "Point":
                    Add(result, layer, FeatureKind.Point, props, new List<List<Vec2>> { new List<Vec2> { ToPoint(c) } });
                    break;
                case "MultiPoint":
                    foreach (var pt in AsList(c)) Add(result, layer, FeatureKind.Point, props, new List<List<Vec2>> { new List<Vec2> { ToPoint(pt) } });
                    break;
                case "LineString":
                    Add(result, layer, FeatureKind.Line, props, new List<List<Vec2>> { ToLine(c) });
                    break;
                case "MultiLineString":
                    Add(result, layer, FeatureKind.Line, props, AsList(c).Select(ToLine).ToList());
                    break;
                case "Polygon":
                    Add(result, layer, FeatureKind.Polygon, props, AsList(c).Select(ToRing).ToList());
                    break;
                case "MultiPolygon":
                    foreach (var poly in AsList(c)) Add(result, layer, FeatureKind.Polygon, props, AsList(poly).Select(ToRing).ToList());
                    break;
                case "GeometryCollection":
                    if (geometry.TryGetValue("geometries", out object gs))
                        foreach (var g in AsList(gs))
                            if (g is Dictionary<string, object> gd) ReadGeometry(gd, props, layer, result);
                    break;
            }
        }

        private static void Add(List<MapFeature> result, string layer, FeatureKind kind, Dictionary<string, object> props, List<List<Vec2>> parts)
        {
            parts.RemoveAll(p => p.Count == 0);
            if (parts.Count == 0) return;
            var f = new MapFeature { Layer = layer, Kind = kind, Parts = parts };
            foreach (var kv in props) f.Properties[kv.Key] = kv.Value;
            result.Add(f);
        }

        private static List<object> AsList(object o) => o as List<object> ?? new List<object>();

        private static Vec2 ToPoint(object o)
        {
            var l = AsList(o);
            if (l.Count < 2 || !(l[0] is double x) || !(l[1] is double y)) throw new FormatException("GeoJSON: zły punkt");
            return new Vec2(x, y);
        }

        private static List<Vec2> ToLine(object o) => AsList(o).Select(ToPoint).ToList();

        /// <summary>Pierścień bez powtórzonego ostatniego punktu.</summary>
        private static List<Vec2> ToRing(object o)
        {
            var ring = ToLine(o);
            if (ring.Count > 1 && ring[0].X == ring[ring.Count - 1].X && ring[0].Y == ring[ring.Count - 1].Y) ring.RemoveAt(ring.Count - 1);
            return ring;
        }
    }
}
