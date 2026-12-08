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

        [TestCase(3.88f, 4.66f, 1.3f)]   // AR-15, chwyt wypoczęty
        [TestCase(3.88f, 4.66f, 0.51f)]  // AR-15, zmęczony (0,8 × powrót 0,64)
        [TestCase(3.4f, 14.2f, 0.51f)]   // strzelba 12
        [TestCase(0.65f, 3.13f, 1.3f)]   // pistolet 9 mm
        public void DefinitionDefaults_ReturnWithoutOscillation(float mass, float momentum, float gain)
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            try
            {
                var r = new WeaponRecoil();
                var p = r.Plant;
                p.Mass = mass; p.Inertia = mass * def.GyrationRadius * def.GyrationRadius; p.BoreHeight = def.BoreHeight;
                p.LinearPid = def.LinearPid; p.PitchPid = def.PitchPid; p.YawPid = def.YawPid; p.Gain = gain;
                r.Fire(def.Forcing, momentum, 0f);
                float peak = 0f, below = 0f, at05 = 0f;
                for (int i = 1; i <= 600; i++)
                {
                    r.Step(0.001f);
                    float rise = -r.Angles.x;
                    peak = Mathf.Max(peak, rise); below = Mathf.Min(below, rise);
                    if (i == 500) at05 = Mathf.Abs(rise);
                }
                Assert.Less(-below, peak * 0.1f, "Przeregulowanie poniżej 10%");
                Assert.Less(at05, peak * 0.1f, "Po 0,5 s lufa wraca do celu");
            }
            finally { Object.DestroyImmediate(def); }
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
