using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Analityczne IK dwóch kości (ramię–przedramię–dłoń) z podpowiedzią łokcia. Działa na dowolnym szkielecie.</summary>
    public static class TwoBoneIK
    {
        private const float Epsilon = 1e-5f;

        /// <param name="weight">0 = bez zmian, 1 = pełne dojście do celu.</param>
        public static void Solve(Transform root, Transform mid, Transform tip, Vector3 target, Vector3 hint, float weight)
        {
            if (weight <= 0f || root == null || mid == null || tip == null) return;

            Quaternion rootStart = root.rotation;
            Quaternion midLocalStart = mid.localRotation;

            Vector3 a = root.position, b = mid.position, c = tip.position;
            float upper = (b - a).magnitude, lower = (c - b).magnitude;
            if (upper < Epsilon || lower < Epsilon) return;

            Vector3 toTarget = target - a;
            Vector3 dir = toTarget.sqrMagnitude > Epsilon ? toTarget.normalized : (c - a).normalized;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upper - lower) + Epsilon, (upper + lower) * 0.9999f);

            Vector3 bendRef = hint - a;
            Vector3 perp = bendRef - Vector3.Dot(bendRef, dir) * dir;
            if (perp.sqrMagnitude < Epsilon)
            {
                Vector3 current = b - a;
                perp = current - Vector3.Dot(current, dir) * dir;
            }
            if (perp.sqrMagnitude < Epsilon) perp = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.99f ? Vector3.up : Vector3.right);
            perp.Normalize();

            float cosA = Mathf.Clamp((upper * upper + d * d - lower * lower) / (2f * upper * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 midGoal = a + (dir * cosA + perp * sinA) * upper;
            Vector3 tipGoal = a + dir * d;

            root.rotation = Quaternion.FromToRotation(b - a, midGoal - a) * root.rotation;
            Vector3 b2 = mid.position, c2 = tip.position;
            mid.rotation = Quaternion.FromToRotation(c2 - b2, tipGoal - b2) * mid.rotation;

            if (weight < 1f)
            {
                Quaternion midLocalSolved = mid.localRotation;
                root.rotation = Quaternion.Slerp(rootStart, root.rotation, weight);
                mid.localRotation = Quaternion.Slerp(midLocalStart, midLocalSolved, weight);
            }
        }
    }
}
