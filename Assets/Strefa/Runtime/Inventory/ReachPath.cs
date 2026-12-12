using System;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Otwór kieszeni: punkt na górnej krawędzi od zewnątrz, normalna na zewnątrz (od ciała), „góra” kieszeni.</summary>
    public readonly struct PocketOpening
    {
        public readonly Vector3 Point, Normal, Up;
        public PocketOpening(Vector3 point, Vector3 normal, Vector3 up) { Point = point; Normal = normal; Up = up; }
    }

    /// <summary>Wynik sprawdzenia zasięgu: z przodu i z boku zwykłe sięgnięcie, z tyłu (nerki) z wykręconym łokciem, poza zasięgiem komunikat.</summary>
    public enum ReachVerdict { Front, Behind, OutOfReach }

    [Serializable]
    public class ReachSettings
    {
        [Tooltip("Punkt podejścia: tyle (m) przed otworem kieszeni, na zewnątrz od ciała; dłoń wchodzi do otworu z tego punktu.")]
        public float Clearance = 0.10f;
        [Tooltip("Łuk omija walec wokół osi tułowia o tym promieniu (m): dłoń nie przechodzi przez ciało.")]
        public float BodyRadius = 0.24f;
        [Tooltip("Część drogi (0–1) do punktu podejścia; reszta to wejście w otwór.")]
        [Range(0.3f, 0.9f)] public float ApproachShare = 0.7f;
        [Tooltip("Czas stały ruchu (s) + droga / prędkość, w granicach min–max.")]
        public float BaseTime = 0.10f;
        public float Speed = 1.8f;
        public float MinTime = 0.18f;
        public float MaxTime = 0.7f;
        [Tooltip("Przytrzymanie dłoni w otworze (s): chwyt przedmiotu.")]
        public float GripHold = 0.15f;
        [Tooltip("Nadgarstek nad otworem (m): palce w kieszeni, dłoń nad krawędzią.")]
        public float WristAbove = 0.06f;
        [Tooltip("Kieszeń za ciałem: z tyłu o więcej niż tyle (m) za osią tułowia.")]
        public float BackDepth = 0.05f;
        [Tooltip("Za ciałem wyżej niż bark minus tyle (m) – górna część pleców: poza zasięgiem.")]
        public float UpperBackBelowShoulder = 0.25f;
        [Tooltip("Za ciałem, po drugiej stronie kręgosłupa dalej niż tyle (m): poza zasięgiem tej ręki.")]
        public float CrossBack = 0.04f;
    }

    /// <summary>
    /// Proceduralne sięgnięcie do kieszeni na ciele (bez MonoBehaviour, układ gracza: y w górę od stóp, oś tułowia w x = z = 0, z do przodu):
    /// otwór kieszeni z klocka, punkt podejścia na zewnątrz, droga łukiem wokół tułowia (nie przez ciało), potem prosto w otwór;
    /// czas od długości drogi; zasięg ręki i kieszenie z tyłu (łokieć wykręcony w bok i do tyłu).
    /// </summary>
    public static class ReachPath
    {
        /// <summary>Otwór z klocka kieszeni: środek, obrót (+Z na zewnątrz, +Y wzdłuż ciała w górę) i rozmiar (szerokość, wysokość, grubość).</summary>
        public static PocketOpening OpeningOf(Vector3 center, Quaternion rotation, Vector3 size)
        {
            Vector3 n = rotation * Vector3.forward, up = rotation * Vector3.up;
            return new PocketOpening(center + up * (size.y * 0.5f) + n * (size.z * 0.5f), n, up);
        }

        /// <summary>Otwór punktu bez klocka (kieszeń z modelu ubrania): normalna z kierunku od osi tułowia w poziomie.</summary>
        public static PocketOpening OpeningAt(Vector3 point)
        {
            var radial = new Vector3(point.x, 0f, point.z);
            Vector3 n = radial.sqrMagnitude > 1e-6f ? radial.normalized : Vector3.forward;
            return new PocketOpening(point, n, Vector3.up);
        }

        /// <summary>Cel nadgarstka w otworze: nad krawędzią, lekko na zewnątrz (palce wchodzą do kieszeni).</summary>
        public static Vector3 WristAt(PocketOpening o, ReachSettings s) => o.Point + o.Up * s.WristAbove + o.Normal * 0.02f;

        /// <summary>Punkt podejścia: przed otworem na zewnątrz i trochę wyżej (dłoń „nad” kieszenią, potem w dół w otwór).</summary>
        public static Vector3 Approach(PocketOpening o, ReachSettings s) => WristAt(o, s) + o.Normal * s.Clearance + o.Up * (s.Clearance * 0.4f);

        /// <summary>Obrót dłoni w otworze: wnętrze do kieszeni, palce w dół wzdłuż ładownicy (<paramref name="palm"/> jak w <see cref="HandPoses.Palm"/>).</summary>
        public static Quaternion HandRotation(PocketOpening o, Quaternion palm)
        {
            var up = Vector3.ProjectOnPlane(o.Up, o.Normal);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            return Quaternion.LookRotation(o.Normal, up.normalized) * palm;
        }

        /// <summary>
        /// Punkt drogi dla <paramref name="u"/> ∈ [0, 1]: do <see cref="ReachSettings.ApproachShare"/> łuk wokół osi tułowia od startu
        /// do punktu podejścia (kąt, promień i wysokość osobno; promień wypchnięty co najmniej do promienia ciała), dalej prosto w otwór.
        /// </summary>
        public static Vector3 Evaluate(Vector3 start, Vector3 approach, Vector3 goal, float u, ReachSettings s)
        {
            u = Mathf.Clamp01(u);
            float a = Mathf.Clamp(s.ApproachShare, 0.05f, 0.95f);
            if (u >= a) return Vector3.Lerp(approach, goal, (u - a) / (1f - a));
            return Arc(start, approach, u / a, s.BodyRadius);
        }

        /// <summary>
        /// Łuk wokół osi tułowia (x = z = 0): kąt krótszą drogą, wysokość liniowo, promień liniowo plus wybrzuszenie do
        /// <paramref name="bodyRadius"/> (sin, zero na końcach), więc dłoń nie wchodzi w tułów między końcami drogi.
        /// </summary>
        public static Vector3 Arc(Vector3 from, Vector3 to, float t, float bodyRadius)
        {
            t = Mathf.Clamp01(t);
            float r0 = new Vector2(from.x, from.z).magnitude, r1 = new Vector2(to.x, to.z).magnitude;
            if (r0 < 1e-4f || r1 < 1e-4f) return Vector3.Lerp(from, to, t);
            float a0 = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            float a1 = a0 + Mathf.DeltaAngle(a0, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            float angle = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
            float r = Mathf.Lerp(r0, r1, t);
            r += Mathf.Max(0f, bodyRadius - r) * Mathf.Sqrt(Mathf.Sin(Mathf.PI * t));
            return new Vector3(Mathf.Sin(angle) * r, Mathf.Lerp(from.y, to.y, t), Mathf.Cos(angle) * r);
        }

        /// <summary>Długość drogi (m), z próbek.</summary>
        public static float Length(Vector3 start, Vector3 approach, Vector3 goal, ReachSettings s, int samples = 24)
        {
            float length = 0f;
            Vector3 prev = start;
            for (int i = 1; i <= samples; i++)
            {
                Vector3 p = Evaluate(start, approach, goal, i / (float)samples, s);
                length += Vector3.Distance(prev, p);
                prev = p;
            }
            return length;
        }

        /// <summary>Czas ruchu z długości drogi: dalej = dłużej (nie stały).</summary>
        public static float Duration(float length, ReachSettings s) => Mathf.Clamp(s.BaseTime + length / Mathf.Max(0.1f, s.Speed), s.MinTime, s.MaxTime);

        /// <summary>
        /// Czy ręka sięgnie do celu nadgarstka: dalej niż długość ręki od barku – nie; za ciałem w górnej części pleców albo po drugiej
        /// stronie kręgosłupa – nie; za ciałem niżej (nerki, tył biodra) – tak, z wykręconym łokciem.
        /// </summary>
        public static ReachVerdict Check(Vector3 wrist, Vector3 shoulder, float armLength, Hand hand, ReachSettings s)
        {
            if (Vector3.Distance(wrist, shoulder) > armLength) return ReachVerdict.OutOfReach;
            if (wrist.z >= -s.BackDepth) return ReachVerdict.Front;
            float side = hand == Hand.Right ? 1f : -1f;
            if (wrist.x * side < -s.CrossBack) return ReachVerdict.OutOfReach;
            if (wrist.y > shoulder.y - s.UpperBackBelowShoulder) return ReachVerdict.OutOfReach;
            return ReachVerdict.Behind;
        }

        /// <summary>
        /// Biegun łokcia przy sięganiu za siebie: łokieć w bok i do tyłu od barku (bark się wykręca), w ułamku <paramref name="behind"/>
        /// (0 = przód, 1 = cel za ciałem). Zwraca też wagę, z jaką ma zastąpić zwykły biegun.
        /// </summary>
        public static (Vector3 hint, float weight) ElbowHint(Vector3 shoulder, Vector3 wrist, Hand hand, ReachSettings s)
        {
            float side = hand == Hand.Right ? 1f : -1f;
            float weight = Mathf.InverseLerp(0.05f, -s.BackDepth - 0.08f, wrist.z);
            return (shoulder + new Vector3(side * 0.22f, -0.38f, -0.32f), weight);
        }

        /// <summary>Ręka do kieszeni: z zegara, a gdy ta ręka jest zajęta (np. trzyma przedmiot), druga, jeśli jest wolna; null – obie zajęte.</summary>
        public static Hand? ChooseHand(Hand byClock, bool leftBusy, bool rightBusy)
        {
            bool busy = byClock == Hand.Left ? leftBusy : rightBusy;
            if (!busy) return byClock;
            var other = byClock == Hand.Left ? Hand.Right : Hand.Left;
            bool otherBusy = other == Hand.Left ? leftBusy : rightBusy;
            return otherBusy ? (Hand?)null : other;
        }
    }
}
