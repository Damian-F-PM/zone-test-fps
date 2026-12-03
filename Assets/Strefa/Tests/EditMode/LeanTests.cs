using NUnit.Framework;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Wychylenie pod Q / E: cel z klawiszy, płynne wejście i wyjście, skrócenie przy ścianie, brak w biegu i w menu.</summary>
    public class LeanTests
    {
        private static LeanSettings S() => new LeanSettings { Offset = 0.3f, Roll = 13f, CameraRoll = 6f, TransitionTime = 0.2f };

        private static LeanState Run(LeanState s, float target, float seconds, LeanSettings set, float limitL = 1f, float limitR = 1f)
        {
            const float dt = 1f / 60f;
            for (float t = 0f; t < seconds - 1e-4f; t += dt) LeanModel.Step(ref s, target, limitL, limitR, dt, set);
            return s;
        }

        [Test]
        public void Target_FromKeys_NotWhileRunningOrExternal()
        {
            Assert.AreEqual(-1f, LeanModel.Target(-1, false, false), "Q: w lewo");
            Assert.AreEqual(1f, LeanModel.Target(1, false, false), "E: w prawo");
            Assert.AreEqual(0f, LeanModel.Target(0, false, false));
            Assert.AreEqual(0f, LeanModel.Target(1, true, false), "w biegu bez wychylenia");
            Assert.AreEqual(0f, LeanModel.Target(-1, false, true), "na linie bez wychylenia");
        }

        [Test]
        public void Step_ReachesFullLeanInAboutTransitionTime_AndBack()
        {
            var set = S();
            var s = Run(default, 1f, 0.1f, set);
            Assert.Greater(s.Amount, 0.2f, "w połowie czasu już wyraźnie wychylony");
            Assert.Less(s.Amount, 0.95f, "nie skokiem");
            s = Run(s, 1f, 0.15f, set);
            Assert.Greater(s.Amount, 0.95f, "po ok. 0,2 s pełne wychylenie");
            s = Run(s, 1f, 1f, set);
            Assert.AreEqual(1f, s.Amount, 1e-4f);
            Assert.AreEqual(0.3f, LeanModel.Offset(s, set), 1e-4f, "0,3 m w bok");
            Assert.AreEqual(13f, LeanModel.Roll(s, set), 1e-3f, "przechył z danych");
            Assert.AreEqual(6f, LeanModel.CameraRoll(s, set), 1e-3f, "obraz przechyla się mniej niż tułów");
            Assert.Less(new LeanSettings().CameraRoll, new LeanSettings().Roll, "domyślnie kamera mniej niż tułów");

            var back = Run(s, 0f, 0.1f, set);
            Assert.Less(back.Amount, 0.8f, "powrót płynny, zaczyna się od razu");
            Assert.Greater(back.Amount, 0f);
            back = Run(back, 0f, 0.5f, set);
            Assert.AreEqual(0f, back.Amount, 1e-4f, "po puszczeniu wraca do pionu");
        }

        [Test]
        public void Step_SwitchSidesSmoothly()
        {
            var set = S();
            var s = Run(default, -1f, 1f, set);
            Assert.AreEqual(-1f, s.Amount, 1e-4f, "Q: pełne w lewo");
            var prev = s.Amount;
            const float dt = 1f / 60f;
            float maxJump = 0f;
            for (int i = 0; i < 60; i++)
            {
                LeanModel.Step(ref s, 1f, 1f, 1f, dt, set);
                maxJump = Mathf.Max(maxJump, Mathf.Abs(s.Amount - prev));
                prev = s.Amount;
            }
            Assert.AreEqual(1f, s.Amount, 1e-3f, "E: przechodzi na drugą stronę");
            Assert.Less(maxJump, 0.25f, "bez skoku między stronami");
        }

        [Test]
        public void Wall_ShortensLeanImmediately_OnlyOnItsSide()
        {
            var set = S();
            Assert.AreEqual(1f, LeanModel.Limit(0.3f, set));
            Assert.AreEqual(0.5f, LeanModel.Limit(0.15f, set), 1e-5f);
            Assert.AreEqual(0f, LeanModel.Limit(0f, set), "kula dotyka ściany: brak miejsca");

            var s = Run(default, 1f, 1f, set);
            LeanModel.Step(ref s, 1f, 1f, 0.4f, 1f / 60f, set);
            Assert.LessOrEqual(s.Amount, 0.4f + 1e-5f, "ściana po prawej skraca od razu, bez wjeżdżania w nią");
            Assert.AreEqual(0.12f, LeanModel.Offset(s, set), 1e-3f);

            var held = Run(s, 1f, 1f, set, 1f, 0.4f);
            Assert.AreEqual(0.4f, held.Amount, 1e-4f, "przy ścianie trzyma skrócone wychylenie");
            var free = Run(held, 1f, 1f, set);
            Assert.AreEqual(1f, free.Amount, 1e-4f, "po odejściu od ściany wraca do pełnego (płynnie)");

            var left = Run(default, -1f, 1f, set, 1f, 0f);
            Assert.AreEqual(-1f, left.Amount, 1e-4f, "ściana po prawej nie przeszkadza w lewo");
        }

        [Test]
        public void RollRotation_RightLeanTiltsRightSideDown()
        {
            var r = LeanModel.RollRotation(13f) * Vector3.right;
            Assert.Less(r.y, 0f, "wychylenie w prawo: prawa strona w dół");
            Assert.Greater((LeanModel.RollRotation(-13f) * Vector3.right).y, 0f);
            Assert.AreEqual(Vector3.forward, LeanModel.RollRotation(13f) * Vector3.forward, "kierunek patrzenia bez zmian");
        }

        [Test]
        public void CameraRoll_AroundLocalViewAxis_LookDirectionUnchanged()
        {
            // Patrzenie prosto, w bok, w górę i w dół: przechył obrazu nie zmienia kierunku patrzenia (nie „kręci” światem),
            // a „góra” kamery odchyla się w bok dokładnie o kąt przechyłu.
            foreach (var (yaw, pitch) in new[] { (0f, 0f), (70f, 0f), (-40f, 50f), (20f, -60f) })
            {
                var view = Quaternion.Euler(-pitch, yaw, 0f);
                var leaned = LeanModel.CameraRotation(view, 6f);
                Assert.Less(Vector3.Angle(view * Vector3.forward, leaned * Vector3.forward), 1e-3f, $"yaw {yaw}, pitch {pitch}: kierunek bez zmian");
                Assert.AreEqual(6f, Vector3.Angle(view * Vector3.up, leaned * Vector3.up), 1e-3f, $"yaw {yaw}, pitch {pitch}: tylko przechył");
                Assert.Greater(Vector3.Dot(leaned * Vector3.up, view * Vector3.right), 0f, "w prawo: góra kamery w prawo (głowa przechylona w prawo)");
            }
            Assert.AreEqual(Quaternion.Euler(10f, 20f, 0f), LeanModel.CameraRotation(Quaternion.Euler(10f, 20f, 0f), 0f));
        }

        [Test]
        public void BodyRoll_ArcSideways_IgnoresPitch()
        {
            foreach (float yawFromBody in new[] { 0f, 35f, -50f })
            {
                var r = LeanModel.BodyRollRotation(13f, yawFromBody);
                Vector3 fwd = Quaternion.Euler(0f, yawFromBody, 0f) * Vector3.forward, right = Quaternion.Euler(0f, yawFromBody, 0f) * Vector3.right;
                Vector3 top = r * Vector3.up;
                Assert.AreEqual(0f, Vector3.Dot(top, fwd), 1e-4f, "tułów w bok, ani w przód, ani w tył");
                Assert.Greater(Vector3.Dot(top, right), 0f, "wychylenie w prawo: czubek kręgosłupa w prawo");
                Assert.AreEqual(13f, Vector3.Angle(Vector3.up, top), 1e-3f);
                // Ten sam łuk przy pochylonym celowaniu (pitch jest w tułowiu, przechył mnożony z lewej).
                var pitched = r * Quaternion.Euler(40f, yawFromBody, 0f);
                Assert.AreEqual(Vector3.Dot(r * (Quaternion.Euler(40f, yawFromBody, 0f) * Vector3.up), fwd), Vector3.Dot(Quaternion.Euler(40f, yawFromBody, 0f) * Vector3.up, fwd), 1e-4f, "pochylenie się nie zmienia");
                Assert.IsTrue(pitched != Quaternion.identity);
            }
        }

        [Test]
        public void Route_QE_LeanOnlyWithMenuClosed()
        {
            var raw = new RawControls { NextHeld = true, PrevHeld = false, Next = true };
            var world = ControlScheme.Route(raw, false);
            Assert.IsTrue(world.LeanRight && !world.LeanLeft, "E przytrzymane: w prawo");
            Assert.IsFalse(world.MenuNext, "poza menu E nie obraca pierścienia");
            var menu = ControlScheme.Route(raw, true);
            Assert.IsFalse(menu.LeanRight || menu.LeanLeft, "z otwartym pierścieniem Q / E nie wychylają");
            Assert.IsTrue(menu.MenuNext, "tylko obracają");
            var q = ControlScheme.Route(new RawControls { PrevHeld = true }, false);
            Assert.IsTrue(q.LeanLeft && !q.LeanRight, "Q przytrzymane: w lewo");
        }

        [Test]
        public void Running_OnlyAboveWalkSpeed()
        {
            var m = new MotorSettings();
            Assert.IsTrue(MotorMath.IsRunning(MotorMath.TargetSpeed(1f, true, false, 1f, m), m), "Shift + do przodu: bieg");
            Assert.IsFalse(MotorMath.IsRunning(MotorMath.TargetSpeed(1f, true, true, 1f, m), m), "w kucaniu Shift nie biegnie: wychylenie działa");
            Assert.IsFalse(MotorMath.IsRunning(MotorMath.TargetSpeed(1f, false, false, 1f, m), m), "chód");
            Assert.IsFalse(MotorMath.IsRunning(MotorMath.TargetSpeed(0f, true, false, 0f, m), m), "stanie z Shiftem");
        }
    }
}
