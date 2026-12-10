using System;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Tor kuli: wylot, miejsce, w którym się zatrzymała (albo koniec zasięgu), i źródło (jak w hałasie).</summary>
    public readonly struct ShotTrace
    {
        public readonly Vector3 Origin;
        public readonly Vector3 End;
        public readonly string Source;

        public ShotTrace(Vector3 origin, Vector3 end, string source)
        {
            Origin = origin; End = end; Source = source;
        }

        /// <summary>Najmniejsza odległość punktu od toru kuli (czysty C#).</summary>
        public float DistanceTo(Vector3 point)
        {
            Vector3 d = End - Origin;
            float lengthSq = d.sqrMagnitude;
            float t = lengthSq > 1e-8f ? Mathf.Clamp01(Vector3.Dot(point - Origin, d) / lengthSq) : 0f;
            return (Origin + d * t - point).magnitude;
        }

        /// <summary>Kula przeszła bliżej niż <paramref name="radius"/> od punktu (ostrzał: morale, kucanie).</summary>
        public bool PassesNear(Vector3 point, float radius) => DistanceTo(point) <= radius;
    }

    /// <summary>Wspólny kanał torów kul (gracz i przeciwnicy): słuchacze sprawdzają, czy kula przeszła obok nich (ostrzał).</summary>
    public static class ShotTraces
    {
        public static event Action<ShotTrace> Fired;

        public static void Emit(Vector3 origin, Vector3 end, string source) => Fired?.Invoke(new ShotTrace(origin, end, source));
    }
}
