using System;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Poza dłoni: zgięcie palców (stopnie na człon: proksymalny, środkowy, dystalny), rozstaw palców
    /// (odwiedzenie w stawie knykciowym, + = od palca środkowego) i skręt kciuka (opozycja, obrót wokół jego osi).
    /// Palce z <see cref="Wrap"/> przy chwycie owijają się wokół walca chwytu (<see cref="GripCylinder"/>):
    /// zgięcie z pozy jest wtedy kształtem, a jego skalę dobiera kontakt z chwytem.
    /// </summary>
    [Serializable]
    public class HandPose
    {
        public Vector3 Thumb = new Vector3(20f, 15f, 10f);
        public Vector3 Index = new Vector3(15f, 10f, 5f);
        public Vector3 Middle = new Vector3(75f, 80f, 50f);
        public Vector3 Ring = new Vector3(75f, 80f, 50f);
        public Vector3 Little = new Vector3(75f, 80f, 50f);

        [Header("Rozstaw (stopnie, + od palca środkowego)")]
        public float ThumbSpread;
        public float IndexSpread;
        public float MiddleSpread;
        public float RingSpread;
        public float LittleSpread;
        [Tooltip("Skręt kciuka wokół jego osi (stopnie, + = opuszka do wnętrza dłoni).")]
        public float ThumbOpposition;

        [Header("Owijanie wokół chwytu (kciuk, wskazujący, środkowy, serdeczny, mały)")]
        public bool[] Wrap = { false, false, true, true, true };

        public Vector3 For(int finger) => finger switch
        {
            0 => Thumb, 1 => Index, 2 => Middle, 3 => Ring, _ => Little,
        };

        public float SpreadFor(int finger) => finger switch
        {
            0 => ThumbSpread, 1 => IndexSpread, 2 => MiddleSpread, 3 => RingSpread, _ => LittleSpread,
        };

        public bool Wraps(int finger) => Wrap != null && finger < Wrap.Length && Wrap[finger];

        public HandPose Clone()
        {
            var c = (HandPose)MemberwiseClone();
            c.Wrap = Wrap != null ? (bool[])Wrap.Clone() : null;
            return c;
        }

        /// <summary>Poza pośrednia (np. wypoczęty ↔ zmęczony chwyt); owijanie z pozy bliższej.</summary>
        public static HandPose Lerp(HandPose a, HandPose b, float t)
        {
            var r = (t < 0.5f ? a : b).Clone();
            r.Thumb = Vector3.Lerp(a.Thumb, b.Thumb, t);
            r.Index = Vector3.Lerp(a.Index, b.Index, t);
            r.Middle = Vector3.Lerp(a.Middle, b.Middle, t);
            r.Ring = Vector3.Lerp(a.Ring, b.Ring, t);
            r.Little = Vector3.Lerp(a.Little, b.Little, t);
            r.ThumbSpread = Mathf.Lerp(a.ThumbSpread, b.ThumbSpread, t);
            r.IndexSpread = Mathf.Lerp(a.IndexSpread, b.IndexSpread, t);
            r.MiddleSpread = Mathf.Lerp(a.MiddleSpread, b.MiddleSpread, t);
            r.RingSpread = Mathf.Lerp(a.RingSpread, b.RingSpread, t);
            r.LittleSpread = Mathf.Lerp(a.LittleSpread, b.LittleSpread, t);
            r.ThumbOpposition = Mathf.Lerp(a.ThumbOpposition, b.ThumbOpposition, t);
            return r;
        }

        /// <summary>Chwyt pistoletowy: palec wskazujący na spuście (bez owijania), reszta owija chwyt, kciuk po drugiej stronie.</summary>
        public static HandPose RightGrip() => new HandPose
        {
            Thumb = new Vector3(20f, 25f, 15f), ThumbSpread = 10f, ThumbOpposition = 35f,
            // Wskazujący wzdłuż szkieletu nad kabłąkiem, lekko zgięty; solver dokłada odchylenie o pochylenie chwytu.
            Index = new Vector3(12f, 20f, 10f), IndexSpread = 0f,
            Middle = new Vector3(70f, 65f, 40f), Ring = new Vector3(70f, 65f, 40f), Little = new Vector3(70f, 65f, 40f),
            RingSpread = 2f, LittleSpread = 5f,
            Wrap = new[] { true, false, true, true, true },
        };

        /// <summary>Podparcie łoża: łoże leży ukośnie we wnętrzu dłoni, palce owijają je od spodu na prawą stronę, kciuk wyprostowany do przodu wzdłuż lewego boku.</summary>
        public static HandPose LeftSupport() => new HandPose
        {
            Thumb = new Vector3(20f, 25f, 20f), ThumbSpread = 0f, ThumbOpposition = 40f,
            Index = new Vector3(65f, 55f, 35f), Middle = new Vector3(65f, 55f, 35f),
            Ring = new Vector3(65f, 55f, 35f), Little = new Vector3(65f, 55f, 35f),
            IndexSpread = 3f, LittleSpread = 4f,
            Wrap = new[] { false, true, true, true, true },
        };

        /// <summary>Dłoń otwarta, palce lekko zgięte (bez chwytu).</summary>
        public static HandPose Relaxed() => new HandPose
        {
            Thumb = new Vector3(10f, 10f, 5f), ThumbSpread = 20f, ThumbOpposition = 10f,
            Index = new Vector3(10f, 12f, 6f), Middle = new Vector3(12f, 14f, 7f),
            Ring = new Vector3(14f, 16f, 8f), Little = new Vector3(16f, 18f, 9f),
            IndexSpread = 4f, RingSpread = 3f, LittleSpread = 7f,
            Wrap = new[] { false, false, false, false, false },
        };
    }

    /// <summary>Chwyt jako walec w świecie: oś, promień. Palce z owijaniem zginają się do jego powierzchni.</summary>
    public struct GripCylinder
    {
        public Vector3 Center;
        public Vector3 Axis;
        public float Radius;

        public GripCylinder(Vector3 center, Vector3 axis, float radius) { Center = center; Axis = axis.normalized; Radius = radius; }

        public float DistanceToSurface(Vector3 p)
        {
            var d = p - Center;
            return (d - Vector3.Dot(d, Axis) * Axis).magnitude - Radius;
        }
    }

    /// <summary>Nakłada pozę palców na kości jednej dłoni (pozy spoczynkowe zapamiętane przy starcie).</summary>
    [Serializable]
    public class FingerRig
    {
        [Tooltip("Oś zgięcia palców w lokalnym układzie kości palca.")]
        public Vector3 CurlAxis = new Vector3(0f, 0f, -1f);
        [Tooltip("Oś rozstawu palców (normalna dłoni) w lokalnym układzie kości palca; + odchyla w stronę kciuka.")]
        public Vector3 SpreadAxis = new Vector3(0f, -1f, 0f);
        [Tooltip("5 palców × 3 człony: kciuk, wskazujący, środkowy, serdeczny, mały.")]
        public Transform[] Bones = new Transform[15];
        [Tooltip("Promień opuszki (m): o tyle oś palca zatrzymuje się nad powierzchnią chwytu.")]
        public float FingerRadius = 0.009f;
        [Tooltip("Ile najwyżej można zgiąć palec ponad pozę, szukając chwytu (×).")]
        public float MaxWrap = 1.8f;

        private Quaternion[] _rest;
        private Vector3[] _dir;
        /// <summary>Skala zgięcia dobrana przy ostatnim owijaniu (palec 0–4; 1 = jak w pozie).</summary>
        public readonly float[] LastWrap = { 1f, 1f, 1f, 1f, 1f };

        public void CaptureRest()
        {
            _rest = new Quaternion[Bones.Length];
            _dir = new Vector3[5];
            for (int i = 0; i < Bones.Length; i++) _rest[i] = Bones[i] != null ? Bones[i].localRotation : Quaternion.identity;
            for (int f = 0; f < 5; f++)
            {
                var next = Bones[f * 3 + 1];
                _dir[f] = next != null && next.localPosition.sqrMagnitude > 1e-8f ? next.localPosition.normalized : Vector3.right;
            }
        }

        public void Apply(HandPose pose, float weight) => Apply(pose, weight, null);

        /// <param name="grip">Walec chwytu; palce z owijaniem zginają się do jego powierzchni.</param>
        public void Apply(HandPose pose, float weight, GripCylinder? grip)
        {
            if (_rest == null) CaptureRest();
            for (int f = 0; f < 5; f++)
            {
                float scale = 1f;
                if (grip.HasValue && pose.Wraps(f)) scale = SolveWrap(pose, f, grip.Value);
                LastWrap[f] = scale;
                Set(pose, f, scale * weight, weight);
            }
        }

        [Tooltip("Normalna wnętrza dłoni w układzie kości dłoni.")]
        public Vector3 PalmNormal = new Vector3(0f, -1f, 0f);
        [Tooltip("Odległość wnętrza dłoni od osi kości dłoni (m) przy rozmiarze 1 w zgłębieniu chwytu (dłoń MPFB: ok. 3,5 cm w środku dłoni, "
                 + "przy fałdzie pod knykciami i ściśnięta na chwycie mniej; przy 3,5 cm palce sięgały tylko do boku walca).")]
        public float PalmHalfThickness = 0.025f;
        /// <summary>Odległość nadgarstek → knykieć środkowego przy rozmiarze dłoni 1 (dłoń MPFB, 1,85 m).</summary>
        public const float ReferenceHandLength = 0.12f;

        /// <summary>
        /// Walec chwytu przyłożony do wnętrza dłoni: oś wzdłuż knykci (wskazujący → mały), powierzchnia na wnętrzu dłoni.
        /// IK kładzie dłoń na punkcie chwytu broni, więc promień chwytu broni wystarcza, żeby palce go objęły.
        /// </summary>
        /// <summary>Gdzie wzdłuż linii nadgarstek → knykieć środkowego leży oś chwytu (0 = nadgarstek, 1 = knykieć).</summary>
        public const float PalmGripAlong = 0.7f;

        public GripCylinder PalmGrip(Transform hand, float radius)
        {
            var index = Bones[3]; var middle = Bones[6]; var little = Bones[12];
            if (hand == null || index == null || middle == null || little == null) return new GripCylinder(Vector3.zero, Vector3.forward, radius);
            float size = Vector3.Distance(hand.position, middle.position) / ReferenceHandLength;
            var n = hand.TransformDirection(PalmNormal).normalized;
            // Chwyt leży w zgięciu dłoni tuż przed knykciami (tam palce zaczynają się owijać), na powierzchni dłoni.
            var palm = Vector3.Lerp(hand.position, middle.position, PalmGripAlong) + n * (PalmHalfThickness * size);
            return new GripCylinder(palm + n * radius, little.position - index.position, radius);
        }

        /// <summary>Opuszka palca (koniec członu dystalnego) w świecie.</summary>
        public Vector3 Tip(int finger)
        {
            var distal = Bones[finger * 3 + 2];
            var mid = Bones[finger * 3 + 1];
            if (distal == null) return Vector3.zero;
            var local = mid != null ? distal.localPosition * 0.8f : _dir[finger] * 0.02f;
            return distal.TransformPoint(local);
        }

        private void Set(HandPose pose, int f, float curlWeight, float shapeWeight)
        {
            Vector3 curl = pose.For(f) * curlWeight;
            float sign = f >= 3 ? -1f : 1f; // serdeczny i mały odchylają się na drugą stronę niż kciuk i wskazujący
            for (int j = 0; j < 3; j++)
            {
                var bone = Bones[f * 3 + j];
                if (bone == null) continue;
                var r = _rest[f * 3 + j];
                if (j == 0)
                {
                    if (f == 0) r *= Quaternion.AngleAxis(pose.ThumbOpposition * shapeWeight, _dir[0]);
                    r *= Quaternion.AngleAxis(pose.SpreadFor(f) * sign * shapeWeight, SpreadAxis);
                }
                bone.localRotation = r * Quaternion.AngleAxis(curl[j], CurlAxis);
            }
        }

        /// <summary>
        /// Domyka wybrane palce opuszką na powierzchni <paramref name="surface"/> (np. prawdziwego łoża): dla każdego palca najmniejsza
        /// skala zgięcia (0 – <see cref="MaxWrap"/>), przy której opuszka dotyka powierzchni; gdy nie dotyka nigdy, skala z najmniejszą
        /// odległością. Liczy się tylko opuszka: człony mogą już leżeć na chwycie, a palec i tak ma się owinąć.
        /// </summary>
        public void WrapTipsTo(HandPose pose, float weight, GripCylinder surface, params int[] fingers)
        {
            if (_rest == null) CaptureRest();
            foreach (int f in fingers)
            {
                float Clearance(float sc)
                {
                    Set(pose, f, sc, 1f);
                    return surface.DistanceToSurface(Tip(f)) - FingerRadius;
                }
                // Pierwsze wejście opuszki w powierzchnię z zewnątrz (gdy prosty palec już jest w chwycie, szuka dalej, aż wyjdzie
                // i znów dotknie); bez takiego wejścia: najmniejsza dodatnia odległość, a gdy palec jest cały czas w chwycie, największa.
                const int samples = 36;
                float best = 0f, bestGap = float.PositiveInfinity, deepest = 0f, deepestGap = float.NegativeInfinity, prevGap = 0f;
                float s = -1f;
                for (int i = 0; i <= samples; i++)
                {
                    float sc = MaxWrap * i / samples;
                    float gap = Clearance(sc);
                    if (i > 0 && prevGap > 0f && gap <= 0f)
                    {
                        float lo = MaxWrap * (i - 1) / samples, hi = sc;
                        for (int k = 0; k < 10; k++)
                        {
                            float mid = 0.5f * (lo + hi);
                            if (Clearance(mid) > 0f) lo = mid; else hi = mid;
                        }
                        s = hi;
                        break;
                    }
                    if (gap > 0f && gap < bestGap) { bestGap = gap; best = sc; }
                    if (gap > deepestGap) { deepestGap = gap; deepest = sc; }
                    prevGap = gap;
                }
                if (s < 0f && bestGap == float.PositiveInfinity) s = deepest;
                if (s < 0f) s = best;
                LastWrap[f] = s;
                Set(pose, f, s * weight, weight);
            }
        }

        private HandPose _thumbScratch;

        /// <summary>
        /// Domyka kciuk opuszką na powierzchni <paramref name="surface"/>: oprócz zgięcia dobiera przywiedzenie (rozstaw, do ±40°)
        /// i opozycję (0–80°), najbliżej pozy. Opuszka nie wychodzi ponad <paramref name="top"/> (np. wierzch łoża):
        /// najwyżej <paramref name="maxAbove"/> (m) nad osią w tym kierunku, a gdy zakres ruchu kciuka na to nie pozwala, najniżej jak się da.
        /// </summary>
        public void WrapThumbTo(HandPose pose, float weight, GripCylinder surface, Vector3 top, float maxAbove)
        {
            if (_rest == null) CaptureRest();
            _thumbScratch ??= pose.Clone();
            var t = _thumbScratch;
            t.Thumb = pose.Thumb;
            float bestSpread = pose.ThumbSpread, bestOpp = pose.ThumbOpposition, bestCurl = 1f, bestScore = float.PositiveInfinity;
            for (float spread = -40f; spread <= 40.1f; spread += 10f)
            for (float opp = 0f; opp <= 80.1f; opp += 20f)
            {
                t.ThumbSpread = spread;
                t.ThumbOpposition = opp;
                for (int i = 0; i <= 12; i++)
                {
                    float sc = MaxWrap * i / 12f;
                    Set(t, 0, sc, 1f);
                    Vector3 tip = Tip(0);
                    float above = Vector3.Dot(tip - surface.Center, top) - maxAbove;
                    float gap = surface.DistanceToSurface(tip) - FingerRadius;
                    // Najpierw nie ponad wierzch, potem kontakt bez wbicia, potem jak najbliżej pozy (rozstaw, opozycja, zgięcie 1).
                    float score = (above > 0f ? 1000f + above * 1000f : 0f) + Mathf.Abs(gap) * 100f + (gap < -0.004f ? 10f : 0f)
                                  + 0.01f * (Mathf.Abs(spread - pose.ThumbSpread) + Mathf.Abs(opp - pose.ThumbOpposition)) + 0.2f * Mathf.Abs(sc - 1f);
                    if (score < bestScore) { bestScore = score; bestSpread = spread; bestOpp = opp; bestCurl = sc; }
                }
            }
            t.ThumbSpread = bestSpread;
            t.ThumbOpposition = bestOpp;
            LastWrap[0] = bestCurl;
            Set(t, 0, bestCurl * weight, weight);
        }

        /// <summary>Najmniejsza skala zgięcia, przy której palec dotyka chwytu (bisekcja po kontakcie opuszki lub członu).</summary>
        private float SolveWrap(HandPose pose, int f, GripCylinder grip)
        {
            float Clearance(float s)
            {
                Set(pose, f, s, 1f);
                float min = grip.DistanceToSurface(Tip(f));
                for (int j = 1; j < 3; j++)
                    if (Bones[f * 3 + j] != null) min = Mathf.Min(min, grip.DistanceToSurface(Bones[f * 3 + j].position));
                return min - FingerRadius;
            }

            float lo = 0f, hi = MaxWrap;
            if (Clearance(hi) > 0f) return hi;   // chwyt za daleko: palec zgięty do końca
            if (Clearance(lo) <= 0f) return lo;  // palec już leży na chwycie
            for (int i = 0; i < 12; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (Clearance(mid) > 0f) lo = mid; else hi = mid;
            }
            return hi;
        }
    }
}
