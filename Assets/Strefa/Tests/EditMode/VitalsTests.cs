using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Vitals;

namespace Strefa.Tests
{
    public class VitalsTests
    {
        private static ExertionContext Still => new ExertionContext { WalkSpeed = 2.5f, SprintSpeed = 5f };
        private static ExertionContext Walk => new ExertionContext { Speed = 2.5f, WalkSpeed = 2.5f, SprintSpeed = 5f };
        private static ExertionContext Sprint(float load = 0f) => new ExertionContext { Speed = 5f, WalkSpeed = 2.5f, SprintSpeed = 5f, LoadRatio = load };
        private static ExertionContext Ads(float moment = 1.36f) => new ExertionContext { WalkSpeed = 2.5f, SprintSpeed = 5f, WeaponRaised = true, Ads = 1f, WeaponMoment = moment };

        private static VitalsModel Model() => new VitalsModel(PlayerVitals.DefaultStatuses());

        private static void Run(VitalsModel model, ExertionContext c, float seconds, float dt = 0.05f)
        {
            for (float t = 0f; t < seconds; t += dt) model.Tick(c, dt);
        }

        // --- Kanały i modyfikatory ---

        [Test]
        public void Channels_EmptyGiveIdentity()
        {
            var totals = new StatTotals();
            Assert.AreEqual(0f, totals.Get(VitalChannels.Tremor));
            Assert.AreEqual(1f, totals.Get(VitalChannels.AdsSpeedScale));
        }

        [Test]
        public void Channels_CombineBySumProductMax()
        {
            var totals = new StatTotals();
            totals.Add(VitalChannels.Tremor, 0.1f); totals.Add(VitalChannels.Tremor, 0.2f);
            totals.Add(VitalChannels.AdsSpeedScale, 0.5f); totals.Add(VitalChannels.AdsSpeedScale, 0.5f);
            totals.Add(VitalChannels.PostureError, 0.3f); totals.Add(VitalChannels.PostureError, 0.7f);
            Assert.AreEqual(0.3f, totals.Get(VitalChannels.Tremor), 1e-5f);
            Assert.AreEqual(0.25f, totals.Get(VitalChannels.AdsSpeedScale), 1e-5f);
            Assert.AreEqual(0.7f, totals.Get(VitalChannels.PostureError), 1e-5f);
        }

        [Test]
        public void Modifier_Timed_ExpiresAndPermanent_RemovedBySource()
        {
            var model = new VitalsModel();
            var coffee = new object();
            model.AddModifier(coffee, VitalChannels.HeartRateOffset, 10f, 1f);
            model.AddModifier("stymulant", VitalChannels.HeartRateOffset, -15f);
            model.Tick(Still, 0.5f);
            Assert.AreEqual(-5f, model.Get(VitalChannels.HeartRateOffset), 1e-4f);
            model.Tick(Still, 0.6f);
            Assert.AreEqual(-15f, model.Get(VitalChannels.HeartRateOffset), 1e-4f);
            Assert.AreEqual(1, model.RemoveSource("stymulant"));
            model.Tick(Still, 0.1f);
            Assert.AreEqual(0f, model.Get(VitalChannels.HeartRateOffset), 1e-4f);
        }

        private sealed class TestColdStatus : PlayerStatus
        {
            public override string DisplayName => "Zimno";
            public override float Value { get; set; } = 1f;
            public override void Tick(VitalsModel model, in ExertionContext context, float dt) { }
            public override void Contribute(StatTotals totals) => totals.Add(VitalChannels.Tremor, 0.5f * Value);
        }

        [Test]
        public void Status_AddedAtRuntime_ContributesUntilRemoved()
        {
            var model = Model();
            Run(model, Still, 1f);
            float before = model.Get(VitalChannels.Tremor);
            var cold = new TestColdStatus();
            model.AddStatus(cold);
            model.Tick(Still, 0.05f);
            Assert.AreEqual(before + 0.5f, model.Get(VitalChannels.Tremor), 1e-3f);
            model.RemoveStatus(cold);
            model.Tick(Still, 0.05f);
            Assert.AreEqual(before, model.Get(VitalChannels.Tremor), 1e-3f);
        }

