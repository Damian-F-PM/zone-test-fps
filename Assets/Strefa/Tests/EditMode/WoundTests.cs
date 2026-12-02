using NUnit.Framework;
using Strefa.Editor.Wounds;
using Strefa.Vitals;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    public class WoundTests
    {
        private WoundCatalog _c;

        [SetUp] public void SetUp() => _c = WoundCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var w in _c.Wounds) Object.DestroyImmediate(w);
            Object.DestroyImmediate(_c);
        }

        private static VitalsModel Model(out WoundsStatus wounds)
        {
            var model = new VitalsModel(PlayerVitals.DefaultStatuses());
            wounds = model.Get<WoundsStatus>();
            return model;
        }

        private static void Run(VitalsModel m, float seconds, float dt = 0.5f)
        {
            var c = new ExertionContext();
            for (float t = 0f; t < seconds; t += dt) m.Tick(c, dt);
        }

        [Test]
        public void DefaultStatuses_WoundsFirst_NoEffectWithoutWounds()
        {
            var m = Model(out var w);
            Assert.AreSame(w, m.Statuses[0], "Rany przed tętnem, żeby tętno widziało ich wkład");
            Run(m, 1f);
            Assert.AreEqual(1f, m.Get(WoundChannels.MoveSpeedScale), 1e-5f);
            Assert.AreEqual(0f, m.Get(WoundChannels.Pain), 1e-5f);
            Assert.AreEqual(1f, w.Value, 1e-5f);
        }

        [Test]
        public void Catalog_HasAllTestWounds()
        {
            foreach (var id in new[] { "scratch", "laceration", "gunshot", "bruise", "sprain", "fracture", "burn_hands", "artery" })
                Assert.IsNotNull(_c.Get(id), id);
        }

        [Test]
        public void Gunshot_BleedsUntilBandaged()
        {
            var m = Model(out var w);
            var wound = w.Inflict(_c.Get("gunshot"), BodyPart.LeftLeg);
            Run(m, 60f);
            Assert.AreEqual(1f - 0.04f, w.Value, 1e-3f, "4% krwi na minutę");
            wound.Bandaged = true;
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
        }

        [Test]
        public void Scratch_ClotsByItself_ThenBloodReturns()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("scratch"), BodyPart.LeftArm);
            Run(m, 60f);
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
            float after = w.Value;
            Assert.Less(after, 1f);
            Run(m, 60f);
            Assert.Greater(w.Value, after, "Bez krwawienia krew wolno wraca");
        }

        [Test]
        public void Effects_DependOnBodyPart()
        {
            var arm = Model(out var wa);
            wa.Inflict(_c.Get("gunshot"), BodyPart.RightArm);
            Run(arm, 0.5f);
            var leg = Model(out var wl);
            wl.Inflict(_c.Get("gunshot"), BodyPart.RightLeg);
            Run(leg, 0.5f);

            Assert.AreEqual(1f, arm.Get(WoundChannels.MoveSpeedScale), 1e-4f, "Ręka nie spowalnia ruchu");
            Assert.Greater(arm.Get(WoundChannels.RopeGripDrainScale), 2f);
            Assert.Less(leg.Get(WoundChannels.MoveSpeedScale), 0.7f);
            Assert.Greater(leg.Get(WoundChannels.FootstepNoiseScale), 1.2f);
            Assert.Less(leg.Get(WoundChannels.KickPowerScale), 0.5f);
            Assert.Greater(arm.Get(VitalChannels.Tremor), leg.Get(VitalChannels.Tremor), "Ranna ręka trzęsie się bardziej");
        }

        [Test]
        public void Wounds_Stack_ProductsMultiply()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("sprain"), BodyPart.LeftLeg);
            w.Inflict(_c.Get("bruise"), BodyPart.RightLeg);
            Run(m, 0.5f);
            Assert.AreEqual(0.65f * 0.9f, m.Get(WoundChannels.MoveSpeedScale), 1e-4f);
        }

        [Test]
        public void Fracture_CannotHitTorso()
        {
            var m = Model(out var w);
            Assert.IsNull(w.Inflict(_c.Get("fracture"), BodyPart.Torso));
            Assert.IsNotNull(w.Inflict(_c.Get("fracture"), BodyPart.LeftLeg));
        }

        [Test]
        public void Pain_FadesToResidual_AndRaisesHeartRate()
        {
            var m = Model(out var w);
            var wound = w.Inflict(_c.Get("bruise"), BodyPart.LeftArm);
            Run(m, 0.5f);
            float early = wound.Pain;
            Assert.Greater(m.Get(VitalChannels.HeartRateOffset), 0f);
            Run(m, 1200f, 2f);
            Assert.Less(wound.Pain, early);
            Assert.AreEqual(0.4f * 0.2f, wound.Pain, 0.01f, "Zostaje część stała bólu");
        }

        [Test]
        public void Artery_KillsWithinMinutes_ClearRestores()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("artery"), BodyPart.LeftLeg);
            Run(m, 60f);
            Assert.IsFalse(w.Dead);
            Assert.Greater(m.Get(VitalChannels.Tremor), 0.1f, "Utrata krwi trzęsie rękami");
            Run(m, 180f);
            Assert.IsTrue(w.Dead);
            w.Clear();
            Assert.AreEqual(1f, w.Value, 1e-6f);
            Assert.AreEqual(0, w.Wounds.Count);
        }

        [Test]
        public void Glass_CrouchingSlowIsSafe_RunningIsRisky()
        {
            var s = new GlassSpec();
            Assert.AreEqual(0f, GlassHazardMath.CutChancePerMeter(1.3f, true, 2.5f, s), 1e-6f);
            float walk = GlassHazardMath.CutChancePerMeter(2.5f, false, 2.5f, s);
            float run = GlassHazardMath.CutChancePerMeter(5f, false, 2.5f, s);
            Assert.AreEqual(s.CutChancePerMeter, walk, 1e-5f);
            Assert.Greater(run, 3f * walk);
            Assert.Greater(GlassHazardMath.CutChance(walk, 8f), 0.5f, "Przejście 8 m marszem raczej kończy się skaleczeniem");
            Assert.Less(GlassHazardMath.Noise(true, 1f, 2.5f, s), GlassHazardMath.Noise(false, 2.5f, 2.5f, s));
        }

        [Test]
        public void Footsteps_LimpingIsLouder()
        {
            var s = new FootstepSettings();
            float crouch = FootstepMath.Radius(1.3f, true, 2.5f, 5f, s, 1f);
            float walk = FootstepMath.Radius(2.5f, false, 2.5f, 5f, s, 1f);
            float sprint = FootstepMath.Radius(5f, false, 2.5f, 5f, s, 1f);
            Assert.Less(crouch, walk);
            Assert.Less(walk, sprint);
            Assert.AreEqual(walk * 1.6f, FootstepMath.Radius(2.5f, false, 2.5f, 5f, s, 1.6f), 1e-4f);
            Assert.AreEqual(0f, FootstepMath.Radius(0f, false, 2.5f, 5f, s, 1f), 1e-6f);
        }
    }
}
