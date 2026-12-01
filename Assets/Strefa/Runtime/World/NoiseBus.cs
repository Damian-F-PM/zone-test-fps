using System;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Hałas w świecie: miejsce, zasięg słyszalności (m) i źródło. Na razie do nakładki, później wejście dla AI.</summary>
    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly string Source;
        public readonly float Time;

        public NoiseEvent(Vector3 position, float radius, string source, float time)
        {
            Position = position; Radius = radius; Source = source; Time = time;
        }
    }

    /// <summary>
    /// Wspólny kanał hałasu. Mechaniki (drzwi, później strzały, kroki) zgłaszają hałas, a słuchacze
    /// (nakładka, w przyszłości przeciwnicy z „zakładaną pozycją” gracza) go odbierają.
    /// </summary>
    public static class NoiseBus
    {
        public static event Action<NoiseEvent> Emitted;
        public static NoiseEvent? Last { get; private set; }

        public static void Emit(Vector3 position, float radius, string source)
        {
            if (radius <= 0f) return;
            var e = new NoiseEvent(position, radius, source, UnityEngine.Time.time);
            Last = e;
            Emitted?.Invoke(e);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { Emitted = null; Last = null; }
    }
}
