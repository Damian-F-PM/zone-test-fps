using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Punkt osłony wypieczony w generatorze sceny: miejsce na NavMeshu przy przeszkodzie.</summary>
    [Serializable]
    public struct CoverPoint
    {
        public Vector3 Position;
        /// <summary>Kierunek (poziomy, znormalizowany) od punktu do przeszkody.</summary>
        public Vector3 Facing;
        /// <summary>Przeszkoda zasłania też stojącego.</summary>
        public bool High;

        public CoverPoint(Vector3 position, Vector3 facing, bool high)
        {
            Position = position; Facing = facing; High = high;
        }
    }

    /// <summary>Czy coś zasłania odcinek (w komponencie raycast bez colliderów strzelca i gracza; w testach atrapa).</summary>
    public interface ICoverProbe
    {
        bool Blocked(Vector3 from, Vector3 to);
    }

    /// <summary>Ocena osłon jako dane (część profilu, <see cref="SoldierProfile"/>).</summary>
    [Serializable]
    public sealed class CoverSettings
    {
        [Tooltip("Wysokość oczu kucającego za osłoną (m): stąd sprawdzana jest zasłona od zagrożenia.")]
        public float CrouchHeight = 0.9f;
        [Tooltip("Wysokość oczu zagrożenia (gracza) nad zakładaną pozycją (m).")]
        public float ThreatHeight = 1.4f;
        [Tooltip("Przeszkoda musi leżeć w stronę zagrożenia: minimalny iloczyn skalarny kierunków.")]
        [Range(-1f, 1f)] public float FacingMinDot = 0.3f;
        [Tooltip("Osłona bliżej zagrożenia niż tyle (m) się nie liczy.")]
        public float MinThreatDistance = 5f;
        [Tooltip("Najlepsza odległość od zagrożenia (m).")]
        public float IdealThreatDistance = 15f;
        [Tooltip("Szuka osłon najdalej tyle od siebie (m).")]
        public float MaxSearch = 20f;
        public float WeightProtection = 1f;
        public float WeightNear = 0.6f;
        public float WeightRange = 0.3f;
        [Tooltip("Za osłoną: dalej niż tyle od punktu (m) już nie jest za osłoną.")]
        public float ArriveDistance = 0.7f;
    }

    /// <summary>Wybór osłony względem zagrożenia (czysty C#): zasłania na wysokości kucnięcia, blisko mnie, w rozsądnej odległości od zagrożenia.</summary>
    public static class CoverScorer
    {
        /// <summary>Czy punkt osłania od zagrożenia w <paramref name="threat"/> (najpierw tani test kierunku, potem jeden promień).</summary>
        public static bool Protects(in CoverPoint point, Vector3 threat, ICoverProbe probe, CoverSettings s)
        {
            Vector3 toThreat = threat - point.Position;
            toThreat.y = 0f;
            float distance = toThreat.magnitude;
            if (distance < 1e-3f) return false;
            if (Vector3.Dot(point.Facing, toThreat / distance) < s.FacingMinDot) return false;
            return probe == null || probe.Blocked(point.Position + Vector3.up * s.CrouchHeight, threat + Vector3.up * s.ThreatHeight);
        }

        /// <summary>Ocena punktu; ujemna, gdy się nie nadaje.</summary>
        public static float Score(in CoverPoint point, Vector3 me, Vector3 threat, ICoverProbe probe, CoverSettings s)
        {
            float toMe = Flat(point.Position - me);
            if (toMe > s.MaxSearch) return -1f;
            float toThreat = Flat(threat - point.Position);
            if (toThreat < s.MinThreatDistance) return -1f;
            if (!Protects(point, threat, probe, s)) return -1f;
            float near = 1f - toMe / Mathf.Max(0.01f, s.MaxSearch);
            float range = 1f - Mathf.Clamp01(Mathf.Abs(toThreat - s.IdealThreatDistance) / Mathf.Max(0.01f, s.IdealThreatDistance));
            return s.WeightProtection + s.WeightNear * near + s.WeightRange * range;
        }

        /// <summary>Najlepszy punkt (indeks) albo -1. <paramref name="exclude"/>: pomijany indeks (np. osłona, która przestała chronić).</summary>
        public static int Best(IReadOnlyList<CoverPoint> points, Vector3 me, Vector3 threat, ICoverProbe probe, CoverSettings s, out float best, int exclude = -1)
        {
            best = -1f;
            int index = -1;
            if (points == null) return -1;
            for (int i = 0; i < points.Count; i++)
            {
                if (i == exclude) continue;
                float score = Score(points[i], me, threat, probe, s);
                if (score > best) { best = score; index = i; }
            }
            return index;
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
