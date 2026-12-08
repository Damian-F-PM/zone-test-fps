using NUnit.Framework;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class RecoilModelTests
    {
        private static float Integrate(RecoilForcing f, float p)
        {
            float sum = 0f;
            for (float t = 0f; t < f.Duration + 0.01f; t += 1e-5f) sum += f.Force(t, p) * 1e-5f;
            return sum;
        }

        [Test]
        public void Forcing_ConservesMomentum_SplitIntoTwoPulses()
        {
            var f = new RecoilForcing();
            Assert.AreEqual(6f, Integrate(f, 6f), 0.02f);
            f.SecondaryShare = 0f;
            Assert.AreEqual(6f, Integrate(f, 6f), 0.02f);
            Assert.AreEqual(0f, f.Force(f.SecondaryDelay + 0.005f, 6f), 1e-5f, "Broń powtarzalna: bez impulsu wtórnego");
        }

        [Test]
        public void Momentum_FromAmmo_Plausible()
        {
            Assert.IsTrue(AmmoRecoilTable.TryMomentum("Ammo.556x45", 1.75f, out float rifle));
            Assert.IsTrue(AmmoRecoilTable.TryMomentum("Ammo.9x19", 1.75f, out float pistol));
            Assert.IsTrue(AmmoRecoilTable.TryMomentum("Ammo.762x51", 1.75f, out float battle));
            Assert.That(rifle, Is.InRange(5f, 8f));
            Assert.Less(pistol, rifle);
            Assert.Greater(battle, rifle * 1.5f);
            Assert.IsFalse(AmmoRecoilTable.TryMomentum("Ammo.nieznany", 1.75f, out _));
        }

        private static float PeakRise(float momentum, float mass = 3.4f, float bore = 0.05f, float gain = 1f)
        {
            var r = new WeaponRecoil();
            r.Plant.Mass = mass; r.Plant.Inertia = mass * 0.36f * 0.36f; r.Plant.BoreHeight = bore; r.Plant.Gain = gain;
            r.Fire(new RecoilForcing(), momentum, 0f);
            float peak = 0f;
            for (int i = 0; i < 300; i++) { r.Step(0.002f); peak = Mathf.Max(peak, -r.Angles.x); }
            return peak;
        }

        [Test]
        public void Rise_GrowsWithMomentumAndBoreHeight_ShrinksWithMassAndGrip()
        {
            float base_ = PeakRise(6.4f);
            Assert.That(base_, Is.InRange(1f, 6f), "Karabinek 5,56: kilka stopni");
            Assert.Greater(PeakRise(12f), base_);
            Assert.Greater(PeakRise(6.4f, bore: 0.08f), base_);
            Assert.Less(PeakRise(6.4f, mass: 5f), base_);
            Assert.Less(PeakRise(6.4f, gain: 1.3f), base_, "Pewniejszy chwyt");
        }

        [Test]
        public void Stable_ReturnsToZeroAfterBurst()
        {
            var r = new WeaponRecoil();
            for (int s = 0; s < 10; s++) { r.Fire(new RecoilForcing(), 6.4f, s % 2 == 0 ? 1f : -1f); r.Step(0.1f); }
            for (int i = 0; i < 200; i++) r.Step(1f / 60f);
            Assert.Less(Mathf.Abs(r.Angles.x), 0.1f);
            Assert.Less(Mathf.Abs(r.Angles.y), 0.1f);
        }
    }
}
