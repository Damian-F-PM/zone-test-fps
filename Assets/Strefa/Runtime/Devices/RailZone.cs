using System;
using System.Collections.Generic;
using Strefa.Mounting;
using UnityEngine;

namespace Strefa.Devices
{
    /// <summary>Gdzie stoi część na odcinku montażowym: odległość od początku odcinka, godzina na tarczy i czym jest przymocowana.</summary>
    [Serializable]
    public struct RailPlacement
    {
        [Tooltip("Początek części (tył) od początku odcinka, metry.")]
        public float Along;
        [Tooltip("Godzina na tarczy wokół osi (0 = 12 = góra, 3 = prawo, 6 = dół, 9 = lewo), co 30°.")]
        public int Clock;
        public FastenerKind Fastener;

        public RailPlacement(float along, int clock, FastenerKind fastener) { Along = along; Clock = clock; Fastener = fastener; }

        public float Angle => RailZone.ClockAngle(Clock);
        public override string ToString() => $"{Along * 100f:0.0} cm, godz. {RailZone.ClockLabel(Clock)}, {FastenerSpec.For(Fastener).DisplayName}";
    }

    /// <summary>
    /// Odcinek części (łoże, lufa), na którym można postawić kilka szyn: płynnie wzdłuż osi i co 30° wokół niej
    /// (tarcza zegara), każdą innym mocowaniem (śruby, obejmy, trytytki, taśma). Szyna dosuwa się do powierzchni:
    /// tablica <see cref="Support"/> (najdalszy punkt przekroju w kierunku godziny, co <see cref="SampleStep"/> wzdłuż)
    /// liczona z siatek przez generator, więc położenie działa bez siatek (testy, logika).
    /// </summary>
    [Serializable]
    public sealed class RailZone
    {
        public const int Clocks = 12;
        /// <summary>Szyny bliżej niż 2 godziny (60°) na tym samym kawałku się zderzają.</summary>
        public const int MinClockGap = 2;

        public string Id = "zone";
        public string DisplayName = "Odcinek";
        [Tooltip("Oś odcinka w układzie części: od Start do End (oś lufy).")]
        public Vector3 Start, End = Vector3.forward * 0.1f;
        public Vector3 Up = Vector3.up;
        [Tooltip("Dozwolone godziny (bit 0 = 12, bit 3 = prawo...). Domyślnie bez góry: tam są przyrządy celownicze.")]
        public int ClockMask = DefaultMask;
        [Tooltip("Dozwolone mocowania (pusto = wszystkie).")]
        public List<FastenerKind> Fasteners = new List<FastenerKind>();
        public float SampleStep = 0.005f;
        [Tooltip("Odległość powierzchni od osi: [próbka * 12 + godzina]. Pusto = Fallback.")]
        public float[] Support = new float[0];
        public float Fallback = 0.015f;

        /// <summary>Godziny 2..10 (bez trzech górnych).</summary>
        public const int DefaultMask = 0x7FC;

        public RailZone() { }

        public RailZone(string id, string displayName, Vector3 start, Vector3 end, params FastenerKind[] fasteners)
        {
            Id = id; DisplayName = displayName; Start = start; End = end;
            Fasteners = new List<FastenerKind>(fasteners);
        }

        public float Length => Vector3.Distance(Start, End);
        public Vector3 Axis => (End - Start).sqrMagnitude > 1e-12f ? (End - Start).normalized : Vector3.forward;
        public SectionFrame Frame => new SectionFrame(Start, Axis, Up);

        public static float ClockAngle(int clock) => Wrap(clock) * 30f;
        public static int Wrap(int clock) => ((clock % Clocks) + Clocks) % Clocks;
        public static string ClockLabel(int clock) => Wrap(clock) == 0 ? "12" : Wrap(clock).ToString();

        /// <summary>Różnica godzin po tarczy (0..6).</summary>
        public static int ClockDistance(int a, int b)
        {
            int d = Mathf.Abs(Wrap(a) - Wrap(b));
            return Mathf.Min(d, Clocks - d);
        }

        public bool AllowsClock(int clock) => (ClockMask & (1 << Wrap(clock))) != 0;
        public bool AllowsFastener(FastenerKind kind) => Fasteners == null || Fasteners.Count == 0 || Fasteners.Contains(kind);

        public IEnumerable<FastenerKind> AllowedFasteners()
        {
            foreach (FastenerKind k in Enum.GetValues(typeof(FastenerKind)))
                if (AllowsFastener(k)) yield return k;
        }

        public FastenerKind DefaultFastener => Fasteners != null && Fasteners.Count > 0 ? Fasteners[0] : FastenerKind.ScrewClamp;

        /// <summary>Najdalej, jak może sięgnąć tył części o długości <paramref name="length"/>.</summary>
        public float MaxAlong(float length) => Mathf.Max(0f, Length - Mathf.Max(0f, length));

        public int Samples => Support != null ? Support.Length / Clocks : 0;

        /// <summary>Odległość powierzchni od osi w kierunku godziny, największa na odcinku [from, to].</summary>
        public float SupportOver(float from, float to, int clock)
        {
            int n = Samples;
            if (n == 0 || SampleStep <= 0f) return Fallback;
            int c = Wrap(clock);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(from, to) / SampleStep), 0, n - 1);
            int i1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(from, to) / SampleStep), 0, n - 1);
            float best = 0f;
            for (int i = i0; i <= i1; i++) best = Mathf.Max(best, Support[i * Clocks + c]);
            return best;
        }

        /// <summary>
        /// Położenie i obrót części w układzie części-gospodarza: tył na <paramref name="along"/>, +Z wzdłuż osi,
        /// +Y od osi na zewnątrz w kierunku godziny, podstawa na powierzchni (plus <paramref name="gap"/>).
        /// </summary>
        public void Place(float along, int clock, float length, out Vector3 position, out Quaternion rotation, float gap = 0.0005f)
        {
            var frame = Frame;
            along = Mathf.Clamp(along, 0f, MaxAlong(length));
            var dir = SectionFrame.AngleDirection(ClockAngle(clock));
            float r = SupportOver(along, along + Mathf.Max(0f, length), clock) + gap;
            position = frame.To3D(dir * r, along);
            rotation = Quaternion.LookRotation(frame.Axis, frame.Direction3D(dir));
        }

        /// <summary>Czy dwie części na tym odcinku się zderzają: zachodzą na siebie wzdłuż i są bliżej niż 60° po tarczy.</summary>
        public static bool Collide(RailPlacement a, float lengthA, RailPlacement b, float lengthB)
        {
            bool overlap = a.Along < b.Along + lengthB - 1e-4f && b.Along < a.Along + lengthA - 1e-4f;
            return overlap && ClockDistance(a.Clock, b.Clock) < MinClockGap;
        }

        /// <summary>Kolejność godzin przy szukaniu wolnego miejsca: spód, boki, skosy.</summary>
        public static readonly int[] PreferredClocks = { 6, 9, 3, 5, 7, 4, 8, 2, 10, 1, 11, 0 };
    }
}
