using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponBuilderTests
    {
        private WeaponDefinition _def;
        private WeaponRig _rig;

        [SetUp]
        public void SetUp()
        {
            _def = WeaponBuilder.CreateCarbineDefinition();
            _rig = WeaponBuilder.BuildCarbine(_def, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_rig.gameObject);
            Object.DestroyImmediate(_def);
        }

        [Test]
        public void RigPointsExist()
        {
            Assert.IsNotNull(_rig.RightGrip);
            Assert.IsNotNull(_rig.LeftGrip);
            Assert.IsNotNull(_rig.Muzzle);
            Assert.IsNotNull(_rig.SightEye);
            Assert.AreSame(_def, _rig.Definition);
        }

        [Test]
        public void Muzzle_AtDefinitionLength()
        {
            Assert.AreEqual(_def.Length, _rig.Muzzle.localPosition.z, 0.0001f);
        }

        [Test]
        public void LeftGrip_InFrontOfRightGrip()
        {
            Assert.Greater(_rig.LeftGrip.localPosition.z, _rig.RightGrip.localPosition.z + 0.15f);
        }

        [Test]
        public void Weapon_HasNoColliders()
        {
            Assert.AreEqual(0, _rig.GetComponentsInChildren<Collider>().Length);
        }
    }
}
