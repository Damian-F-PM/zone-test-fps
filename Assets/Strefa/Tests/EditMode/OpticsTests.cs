using NUnit.Framework;
using Strefa.Devices;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Lasery, kolimator i luneta (obraz w obrazie) na szynach broni.</summary>
    public class OpticsTests
    {
        private WeaponPartCatalog _c;

        [SetUp]
        public void SetUp() => _c = WeaponPartCatalogBuilder.Build();

        private ItemInstance New(string id) => _c.Get(id).CreateItem();

        [Test]
        public void M4TopRail_TakesCarryHandle_RedDot_AndScope()
        {
            var slot = _c.Get("ar_upper_m4a1").FindSlot("top");
            Assert.IsTrue(slot.IsRail);
            foreach (var id in new[] { "ar_carry_handle", "sight_reddot", "sight_scope_4x" })
                Assert.IsTrue(slot.Fits(_c.Get(id), out string reason), $"{id}: {reason}");
            Assert.IsFalse(slot.Fits(_c.Get("laser_visible"), out _), "laser nie na szynę celownika");
        }

        [Test]
        public void CarryHandle_StaysWhereItWas_OnTheNewRail()
        {
            var a = _c.Presets[1].Build(); // M4A1 z rączką
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.SightEye, out var eye, out _));
            Assert.AreEqual(0.094f, eye.y, 1e-4f, "linia celowania przez przeziernik jak dawniej");
            Assert.AreEqual(-0.24f, eye.z, 1e-4f);
        }

        [Test]
        public void RedDot_MovesEyeOntoItsOpticalAxis_AndScopeToEyeRelief()
        {
            var a = _c.Presets[1].Build();
            var upper = a.Find("upper");
            a.Remove(upper, "top");
            Assert.IsTrue(a.TryInstall(upper, "top", New("sight_reddot"), out string reason), reason);
            var layout = a.Layout();
            Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.SightEye, out var eye, out _));
            Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, OpticsAnchors.Reticle, out var dot, out _));
            Assert.AreEqual(dot.x, eye.x, 1e-5f);
            Assert.AreEqual(dot.y, eye.y, 1e-5f, "kropka na osi oka: celuje tam, gdzie patrzy");
            Assert.Greater(dot.z, eye.z + 0.15f);

            a.Remove(upper, "top");
            Assert.IsTrue(a.TryInstall(upper, "top", New("sight_scope_4x"), out reason), reason);
            layout = a.Layout();
            DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.SightEye, out eye, out _);
            Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, OpticsAnchors.ScopeEyepiece, out var ocular, out _));
            Assert.AreEqual(ocular.y, eye.y, 1e-5f);
            Assert.AreEqual(0.075f, ocular.z - eye.z, 0.002f, "odległość oka od okularu");
        }

        [Test]
        public void ScopeFov_ShowsEyepieceAngle_DividedByMagnification()
        {
            float lens = 2f * Mathf.Atan(0.016f / 0.075f) * Mathf.Rad2Deg;
            Assert.AreEqual(lens, WeaponOpticsBuilder.ScopeFov(0.016f, 0.075f, 1f), 1e-3f, "1×: obraz jak bez lunety");
            float fov4 = WeaponOpticsBuilder.ScopeFov(0.016f, 0.075f, 4f);
            Assert.AreEqual(lens / 4f, fov4, 0.2f);
            Assert.Less(fov4, lens / 3.9f + 0.2f);
        }

        [Test]
        public void Weapon_BuildsLasers_RedDot_AndScopeCamera()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                Assert.IsNotNull(rig.GetComponent<WeaponOptics>());
                Assert.IsTrue(modular.BuildPreset(1)); // M4A1: płaska komora z szyną
                var a = modular.Assembly;
                var hg = a.Find("upper/barrel/handguard");
                Assert.IsTrue(a.TryInstall(hg, "rail_handguard_1", New("rail_clamp_100"), out string reason), reason);
                var rail = a.Find("upper/barrel/handguard/rail_handguard_1");
                Assert.IsTrue(a.TryInstall(rail, "rail", New("laser_visible"), out reason), reason);
                Assert.IsTrue(a.TryInstall(hg, "rail_handguard_2", New("rail_clamp_50"), out reason), reason);
                Assert.IsTrue(a.TryInstall(a.Find("upper/barrel/handguard/rail_handguard_2"), "rail", New("laser_ir"), out reason), reason);
                var upper = a.Find("upper");
                a.Remove(upper, "top");
                Assert.IsTrue(a.TryInstall(upper, "top", New("sight_scope_4x"), out reason), reason);
                modular.Rebuild();

                var optics = modular.Optics;
                Assert.AreEqual(2, optics.Lasers.Count);
                Assert.IsTrue(optics.Lasers.Exists(l => l.Laser.Infrared));
                Assert.AreEqual(1, optics.Scopes.Count);
                var scope = optics.Scopes[0];
                Assert.IsNotNull(scope.Camera);
                Assert.IsFalse(scope.Camera.enabled, "kamera lunety tylko w celowaniu");
                // Laser świeci do przodu, wzdłuż lufy.
                Assert.Greater(Vector3.Dot(optics.Lasers[0].Emitter.forward, rig.transform.forward), 0.99f);
                // Oko (SightEye) na osi lunety.
                Assert.AreEqual(scope.Eyepiece.localPosition.y, rig.SightEye.localPosition.y, 1e-4f);

                a.Remove(upper, "top");
                Assert.IsTrue(a.TryInstall(upper, "top", New("sight_reddot"), out reason), reason);
                modular.Rebuild();
                Assert.AreEqual(0, modular.Optics.Scopes.Count);
                Assert.AreEqual(1, modular.Optics.Sights.Count);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }
    }
}
