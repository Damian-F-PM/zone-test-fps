using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>Proste narzędzie do składania siatek: listy wierzchołków, normalnych i trójkątów.</summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
            for (int k = 0; k < 4; k++) Normals.Add(normal);
            Triangles.Add(i); Triangles.Add(i + 1); Triangles.Add(i + 2);
            Triangles.Add(i); Triangles.Add(i + 2); Triangles.Add(i + 3);
        }

        /// <summary>Prostopadłościan o środku <paramref name="center"/> i osiach (półwymiary w długości wektorów).</summary>
        public void Box(Vector3 center, Vector3 x, Vector3 y, Vector3 z)
        {
            Vector3 P(float a, float b, float c) => center + x * a + y * b + z * c;
            Vector3 nx = x.normalized, ny = y.normalized, nz = z.normalized;
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), nx);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), -nx);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), ny);
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), -ny);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), nz);
            Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), -nz);
        }

        public void Append(MeshData other)
        {
            int o = Vertices.Count;
            Vertices.AddRange(other.Vertices);
            Normals.AddRange(other.Normals);
            foreach (var t in other.Triangles) Triangles.Add(t + o);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (Vertices.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(Vertices);
            m.SetNormals(Normals);
            m.SetTriangles(Triangles, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>
    /// Siatki opasek po obrysie z <see cref="StrapSection"/>: trytytka (pasek, zamek, ucięta końcówka), stalowa trytytka,
    /// opaska ślimakowa (pasek, obudowa ze śrubą) i taśma (kilka zwojów po spirali, poszarpany koniec). Low-poly, liczone raz przy montażu.
    /// Do tego proste bryły obrotowe (latarka) i rurka (kabel).
    /// </summary>
    public static class StrapMeshBuilder
    {
        /// <param name="headDirection">Kierunek w przekroju, w którą stronę ma wypaść zamek trytytki / obudowa opaski.</param>
        /// <param name="seed">Ziarno drobnych różnic (taśma, obrót zamka), żeby dwie opaski nie były identyczne.</param>
        public static MeshData Build(Loop2D loop, SectionFrame frame, FastenerSpec spec, Vector2 headDirection, int seed)
        {
            var data = new MeshData();
            if (loop == null || loop.Count < 2) return data;
            if (spec.Kind == FastenerKind.Tape) { Tape(data, loop, frame, spec, seed); return data; }

            Band(data, loop, frame, spec.Width * 0.5f, spec.Thickness, 0f, closed: true, turns: 1f, axialDrift: 0f, seed: seed);
            int head = HeadIndex(loop, headDirection);
            Vector3 p = frame.To3D(loop.Points[head]);
            Vector3 n = frame.Direction3D(loop.Normals[head]).normalized;
            Vector3 t = Vector3.Cross(frame.Axis, n).normalized; // styczna (kierunek obiegu)
            Vector3 a = frame.Axis;
            switch (spec.Kind)
            {
                case FastenerKind.HoseClamp:
                    data.Box(p + n * (spec.Thickness + 0.0035f), n * 0.0035f, t * 0.007f, a * (spec.Width * 0.5f + 0.0015f));
                    data.Box(p + n * (spec.Thickness + 0.0085f), n * 0.002f, t * 0.008f, a * 0.002f);
                    break;
                case FastenerKind.ScrewClamp:
                    // Dwa ucha obejmy i śruba przez nie (zacisk szyny).
                    data.Box(p + n * (spec.Thickness + 0.004f) + t * 0.0032f, n * 0.004f, t * 0.0016f, a * spec.Width * 0.5f);
                    data.Box(p + n * (spec.Thickness + 0.004f) - t * 0.0032f, n * 0.004f, t * 0.0016f, a * spec.Width * 0.5f);
                    data.Box(p + n * (spec.Thickness + 0.005f), n * 0.0018f, t * 0.0075f, a * 0.0018f);
                    break;
                case FastenerKind.SteelZipTie:
                    data.Box(p + n * (spec.Thickness + 0.0015f), n * 0.0015f, t * 0.003f, a * (spec.Width * 0.5f + 0.0005f));
                    data.Box(p + n * (spec.Thickness + 0.0012f) + t * 0.008f, n * spec.Thickness, t * 0.005f, a * spec.Width * 0.5f);
                    break;
                default:
                    data.Box(p + n * (spec.Thickness + 0.0028f), n * 0.0028f, t * 0.0035f, a * (spec.Width * 0.5f + 0.0008f));
                    // Ucięta końcówka wychodzi z zamka stycznie, długość trochę inna przy każdej opasce.
                    float tail = 0.004f + 0.006f * Hash(seed, 7);
                    data.Box(p + n * (spec.Thickness + 0.0045f) + t * (0.0035f + tail), n * spec.Thickness * 0.5f, t * tail, a * spec.Width * 0.5f);
                    break;
            }
            return data;
        }

        /// <summary>Punkt pętli najdalej w danym kierunku (tam siedzi zamek).</summary>
        public static int HeadIndex(Loop2D loop, Vector2 direction)
        {
            int best = 0;
            float bestDot = float.NegativeInfinity;
            for (int i = 0; i < loop.Count; i++)
            {
                float d = Vector2.Dot(loop.Normals[i], direction);
                if (d > bestDot) { bestDot = d; best = i; }
            }
            return best;
        }

        private static void Tape(MeshData data, Loop2D loop, SectionFrame frame, FastenerSpec spec, int seed)
        {
            float turns = spec.Turns + (Hash(seed, 3) - 0.5f) * 0.6f;
            Band(data, loop, frame, spec.Width * 0.5f, spec.Thickness, 0f, closed: false, turns: turns,
                axialDrift: spec.Width * 0.15f, seed: seed);
        }

        /// <summary>
        /// Pasek wzdłuż pętli: prostokątny przekrój (szerokość wzdłuż osi, grubość na zewnątrz). Dla taśmy otwarty,
        /// po spirali (<paramref name="turns"/> zwojów, każdy zwój o grubość dalej), z lekkim dryfem wzdłuż osi.
        /// </summary>
        public static void Band(MeshData data, Loop2D loop, SectionFrame frame, float halfWidth, float thickness, float baseOffset,
            bool closed, float turns, float axialDrift, int seed)
        {
            int n = loop.Count;
            int samples = closed ? n : Mathf.Max(2, Mathf.CeilToInt(n * turns) + 1);
            var inner = new Vector3[samples];
            var outer = new Vector3[samples];
            var normals = new Vector3[samples];
            var widths = new float[samples];
            var shifts = new float[samples];
            for (int s = 0; s < samples; s++)
            {
                int i = s % n;
                float lap = closed ? 0f : (float)s / n;
                float offset = baseOffset + thickness * Mathf.Floor(lap) + thickness * (lap - Mathf.Floor(lap));
                Vector3 nn = frame.Direction3D(loop.Normals[i]).normalized;
                normals[s] = nn;
                inner[s] = frame.To3D(loop.Points[i]) + nn * offset;
                outer[s] = inner[s] + nn * thickness;
                float w = halfWidth;
                // Poszarpany koniec taśmy: ostatnie próbki trochę węższe i szersze.
                if (!closed && s >= samples - 3) w *= 0.85f + 0.3f * Hash(seed, s);
                widths[s] = w;
                shifts[s] = closed ? 0f : axialDrift * (lap / Mathf.Max(0.01f, turns) - 0.5f) + axialDrift * 0.3f * Mathf.Sin(lap * 6.283f);
            }
            Vector3 a = frame.Axis;
            int segments = closed ? samples : samples - 1;
            for (int s = 0; s < segments; s++)
            {
                int k = (s + 1) % samples;
                Vector3 aS = a * shifts[s], aK = a * shifts[k];
                Vector3 wS = a * widths[s], wK = a * widths[k];
                Vector3 nAvg = (normals[s] + normals[k]).normalized;
                // Zewnętrzna, wewnętrzna i dwie boczne ścianki.
                data.Quad(outer[s] + aS - wS, outer[s] + aS + wS, outer[k] + aK + wK, outer[k] + aK - wK, nAvg);
                data.Quad(inner[k] + aK - wK, inner[k] + aK + wK, inner[s] + aS + wS, inner[s] + aS - wS, -nAvg);
                data.Quad(inner[s] + aS + wS, inner[k] + aK + wK, outer[k] + aK + wK, outer[s] + aS + wS, a);
                data.Quad(outer[s] + aS - wS, outer[k] + aK - wK, inner[k] + aK - wK, inner[s] + aS - wS, -a);
            }
        }

        /// <summary>Bryła obrotowa wokół lokalnej osi +Z: profil (z, promień) od tyłu do przodu, z zaślepkami. Np. latarka.</summary>
        public static MeshData Lathe(IReadOnlyList<Vector2> profile, int sides = 12)
        {
            var data = new MeshData();
            if (profile.Count < 2) return data;
            Vector3 Ring(float z, float r, int k)
            {
                float a = k * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }
            for (int p = 0; p + 1 < profile.Count; p++)
            {
                Vector2 c0 = profile[p], c1 = profile[p + 1];
                for (int k = 0; k < sides; k++)
                {
                    float am = (k + 0.5f) * Mathf.PI * 2f / sides;
                    var radial = new Vector3(Mathf.Cos(am), Mathf.Sin(am), 0f);
                    var slope = new Vector2(c1.x - c0.x, c1.y - c0.y);
                    Vector3 normal = (radial * slope.x - Vector3.forward * slope.y).normalized;
                    if (normal.sqrMagnitude < 0.5f) normal = radial;
                    data.Quad(Ring(c0.x, c0.y, k), Ring(c1.x, c1.y, k), Ring(c1.x, c1.y, k + 1), Ring(c0.x, c0.y, k + 1), normal);
                }
            }
            Cap(data, profile[0], sides, -1f);
            Cap(data, profile[profile.Count - 1], sides, 1f);
            return data;
        }

        /// <summary>Otwarta rura wokół osi +Z (tubus kolimatora): ścianka zewnętrzna, wewnętrzna i pierścienie na końcach.</summary>
        public static MeshData OpenTube(float z0, float z1, float outer, float inner, int sides = 20)
        {
            var data = new MeshData();
            Vector3 Ring(float z, float r, int k)
            {
                float a = k * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }
            for (int k = 0; k < sides; k++)
            {
                float am = (k + 0.5f) * Mathf.PI * 2f / sides;
                var radial = new Vector3(Mathf.Cos(am), Mathf.Sin(am), 0f);
                data.Quad(Ring(z0, outer, k), Ring(z1, outer, k), Ring(z1, outer, k + 1), Ring(z0, outer, k + 1), radial);
                data.Quad(Ring(z0, inner, k + 1), Ring(z1, inner, k + 1), Ring(z1, inner, k), Ring(z0, inner, k), -radial);
                data.Quad(Ring(z0, outer, k + 1), Ring(z0, outer, k), Ring(z0, inner, k), Ring(z0, inner, k + 1), Vector3.back);
                data.Quad(Ring(z1, outer, k), Ring(z1, outer, k + 1), Ring(z1, inner, k + 1), Ring(z1, inner, k), Vector3.forward);
            }
            return data;
        }

        /// <summary>Płaski krążek w płaszczyźnie XY o normalnej −Z (zwrócony do tyłu, do oka), UV od 0 do 1 na średnicy.</summary>
        public static Mesh Disk(float radius, int sides = 32)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var normals = new List<Vector3> { Vector3.back };
            var tris = new List<int>();
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                verts.Add(new Vector3(d.x * radius, d.y * radius, 0f));
                // Patrząc od tyłu (+Z w głąb) prawo ekranu to +X: obraz z kamery bez odbicia.
                uv.Add(new Vector2(0.5f + d.x * 0.5f, 0.5f + d.y * 0.5f));
                normals.Add(Vector3.back);
            }
            for (int k = 0; k < sides; k++) { tris.Add(0); tris.Add(2 + k); tris.Add(1 + k); }
            var mesh = new Mesh { name = "Disk" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Cap(MeshData data, Vector2 at, int sides, float sign)
        {
            int c = data.Vertices.Count;
            var normal = Vector3.forward * sign;
            data.Vertices.Add(new Vector3(0f, 0f, at.x)); data.Normals.Add(normal);
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                data.Vertices.Add(new Vector3(Mathf.Cos(a) * at.y, Mathf.Sin(a) * at.y, at.x));
                data.Normals.Add(normal);
            }
            for (int k = 0; k < sides; k++)
            {
                if (sign > 0f) { data.Triangles.Add(c); data.Triangles.Add(c + 1 + k); data.Triangles.Add(c + 2 + k); }
                else { data.Triangles.Add(c); data.Triangles.Add(c + 2 + k); data.Triangles.Add(c + 1 + k); }
            }
        }

        /// <summary>Rurka o promieniu <paramref name="radius"/> wzdłuż łamanej (kabel włącznika).</summary>
        public static MeshData Tube(IReadOnlyList<Vector3> path, float radius, int sides = 6)
        {
            var data = new MeshData();
            if (path.Count < 2) return data;
            Vector3 prevUp = Vector3.up;
            var rings = new List<Vector3[]>();
            var ringNormals = new List<Vector3[]>();
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 dir = (i + 1 < path.Count ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
                if (i > 0 && i + 1 < path.Count) dir = (path[i + 1] - path[i - 1]).normalized;
                Vector3 side = Vector3.Cross(dir, prevUp);
                if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(dir, Vector3.right);
                side.Normalize();
                Vector3 up = Vector3.Cross(side, dir).normalized;
                prevUp = up;
                var ring = new Vector3[sides];
                var rn = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    rn[k] = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    ring[k] = path[i] + rn[k] * radius;
                }
                rings.Add(ring);
                ringNormals.Add(rn);
            }
            for (int i = 0; i + 1 < rings.Count; i++)
                for (int k = 0; k < sides; k++)
                {
                    int k1 = (k + 1) % sides;
                    var normal = (ringNormals[i][k] + ringNormals[i][k1] + ringNormals[i + 1][k] + ringNormals[i + 1][k1]).normalized;
                    data.Quad(rings[i][k], rings[i][k1], rings[i + 1][k1], rings[i + 1][k], normal);
                }
            return data;
        }

        /// <summary>Deterministyczna liczba 0..1 z ziarna i indeksu.</summary>
        public static float Hash(int seed, int index)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u + (uint)index * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
