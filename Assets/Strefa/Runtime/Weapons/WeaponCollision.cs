using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Ustawienia reakcji broni na przeszkody.</summary>
    [System.Serializable]
    public class WeaponCollisionSettings
    {
        [Tooltip("Promień sfery sprawdzającej wzdłuż lufy (m).")]
        public float ProbeRadius = 0.04f;
        [Tooltip("O ile broń może się cofnąć, zanim przejdzie w low/high ready (m).")]
        public float MaxRetract = 0.10f;
        [Tooltip("Wymuszona pozycja puszcza, gdy wnikanie spadnie poniżej tego ułamka MaxRetract.")]
        public float ReleaseFraction = 0.5f;
        [Tooltip("Szybkość cofania i powrotu broni (m/s).")]
        public float RetractSpeed = 1.5f;
        [Tooltip("Sprawdzanie zaczyna się tyle za dołkiem, żeby złapać ścianę tuż przed klatką (m).")]
        public float ProbeBackOffset = 0.10f;
    }

    public static class WeaponCollision
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>
        /// Odległość od <paramref name="origin"/> do pierwszej przeszkody wzdłuż <paramref name="direction"/>
        /// (sfera o promieniu <paramref name="radius"/>), z pominięciem colliderów pod <paramref name="ignoreRoot"/>.
        /// Zwraca <paramref name="length"/>, gdy droga jest wolna.
        /// </summary>
        public static float Measure(Vector3 origin, Vector3 direction, float length, float radius, int mask, Transform ignoreRoot, float backOffset = 0f)
        {
            Vector3 dir = direction.normalized;
            Vector3 start = origin - dir * backOffset;
            int count = Physics.SphereCastNonAlloc(start, radius, dir, Hits, length + backOffset, mask, QueryTriggerInteraction.Ignore);
            float best = length;
            for (int i = 0; i < count; i++)
            {
                var h = Hits[i];
                if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot)) continue;
                float d = h.distance - backOffset;
                if (h.distance <= 0f && h.point == Vector3.zero) d = -backOffset; // sfera startowa już w przeszkodzie
                if (d < best) best = d;
            }
            return Mathf.Max(best, 0f);
        }

        /// <summary>
        /// Decyzja: najpierw cofnięcie broni do MaxRetract, przy większym wnikaniu wymuszona pozycja
        /// (low ready, jeśli wolna, inaczej high ready, inaczej low ready z pełnym cofnięciem).
        /// Raz wybrana pozycja trzyma się do zwolnienia (histereza), żeby broń nie skakała.
        /// </summary>
        public static (float retract, ReadyStance? forced) Decide(float penetration, ReadyStance? previous, bool lowClear, bool highClear,
            WeaponCollisionSettings s)
        {
            penetration = Mathf.Max(0f, penetration);
            bool force = penetration > s.MaxRetract || (previous.HasValue && penetration > s.MaxRetract * s.ReleaseFraction);
            if (!force) return (Mathf.Min(penetration, s.MaxRetract), null);

            if (previous.HasValue) return (previous == ReadyStance.LowReady && !lowClear && !highClear ? s.MaxRetract : 0f, previous);
            if (lowClear) return (0f, ReadyStance.LowReady);
            if (highClear) return (0f, ReadyStance.HighReady);
            return (s.MaxRetract, ReadyStance.LowReady);
        }
    }
}
