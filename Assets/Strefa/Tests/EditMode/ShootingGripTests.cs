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
        public void Rested_ReachesHandguardFront_WhenPartGivesIt()
        {
            var p = SupportGrip.LocalPosition(Left, Right, Mag, false, _def, 0f, 1f, 0.2f);
            Assert.AreEqual(Left.z + 0.2f, p.z, 1e-5f, "dłoń przy przodzie łoża zamiast RestedHandReach");
            p = SupportGrip.LocalPosition(Left, Right, Mag, false, _def, 0f, 0.5f, 0.2f);
            Assert.AreEqual(Left.z + 0.1f, p.z, 1e-5f, "zasięg ręki skraca sięgnięcie");
            Assert.AreEqual(Left, SupportGrip.LocalPosition(Left, Right, Mag, true, _def, 0f, 1f, 0.2f), "chwyt przedni bez zmian");
        }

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
        public void Pistol_TwoHandedGrip_Unchanged()
        {
            var left = new Vector3(-0.05f, -0.01f, 0.03f);
            var right = new Vector3(0.03f, 0.02f, 0.02f);
            Assert.AreEqual(left, SupportGrip.LocalPosition(left, right, Mag, false, _def, 0f));
            Assert.AreEqual(left, SupportGrip.LocalPosition(left, right, Mag, false, _def, 1f));
        }

        [Test]
        public void Tired_TubeMagazineAhead_SlidesBackBetweenGrips()
        {
            var tube = new Vector3(0f, -0.05f, Left.z + 0.1f);
            var p = SupportGrip.LocalPosition(Left, Right, tube, false, _def, 1f);
            Assert.AreEqual(Vector3.Lerp(Left, Right, _def.TiredHandBack).z, p.z, 1e-5f, "Bez gniazda pod spodem: część drogi do chwytu pistoletowego");
            Assert.AreEqual(Left.x, p.x, 1e-5f, "Dłoń zostaje z boku broni");
            Assert.AreEqual(Left.y, p.y, 1e-5f);
        }

        [Test]
        public void Tired_SideBoxMagazine_Ignored()
        {
            var box = new Vector3(-0.3f, 0f, 0.25f);
            var p = SupportGrip.LocalPosition(Left, Right, box, false, _def, 1f);
            Assert.AreEqual(Left.x, p.x, 1e-5f, "Dłoń nie idzie w bok do skrzynki z taśmą");
        }

        [Test]
        public void Rested_ReachScale_ShortensReach_NeverBehindGrip()
        {
            var p = SupportGrip.LocalPosition(Left, Right, Mag, false, _def, 0f, 0.5f);
            Assert.AreEqual(Left.z + _def.RestedHandReach * 0.5f, p.z, 1e-5f);
            Assert.AreEqual(Left, SupportGrip.LocalPosition(Left, Right, Mag, false, _def, 0f, 0f));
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
        public void Handler_RestedGrip_ScalesBetweenValues()
        {
            var go = new GameObject("handler");
            try
            {
                var h = go.AddComponent<WeaponHandler>();
                Assert.AreEqual(1.3f, h.GripScale(1.3f, 0.8f), 1e-5f, "Domyślnie wypoczęty");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
