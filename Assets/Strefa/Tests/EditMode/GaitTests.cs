using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    public class GaitTests
    {
        private static bool Flat(Vector3 p, out Vector3 g, out Vector3 n) { g = new Vector3(p.x, 0f, p.z); n = Vector3.up; return true; }

        /// <summary>Schody wzdłuż +Z: stopień 0,30 m głębokości, 0,18 m wysokości od z = 0.</summary>
        private static bool Stairs(Vector3 p, out Vector3 g, out Vector3 n)
        {
            float y = p.z > 0f ? Mathf.Floor(p.z / 0.30f + 1f) * 0.18f : 0f;
            g = new Vector3(p.x, y, p.z); n = Vector3.up; return true;
        }

        [Test]
        public void Standing_NoSteps()
        {
            var g = new GaitModel(new GaitSettings());
            g.Reset(Vector3.zero, 0f, Flat);
            for (int i = 0; i < 120; i++) g.Step(Vector3.zero, Vector3.zero, 0f, 1f / 60f, Flat);
            Assert.AreEqual(0, g.Steps);
            Assert.AreEqual(-g.Settings.StandHalfWidth, g.Feet[0].Planted.x, 1e-4f);
            Assert.AreEqual(g.Settings.StandHalfWidth, g.Feet[1].Planted.x, 1e-4f);
        }

        [Test]
        public void Strafing_FeetNeverCross_NoSplits()
        {
            foreach (float dir in new[] { 2.5f, -2.5f, 1.6f, -1.6f, 1f, -1f })
            {
                var g = new GaitModel(new GaitSettings());
                g.Reset(Vector3.zero, 0f, Flat);
                var v = new Vector3(dir, 0f, 0f);
                var body = Vector3.zero;
                for (int i = 0; i < 240; i++)
                {
                    body += v / 60f;
                    g.Step(body, v, 0f, 1f / 60f, Flat);
                    float l = g.Current(0, body, v, 0f, Flat).position.x, r = g.Current(1, body, v, 0f, Flat).position.x;
                    Assert.That(r - l, Is.GreaterThan(0.05f), $"nogi się krzyżują (krok {i}, kierunek {dir})");
                    Assert.That(r - l, Is.LessThan(0.8f), $"szpagat (krok {i}, kierunek {dir})");
                }
                Assert.That(g.Steps, Is.GreaterThan(4), "stopy idą za ciałem");
                Assert.That(Mathf.Abs((g.Feet[0].Planted.x + g.Feet[1].Planted.x) * 0.5f - body.x), Is.LessThan(0.6f), "stopy nadążają za ciałem");
            }
        }

        [Test]
        public void FastStrafing_FeetKeepUpWithBody()
        {
            var g = new GaitModel(new GaitSettings());
            g.Reset(Vector3.zero, 0f, Flat);
            var v = new Vector3(2.5f, 0f, 0f);
            var body = Vector3.zero;
            for (int i = 0; i < 240; i++) { body += v / 60f; g.Step(body, v, 0f, 1f / 60f, Flat); }
            Assert.That(Mathf.Abs((g.Feet[0].Planted.x + g.Feet[1].Planted.x) * 0.5f - body.x), Is.LessThan(0.5f), "przy 2,5 m/s w bok stopy nadążają");
        }

        [Test]
        public void StanceWidth_WideStanding_NarrowWalking_SettlesWideAfterStop()
        {
            var g = new GaitModel(new GaitSettings());
            Assert.That(g.Settings.StandHalfWidth, Is.GreaterThan(g.Settings.HalfWidth), "w miejscu szerzej (barki)");
            Assert.AreEqual(g.Settings.HalfWidth, g.HalfWidthAt(1.5f), 1e-4f, "w marszu węziej");
            g.Reset(Vector3.zero, 0f, Flat);
            var v = new Vector3(0f, 0f, 1.5f);
            var body = Vector3.zero;
            for (int i = 0; i < 120; i++) { body += v / 60f; g.Step(body, v, 0f, 1f / 60f, Flat); }
            float walkingGap = Mathf.Abs(g.Feet[1].Planted.x - g.Feet[0].Planted.x);
            Assert.That(walkingGap, Is.EqualTo(2f * g.Settings.HalfWidth).Within(0.03f), "krok się nie rozjeżdża");
            for (int i = 0; i < 120; i++) g.Step(body, Vector3.zero, 0f, 1f / 60f, Flat);
            Assert.AreEqual(2f * g.Settings.StandHalfWidth, g.Feet[1].Planted.x - g.Feet[0].Planted.x, 0.01f, "po zatrzymaniu stopy dostawiają się szerzej");
        }

        [Test]
        public void Walking_AlternatesFeet_OneInAirAtATime_FeetStayNearBody()
        {
            var g = new GaitModel(new GaitSettings());
            g.Reset(Vector3.zero, 0f, Flat);
            var v = new Vector3(0f, 0f, 1.5f);
            var body = Vector3.zero;
            int last = -1, alternations = 0, steps = 0;
            for (int i = 0; i < 180; i++)
            {
                body += v / 60f;
                g.Step(body, v, 0f, 1f / 60f, Flat);
                Assert.IsFalse(g.Feet[0].Swinging && g.Feet[1].Swinging, "Obie stopy w powietrzu");
                if (g.Steps != steps)
                {
                    steps = g.Steps;
                    if (last >= 0 && g.LastStepFoot != last) alternations++;
                    last = g.LastStepFoot;
                }
                for (int f = 0; f < 2; f++)
                    Assert.Less(Vector3.Distance(g.Current(f, body, v, 0f, Flat).position, body), 0.8f);
            }
            Assert.GreaterOrEqual(steps, 6, "Za mało kroków na 4,5 m");
            Assert.GreaterOrEqual(alternations, steps - 2, "Kroki nie są naprzemienne");
        }

        [Test]
        public void TurningInPlace_FeetFollowBody()
        {
            var g = new GaitModel(new GaitSettings());
            g.Reset(Vector3.zero, 0f, Flat);
            for (int i = 0; i < 60; i++) g.Step(Vector3.zero, Vector3.zero, i * 1.5f, 1f / 60f, Flat);
            for (int i = 0; i < 120; i++) g.Step(Vector3.zero, Vector3.zero, 90f, 1f / 60f, Flat);
            Assert.Greater(g.Steps, 0);
            for (int f = 0; f < 2; f++)
            {
                Assert.AreEqual(90f, g.Feet[f].Yaw, 1f);
                Assert.AreEqual(0f, g.Feet[f].Planted.x, 0.02f, "Po obrocie stopy po bokach osi (x ≈ 0)");
            }
        }

        [Test]
        public void Stairs_FeetPlantedOnTreads()
        {
            var g = new GaitModel(new GaitSettings());
            var body = new Vector3(0f, 0f, -0.5f);
            g.Reset(body, 0f, Stairs);
            var v = new Vector3(0f, 0f, 0.8f);
            for (int i = 0; i < 150; i++)
            {
                body += v / 60f;
                Stairs(body, out var gb, out _);
                body.y = gb.y;
                g.Step(body, v, 0f, 1f / 60f, Stairs);
                for (int f = 0; f < 2; f++)
                    if (!g.Feet[f].Swinging)
                    {
                        Stairs(g.Feet[f].Planted, out var tread, out _);
                        Assert.AreEqual(tread.y, g.Feet[f].Planted.y, 1e-4f);
                    }
            }
            Assert.Greater(g.Feet[0].Planted.y, 0.3f, "Stopa weszła na schody");
        }

        [Test]
        public void Teleport_ResetsFeet()
        {
            var g = new GaitModel(new GaitSettings());
            g.Reset(Vector3.zero, 0f, Flat);
            g.Step(new Vector3(10f, 0f, 0f), Vector3.zero, 0f, 1f / 60f, Flat);
            Assert.AreEqual(10f + g.Settings.StandHalfWidth, g.Feet[1].Planted.x, 1e-3f);
        }

        [Test]
        public void Player_OnStep_FootRaised_PelvisDrops()
        {
            var player = PlayerBuilder.Build(null);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            // Stopień 0,12 m pod prawą stopą (x > 0).
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.transform.position = new Vector3(0.5f, 0.06f, 0f);
            step.transform.localScale = new Vector3(0.8f, 0.12f, 0.8f);
            try
            {
                Physics.SyncTransforms();
                var feet = player.GetComponent<FootPlacement>();
                Assert.IsNotNull(feet);
                feet.Tick(0f);
                var left = MannequinBuilder.FindBone(player, HumanBodyBones.LeftFoot).position;
                var right = MannequinBuilder.FindBone(player, HumanBodyBones.RightFoot).position;
                Assert.AreEqual(1f, feet.Weight, 1e-4f);
                Assert.AreEqual(0.06f, left.y, 0.01f, "Lewa kostka nad podłogą");
                Assert.AreEqual(0.18f, right.y, 0.01f, "Prawa kostka nad stopniem");
                Assert.GreaterOrEqual(feet.PelvisDrop, 0f);
            }
            finally
            {
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(step);
                Object.DestroyImmediate(player);
            }
        }
    }
}
