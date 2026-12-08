using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Devices;
using Strefa.Editor.Inventory;
using Strefa.Editor.WeaponParts;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Bronie arsenału (modele z rzutów): katalog, kaliber i pojemność, magazynki-przedmioty.</summary>
    public class ArsenalTests
    {
        private WeaponPartCatalog _c;

        [SetUp] public void SetUp() => _c = WeaponPartCatalogBuilder.Build();

        private DevicePreset Preset(string id) => _c.Presets.Find(p => p.name == id);

        [Test]
        public void Data_HasAllWeapons_WithCaliberAndCapacity()
        {
            var weapons = WeaponArsenalCatalog.Load().weapons;
            Assert.AreEqual(34, weapons.Count, "37 broni z rzutów bez trzech AR-15");
            foreach (var w in weapons)
            {
                StringAssert.StartsWith("Ammo.", w.caliber, w.key);
                Assert.Greater(w.capacity, 0, w.key);
                Assert.Greater(w.parts.Count, 0, w.key);
            }
        }

        [Test]
        public void Presets_ExistForEveryWeapon_WithModelsAndAmmo()
        {
            foreach (var w in WeaponArsenalCatalog.Load().weapons)
            {
                var p = Preset($"preset_{w.key}");
                Assert.IsNotNull(p, w.key);
                Assert.AreEqual(w.caliber, p.Caliber, w.key);
                Assert.AreEqual(w.capacity, p.MagazineCapacity, w.key);
                foreach (var part in p.AllParts())
                    Assert.Greater(((PartDefinition)part).Models.Count, 0, $"{w.key}: {part.Id} bez modelu");
            }
        }

        [Test]
        public void KnownWeapons_HaveRightAmmo()
        {
            Assert.AreEqual("Ammo.545x39", Preset("preset_ak74").Caliber);
            Assert.AreEqual(30, Preset("preset_ak74").MagazineCapacity);
            Assert.AreEqual("Ammo.762x39", Preset("preset_akm").Caliber);
            Assert.AreEqual("Ammo.9x19", Preset("preset_glock17").Caliber);
            Assert.AreEqual(17, Preset("preset_glock17").MagazineCapacity);
            Assert.AreEqual("Ammo.12ga", Preset("preset_r870").Caliber);
            Assert.AreEqual(100, Preset("preset_pkm").MagazineCapacity);
            Assert.AreEqual(20, Preset("preset_m16a1").MagazineCapacity, "M16A1 ma magazynek 20");
            Assert.AreEqual("Ammo.556x45", Preset("preset_m16a2").Caliber);
        }

        [Test]
        public void Layout_MuzzleInFrontOfButt_AndEyeAboveBore()
        {
            foreach (var w in WeaponArsenalCatalog.Load().weapons)
            {
                var layout = Preset($"preset_{w.key}").Build().Layout();
                Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Muzzle, out var muzzle, out _), w.key);
                Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Butt, out var butt, out _), w.key);
                Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.SightEye, out var eye, out _), w.key);
                Assert.Greater(muzzle.z - butt.z, 0.15f, w.key);
                Assert.GreaterOrEqual(eye.y, WeaponPartCatalogBuilder.BoreY, w.key);
            }
        }

        [Test]
        public void Parts_DoNotFitOtherWeapons()
        {
            var ak = Preset("preset_ak74").Build();
            var akmStock = _c.Get("akm_stock").CreateItem();
            Assert.IsNotNull(ak.Remove(ak.Root, "stock"));
            Assert.IsFalse(ak.CanInstall(ak.Root, "stock", akmStock, out _), "Kolba AKM ma złącze AKM");
            Assert.IsTrue(ak.CanInstall(ak.Root, "stock", _c.Get("ak74_stock").CreateItem(), out _));
        }

        [Test]
        public void MagazineRules_CheckCaliber()
        {
            var items = ItemCatalogBuilder.Build();
            var stanag = items.Get<MagazineDefinition>("mag_stanag30").CreateMagazine(30);
            var ak = items.Get<MagazineDefinition>(ItemCatalogBuilder.MagazineId("Ammo.545x39", 30)).CreateMagazine(30);
            Assert.IsTrue(MagazineRules.Compatible(stanag, 30, "Ammo.556x45"));
            Assert.IsFalse(MagazineRules.Compatible(stanag, 30, "Ammo.545x39"), "Ta sama pojemność, inny kaliber");
            Assert.IsTrue(MagazineRules.Compatible(ak, 30, "Ammo.545x39"));
            Assert.IsTrue(MagazineRules.Compatible(ak, 30, ""), "Bez kalibru: tylko pojemność");
            Assert.IsNotNull(items.Get<MagazineDefinition>(ItemCatalogBuilder.MagazineId("Ammo.762x54R", 100)), "PKM");
            Assert.IsNotNull(items.Get<MagazineDefinition>("mag_stanag20"), "M16A1");
            foreach (var a in items.AllAssets()) Object.DestroyImmediate(a);
        }

        [Test]
        public void WeaponAmmo_RearmForOtherWeapon()
        {
            var ammo = new WeaponAmmo(30, 3, chambered: false);
            ammo.Configure(30, "Ammo.556x45");
            ammo.Rearm(8, "Ammo.9x18");
            Assert.AreEqual(8, ammo.Capacity);
            Assert.AreEqual(8, ammo.Magazine);
            Assert.IsTrue(ammo.Chambered);
            Assert.AreEqual("Ammo.9x18", ammo.Caliber);
            ammo.Configure(8);
            Assert.AreEqual("Ammo.9x18", ammo.Caliber, "Configure bez kalibru go nie zmienia");
        }
    }
}
