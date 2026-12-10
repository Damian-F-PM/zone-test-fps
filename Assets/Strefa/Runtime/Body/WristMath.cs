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
        {
            Vector3 dir = wrist - shoulder;
            if (dir.sqrMagnitude < 1e-8f || handDir.sqrMagnitude < 1e-8f) return fallbackHint;
            dir.Normalize();
            Vector3 h = handDir.normalized, t = towardTorso.normalized, u = up.normalized;
            Vector3 e0 = Vector3.ProjectOnPlane(-u, dir);
            if (e0.sqrMagnitude < 1e-6f) e0 = Vector3.ProjectOnPlane(-t, dir);
            e0.Normalize();
            Vector3 e1 = Vector3.Cross(dir, e0);
            // Łokieć po przeciwnej stronie linii bark → nadgarstek niż dłoń: wtedy przedramię skręca w stronę dłoni.
            // Próbki co 5° po okręgu, tylko te poza tułowiem i pod barkiem.
            Vector3 best = Vector3.zero;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f * Mathf.Deg2Rad;
                Vector3 p = e0 * Mathf.Cos(a) + e1 * Mathf.Sin(a);
                if (Vector3.Dot(p, t) > 0f || Vector3.Dot(p, u) > -MinElbowDown) continue;
                float score = -Vector3.Dot(p, h);
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best == Vector3.zero ? fallbackHint : shoulder + best * 0.3f;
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
