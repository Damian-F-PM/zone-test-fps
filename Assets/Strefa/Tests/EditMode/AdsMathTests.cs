using NUnit.Framework;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class AdsMathTests
    {
        [Test]
        public void HolderPoseForSight_PutsSightInEye_AlongView()
        {
            var eye = new Vector3(0.05f, 1.68f, 0.2f);
            var view = Quaternion.Euler(-12f, 37f, 0f);
            var sightLocal = new Vector3(0f, 0.075f, 0.12f);
            var (pos, rot) = AdsMath.HolderPoseForSight(eye, view, sightLocal, Quaternion.identity);

            Vector3 sightWorld = pos + rot * sightLocal;
            Assert.That(Vector3.Distance(eye, sightWorld), Is.LessThan(1e-4f));
            Assert.That(Vector3.Angle(view * Vector3.forward, rot * Vector3.forward), Is.LessThan(0.01f));
        }

        [Test]
        public void HolderPoseForSight_CantedSight_AlignsSightAxis()
        {
            // Np. kolimator na skośnym montażu: oś przyrządu obrócona względem broni.
            var sightRot = Quaternion.Euler(0f, 0f, 45f);
            var sightLocal = new Vector3(0.04f, 0.05f, 0.2f);
            var view = Quaternion.Euler(5f, -20f, 0f);
            var (pos, rot) = AdsMath.HolderPoseForSight(Vector3.one, view, sightLocal, sightRot);

            Assert.That(Vector3.Distance(Vector3.one, pos + rot * sightLocal), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(view, rot * sightRot), Is.LessThan(0.01f));
        }

        [Test]
        public void Fov_LerpsAndClamps()
        {
            Assert.AreEqual(75f, AdsMath.Fov(75f, 55f, 0f), 1e-4f);
            Assert.AreEqual(55f, AdsMath.Fov(75f, 55f, 1f), 1e-4f);
            Assert.AreEqual(65f, AdsMath.Fov(75f, 55f, 0.5f), 1e-4f);
            Assert.AreEqual(55f, AdsMath.Fov(75f, 55f, 3f), 1e-4f);
        }

        [Test]
        public void SensitivityScale_OneAtHip_LowerWhenZoomed()
        {
            Assert.AreEqual(1f, AdsMath.SensitivityScale(75f, 75f), 1e-5f);
            float s = AdsMath.SensitivityScale(75f, 55f);
            Assert.Less(s, 1f);
            Assert.Greater(s, 0.6f);
        }

        [Test]
        public void ZeroedShot_CrossesSightLineAtZeroDistance()
        {
            var muzzle = new Vector3(0f, 1.50f, 0.85f);
            var sight = new Vector3(0f, 1.545f, 0.12f);
            var dir = AdsMath.ZeroedShotDirection(muzzle, sight, Vector3.forward, 50f);
            // Na 50 m przed okiem tor przecina linię celowniczą.
            float t = (sight.z + 50f - muzzle.z) / dir.z;
            Vector3 atZero = muzzle + dir * t;
            Assert.AreEqual(sight.y, atZero.y, 1e-4f);
            Assert.AreEqual(0f, atZero.x, 1e-4f);
            Assert.Greater(dir.y, 0f, "Lufa pod linią celowniczą, więc strzał idzie lekko w górę");
        }

        [TestCase(ReadyStance.Forward, false, 0f, 1f, 1f, false, ExpectedResult = true)]
        [TestCase(ReadyStance.LowReady, false, 0f, 1f, 1f, false, ExpectedResult = false)]
        [TestCase(ReadyStance.Forward, true, 0f, 1f, 1f, false, ExpectedResult = false)]
        [TestCase(ReadyStance.Forward, false, 0.05f, 1f, 1f, false, ExpectedResult = false)]
        [TestCase(ReadyStance.Forward, false, 0f, 0f, 1f, false, ExpectedResult = false)]
        [TestCase(ReadyStance.Forward, false, 0f, 1f, 0.2f, false, ExpectedResult = false)]
        [TestCase(ReadyStance.Forward, false, 0f, 1f, 1f, true, ExpectedResult = false)]
        public bool CanAim(ReadyStance stance, bool forced, float retract, float shoulder, float leftHand, bool sprinting) =>
            AdsMath.CanAim(stance, forced, retract, shoulder, leftHand, sprinting);

        [Test]
        public void Recoil_KicksUpAndBack_ThenReturns()
        {
            var r = new WeaponRecoil();
            r.Fire(new RecoilForcing(), 6.4f, 0f);
            r.Step(0.03f);
            Assert.Less(r.Angles.x, -0.5f, "Lufa w górę");
            Assert.Less(r.Offset.z, -0.005f, "Broń do tyłu");
            for (int i = 0; i < 90; i++) r.Step(1f / 60f);
            Assert.Less(Mathf.Abs(r.Angles.x), 0.1f);
            Assert.Less(r.Offset.magnitude, 0.002f);
        }

        [Test]
        public void RangeTarget_OffsetFromCenter_ShooterPerspective()
        {
            // Strzelec patrzy wzdłuż +Z; punkt 10 cm w prawo i 5 cm w dół od środka.
            var o = RangeTarget.OffsetFromCenter(new Vector3(0f, 1.2f, 20f), Vector3.up, Vector3.forward, new Vector3(0.1f, 1.15f, 20f));
            Assert.AreEqual(0.1f, o.x, 1e-4f);
            Assert.AreEqual(-0.05f, o.y, 1e-4f);
        }
    }
}