        // --- Tętno ---

        [Test]
        public void Heart_Target_RisesWithEffortLoadAndCrouch()
        {
            var heart = new HeartRateStatus();
            float rest = heart.TargetFor(Still, 0f), walk = heart.TargetFor(Walk, 0f), sprint = heart.TargetFor(Sprint(), 0f);
            Assert.AreEqual(65f, rest, 0.01f);
            Assert.AreEqual(90f, walk, 0.01f);
            Assert.AreEqual(160f, sprint, 0.01f);
            Assert.Greater(heart.TargetFor(Sprint(1f), 0f), sprint);
            var crouchWalk = new ExertionContext { Speed = 1.3f, WalkSpeed = 2.5f, SprintSpeed = 5f, Crouched = true };
            var slowWalk = crouchWalk; slowWalk.Crouched = false;
            Assert.Greater(heart.TargetFor(crouchWalk, 0f), heart.TargetFor(slowWalk, 0f));
            Assert.LessOrEqual(heart.TargetFor(Sprint(5f), 50f), heart.Max);
            var tactical = Sprint(); tactical.Speed = 6.5f; tactical.TacticalSprint = true;
            Assert.AreEqual(185f, heart.TargetFor(tactical, 0f), 0.01f);
        }

        [Test]
        public void Heart_RisesFast_FallsSlow()
        {
            var model = Model();
            var heart = model.Get<HeartRateStatus>();
            Run(model, Sprint(), 8f);
            float afterSprint = heart.Value;
            Assert.Greater(afterSprint, 140f, "Po 8 s sprintu tętno blisko 160");
            Run(model, Still, 8f);
            Assert.Greater(heart.Value, 110f, "Po 8 s odpoczynku tętno wciąż wysokie");
            Run(model, Still, 120f);
            Assert.Less(heart.Value, 70f);
        }

        [Test]
        public void Heart_FallsSlower_WhenLongFatigued()
        {
            float Fall(float fatigue)
            {
                var model = Model();
                model.Get<HeartRateStatus>().Value = 160f;
                model.Get<LongFatigueStatus>().Value = fatigue;
                Run(model, Still, 10f);
                return model.Get<HeartRateStatus>().Value;
            }
            Assert.Greater(Fall(1f), Fall(0f) + 5f);
        }

        [Test]
        public void Heart_DrivesBreathAndPulse_PulseHiddenAtRest()
        {
            var model = Model();
            Run(model, Still, 1f);
            float restBreath = model.Get(VitalChannels.BreathAmplitude), restRate = model.Get(VitalChannels.BreathRate);
            Assert.AreEqual(0f, model.Get(VitalChannels.PulseAmplitude), 1e-4f);
            model.Get<HeartRateStatus>().Value = 170f;
            model.Tick(Still, 0.01f);
            Assert.Greater(model.Get(VitalChannels.BreathAmplitude), restBreath * 3f);
            Assert.Greater(model.Get(VitalChannels.BreathRate), restRate * 2f);
            Assert.Greater(model.Get(VitalChannels.PulseAmplitude), 0.2f);
        }

        // --- Zmęczenie długie ---

        [Test]
        public void LongFatigue_EightMinutesSprintFullLoad_AboutHalf()
        {
            var model = Model();
            Run(model, Sprint(1f), 480f, 0.1f);
            Assert.AreEqual(0.5f, model.Get<LongFatigueStatus>().Value, 0.06f);
        }

        [Test]
        public void LongFatigue_NoGainAtRest_RecoversOnlyWhenStill()
        {
            var model = Model();
            var fatigue = model.Get<LongFatigueStatus>();
            fatigue.Value = 0.5f;
            Run(model, Walk, 60f, 0.1f);
            Assert.GreaterOrEqual(fatigue.Value, 0.5f, "Marsz bez obciążenia nie regeneruje");
            Run(model, Still, 600f, 0.1f);
            Assert.Less(fatigue.Value, 0.5f);
            Assert.Greater(fatigue.Value, 0.25f, "Regeneracja bardzo wolna");
        }

