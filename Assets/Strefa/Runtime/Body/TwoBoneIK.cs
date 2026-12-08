using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Analityczne IK dwóch kości (ramię–przedramię–dłoń) z podpowiedzią łokcia. Działa na dowolnym szkielecie.</summary>
    public static class TwoBoneIK
    {
        private const float Epsilon = 1e-5f;

        /// <param name="weight">0 = bez zmian, 1 = pełne dojście do celu.</param>
        /// <param name="restFlex">Kierunek, w który zgina się dalsza kość w T-pozie, w układzie kości (np. przód dla łokcia).
        /// Podany: obie kości dostają skręt jak w zawiasie (oś zgięcia z płaszczyzny ramię–łokieć), niezależny od poprzedniej
        /// klatki; bez tego skręt wokół osi kości zostaje taki, jaki dał najkrótszy obrót, i wędruje z pozą.</param>
        public static void Solve(Transform root, Transform mid, Transform tip, Vector3 target, Vector3 hint, float weight,
            Vector3 restFlex = default)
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

            if (restFlex.sqrMagnitude > Epsilon)
            {
                // Odcinki w układach kości są stałe (staw dziecka względem rodzica), oś zawiasu też.
                Vector3 upperLocal = Quaternion.Inverse(root.rotation) * (b - a);
                Vector3 lowerLocal = Quaternion.Inverse(mid.rotation) * (c - b);
                Vector3 hingeUpper = Vector3.Cross(upperLocal, restFlex);
                Vector3 hingeLower = Vector3.Cross(lowerLocal, restFlex);
                // Oś zgięcia w świecie: normalna płaszczyzny (kierunek do celu, łokieć), zwrot jak przy zgięciu w T-pozie.
                Vector3 hinge = Vector3.Cross(perp, dir);
                if (hingeUpper.sqrMagnitude > Epsilon && hingeLower.sqrMagnitude > Epsilon)
                {
                    root.rotation = Quaternion.LookRotation(midGoal - a, hinge) * Quaternion.Inverse(Quaternion.LookRotation(upperLocal, hingeUpper));
                    mid.rotation = Quaternion.LookRotation(tipGoal - midGoal, hinge) * Quaternion.Inverse(Quaternion.LookRotation(lowerLocal, hingeLower));
                    if (weight < 1f) Blend(root, mid, rootStart, midLocalStart, weight);
                    return;
                }
            }

            root.rotation = Quaternion.FromToRotation(b - a, midGoal - a) * root.rotation;
            Vector3 b2 = mid.position, c2 = tip.position;
            mid.rotation = Quaternion.FromToRotation(c2 - b2, tipGoal - b2) * mid.rotation;

            if (weight < 1f) Blend(root, mid, rootStart, midLocalStart, weight);
        }

        private static void Blend(Transform root, Transform mid, Quaternion rootStart, Quaternion midLocalStart, float weight)
        {
            Quaternion midLocalSolved = mid.localRotation;
            root.rotation = Quaternion.Slerp(rootStart, root.rotation, weight);
            mid.localRotation = Quaternion.Slerp(midLocalStart, midLocalSolved, weight);
        }
    }
}
