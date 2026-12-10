using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Nadgarstek w linii z przedramieniem: wybór obrotu łokcia wokół linii bark → nadgarstek (biegun dla <see cref="TwoBoneIK"/>)
    /// tak, żeby przedramię szło jak najbliżej kierunku dłoni, i pomiar kątów nadgarstka (odchylenie łokciowe/promieniowe, zgięcie).
    /// </summary>
    public static class WristMath
    {
        /// <summary>Najmniej tyle (składowa kierunku łokcia w dół, 0–1) łokieć zostaje pod linią bark → nadgarstek.</summary>
        public const float MinElbowDown = 0.25f;

        /// <summary>
        /// Biegun łokcia, przy którym przedramię (łokieć → nadgarstek) jest najbliżej kierunku dłoni <paramref name="handDir"/>
        /// (nadgarstek → knykieć środkowego). Łokieć nie idzie w tułów (<paramref name="towardTorso"/>) ani nad linię barku.
        /// </summary>
        public static Vector3 SwivelHint(Vector3 shoulder, Vector3 wrist, Vector3 handDir, Vector3 towardTorso, Vector3 up, Vector3 fallbackHint)
            => SwivelHint(shoulder, wrist, handDir, towardTorso, up, fallbackHint, 0f, 0f);

        /// <summary>Łokieć najwyżej tyle (m) poniżej nadgarstka bez kary (niżej = jak przy prawdziwym chwycie łoża, łokieć pod bronią).</summary>
        public const float ElbowBelowWrist = 0.10f;
        /// <summary>Wagi kosztu: wysokość łokcia nad progiem (na metr), łokieć odstawiony w bok (składowa kierunku łokcia od tułowia).</summary>
        public const float HeightCost = 8f, WingCost = 0.15f;

        /// <summary>
        /// Jak wyżej, z długościami ramienia i przedramienia (&gt; 0): wtedy koszt liczy prawdziwe położenie łokcia: przedramię
        /// w stronę dłoni, łokieć co najmniej <see cref="ElbowBelowWrist"/> pod nadgarstkiem i nieodstawiony w bok (pod bronią).
        /// </summary>
        public static Vector3 SwivelHint(Vector3 shoulder, Vector3 wrist, Vector3 handDir, Vector3 towardTorso, Vector3 up, Vector3 fallbackHint,
            float upper, float lower)
        {
            Vector3 dir = wrist - shoulder;
            if (dir.sqrMagnitude < 1e-8f || handDir.sqrMagnitude < 1e-8f) return fallbackHint;
            float d = dir.magnitude;
            dir /= d;
            Vector3 h = handDir.normalized, t = towardTorso.normalized, u = up.normalized;
            Vector3 e0 = Vector3.ProjectOnPlane(-u, dir);
            if (e0.sqrMagnitude < 1e-6f) e0 = Vector3.ProjectOnPlane(-t, dir);
            e0.Normalize();
            Vector3 e1 = Vector3.Cross(dir, e0);
            bool lengths = upper > 0f && lower > 0f;
            float cosA = 0f, sinA = 1f;
            if (lengths)
            {
                float dd = Mathf.Clamp(d, Mathf.Abs(upper - lower) + 1e-4f, (upper + lower) * 0.9999f);
                cosA = Mathf.Clamp((upper * upper + dd * dd - lower * lower) / (2f * upper * dd), -1f, 1f);
                sinA = Mathf.Sqrt(1f - cosA * cosA);
            }
            // Próbki co 5° po okręgu, tylko łokieć poza tułowiem i pod barkiem.
            Vector3 best = Vector3.zero;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f * Mathf.Deg2Rad;
                Vector3 p = e0 * Mathf.Cos(a) + e1 * Mathf.Sin(a);
                if (Vector3.Dot(p, t) > 0f || Vector3.Dot(p, u) > -MinElbowDown) continue;
                float score;
                if (lengths)
                {
                    Vector3 elbow = shoulder + (dir * cosA + p * sinA) * upper;
                    float align = Vector3.Dot((wrist - elbow).normalized, h);
                    float high = Mathf.Max(0f, Vector3.Dot(elbow - wrist, u) + ElbowBelowWrist);
                    float wing = Mathf.Max(0f, -Vector3.Dot(p, t));
                    score = align - HeightCost * high - WingCost * wing;
                }
                else score = -Vector3.Dot(p, h);
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best == Vector3.zero ? fallbackHint : shoulder + best * 0.3f;
        }

        /// <summary>Łokieć z dwukostnego IK (jak <see cref="TwoBoneIK"/>): bark, cel nadgarstka, biegun, długości ramienia i przedramienia.</summary>
        public static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 hint, float upper, float lower)
        {
            Vector3 dir = wrist - shoulder;
            float d = dir.magnitude;
            if (d < 1e-5f || upper <= 0f || lower <= 0f) return shoulder;
            dir /= d;
            d = Mathf.Clamp(d, Mathf.Abs(upper - lower) + 1e-4f, (upper + lower) * 0.9999f);
            Vector3 perp = Vector3.ProjectOnPlane(hint - shoulder, dir);
            if (perp.sqrMagnitude < 1e-8f) perp = Vector3.Cross(dir, Vector3.up);
            perp.Normalize();
            float cosA = Mathf.Clamp((upper * upper + d * d - lower * lower) / (2f * upper * d), -1f, 1f);
            return shoulder + (dir * cosA + perp * Mathf.Sqrt(1f - cosA * cosA)) * upper;
        }

        /// <summary>Granice ruchu nadgarstka (stopnie): odchylenie łokciowe / promieniowe, zgięcie dłoniowe / grzbietowe.</summary>
        public const float MaxUlnar = 30f, MaxRadial = 20f, MaxPalmar = 60f, MaxDorsal = 60f;

        /// <summary>
        /// Wygięcie nadgarstka (stopnie, ważone): ile kąty <paramref name="angles"/> (<see cref="WristAngles"/>) wychodzą poza połowę
        /// granic ruchu, odchylenie liczone mocniej niż zgięcie (bardziej widać), poza granicami jeszcze mocniej.
        /// </summary>
        public static float Strain(Vector2 angles)
        {
            float dev = angles.x >= 0f ? angles.x / MaxUlnar : -angles.x / MaxRadial;
            float flex = angles.y >= 0f ? angles.y / MaxPalmar : -angles.y / MaxDorsal;
            float Over(float v) => Mathf.Max(0f, v - 0.5f) + 3f * Mathf.Max(0f, v - 1f);
            return 30f * Over(dev) + 15f * Over(flex);
        }

        /// <summary>
        /// Kąty nadgarstka (stopnie) z kierunku przedramienia i układu dłoni: x = odchylenie (+ łokciowe, w stronę małego palca;
        /// − promieniowe), y = zgięcie (+ dłoniowe, w stronę wnętrza dłoni; − grzbietowe).
        /// </summary>
        /// <param name="palmNormal">Kierunek, w który patrzy wnętrze dłoni.</param>
        /// <param name="indexToLittle">Oś knykci od wskazującego do małego.</param>
        public static Vector2 WristAngles(Vector3 forearmDir, Vector3 handDir, Vector3 palmNormal, Vector3 indexToLittle)
        {
            Vector3 h = handDir.normalized;
            Vector3 n = Vector3.ProjectOnPlane(palmNormal, h).normalized;
            Vector3 k = Vector3.Cross(h, n);
            if (Vector3.Dot(k, indexToLittle) < 0f) k = -k;
            Vector3 f = forearmDir.normalized;
            float x = Vector3.Dot(f, h);
            // Dłoń odchylona w stronę małego palca względem przedramienia = przedramię odchylone od niej w stronę kciuka.
            float ulnar = Mathf.Atan2(-Vector3.Dot(f, k), x) * Mathf.Rad2Deg;
            float palmar = Mathf.Atan2(-Vector3.Dot(f, n), x) * Mathf.Rad2Deg;
            return new Vector2(ulnar, palmar);
        }
    }
}
