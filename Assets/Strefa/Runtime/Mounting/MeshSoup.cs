using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>
    /// Trójkąty kilku siatek w jednym układzie (np. broni). Przekrój płaszczyzną liczony z przecięć krawędzi trójkątów,
    /// a nie z samych wierzchołków: długie ścianki (lufa, łoże, szyna) bez wierzchołków w miejscu opaski też się liczą,
    /// więc opaska obejmuje prawdziwy kształt, a nie wchodzi w bryłę.
    /// </summary>
    public sealed class MeshSoup
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public bool IsEmpty => Triangles.Count == 0;

        public void Add(Mesh mesh, Matrix4x4 toSpace)
        {
            if (mesh == null || !mesh.isReadable) return;
            int o = Vertices.Count;
            foreach (var v in mesh.vertices) Vertices.Add(toSpace.MultiplyPoint3x4(v));
            foreach (var t in mesh.triangles) Triangles.Add(t + o);
        }

        public void Add(MeshData data, Matrix4x4 toSpace)
        {
            int o = Vertices.Count;
            foreach (var v in data.Vertices) Vertices.Add(toSpace.MultiplyPoint3x4(v));
            foreach (var t in data.Triangles) Triangles.Add(t + o);
        }

        public void Add(MeshSoup other)
        {
            int o = Vertices.Count;
            Vertices.AddRange(other.Vertices);
            foreach (var t in other.Triangles) Triangles.Add(t + o);
        }

        /// <summary>Wszystkie siatki pod <paramref name="root"/> we współrzędnych <paramref name="space"/>.</summary>
        public static MeshSoup From(Transform space, Transform root)
        {
            var soup = new MeshSoup();
            if (root == null) return soup;
            var toSpace = space.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                soup.Add(mf.sharedMesh, toSpace * mf.transform.localToWorldMatrix);
            return soup;
        }

        /// <summary>Trójkąty, które choć jednym wierzchołkiem leżą w pasie [from, to] wzdłuż osi i do <paramref name="radius"/> od niej.</summary>
        public MeshSoup Near(SectionFrame frame, float from, float to, float radius)
        {
            var result = new MeshSoup();
            var map = new Dictionary<int, int>();
            float r2 = radius * radius;
            for (int i = 0; i + 2 < Triangles.Count; i += 3)
            {
                bool keep = false;
                float minA = float.MaxValue, maxA = float.MinValue;
                for (int k = 0; k < 3; k++)
                {
                    var p = Vertices[Triangles[i + k]];
                    float a = frame.Along(p);
                    minA = Mathf.Min(minA, a); maxA = Mathf.Max(maxA, a);
                    if (frame.To2D(p).sqrMagnitude <= r2) keep = true;
                }
                if (!keep || maxA < from || minA > to) continue;
                for (int k = 0; k < 3; k++)
                {
                    int src = Triangles[i + k];
                    if (!map.TryGetValue(src, out int dst))
                    {
                        dst = result.Vertices.Count;
                        result.Vertices.Add(Vertices[src]);
                        map[src] = dst;
                    }
                    result.Triangles.Add(dst);
                }
            }
            return result;
        }

        /// <summary>
        /// Punkty przekroju w pasie szerokości 2 × <paramref name="halfWidth"/>: przecięcia krawędzi z płaszczyznami
        /// na początku, w środku i na końcu pasa oraz wierzchołki wewnątrz pasa (w 2D przekroju).
        /// </summary>
        public List<Vector2> Section(SectionFrame frame, float halfWidth)
        {
            var result = new List<Vector2>();
            int planes = halfWidth > 1e-5f ? 3 : 1;
            for (int i = 0; i + 2 < Triangles.Count; i += 3)
            {
                var a = Vertices[Triangles[i]];
                var b = Vertices[Triangles[i + 1]];
                var c = Vertices[Triangles[i + 2]];
                float da = frame.Along(a), db = frame.Along(b), dc = frame.Along(c);
                for (int k = 0; k < planes; k++)
                {
                    float s = planes == 1 ? 0f : (k - 1) * halfWidth;
                    Cut(a, b, da - s, db - s, frame, result);
                    Cut(b, c, db - s, dc - s, frame, result);
                    Cut(c, a, dc - s, da - s, frame, result);
                }
            }
            foreach (var v in Vertices)
                if (Mathf.Abs(frame.Along(v)) <= halfWidth) result.Add(frame.To2D(v));
            return result;
        }

        private static void Cut(Vector3 p, Vector3 q, float dp, float dq, SectionFrame frame, List<Vector2> into)
        {
            if ((dp > 0f) == (dq > 0f) || Mathf.Approximately(dp, dq)) return;
            float t = dp / (dp - dq);
            into.Add(frame.To2D(Vector3.Lerp(p, q, t)));
        }

        /// <summary>
        /// Gęsta chmura punktów powierzchni w pasie [from, to]: wierzchołki i przecięcia krawędzi z płaszczyznami co
        /// <paramref name="step"/> (3D). Dla kodu, który liczy na punktach (dosunięcie przedmiotu, kabel), a nie na zupie.
        /// </summary>
        public List<Vector3> SurfacePoints(SectionFrame frame, float from, float to, float step)
        {
            var result = new List<Vector3>();
            foreach (var v in Vertices)
            {
                float a = frame.Along(v);
                if (a >= from && a <= to) result.Add(v);
            }
            if (step <= 1e-5f) return result;
            for (int i = 0; i + 2 < Triangles.Count; i += 3)
            {
                var p = Vertices[Triangles[i]];
                var q = Vertices[Triangles[i + 1]];
                var r = Vertices[Triangles[i + 2]];
                float dp = frame.Along(p), dq = frame.Along(q), dr = frame.Along(r);
                float lo = Mathf.Max(from, Mathf.Min(dp, Mathf.Min(dq, dr)));
                float hi = Mathf.Min(to, Mathf.Max(dp, Mathf.Max(dq, dr)));
                for (float s = Mathf.Ceil(lo / step) * step; s <= hi; s += step)
                {
                    Cut3(p, q, dp - s, dq - s, result);
                    Cut3(q, r, dq - s, dr - s, result);
                    Cut3(r, p, dr - s, dp - s, result);
                }
            }
            return result;
        }

        private static void Cut3(Vector3 p, Vector3 q, float dp, float dq, List<Vector3> into)
        {
            if ((dp > 0f) == (dq > 0f) || Mathf.Approximately(dp, dq)) return;
            into.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
        }

        /// <summary>Otoczka wypukła przekroju (pusta, gdy płaszczyzna nic nie tnie).</summary>
        public List<Vector2> Hull(SectionFrame frame, float halfWidth) => Hull2D.Compute(Section(frame, halfWidth));

        /// <summary>Obrys opaski wokół przekroju tej zupy i dodatkowych punktów (np. bryły przedmiotu); null = pusto.</summary>
        public Loop2D Loop(SectionFrame frame, float halfWidth, float clearance, IReadOnlyList<Vector3> extra = null)
        {
            var pts = Section(frame, halfWidth);
            if (extra != null) pts.AddRange(StrapSection.Slice(extra, frame, halfWidth));
            var hull = Hull2D.Compute(pts);
            return hull.Count == 0 ? null : Hull2D.Inflate(hull, clearance);
        }
    }
}
