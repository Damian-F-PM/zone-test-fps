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
            Assert.AreEqual(_def.Length, _rig.Muzzle.localPosition.z, 0.002f);
        }

        [Test]
        public void LeftGrip_InFrontOfRightGrip()
        {
            Assert.Greater(_rig.LeftGrip.localPosition.z, _rig.RightGrip.localPosition.z + 0.15f);
        }

        [Test]
        public void Grips_HaveHandOrientation()
        {
            // Chwyty jako walce: prawy pionowo w dół, wnętrze dłoni z prawej; lewy wzdłuż łoża, wnętrze dłoni od spodu.
            Assert.Less((_rig.RightGrip.localRotation * Vector3.up).y, -0.7f);
            Assert.Less((_rig.RightGrip.localRotation * Vector3.forward).x, -0.7f);
            Assert.Less((_rig.LeftGrip.localRotation * Vector3.up).z, -0.9f);
            Assert.Greater((_rig.LeftGrip.localRotation * Vector3.forward).y, 0.7f);
        }

        [Test]
        public void Weapon_HasNoColliders()
        {
            Assert.AreEqual(0, _rig.GetComponentsInChildren<Collider>().Length);
        }

        [Test]
        public void ReloadPoints_AreDirectChildrenOfWeapon()
        {
            var rig = WeaponBuilder.BuildCarbine(WeaponBuilder.CreateCarbineDefinition(), null, null);
            try
            {
                foreach (var t in new[] { rig.Magazine, rig.MagazineGrip, rig.MagazineOut, rig.BoltCatch })
                {
                    Assert.IsNotNull(t);
                    Assert.AreSame(rig.transform, t.parent, $"{t.name} musi być bezpośrednim dzieckiem broni");
                }
                Assert.Less(rig.MagazineOut.localPosition.y, rig.MagazineGrip.localPosition.y, "Wysunięcie magazynka w dół");
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }
    }
}
