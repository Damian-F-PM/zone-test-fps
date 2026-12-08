using NUnit.Framework;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class ShootingGripTests
    {
        private static readonly Vector3 Left = new Vector3(0f, -0.02f, 0.45f);
        private static readonly Vector3 Right = new Vector3(0f, -0.08f, 0.12f);
        private static readonly Vector3 Mag = new Vector3(0f, -0.15f, 0.25f);

        private WeaponDefinition _def;
        [SetUp] public void SetUp() => _def = ScriptableObject.CreateInstance<WeaponDefinition>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(_def);

        [Test]
        public void Rested_ReachesFurtherAlongHandguard()
        {
            var p = SupportGrip.LocalPosition(Left, Right, Mag, false, _def, 0f);
            Assert.AreEqual(Left.z + _def.RestedHandReach, p.z, 1e-5f);
        }

        [Test]
        public void Rested_OnForegrip_StaysOnGrip()
        {
            Assert.AreEqual(Left, SupportGrip.LocalPosition(Left, Right, Mag, true, _def, 0f));
        }

        [Test]
        public void Tired_HandAtMagwell_BetweenGrips()
        {
            var p = SupportGrip.LocalPosition(Left, Right, Mag, false, _def, 1f);
            Assert.Less(p.z, Left.z - 0.1f, "Dłoń wyraźnie bliżej ciała");
            Assert.Greater(p.z, Right.z, "Przed chwytem pistoletowym");
            var noMag = SupportGrip.LocalPosition(Left, Right, null, false, _def, 1f);
            Assert.Less(noMag.z, Left.z - 0.1f);
            Assert.Greater(noMag.z, Right.z);
        }

        [Test]
        public void GripFatigue_SwitchesAroundSeventyPercent()
        {
            var status = new LongFatigueStatus();
            Assert.AreEqual(0f, status.GripFatigue(0.5f), 1e-5f);
            Assert.AreEqual(0.5f, status.GripFatigue(0.7f), 1e-3f);
            Assert.AreEqual(1f, status.GripFatigue(0.85f), 1e-5f);
        }

        [Test]
        public void Recoil_SoftImpulse_BuildsUpOverTime()
        {
            var hard = new WeaponRecoil();
            var soft = new WeaponRecoil();
            hard.Kick(2.5f, 0.025f, 0f);
            soft.Kick(2.5f, 0.025f, 0f, 0.035f);
            Assert.AreEqual(0f, soft.Angles.x, 1e-5f, "Miękki impuls jeszcze nie oddany");
            hard.Step(1f / 60f, 0.09f);
            soft.Step(1f / 60f, 0.09f);
            Assert.Less(Mathf.Abs(soft.Angles.x), Mathf.Abs(hard.Angles.x), "Łagodniejszy szczyt na początku");
            for (int i = 0; i < 90; i++) soft.Step(1f / 60f, 0.09f);
            Assert.Less(Mathf.Abs(soft.Angles.x), 0.05f, "Wraca do zera");
        }

        [Test]
        public void Handler_RestedGrip_ScalesBetweenValues()
        {
            var go = new GameObject("handler");
            try
            {
                var h = go.AddComponent<WeaponHandler>();
                Assert.AreEqual(0.8f, h.GripScale(0.8f, 1.15f), 1e-5f, "Domyślnie wypoczęty");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
