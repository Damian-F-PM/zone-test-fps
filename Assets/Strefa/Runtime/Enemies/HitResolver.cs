using System;
using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Strefa krytyczna w segmencie ciała: mózg i serce zabijają od razu, płuco i szyja dają krwotok.</summary>
    public enum CriticalKind { None, Brain, Heart, Lung, Neck }

    /// <summary>Mała strefa krytyczna jako kula w układzie segmentu (kości z colliderem).</summary>
    [Serializable]
    public sealed class CriticalSphere
    {
        public CriticalKind Kind;
        public Vector3 Center;
        [Min(0.001f)] public float Radius = 0.05f;

        public CriticalSphere() { }
        public CriticalSphere(CriticalKind kind, Vector3 center, float radius) { Kind = kind; Center = center; Radius = radius; }
    }

    /// <summary>Skutek trafienia: rodzaj rany (id z katalogu ran), część ciała, czy zabija od razu, czy zatrzymał je pancerz.</summary>
    public readonly struct HitOutcome
    {
        public readonly string WoundId;
        public readonly BodyPart Part;
        public readonly bool Lethal;
        public readonly bool Stopped;
        public readonly CriticalKind Critical;

        public HitOutcome(string woundId, BodyPart part, bool lethal, bool stopped, CriticalKind critical)
        {
            WoundId = woundId; Part = part; Lethal = lethal; Stopped = stopped; Critical = critical;
        }

        public string Describe()
        {
            string where = WoundDefinition.PartName(Part);
            if (Stopped) return $"pancerz zatrzymał kulę ({where}): stłuczenie";
            return Critical switch
            {
                CriticalKind.Brain => "trafienie w mózg: śmierć",
                CriticalKind.Heart => "trafienie w serce: śmierć",
                CriticalKind.Lung => $"płuco ({where}): krwotok",
                CriticalKind.Neck => "szyja: krwotok",
                _ => $"postrzał ({where})",
            };
        }
    }

    /// <summary>
    /// Rozstrzyga trafienie bez Unity: segment ciała (część i strefa pancerza), strefa krytyczna, energia pocisku (J, z kalibru)
    /// i ochrona balistyczna strefy (J, właściwość pancerza). Kula o energii nie większej niż ochrona zatrzymuje się na pancerzu
    /// i daje stłuczenie (płyta zatrzymuje pistolet i większość karabinów, miękki wkład tylko pistolet). Przebita albo bez
    /// pancerza: mózg i serce zabijają, płuco i szyja to krwotok, reszta to rana postrzałowa.
    /// </summary>
    public static class HitResolver
    {
        public const string Gunshot = "gunshot", Bruise = "bruise", Artery = "artery";
        /// <summary>Energia, gdy kaliber jest nieznany (J): jak lekki karabin.</summary>
        public const float DefaultEnergy = 1500f;

        public static bool Stops(float protection, float energy) => protection > 0f && energy <= protection;

        public static HitOutcome Resolve(BodyPart part, CriticalKind critical, float energy, float protection)
        {
            if (Stops(protection, energy)) return new HitOutcome(Bruise, part, false, true, CriticalKind.None);
            return critical switch
            {
                CriticalKind.Brain or CriticalKind.Heart => new HitOutcome(Gunshot, part, true, false, critical),
                CriticalKind.Lung or CriticalKind.Neck => new HitOutcome(Artery, part, false, false, critical),
                _ => new HitOutcome(Gunshot, part, false, false, CriticalKind.None),
            };
        }

        /// <summary>Kula leci w tym samym kierunku, w który patrzy przód segmentu: trafienie od tyłu.</summary>
        public static bool FromBehind(Vector3 shotDirection, Vector3 segmentForward) => Vector3.Dot(shotDirection, segmentForward) > 0f;

        /// <summary>Strefa pancerza dla trafienia: klatka i brzuch od tyłu to plecy (tylna płyta).</summary>
        public static BodyZone ArmorZone(BodyZone zone, bool fromBehind) =>
            fromBehind && (zone == BodyZone.Chest || zone == BodyZone.Abdomen) ? BodyZone.Back : zone;

        /// <summary>Odległość wzdłuż promienia do wejścia w kulę (0, gdy początek jest w środku); -1, gdy promień ją omija.</summary>
        public static float RaySphere(Vector3 origin, Vector3 direction, Vector3 center, float radius)
        {
            Vector3 d = direction.sqrMagnitude > 1e-12f ? direction.normalized : Vector3.forward;
            Vector3 oc = origin - center;
            float b = Vector3.Dot(oc, d);
            float c = oc.sqrMagnitude - radius * radius;
            if (c <= 0f) return 0f;
            if (b > 0f) return -1f;
            float disc = b * b - c;
            if (disc < 0f) return -1f;
            return -b - Mathf.Sqrt(disc);
        }

        /// <summary>
        /// Pierwsza strefa krytyczna na drodze kuli przez segment (promień w układzie segmentu, od punktu wejścia),
        /// nie dalej niż <paramref name="maxDistance"/>. None, gdy kula żadnej nie trafia.
        /// </summary>
        public static CriticalKind FirstCritical(Vector3 origin, Vector3 direction, IReadOnlyList<CriticalSphere> spheres, float maxDistance = 1f)
        {
            var best = CriticalKind.None;
            float bestDistance = maxDistance;
            if (spheres == null) return best;
            foreach (var s in spheres)
            {
                if (s == null || s.Kind == CriticalKind.None) continue;
                float t = RaySphere(origin, direction, s.Center, s.Radius);
                if (t >= 0f && t <= bestDistance) { bestDistance = t; best = s.Kind; }
            }
            return best;
        }
    }
}
