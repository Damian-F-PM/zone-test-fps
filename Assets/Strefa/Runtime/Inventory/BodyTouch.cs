using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Wariant H: plansza 2D z sylwetką (kursor = znacznik dłoni) albo „dotyk” (dłoń w 3D po powierzchni ciała).</summary>
    public enum TouchVariant { Board, Touch }

    /// <summary>Punkt na powierzchni tułowia: kąt wokół osi (stopnie, 0 = przód, +90 = prawy bok, ±180 = plecy) i wysokość od stóp (m).</summary>
    public struct SurfacePoint
    {
        public float Angle;
        public float Height;
        public SurfacePoint(float angle, float height) { Angle = angle; Height = height; }
    }

    [Serializable]
    public class BodyTouchSettings
    {
        [Tooltip("Ruch myszy: metry powierzchni ciała na piksel.")]
        public float MetersPerPixel = 0.0012f;
        [Tooltip("Zakres wysokości (część wzrostu): od dołu bioder do góry klatki.")]
        public float MinHeight = 0.38f;
        public float MaxHeight = 0.80f;
        [Tooltip("Największy kąt od przodu (stopnie): dłoń nie przechodzi przez środek pleców.")]
        public float MaxAngle = 165f;
        [Tooltip("Dłoń leży tyle (m) nad powierzchnią ciała (na oporządzeniu).")]
        public float GearThickness = 0.05f;
        [Tooltip("Kieszeń „pod palcami”, gdy dłoń jest nie dalej niż tyle (m, po powierzchni) od jej punktu.")]
        public float PickRadius = 0.07f;
        [Tooltip("Wskazana kieszeń zostaje, dopóki dłoń nie odejdzie dalej niż promień × tyle.")]
        public float ReleaseScale = 1.35f;
        [Tooltip("Zmiana ręki przy kącie zegara (stopnie, prawa od tego kąta) z histerezą ± tyle.")]
        public float HandHysteresis = 10f;
    }

    /// <summary>
    /// Wariant „dotyk” (bez MonoBehaviour): mapa tułowia jako eliptyczny walec o promieniach zależnych od wysokości (biodra, pas,
    /// klatka), mysz przesuwa punkt dłoni po powierzchni (kąt, wysokość), ręka z zegara z histerezą, kieszeń pod palcami
    /// po odległości na powierzchni (ładownice jedna nad drugą rozróżnia wysokość). Układ gracza: y w górę od stóp, z do przodu.
    /// </summary>
    public static class BodyTouch
    {
        /// <summary>Przekrój tułowia (część wzrostu → półszerokość, półgłębokość jako część wzrostu): biodra, pas, klatka, góra klatki.</summary>
        private static readonly Vector3[] Sections =
        {
            new Vector3(0.44f, 0.100f, 0.072f),
            new Vector3(0.52f, 0.102f, 0.070f),
            new Vector3(0.60f, 0.090f, 0.066f),
            new Vector3(0.70f, 0.100f, 0.074f),
            new Vector3(0.80f, 0.106f, 0.070f),
        };

        /// <summary>Półosie przekroju (m) na wysokości <paramref name="height"/> przy wzroście <paramref name="stature"/>.</summary>
        public static Vector2 Radii(float height, float stature)
        {
            float h = height / Mathf.Max(0.5f, stature);
            Vector3 lo = Sections[0], hi = Sections[Sections.Length - 1];
            if (h <= lo.x) return new Vector2(lo.y, lo.z) * stature;
            if (h >= hi.x) return new Vector2(hi.y, hi.z) * stature;
            for (int i = 1; i < Sections.Length; i++)
            {
                if (h > Sections[i].x) continue;
                float t = Mathf.InverseLerp(Sections[i - 1].x, Sections[i].x, h);
                return new Vector2(Mathf.Lerp(Sections[i - 1].y, Sections[i].y, t), Mathf.Lerp(Sections[i - 1].z, Sections[i].z, t)) * stature;
            }
            return new Vector2(hi.y, hi.z) * stature;
        }

        /// <summary>Punkt i normalna na powierzchni (z grubością oporządzenia) w układzie gracza.</summary>
        public static (Vector3 point, Vector3 normal) PointOf(SurfacePoint p, float stature, float thickness)
        {
            Vector2 r = Radii(p.Height, stature);
            float a = p.Angle * Mathf.Deg2Rad;
            float sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            // Kąt biegunowy (jak ToSurface): promień elipsy w kierunku kąta, grubość oporządzenia w tym samym kierunku.
            float radius = r.x * r.y / Mathf.Sqrt(r.y * r.y * sin * sin + r.x * r.x * cos * cos);
            var dir = new Vector3(sin, 0f, cos);
            var onBody = dir * radius + Vector3.up * p.Height;
            var normal = new Vector3(onBody.x / (r.x * r.x), 0f, onBody.z / (r.y * r.y)).normalized;
            return (onBody + dir * thickness, normal);
        }

        /// <summary>Punkt w układzie gracza → (kąt, wysokość) na powierzchni.</summary>
        public static SurfacePoint ToSurface(Vector3 local) => new SurfacePoint(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, local.y);

        /// <summary>Ruch myszy (piksele: x w prawo, y w górę) przesuwa dłoń po powierzchni; kąt i wysokość w granicach z ustawień.</summary>
        public static SurfacePoint Step(SurfacePoint p, Vector2 pixels, float stature, BodyTouchSettings s)
        {
            Vector2 r = Radii(p.Height, stature);
            float radius = Mathf.Max(0.05f, (r.x + r.y) * 0.5f);
            p.Angle = Mathf.Clamp(Mathf.DeltaAngle(0f, p.Angle) + pixels.x * s.MetersPerPixel / radius * Mathf.Rad2Deg, -s.MaxAngle, s.MaxAngle);
            p.Height = Mathf.Clamp(p.Height + pixels.y * s.MetersPerPixel, s.MinHeight * stature, s.MaxHeight * stature);
            return p;
        }

        /// <summary>Odległość po powierzchni (m) między dwoma punktami (łuk na średnim promieniu i różnica wysokości).</summary>
        public static float SurfaceDistance(SurfacePoint a, SurfacePoint b, float stature)
        {
            Vector2 r = Radii((a.Height + b.Height) * 0.5f, stature);
            float arc = Mathf.Abs(Mathf.DeltaAngle(a.Angle, b.Angle)) * Mathf.Deg2Rad * (r.x + r.y) * 0.5f;
            return Mathf.Sqrt(arc * arc + (a.Height - b.Height) * (a.Height - b.Height));
        }

        /// <summary>Indeks kieszeni pod palcami (−1: żadnej): najbliższa w promieniu; obecna zostaje do promienia × ReleaseScale.</summary>
        public static int PocketUnder(SurfacePoint hand, IReadOnlyList<SurfacePoint> pockets, int current, float stature, BodyTouchSettings s)
        {
            if (pockets == null) return -1;
            if (current >= 0 && current < pockets.Count && SurfaceDistance(hand, pockets[current], stature) <= s.PickRadius * s.ReleaseScale)
            {
                // Obecna zostaje, chyba że inna jest wyraźnie bliżej i w promieniu.
                float keep = SurfaceDistance(hand, pockets[current], stature);
                int better = Nearest(hand, pockets, stature, s.PickRadius);
                return better >= 0 && better != current && SurfaceDistance(hand, pockets[better], stature) < keep * 0.6f ? better : current;
            }
            return Nearest(hand, pockets, stature, s.PickRadius);
        }

        private static int Nearest(SurfacePoint hand, IReadOnlyList<SurfacePoint> pockets, float stature, float radius)
        {
            int best = -1;
            float bestDist = radius;
            for (int i = 0; i < pockets.Count; i++)
            {
                float d = SurfaceDistance(hand, pockets[i], stature);
                if (d <= bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        /// <summary>Ręka dla kąta (zegar: prawa od <paramref name="rightFrom"/> do tyłu) z histerezą: obecna zostaje przy granicy.</summary>
        public static Hand HandFor(float angle, Hand current, float rightFrom, float hysteresis)
        {
            angle = Mathf.DeltaAngle(0f, angle);
            float edge = current == Hand.Right ? rightFrom - hysteresis : rightFrom + hysteresis;
            return angle >= edge ? Hand.Right : Hand.Left;
        }
    }
}
