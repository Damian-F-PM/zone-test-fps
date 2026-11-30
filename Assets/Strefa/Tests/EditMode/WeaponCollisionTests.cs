using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponCollisionTests
    {
        private readonly WeaponCollisionSettings _s = new WeaponCollisionSettings();

        [Test]
        public void NoPenetration_NoReaction()
        {
            var (retract, forced) = WeaponCollision.Decide(0f, null, true, true, _s);
            Assert.AreEqual(0f, retract);
            Assert.IsNull(forced);
        }

        [Test]
        public void SmallPenetration_RetractsOnly()
        {
            var (retract, forced) = WeaponCollision.Decide(0.06f, null, true, true, _s);
            Assert.AreEqual(0.06f, retract, 0.0001f);
            Assert.IsNull(forced);
        }

        [Test]
        public void LargePenetration_ForcesLowReadyWhenClear()
        {
            var (_, forced) = WeaponCollision.Decide(0.3f, null, true, true, _s);
            Assert.AreEqual(ReadyStance.LowReady, forced);
        }

        [Test]
        public void LargePenetration_ForcesHighReadyWhenOnlyHighClear()
        {
            var (_, forced) = WeaponCollision.Decide(0.3f, null, false, true, _s);
            Assert.AreEqual(ReadyStance.HighReady, forced);
        }

        [Test]
        public void NothingClear_LowReadyFullyRetracted()
        {
            var (retract, forced) = WeaponCollision.Decide(0.3f, null, false, false, _s);
            Assert.AreEqual(ReadyStance.LowReady, forced);
            Assert.AreEqual(_s.MaxRetract, retract, 0.0001f);
        }

        [Test]
        public void Hysteresis_KeepsForcedStanceUntilRelease()
        {
            var (_, keep) = WeaponCollision.Decide(_s.MaxRetract * 0.7f, ReadyStance.HighReady, true, true, _s);
            Assert.AreEqual(ReadyStance.HighReady, keep, "Wymuszona pozycja nie powinna się zmieniać ani puszczać powyżej progu");
            var (_, released) = WeaponCollision.Decide(_s.MaxRetract * 0.3f, ReadyStance.HighReady, true, true, _s);
            Assert.IsNull(released);
        }

        [Test]
        public void Measure_FindsWallAhead()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0f, 0f, 0.6f);
            wall.transform.localScale = new Vector3(2f, 2f, 0.2f); // przednia ściana na z = 0,5
            Physics.SyncTransforms();
            float free = WeaponCollision.Measure(Vector3.zero, Vector3.forward, 0.85f, 0.04f, ~0, null, 0.1f);
            Object.DestroyImmediate(wall);
            Assert.AreEqual(0.46f, free, 0.01f); // 0,5 - promień sfery
        }

        [Test]
        public void Measure_IgnoresOwnColliders()
        {
            var owner = new GameObject("Owner");
            var own = GameObject.CreatePrimitive(PrimitiveType.Cube);
            own.transform.SetParent(owner.transform, false);
            own.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            Physics.SyncTransforms();
            float free = WeaponCollision.Measure(Vector3.zero, Vector3.forward, 0.85f, 0.04f, ~0, owner.transform, 0.1f);
            Object.DestroyImmediate(owner);
            Assert.AreEqual(0.85f, free, 0.001f);
        }

        [Test]
        public void Suppressor_ExtendsWeaponLength()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                float baseLength = rig.Length;
                var modular = rig.GetComponent<ModularWeapon>();
                var suppressor = WeaponPartCatalogBuilder.Build().Get("suppressor_556");
                Assert.IsTrue(modular.Assembly.TryInstallAt("barrel/muzzle", suppressor.CreateItem(), out string reason), reason);
                modular.Rebuild();
                Assert.AreEqual(baseLength + 0.15f, rig.Length, 0.0001f);
                modular.Assembly.Remove(modular.Assembly.Find("barrel"), "muzzle");
                modular.Rebuild();
                Assert.AreEqual(baseLength, rig.Length, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(rig.gameObject);
                Object.DestroyImmediate(def);
            }
        }
    }
}
