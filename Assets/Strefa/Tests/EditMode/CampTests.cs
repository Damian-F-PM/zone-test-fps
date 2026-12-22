using NUnit.Framework;
using Strefa.Editor.Camp;
using Strefa.Editor.Wounds;
using Strefa.Vitals;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    public class CampTests
    {
        private CampSettings _s;
        private WoundCatalog _c;

        [SetUp]
        public void SetUp()
        {
            _s = CampSettingsBuilder.Build();
            _c = WoundCatalogBuilder.Build();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_s);
            foreach (var w in _c.Wounds) Object.DestroyImmediate(w);
            Object.DestroyImmediate(_c);
        }

        private CampActivity Act(string id) => _s.Activities.Find(a => a.Id == id);
        private static VitalsModel Model(out WoundsStatus w) { var m = new VitalsModel(PlayerVitals.DefaultStatuses()); w = m.Get<WoundsStatus>(); return m; }

        [Test]
        public void Night_FromDuskToDawn()
        {
            Assert.IsTrue(CampNight.IsNight(_s, 23f));
            Assert.IsTrue(CampNight.IsNight(_s, 2f));
            Assert.IsFalse(CampNight.IsNight(_s, 12f));
            Assert.AreEqual(7f, CampNight.HoursUntilDawn(_s, 22f), 1e-4f);
            Assert.AreEqual(4f, CampNight.HoursUntilDawn(_s, 1f), 1e-4f);
        }

        [Test]
        public void Sleep_RefusedByDay_RestsUntilDawn_AndAdvancesClock()
        {
            var m = Model(out _);
            Assert.IsNotNull(CampNight.Refusal(_s, Act("sleep"), 14f, null, true, false));
            var clock = new GameClock(22f, 1f);
            Assert.IsNull(CampNight.Refusal(_s, Act("sleep"), clock.Hours, null, true, false));
            StringAssert.Contains("wypoczęty", CampNight.Apply(_s, Act("sleep"), m, clock));
            Assert.AreEqual(5, clock.Hour);
            Assert.AreEqual(1, clock.Day);
            Assert.AreEqual(0f, m.Get<SleepDebtStatus>().Value, 1e-5f);
        }

        [Test]
        public void ActivitiesEatNight_ShortSleep_LeavesSleepDebt()
        {
            var m = Model(out _);
            var clock = new GameClock(1f, 1f);
            CampNight.Apply(_s, Act("weapon"), m, clock);
            Assert.AreEqual(2.5f, clock.Hours, 1e-3f);
            StringAssert.Contains("niewyspany", CampNight.Apply(_s, Act("sleep"), m, clock));
            Assert.AreEqual(1f - 2.5f / 6f, m.Get<SleepDebtStatus>().Value, 1e-3f);
            m.Tick(new ExertionContext(), 0.1f);
            Assert.Less(m.Get(VitalChannels.AdsSpeedScale), 1f, "Niewyspanie spowalnia celowanie");
        }

        [Test]
        public void Activity_RefusedWhenDawnTooClose()
        {
            StringAssert.Contains("świtem", CampNight.Refusal(_s, Act("weapon"), 4f, null, true, false));
            Assert.IsNotNull(CampNight.Refusal(_s, Act("weapon"), 22f, null, false, false), "Bez broni nie ma czego czyścić");
        }

        [Test]
        public void TreatWounds_StopsBleeding_LowersPain()
        {
            var m = Model(out var w);
            var gunshot = w.Inflict(_c.Get("gunshot"), BodyPart.Torso);
            Assert.IsNull(CampNight.Refusal(_s, Act("treat"), 22f, w, true, false));
            float pain = gunshot.Pain;
            CampNight.Apply(_s, Act("treat"), m, new GameClock(22f, 1f));
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
            Assert.IsTrue(gunshot.Cleaned);
            Assert.Less(gunshot.Pain, pain);
            Assert.IsNotNull(CampNight.Refusal(_s, Act("treat"), 23.5f, w, true, false), "Drugi raz nic nie da");
        }

        [Test]
        public void TreatWounds_HalvesSevereEffects_AndSleepHealsLightOnes()
        {
            var m = Model(out var w);
            var gunshot = w.Inflict(_c.Get("gunshot"), BodyPart.LeftLeg);
            w.Inflict(_c.Get("scratch"), BodyPart.LeftArm);
            CampNight.Apply(_s, Act("treat"), m, new GameClock(22f, 1f));
            Assert.AreEqual(_s.TreatedEffectScale, gunshot.EffectScale, 1e-4f);
            CampNight.Apply(_s, Act("sleep"), m, new GameClock(23.5f, 1f));
            Assert.AreEqual(1, w.Wounds.Count, "Draśnięcie zagoiło się przez noc, postrzał został");
            Assert.AreSame(gunshot, w.Wounds[0]);
        }

        [Test]
        public void RemoveTourniquet_RestoresLimb_KeepsWoundDressed()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("artery"), BodyPart.LeftLeg);
            w.Inflict(_c.Get("tourniquet"), BodyPart.LeftLeg);
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
            CampNight.Apply(_s, Act("tourniquet_off"), m, new GameClock(22f, 1f));
            Assert.IsFalse(w.HasTourniquet(BodyPart.LeftLeg));
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f, "Rana pod opaską porządnie opatrzona");
            Assert.IsNotNull(CampNight.Refusal(_s, Act("tourniquet_off"), 23f, w, true, false));
        }

        [Test]
        public void Sleep_WithBleedingWound_IsDeadly()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("gunshot"), BodyPart.LeftLeg);
            StringAssert.Contains("Wykrwawiłeś", CampNight.Apply(_s, Act("sleep"), m, new GameClock(22f, 1f)));
            Assert.IsTrue(w.Dead);
        }

        [Test]
        public void Sleep_WithoutBleeding_RestoresBlood_EasesPain()
        {
            var m = Model(out var w);
            var fracture = w.Inflict(_c.Get("fracture"), BodyPart.LeftArm);
            w.Value = 0.8f;
            float pain = fracture.Pain;
            CampNight.Apply(_s, Act("sleep"), m, new GameClock(22f, 1f));
            Assert.AreEqual(1f, w.Value, 1e-4f);
            Assert.Less(fracture.Pain, pain);
        }

        [Test]
        public void Save_RoundTrip_RestoresBodyAndClock()
        {
            var m = Model(out var w);
            var wound = w.Inflict(_c.Get("fracture"), BodyPart.RightLeg);
            wound.Splinted = true;
            wound.EffectScale = 0.45f;
            wound.Healing = 0.25f;
            w.Value = 0.9f;
            w.TakePainkiller(0.7f, 300f);
            m.Get<SleepDebtStatus>().Value = 0.4f;
            var clock = new GameClock(5f, 1f);
            clock.AdvanceGame(24f * 3600f);
            string json = CampSave.Capture(m, clock, new Vector3(1f, 2f, 3f), 90f).ToJson();

            var m2 = Model(out var w2);
            var clock2 = new GameClock(12f, 1f);
            var save = CampSave.FromJson(json);
            Assert.AreEqual(0, save.Restore(m2, clock2, _c.Get));
            Assert.AreEqual(1, clock2.Day);
            Assert.AreEqual(5, clock2.Hour);
            Assert.AreEqual(0.9f, w2.Value, 1e-4f);
            Assert.AreEqual(1, w2.Wounds.Count);
            Assert.IsTrue(w2.Wounds[0].Splinted);
            Assert.AreEqual(0.45f, w2.Wounds[0].EffectScale, 1e-4f);
            Assert.AreEqual(0.25f, w2.Wounds[0].Healing, 1e-4f);
            Assert.AreEqual(300f, w2.PainkillerSeconds, 1e-3f);
            Assert.AreEqual(0.4f, m2.Get<SleepDebtStatus>().Value, 1e-4f);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), save.Position);
        }
    }
}
