using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Wounds;
using Strefa.Vitals;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    public class TreatmentTests
    {
        private CampSettings _s;
        private WoundCatalog _c;
        private VitalsModel _m;
        private WoundsStatus _w;
        private GameClock _clock;
        private List<string> _items;

        [SetUp]
        public void SetUp()
        {
            _s = CampSettings.CreateDefault();
            _c = WoundCatalogBuilder.Build();
            _m = new VitalsModel(PlayerVitals.DefaultStatuses());
            _w = _m.Get<WoundsStatus>();
            _clock = new GameClock(22f, 1f);
            _items = new List<string>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_s);
            foreach (var w in _c.Wounds) Object.DestroyImmediate(w);
            Object.DestroyImmediate(_c);
        }

        private TreatmentSession Session() => new TreatmentSession(_s, _m, _clock, _items.Contains, _items.Remove, seed: 7);

        /// <summary>Uważny gracz: trzyma się środka kanału i klika w środek punktów.</summary>
        private static void Play(TreatmentSession s)
        {
            for (int i = 0; i < 5000 && s.Active != null; i++) Step(s, s.Active);
            Assert.IsNull(s.Active, "Zabieg się kończy");
        }

        private static void Step(TreatmentSession s, IProcedureGame game)
        {
            switch (game)
            {
                case BulletGame b:
                    float y = Mathf.Clamp(b.Tip.y + (b.Grabbed ? -0.02f : 0.02f), 0.02f, BulletGame.BottomY);
                    s.Tick(new Vector2(b.CenterX(y), y), false, b.Grabbed || b.Tip.y > 0.83f, 0.02f);
                    break;
                case StitchGame g: s.Tick(g.Targets[g.Index], true, true, 0.02f); break;
                default: s.Tick(default, false, false, 0.1f); break;
            }
        }

        [Test]
        public void Gunshot_ThreeProcedures_HalvesEffects_AndTakesTime()
        {
            var shot = _w.Inflict(_c.Get("gunshot"), BodyPart.LeftLeg);
            _items.AddRange(new[] { "antiseptic", "gauze" });
            var s = Session();
            StringAssert.Contains("wyjmij kulę", s.Rows[0].Text);
            s.Choose(0); Play(s);
            Assert.AreEqual(0f, _w.TotalBleed, "Krew stoi od pierwszego zabiegu");
            StringAssert.Contains("odkaź", s.Rows[0].Text);
            s.Choose(0); Play(s);
            Assert.IsEmpty(_items, "Odkażacz i gaza zużyte");
            StringAssert.Contains("zszyj", s.Rows[0].Text);
            Assert.IsFalse(shot.Cleaned);
            s.Choose(0); Play(s);
            Assert.IsTrue(shot.Cleaned);
            Assert.AreEqual(_s.TreatedEffectScale, shot.EffectScale, 1e-4f);
            Assert.AreEqual(23.5f, _clock.Hours, 1e-2f);
            Assert.IsEmpty(s.Rows);
            Assert.AreEqual("Nie ma ran do opatrzenia.", CampNight.Refusal(_s, _s.Activities.First(a => a.Kind == CampActivityKind.TreatWounds), 23f, _w, true));
        }

        [Test]
        public void Quality_ChangesHealingSpeed_Only()
        {
            var good = _w.Inflict(_c.Get("laceration"), BodyPart.LeftArm);
            var bad = _w.Inflict(_c.Get("laceration"), BodyPart.RightArm);
            for (int i = 0; i < 2; i++) { WoundTreatment.Complete(good, 1f, 0.7f, 0.5f); WoundTreatment.Complete(bad, 0f, 0.7f, 0.5f); }
            Assert.IsTrue(good.Cleaned && bad.Cleaned);
            Assert.AreEqual(good.PainScale, bad.PainScale);
            _w.Heal(8f);
            Assert.Greater(good.Healing, bad.Healing * 2f);
            Assert.Greater(bad.Healing, 0f);
        }

        [Test]
        public void Disinfect_WithoutSupplies_WorksButWorse()
        {
            var scratch = _w.Inflict(_c.Get("scratch"), BodyPart.LeftArm);
            var s = Session();
            s.Choose(0); Play(s);
            StringAssert.Contains("wodą", s.Message);
            Assert.Less(scratch.HealRate, 1f);
        }

        [Test]
        public void Tourniquet_RemovedInCamp_WoundStaysDressed()
        {
            _w.Inflict(_c.Get("artery"), BodyPart.LeftLeg);
            _w.Inflict(_c.Get("tourniquet"), BodyPart.LeftLeg);
            var s = Session();
            s.Choose(s.Rows.ToList().FindIndex(r => r.Text.Contains("zdejmij"))); Play(s);
            Assert.IsFalse(_w.HasTourniquet(BodyPart.LeftLeg));
            Assert.AreEqual(0f, _w.TotalBleed);
        }

        [Test]
        public void Painkillers_SteadyTheHand()
        {
            _w.Inflict(_c.Get("fracture"), BodyPart.LeftLeg);
            _items.Add("painkillers");
            var s = Session();
            float before = WoundTreatment.Tremor(_w, 0f);
            s.Choose(s.Rows.Count - 1);
            Assert.IsEmpty(_items);
            Assert.Less(WoundTreatment.Tremor(_w, 0f), before * 0.5f);
            Assert.AreEqual(1, s.Rows.Count, "Druga tabletka niepotrzebna");
        }

        [Test]
        public void Cancel_ChangesNothing()
        {
            var shot = _w.Inflict(_c.Get("gunshot"), BodyPart.Torso);
            var s = Session();
            s.Choose(0);
            s.Tick(new Vector2(0.5f, 0.5f), false, false, 0.1f);
            s.Cancel();
            Assert.IsNull(s.Active);
            Assert.AreEqual(0, shot.ProceduresDone);
            Assert.AreEqual(22f, _clock.Hours, 1e-3f);
        }

        [Test]
        public void Procedures_BlockedJustBeforeDawn()
        {
            _w.Inflict(_c.Get("gunshot"), BodyPart.Torso);
            _clock.SetHour(4.5f);
            StringAssert.Contains("świtem", Session().Rows[0].Reason);
        }

        [Test]
        public void Bullet_CarefulIsClean_StraightDownTouchesWalls()
        {
            float Run(bool careful, float tremor)
            {
                var g = new BulletGame(3, tremor);
                for (int i = 0; i < 5000 && !g.Done; i++)
                {
                    float y = Mathf.Clamp(g.Tip.y + (g.Grabbed ? -0.02f : 0.02f), 0.02f, BulletGame.BottomY);
                    bool bottom = g.Tip.y > 0.83f;
                    g.Tick(new Vector2(careful || bottom || g.Grabbed ? g.CenterX(y) : 0.5f, y), false, g.Grabbed || bottom, 0.02f);
                }
                Assert.IsTrue(g.Done);
                return g.Quality;
            }
            float clean = Run(true, 0f);
            Assert.Greater(clean, 0.95f);
            Assert.Less(Run(false, 0f), clean - 0.1f);
        }

        [Test]
        public void Bullet_EnteredOnlyThroughMouth_AndDroppedWhenReleased()
        {
            var g = new BulletGame(1, 0f);
            for (int i = 0; i < 200; i++) g.Tick(new Vector2(0.95f, 0.8f), false, true, 0.02f);
            Assert.LessOrEqual(g.Tip.y, BulletGame.MouthY + 1e-4f, "Obok wylotu jest skóra");
            for (int i = 0; i < 1000 && !g.Grabbed; i++)
            {
                float y = g.Tip.y > 0.1f && Mathf.Abs(g.Tip.x - 0.5f) > 0.03f && g.Tip.y <= BulletGame.MouthY ? 0.05f : g.Tip.y + 0.02f;
                g.Tick(new Vector2(g.CenterX(y), y), false, true, 0.02f);
            }
            Assert.IsTrue(g.Grabbed);
            g.Tick(new Vector2(g.Tip.x, 0.6f), false, false, 0.02f);
            Assert.IsFalse(g.Grabbed);
            Assert.AreEqual(BulletGame.BottomY, g.Bullet.y, 1e-4f);
        }

        [Test]
        public void Stitch_AccuracyAndPricksDecideQuality()
        {
            var clean = new StitchGame(1, 0f);
            while (!clean.Done) clean.Tick(clean.Targets[clean.Index], true, true, 0.02f);
            Assert.AreEqual(1f, clean.Quality, 1e-3f);

            var sloppy = new StitchGame(1, 0f);
            sloppy.Tick(new Vector2(0.99f, 0.01f), true, true, 0.02f);
            Assert.AreEqual(1, sloppy.Pricks);
            Assert.AreEqual(0, sloppy.Index, "Pudło nie robi szwu");
            while (!sloppy.Done) { var t = sloppy.Targets[sloppy.Index]; sloppy.Tick(new Vector2(t.x + 0.05f, t.y), true, true, 0.02f); }
            Assert.Less(sloppy.Quality, 0.6f);
            Assert.GreaterOrEqual(sloppy.Quality, StitchGame.WorstQuality);
        }
    }
}
