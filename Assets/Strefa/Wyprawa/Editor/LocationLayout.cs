using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Układ lokacji na terenie z mapy, bez typów edytora (testy EditMode): wyjścia wzdłuż skraju mapy, miejsce wejścia na drodze przy
    /// krawędzi, wybór budynku kuriera i miejsca przy jego ścianie, pętla patrolu wokół osiedla. Współrzędne mapy: x na wschód,
    /// y na północ (w scenie z), róg mapy w (0, 0), kwadrat o boku <c>extent</c>.
    /// </summary>
    public static class LocationLayout
    {
        /// <summary>Preset bloków osiedla na mapie (warstwa budynki, pole preset).</summary>
        public const string BlockPreset = "blok_wielka_plyta";

        /// <summary>Prostokąt wyjścia: środek i pół-wymiary (x, y mapy).</summary>
        public struct Strip
        {
            public string Name;
            public Vector2 Center;
            public Vector2 HalfExtents;

            public bool Contains(Vector2 p) =>
                Mathf.Abs(p.x - Center.x) <= HalfExtents.x && Mathf.Abs(p.y - Center.y) <= HalfExtents.y;
        }

        /// <summary>Punkt i kierunek (jednostkowy, w poziomie).</summary>
        public struct Placement
        {
            public Vector2 Position;
            public Vector2 Facing;
        }

        /// <summary>Cztery pasy szerokości <paramref name="width"/> wzdłuż krawędzi mapy, w jej obrębie (narożniki należą do dwóch pasów).</summary>
        public static List<Strip> EdgeExits(float extent, float width)
        {
            float h = width / 2f, e = extent / 2f;
            return new List<Strip>
            {
                new Strip { Name = "Zachod", Center = new Vector2(h, e), HalfExtents = new Vector2(h, e) },
                new Strip { Name = "Wschod", Center = new Vector2(extent - h, e), HalfExtents = new Vector2(h, e) },
                new Strip { Name = "Poludnie", Center = new Vector2(e, h), HalfExtents = new Vector2(e, h) },
                new Strip { Name = "Polnoc", Center = new Vector2(e, extent - h), HalfExtents = new Vector2(e, h) },
            };
        }

        public static bool InsideAny(IEnumerable<Strip> strips, Vector2 p)
        {
            foreach (var s in strips) if (s.Contains(p)) return true;
            return false;
        }

        /// <summary>
        /// Wejście do lokacji z drogi, która dochodzi do krawędzi mapy (koniec bliżej niż <paramref name="edgeTolerance"/> od brzegu):
        /// punkt <paramref name="inset"/> m wzdłuż drogi od tego końca, przodem w głąb drogi. Spośród kandydatów najbliższy celowi
        /// <paramref name="objective"/>, ale nie bliżej niż <paramref name="minDistance"/> (gdy żaden nie spełnia: najdalszy).
        /// False, gdy żadna droga nie dochodzi do krawędzi.
        /// </summary>
        public static bool EdgeRoadSpawn(IEnumerable<IList<Vector2>> roads, float extent, float inset, float edgeTolerance,
            Vector2 objective, float minDistance, out Placement spawn)
        {
            spawn = default;
            bool found = false, foundFar = false;
            float best = float.MaxValue, farthest = -1f;
            Placement far = default;
            foreach (var road in roads)
            {
                if (road == null || road.Count < 2) continue;
                for (int end = 0; end < 2; end++)
                {
                    var line = new List<Vector2>(road);
                    if (end == 1) line.Reverse();
                    if (EdgeDistance(line[0], extent) > edgeTolerance) continue;
                    var p = Along(line, inset, out var dir);
                    float d = Vector2.Distance(p, objective);
                    var candidate = new Placement { Position = p, Facing = dir };
                    if (d >= minDistance && d < best) { best = d; spawn = candidate; found = true; }
                    if (d > farthest) { farthest = d; far = candidate; foundFar = true; }
                }
            }
            if (!found && foundFar) { spawn = far; found = true; }
            return found;
        }

        /// <summary>Odległość punktu od najbliższej krawędzi mapy.</summary>
        public static float EdgeDistance(Vector2 p, float extent) =>
            Mathf.Min(Mathf.Min(p.x, extent - p.x), Mathf.Min(p.y, extent - p.y));

        /// <summary>Punkt <paramref name="distance"/> m wzdłuż linii od jej początku i kierunek odcinka w tym miejscu (koniec linii, gdy krótsza).</summary>
        public static Vector2 Along(IList<Vector2> line, float distance, out Vector2 direction)
        {
            direction = (line[1] - line[0]).normalized;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                var seg = line[i + 1] - line[i];
                float len = seg.magnitude;
                if (len < 1e-4f) continue;
                direction = seg / len;
                if (distance <= len) return line[i] + direction * distance;
                distance -= len;
            }
            return line[line.Count - 1];
        }

        /// <summary>
        /// Budynek kuriera: spośród bloków osiedla (<see cref="BlockPreset"/>) najdalszy od <paramref name="from"/> (wejścia gracza),
        /// żeby droga do celu prowadziła przez osiedle. Remis: niższy indeks. −1: brak bloków.
        /// </summary>
        public static int ChooseCourierBuilding(IList<IList<Vector2>> rings, IList<string> presets, Vector2 from)
        {
            int best = -1;
            float bestDistance = -1f;
            for (int i = 0; i < rings.Count; i++)
            {
                if (presets[i] != BlockPreset || rings[i] == null || rings[i].Count < 3) continue;
                float d = Vector2.Distance(Centroid(rings[i]), from);
                if (d > bestDistance + 1e-3f) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Miejsce przy ścianie budynku <paramref name="ring"/>: środek ściany zwróconej najbardziej w stronę <paramref name="toward"/>,
        /// odsunięty o <paramref name="offset"/> m na zewnątrz (w pasie wypłaszczenia wokół budynku); przodem od ściany. Ściana,
        /// przed którą punkt wpadłby w inny budynek z <paramref name="obstacles"/>, jest pomijana.
        /// </summary>
        public static Placement BesideWall(IList<Vector2> ring, Vector2 toward, float offset, IList<IList<Vector2>> obstacles)
        {
            var c = Centroid(ring);
            var to = (toward - c).normalized;
            bool ccw = SignedArea(ring) > 0f;
            var walls = new List<(float score, Placement place)>();
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                var edge = b - a;
                if (edge.sqrMagnitude < 1e-4f) continue;
                // Przeciwnie do wskazówek zegara (x wschód, y północ): zewnątrz po prawej od krawędzi.
                var outward = ccw ? new Vector2(edge.y, -edge.x).normalized : new Vector2(-edge.y, edge.x).normalized;
                var p = (a + b) / 2f + outward * offset;
                walls.Add((Vector2.Dot(outward, to), new Placement { Position = p, Facing = outward }));
            }
            walls.Sort((x, y) => y.score.CompareTo(x.score));
            foreach (var w in walls)
            {
                bool blocked = PointInRing(ring, w.place.Position);
                if (obstacles != null)
                    foreach (var o in obstacles)
                        if (o != null && o != ring && PointInRing(o, w.place.Position)) { blocked = true; break; }
                if (!blocked) return w.place;
            }
            return walls.Count > 0 ? walls[0].place : new Placement { Position = c, Facing = Vector2.up };
        }

        /// <summary>
        /// Pętla patrolu wokół budynków <paramref name="rings"/>: narożniki i środki boków prostokąta otaczającego, poszerzonego
        /// o <paramref name="margin"/> m, przeciwnie do wskazówek zegara od narożnika południowo-zachodniego. Punkty poza budynkami.
        /// </summary>
        public static List<Vector2> PatrolLoop(IList<IList<Vector2>> rings, float margin)
        {
            Bounds(rings, out var min, out var max);
            min -= new Vector2(margin, margin);
            max += new Vector2(margin, margin);
            var mid = (min + max) / 2f;
            var loop = new List<Vector2>
            {
                min, new Vector2(mid.x, min.y), new Vector2(max.x, min.y), new Vector2(max.x, mid.y),
                max, new Vector2(mid.x, max.y), new Vector2(min.x, max.y), new Vector2(min.x, mid.y),
            };
            loop.RemoveAll(p => { foreach (var r in rings) if (PointInRing(r, p)) return true; return false; });
            return loop;
        }

        /// <summary>Pętla zaczynająca się od punktu <paramref name="start"/> (kolejność bez zmian).</summary>
        public static List<Vector2> Rotate(IList<Vector2> loop, int start)
        {
            var result = new List<Vector2>(loop.Count);
            for (int i = 0; i < loop.Count; i++) result.Add(loop[(start + i) % loop.Count]);
            return result;
        }

        public static int NearestIndex(IList<Vector2> points, Vector2 p)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float d = (points[i] - p).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        public static void Bounds(IEnumerable<IList<Vector2>> rings, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            foreach (var r in rings)
                foreach (var p in r)
                {
                    min = new Vector2(Mathf.Min(min.x, p.x), Mathf.Min(min.y, p.y));
                    max = new Vector2(Mathf.Max(max.x, p.x), Mathf.Max(max.y, p.y));
                }
        }

        /// <summary>Środek wierzchołków (pierścień GeoJSON może powtarzać pierwszy punkt na końcu: pomijany).</summary>
        public static Vector2 Centroid(IList<Vector2> ring)
        {
            int n = ring.Count;
            if (n > 1 && ring[0] == ring[n - 1]) n--;
            var sum = Vector2.zero;
            for (int i = 0; i < n; i++) sum += ring[i];
            return n > 0 ? sum / n : Vector2.zero;
        }

        public static float SignedArea(IList<Vector2> ring)
        {
            float a = 0f;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 p = ring[i], q = ring[(i + 1) % ring.Count];
                a += p.x * q.y - q.x * p.y;
            }
            return a / 2f;
        }

        public static bool PointInRing(IList<Vector2> ring, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vector2 a = ring[i], b = ring[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
    }
}
