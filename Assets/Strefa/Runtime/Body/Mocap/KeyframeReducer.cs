using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body.Mocap
{
    /// <summary>
    /// Wybór klatek kluczowych z gęstego nagrania (Douglas–Peucker po czasie): zostają te, bez których interpolacja
    /// odjechałaby od nagrania o więcej niż tolerancja położenia, obrotu albo zgięcia palców.
    /// </summary>
    public static class KeyframeReducer
    {
        public struct Tolerance
        {
            public float Position;    // m
            public float Rotation;    // stopnie
            public float FingerCurl;  // stopnie

            public static Tolerance Default => new Tolerance { Position = 0.005f, Rotation = 3f, FingerCurl = 6f };
        }

        public static List<HandKeyframe> Reduce(IReadOnlyList<HandKeyframe> dense, Tolerance tol)
        {
            var result = new List<HandKeyframe>();
            if (dense == null || dense.Count == 0) return result;
            if (dense.Count <= 2) { result.AddRange(dense); return result; }
            var keep = new bool[dense.Count];
            keep[0] = keep[dense.Count - 1] = true;
            Split(dense, 0, dense.Count - 1, tol, keep);
            for (int i = 0; i < dense.Count; i++) if (keep[i]) result.Add(dense[i]);
            return result;
        }

        private static void Split(IReadOnlyList<HandKeyframe> d, int a, int b, Tolerance tol, bool[] keep)
        {
            if (b - a < 2) return;
            int worst = -1; float worstScore = 1f;
            for (int i = a + 1; i < b; i++)
            {
                float u = Mathf.InverseLerp(d[a].Time, d[b].Time, d[i].Time);
                float pos = Vector3.Distance(Vector3.Lerp(d[a].Position, d[b].Position, u), d[i].Position) / tol.Position;
                float rot = Quaternion.Angle(Quaternion.Slerp(d[a].Rotation, d[b].Rotation, u), d[i].Rotation) / tol.Rotation;
                float fin = FingerError(d[a].Fingers, d[b].Fingers, d[i].Fingers, u) / tol.FingerCurl;
                float score = Mathf.Max(pos, Mathf.Max(rot, fin));
                if (score > worstScore) { worstScore = score; worst = i; }
            }
            if (worst < 0) return;
            keep[worst] = true;
            Split(d, a, worst, tol, keep);
            Split(d, worst, b, tol, keep);
        }

        private static float FingerError(HandPose a, HandPose b, HandPose x, float u)
        {
            if (a == null || b == null || x == null) return 0f;
            var m = HandPose.Lerp(a, b, u);
            float e = 0f;
            for (int f = 0; f < 5; f++)
            {
                var d = m.For(f) - x.For(f);
                e = Mathf.Max(e, Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z))));
                e = Mathf.Max(e, Mathf.Abs(m.SpreadFor(f) - x.SpreadFor(f)));
            }
            return Mathf.Max(e, Mathf.Abs(m.ThumbOpposition - x.ThumbOpposition));
        }
    }
}
