using NUnit.Framework;
using Strefa.Weapons;

namespace Strefa.Tests
{
    public class CombatModeTests
    {
        private static readonly CombatModeSettings S = new CombatModeSettings();

        [Test]
        public void StartsInPatrol_AimSwitchesToEngagement_PatrolAfterQuietTime()
        {
            var m = new CombatModeModel();
            Assert.AreEqual(CombatMode.Patrol, m.Tick(0f, false, -10f, S), "start w patrolu");
            Assert.AreEqual(CombatMode.Engagement, m.Tick(1f, true, -10f, S), "PPM");
            Assert.AreEqual(CombatMode.Engagement, m.Tick(1f + S.PatrolAfter - 0.1f, false, -10f, S));
            Assert.AreEqual(CombatMode.Patrol, m.Tick(1f + S.PatrolAfter + 0.1f, false, -10f, S), "po progu bez strzału i celowania");
        }

        [Test]
        public void ShotsDelayPatrol_ButHipShotDoesNotStartEngagement()
        {
            var m = new CombatModeModel();
            m.Tick(0f, true, -10f, S);
            m.Tick(0.5f, false, -10f, S);
            Assert.AreEqual(CombatMode.Engagement, m.Tick(20f, false, 20f, S), "strzał w walce");
            Assert.AreEqual(CombatMode.Engagement, m.Tick(20f + S.PatrolAfter - 1f, false, 20f, S), "próg liczony od ostatniego strzału");
            Assert.AreEqual(CombatMode.Patrol, m.Tick(20f + S.PatrolAfter + 1f, false, 20f, S));
            Assert.AreEqual(CombatMode.Patrol, m.Tick(100f, false, 100f, S), "strzał z biodra w patrolu nie zmienia trybu");
            Assert.AreEqual(0f, m.TimeToPatrol(100f, S));
        }

        [Test]
        public void Carry_PatrolMapsReadyStances()
        {
            Assert.AreEqual(WeaponCarry.CompressedLowReady, CombatModeModel.CarryFor(CombatMode.Patrol, ReadyStance.LowReady));
            Assert.AreEqual(WeaponCarry.Hip, CombatModeModel.CarryFor(CombatMode.Patrol, ReadyStance.Forward));
            Assert.AreEqual(WeaponCarry.Slung, CombatModeModel.CarryFor(CombatMode.Patrol, ReadyStance.HighReady));
            Assert.AreEqual(WeaponCarry.LowReady, CombatModeModel.CarryFor(CombatMode.Engagement, ReadyStance.LowReady));
            Assert.AreEqual(WeaponCarry.Forward, CombatModeModel.CarryFor(CombatMode.Engagement, ReadyStance.Forward));
            Assert.AreEqual(WeaponCarry.HighReady, CombatModeModel.CarryFor(CombatMode.Engagement, ReadyStance.HighReady));
        }

        [Test]
        public void AdsFromPatrolCarry_IsFaster_HipFastest()
        {
            float compressed = CombatModeModel.AdsSpeedFrom(WeaponCarry.CompressedLowReady, S);
            float hip = CombatModeModel.AdsSpeedFrom(WeaponCarry.Hip, S);
            Assert.AreEqual(1f, CombatModeModel.AdsSpeedFrom(WeaponCarry.LowReady, S));
            Assert.That(compressed, Is.GreaterThan(1f));
            Assert.That(hip, Is.GreaterThan(compressed));
        }

        [Test]
        public void Force_SetsModeAndTimer()
        {
            var m = new CombatModeModel();
            m.Force(CombatMode.Engagement, 5f, S);
            Assert.AreEqual(CombatMode.Engagement, m.Tick(6f, false, -10f, S));
            m.Force(CombatMode.Patrol, 6f, S);
            Assert.AreEqual(CombatMode.Patrol, m.Tick(6.1f, false, -10f, S));
        }
    }
}