        [Test]
        public void LongFatigue_MakesPostureWorseAndAdsSlower()
        {
            var model = Model();
            model.Tick(Still, 0.01f);
            Assert.AreEqual(0f, model.Get(VitalChannels.PostureError), 1e-4f);
            Assert.AreEqual(1f, model.Get(VitalChannels.AdsSpeedScale), 1e-4f);
            model.Get<LongFatigueStatus>().Value = 0.8f;
            model.Tick(Still, 0.01f);
            Assert.Greater(model.Get(VitalChannels.PostureError), 0.5f);
            Assert.Less(model.Get(VitalChannels.AdsSpeedScale), 0.75f);
            Assert.Greater(model.Get(VitalChannels.Drift), 0.3f);
        }

        // --- Zmęczenie rąk ---

        [Test]
        public void Arms_ReferenceRifleInAds_FullAfterAMinute()
        {
            var model = Model();
            Run(model, Ads(), 30f);
            Assert.AreEqual(0.5f, model.Get<ArmFatigueStatus>().Value, 0.03f);
            Run(model, Ads(), 31f);
            Assert.AreEqual(1f, model.Get<ArmFatigueStatus>().Value, 1e-3f);
        }

        [Test]
        public void Arms_HeavierMomentAndOneHand_TireFaster_LoweredRecovers()
        {
            var arms = new ArmFatigueStatus();
            float baseRate = arms.Rate(Ads(), 0f);
            Assert.Greater(arms.Rate(Ads(1.36f + 0.5f * 1f), 0f), baseRate, "Tłumik na końcu lufy");
            var oneHand = Ads(); oneHand.OneHanded = true;
            Assert.AreEqual(baseRate * 2f, arms.Rate(oneHand, 0f), 1e-5f);
            Assert.Greater(arms.Rate(Ads(), 1f), baseRate);
            Assert.Less(arms.Rate(Still, 0f), 0f);
            var slung = Ads(); slung.Slung = true;
            Assert.Less(arms.Rate(slung, 0f), arms.Rate(Still, 0f), "Na pasie odpoczywa szybciej");
        }

        [Test]
        public void Arms_TremorAndSag_GrowWithFatigue()
        {
            var model = Model();
            model.Tick(Still, 0.01f);
            float tremor = model.Get(VitalChannels.Tremor);
            model.Get<ArmFatigueStatus>().Value = 1f;
            model.Tick(Ads(), 0.01f);
            Assert.Greater(model.Get(VitalChannels.Tremor), tremor + 0.3f);
            Assert.Greater(model.Get(VitalChannels.Sag), 1f);
        }

        // --- Wstrzymanie oddechu ---

        [Test]
        public void BreathHold_SuppressesBreath_ExhaustsAndSpikesHeart()
        {
            var model = Model();
            var hold = Ads(); hold.HoldBreath = true;
            Run(model, hold, 0.5f);
            Assert.Greater(model.Get(VitalChannels.BreathSuppression), 0.9f);
            Run(model, hold, 9f);
            var breath = model.Get<BreathHoldStatus>();
            Assert.IsFalse(breath.Holding, "Zapas wyczerpany");
            Assert.Greater(model.Get(VitalChannels.HeartRateOffset), 5f, "Po puszczeniu tętno skacze");
            Run(model, hold, 0.5f);
            Assert.IsFalse(breath.Holding, "Po wyczerpaniu trzeba odczekać");
        }

        [Test]
        public void BreathHold_ShorterAtHighHeartRate()
        {
            float HoldTime(float bpm)
            {
                var model = Model();
                var heart = model.Get<HeartRateStatus>();
                var hold = Ads(); hold.HoldBreath = true;
                float t = 0f;
                for (; t < 20f; t += 0.05f)
                {
                    heart.Value = bpm;
                    model.Tick(hold, 0.05f);
                    if (!model.Get<BreathHoldStatus>().Holding) break;
                }
                return t;
            }
            Assert.Greater(HoldTime(65f), HoldTime(180f) + 2f);
        }
    }
}
