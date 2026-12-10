using NUnit.Framework;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Biegun łokcia dobrany z kierunku dłoni (nadgarstek w linii z przedramieniem) i pomiar kątów nadgarstka.</summary>
    public class WristMathTests
    {
        private static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 hint, float upper, float lower)
        {
            Vector3 dir = (wrist - shoulder).normalized;
            float d = Vector3.Distance(shoulder, wrist);
            Vector3 perp = Vector3.ProjectOnPlane(hint - shoulder, dir).normalized;
            float cosA = (upper * upper + d * d - lower * lower) / (2f * upper * d);
            return shoulder + (dir * cosA + perp * Mathf.Sqrt(1f - cosA * cosA)) * upper;
        }

        [Test]
        public void Swivel_PutsForearmAlongHand_ForTypicalHandguardPose()
        {
            // Lewy bark, nadgarstek przed nim pod łożem; dłoń idzie do przodu i lekko w prawo i w górę (wzdłuż łoża).
            Vector3 shoulder = new Vector3(-0.18f, 1.45f, 0f), wrist = new Vector3(-0.05f, 1.30f, 0.45f);
            Vector3 handDir = new Vector3(0.25f, 0.15f, 1f).normalized;
            Vector3 fixedHint = shoulder + new Vector3(-0.12f, -0.45f, 0.25f);

            Vector3 hint = WristMath.SwivelHint(shoulder, wrist, handDir, Vector3.right, Vector3.up, fixedHint);
            float before = Vector3.Angle(wrist - Elbow(shoulder, wrist, fixedHint, 0.3f, 0.27f), handDir);
            float after = Vector3.Angle(wrist - Elbow(shoulder, wrist, hint, 0.3f, 0.27f), handDir);

            Assert.Less(after, before, "przedramię bliżej kierunku dłoni niż ze stałym biegunem");
            Assert.Less(after, 30f, "nadgarstek w granicach ruchu (odchylenie do ok. 30°)");
            Vector3 elbow = Elbow(shoulder, wrist, hint, 0.3f, 0.27f);
            Assert.Less(elbow.y, shoulder.y, "łokieć pod barkiem");
        }

        [Test]
        public void SwivelWithLengths_ElbowUnderWrist_NotWinged()
        {
            Vector3 shoulder = new Vector3(-0.18f, 1.45f, 0f), wrist = new Vector3(-0.05f, 1.35f, 0.48f);
            Vector3 handDir = new Vector3(0.6f, 0.2f, 1f).normalized; // dłoń ukośnie na łożu, w prawo i do przodu
            Vector3 hint = WristMath.SwivelHint(shoulder, wrist, handDir, Vector3.right, Vector3.up, shoulder + Vector3.down, 0.3f, 0.27f);
            Vector3 elbow = Elbow(shoulder, wrist, hint, 0.3f, 0.27f);
            Assert.Less(elbow.y, wrist.y - 0.05f, "łokieć pod nadgarstkiem (pod bronią)");
            Assert.Less(wrist.x - elbow.x, 0.25f, "łokieć nie odstawiony daleko w bok");
            Assert.Less(Vector3.Angle(wrist - elbow, handDir), 45f, "przedramię w stronę dłoni");
        }

        [Test]
        public void Swivel_ElbowNeverGoesIntoTorso()
        {
            Vector3 shoulder = new Vector3(-0.18f, 1.45f, 0f), wrist = new Vector3(-0.05f, 1.30f, 0.45f);
            Vector3 handDir = Vector3.left; // dłoń w lewo: optymalny łokieć byłby w tułowiu
            Vector3 hint = WristMath.SwivelHint(shoulder, wrist, handDir, Vector3.right, Vector3.up, shoulder + Vector3.down);
            Vector3 dir = (wrist - shoulder).normalized;
            Vector3 perp = Vector3.ProjectOnPlane(hint - shoulder, dir).normalized;
            Assert.LessOrEqual(Vector3.Dot(perp, Vector3.right), 1e-3f);
            Assert.Less(Vector3.Dot(perp, Vector3.up), 0f);
        }

        [Test]
        public void Strain_ZeroInsideHalfRange_GrowsBeyondLimit()
        {
            Assert.AreEqual(0f, WristMath.Strain(new Vector2(10f, -20f)));
            float near = WristMath.Strain(new Vector2(25f, 0f)), over = WristMath.Strain(new Vector2(40f, 0f));
            Assert.Greater(near, 0f);
            Assert.Greater(over, 3f * near, "poza granicą (30° łokciowo) koszt rośnie szybciej");
            Assert.Greater(WristMath.Strain(new Vector2(-25f, 0f)), WristMath.Strain(new Vector2(25f, 0f)), "promieniowo granica mniejsza (20°)");
        }

        [Test]
        public void Elbow_MatchesBoneLengths()
        {
            Vector3 s = new Vector3(-0.18f, 1.45f, 0f), w = new Vector3(-0.05f, 1.30f, 0.45f);
            Vector3 e = WristMath.Elbow(s, w, s + Vector3.down, 0.3f, 0.27f);
            Assert.AreEqual(0.3f, Vector3.Distance(s, e), 1e-4f);
            Assert.AreEqual(0.27f, Vector3.Distance(e, w), 1e-4f);
            Assert.Less(e.y, s.y);
        }

        [Test]
        public void WristAngles_StraightIsZero_SignsMatchAnatomy()
        {
            Vector3 h = Vector3.forward, n = Vector3.down, k = Vector3.right; // dłoń do przodu, wnętrze w dół, mały palec w prawo
            Assert.AreEqual(Vector2.zero, WristMath.WristAngles(h, h, n, k));

            // Dłoń odchylona o 20° w stronę małego palca (w prawo) względem przedramienia: odchylenie łokciowe +20°.
            Vector3 hand = Quaternion.AngleAxis(20f, Vector3.up) * h;
            Vector2 a = WristMath.WristAngles(Vector3.forward, hand, n, k);
            Assert.AreEqual(20f, a.x, 0.5f);
            Assert.AreEqual(0f, a.y, 0.5f);

            // Dłoń zgięta o 30° w stronę wnętrza (w dół): zgięcie dłoniowe +30°.
            hand = Quaternion.AngleAxis(30f, Vector3.right) * h;
            a = WristMath.WristAngles(Vector3.forward, hand, Quaternion.AngleAxis(30f, Vector3.right) * n, k);
            Assert.AreEqual(30f, a.y, 0.5f);
        }
    }
}
