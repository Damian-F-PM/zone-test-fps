using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Devices;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Inventory;
using Strefa.Mounting;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class ModularWeaponTests
    {
        private WeaponPartCatalog _c;

        [SetUp]
        public void SetUp() => _c = WeaponPartCatalogBuilder.Build();

        private DeviceAssembly Standard() => _c.Presets[0].Build();
        private ItemInstance New(string id) => _c.Get(id).CreateItem();

        // ---------- Drzewo i złącza ----------

        [Test]
        public void Presets_BuildWithoutErrors_AndAreComplete()
        {
            foreach (var preset in _c.Presets)
            {
                var errors = new List<string>();
                var a = preset.Build(errors);
                CollectionAssert.IsEmpty(errors, preset.DisplayName);
                CollectionAssert.IsEmpty(a.MissingRequired(), preset.DisplayName);
            }
        }

        [Test]
        public void Install_RejectsWrongConnector()
        {
            // Hamulec AK-74 ma gwint 24×1,5 (5,45), lufa AR-15 1/2-28 (5,56).
            var a = Standard();
            var barrel = a.Find("upper/barrel");
            a.Remove(barrel, "muzzle");
            Assert.IsFalse(a.CanInstall(barrel, "muzzle", New("ak74_muzzle"), out string reason));
            StringAssert.Contains("złącze", reason);
            Assert.IsTrue(a.CanInstall(barrel, "muzzle", New("ar_muzzle_a1"), out reason), reason);
        }

        [Test]
        public void Install_HandguardMustMatchBarrelLength()
        {
            // Łoże karabinkowe (M4) nie wejdzie na lufę 508 mm, karabinowe A1 tak.
            var a = Standard();
            var barrel = a.Find("upper/barrel");
            a.Remove(barrel, "handguard");
            Assert.IsFalse(a.CanInstall(barrel, "handguard", New("ar_hg_m4"), out string reason));
            StringAssert.Contains("złącze", reason);
            Assert.IsTrue(a.CanInstall(barrel, "handguard", New("ar_hg_a1"), out reason), reason);
        }

        [Test]
        public void Install_TopRailOnlyOnFlatTopUpper()
        {
            var m4 = _c.Presets[1].Build();
            var handle = m4.Remove(m4.Find("upper"), "top");
            Assert.IsNotNull(handle);
            Assert.IsTrue(m4.CanInstall(m4.Find("upper"), "top", handle, out string reason), reason);
            var a2 = Standard();
            Assert.IsFalse(a2.CanInstall(a2.Find("upper"), "top", handle, out _), "M16A2 ma rączkę w komorze zamkowej");
        }

        [Test]
        public void Install_RejectsOccupiedSlotAndDuplicates()
        {
            var a = Standard();
            Assert.IsFalse(a.CanInstall(a.Find("upper"), "barrel", New("ar_barrel_370"), out string reason));
            StringAssert.Contains("zajęty", reason);
            var handguard = a.Find("upper/barrel/handguard");
            Assert.IsFalse(a.CanInstall(a.Root, "grip", handguard, out _), "Część z urządzenia nie wejdzie drugi raz");
            Assert.IsFalse(a.CanInstall(a.Root, "nope", New("ar_stock_m4"), out _));
        }

        [Test]
        public void Remove_TakesSubtreeWithIt()
        {
            var a = Standard();
            var sight = a.Find("upper/barrel/gas_block");
            Assert.IsNotNull(sight);
            var barrel = a.Remove(a.Find("upper"), "barrel");
            Assert.IsFalse(a.Contains(sight));
            Assert.AreSame(sight, DeviceAssembly.InSlot(barrel, "gas_block"), "Muszka zostaje na zdjętej lufie");
            Assert.IsTrue(a.TryInstall(a.Find("upper"), "barrel", barrel, out string reason), reason);
            Assert.IsTrue(a.Contains(sight));
        }

        [Test]
        public void MissingRequired_ListsNestedPaths()
        {
            var a = Standard();
            a.Remove(a.Find("upper/bolt"), "firing_pin");
            a.Remove(a.Find("upper"), "barrel");
            CollectionAssert.AreEquivalent(new[] { "upper/barrel", "upper/bolt/firing_pin" }, a.MissingRequired());
            Assert.IsFalse(a.IsComplete);
        }

        [Test]
        public void AllPartsWithShape_HaveModels()
        {
            foreach (var p in _c.Parts)
            {
                if (p.Id is "ar_bolt" or "ar_firing_pin" or "ar_buffer_spring") continue;
                if (StrapMountable.Of(p) != null) continue; // bryła z profilu (latarka), budowana w kodzie
                Assert.Greater(p.Models.Count, 0, p.Id);
                foreach (var m in p.Models) Assert.IsNotNull(m.Mesh, p.Id);
            }
        }

        // ---------- Parametry i punkty ----------

        [Test]
        public void Stats_CombinePerProperty()
        {
            var a = Standard();
            float mass = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Mass, 0f);
            float ergo = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Ergonomics, 0f);
            float recoil = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Recoil, 1f);
            Assert.IsNotNull(a.Remove(a.Find("upper/barrel"), "muzzle"));
            var s = a.Stats();
            Assert.AreEqual(mass - 0.05f, WeaponStatIds.Get(s, WeaponStatIds.Mass, 0f), 1e-4f, "masa: suma");
            Assert.AreEqual(ergo + 1f, WeaponStatIds.Get(s, WeaponStatIds.Ergonomics, 0f), 1e-4f, "ergonomia: suma");
            Assert.AreEqual(recoil / 0.9f, WeaponStatIds.Get(s, WeaponStatIds.Recoil, 1f), 1e-4f, "odrzut: iloczyn");
        }

        [Test]
        public void Anchor_DeepestPartWins()
        {
            var a = Standard();
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.Muzzle, out var withDevice, out _));
            a.Remove(a.Find("upper/barrel"), "muzzle");
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.Muzzle, out var bare, out _));
            Assert.AreEqual(withDevice.z - 0.0275f, bare.z, 1e-3f, "Bez tłumika płomienia wylot na końcu lufy");

            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onHandguard, out _));
            a.Remove(a.Find("upper/barrel"), "handguard");
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onLower, out _));
            Assert.Greater(onHandguard.z, onLower.z + 0.05f, "Bez łoża lewa dłoń wraca na gniazdo magazynka");
        }

        [Test]
        public void Builder_M16A2_Dimensions()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                // Stopka kolby A2 (z = −0,3685 w układzie AR) → wylot tłumika płomienia (0,6384): 1,007 m.
                Assert.AreEqual(1.007f, rig.Length, 0.002f);
                Assert.AreEqual(def.Length, rig.Length, 0.002f);
                Assert.That(Vector3.Distance(new Vector3(0f, 0.094f, 0.1285f), rig.SightEye.localPosition), Is.LessThan(1e-3f));
                Assert.That(Vector3.Distance(new Vector3(0f, 0.0251f, 0.4326f), rig.Magazine.localPosition), Is.LessThan(1e-3f));
                Assert.Less(rig.RightGrip.localPosition.z, rig.Magazine.localPosition.z, "Chwyt za gniazdem magazynka");
                Assert.That(rig.Mass, Is.InRange(3.6f, 4.1f));
                Assert.That(rig.CenterOfMassOverride, Is.InRange(0.3f, 0.55f));
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        [Test]
        public void Builder_M4A1_IsShorter_AndPresetsSwitch()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                Assert.AreEqual("M16A2", modular.PresetName);
                Assert.IsTrue(modular.BuildPreset(1));
                Assert.AreEqual("M4A1", modular.PresetName);
                // Kolba M4 (stopka −0,2832) i lufa 370 mm z tłumikiem płomienia (wylot 0,4941).
                Assert.AreEqual(0.7773f, rig.Length, 0.002f);
                Assert.Less(rig.RecoilScale, 1f);
                Assert.Greater(rig.AdsSpeedScale, 0.7f);
                Assert.AreEqual(rig.transform, rig.Magazine.parent);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        [Test]
        public void Builder_VisualsHaveNoColliders_AndRebuildReplacesThem()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var parts = rig.transform.Find(ModularWeapon.PartsRootName);
                int models = parts.GetComponentsInChildren<MeshRenderer>().Length;
                Assert.Greater(models, 10);
                rig.GetComponent<ModularWeapon>().Rebuild();
                Assert.AreEqual(models, parts.GetComponentsInChildren<MeshRenderer>().Length);
                Assert.AreEqual(0, rig.GetComponentsInChildren<Collider>().Length);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        // ---------- Brud i zużycie ----------

        [Test]
        public void Condition_DirtFirst_DirtyWearsFaster_CleaningKeepsWear()
        {
            var c = new ConditionComponent { DirtPerUse = 0.01f, WearPerUse = 0.001f, DirtWearBoost = 2f };
            var clean = new PartConditionState();
            clean.ApplyUse(c);
            Assert.AreEqual(0.01f, clean.Dirt, 1e-6f);
            Assert.AreEqual(0.001f, clean.Wear, 1e-6f);

            var dirty = new PartConditionState { Dirt = 1f };
            dirty.ApplyUse(c);
            Assert.AreEqual(0.003f, dirty.Wear, 1e-6f, "Całkiem brudna część zużywa się 3× szybciej");

            dirty.Clean();
            Assert.AreEqual(0f, dirty.Dirt);
            Assert.AreEqual(0.003f, dirty.Wear, 1e-6f, "Czyszczenie nie cofa zużycia");

            var scaled = new PartConditionState();
            scaled.ApplyUse(c, dirtScale: 2f);
            Assert.AreEqual(0.02f, scaled.Dirt, 1e-6f);
        }

        [Test]
        public void Assembly_ApplyUse_ReachesNestedParts()
        {
            var a = Standard();
            for (int i = 0; i < 10; i++) a.ApplyUse();
            Assert.Greater(a.Find("upper/bolt/firing_pin").GetState<PartConditionState>().Dirt, 0f);
            Assert.Greater(a.Find("upper/bolt").GetState<PartConditionState>().Wear, 0f);
            a.Clean();
            Assert.AreEqual(0f, a.Find("upper/bolt").GetState<PartConditionState>().Dirt);
        }

        // ---------- Zacięcia ----------

        [Test]
        public void Reliability_CleanNewWeapon_OnlyBaseChance()
        {
            var r = new FirearmReliability();
            r.Evaluate(Standard());
            Assert.AreEqual(FirearmReliability.BaseChance, r.ChancePerShot, 1e-7f);
            Assert.AreEqual(MalfunctionCause.Ammunition, r.Choose(0.5f).Cause);
        }

        [Test]
        public void Reliability_DirtRaisesChance_AndPicksDirtyPart()
        {
            var a = Standard();
            a.Find("upper/bolt").GetState<PartConditionState>().Dirt = 1f;
            var r = new FirearmReliability();
            r.Evaluate(a);
            Assert.Greater(r.ChancePerShot, 0.015f);
            var pick = r.Choose(0f);
            Assert.AreEqual(MalfunctionCause.Dirt, pick.Cause);
            Assert.AreEqual(MalfunctionType.FailureToExtract, pick.Type);
            Assert.AreEqual(MalfunctionStage.AfterFire, MalfunctionCatalog.StageOf(pick.Type));

            a.Clean();
            r.Evaluate(a);
            Assert.AreEqual(FirearmReliability.BaseChance, r.ChancePerShot, 1e-7f);
        }

        [Test]
        public void Reliability_BelowThresholdsDoesNotMatter()
        {
            Assert.AreEqual(0f, FirearmReliability.Curve(FirearmReliability.DirtThreshold, FirearmReliability.DirtThreshold));
            Assert.AreEqual(1f, FirearmReliability.Curve(1f, FirearmReliability.WearThreshold), 1e-6f);
            Assert.Less(FirearmReliability.Curve(0.5f, 0.2f), FirearmReliability.Curve(0.8f, 0.2f));
        }

        [Test]
        public void RoundsUntilFailure_Geometric()
        {
            Assert.AreEqual(-1, FirearmReliability.RoundsUntilFailure(0f, 0.5f));
            Assert.AreEqual(1, FirearmReliability.RoundsUntilFailure(1f, 0.5f));
            Assert.AreEqual(1, FirearmReliability.RoundsUntilFailure(0.1f, 1f));
            // Mediana przy p = 0,01 to ok. 69 strzałów.
            Assert.AreEqual(69, FirearmReliability.RoundsUntilFailure(0.01f, 0.5f));
            Assert.Greater(FirearmReliability.RoundsUntilFailure(0.01f, 0.01f), FirearmReliability.RoundsUntilFailure(0.01f, 0.5f));
        }

        [Test]
        public void Ammo_RackBolt_EjectsAndFeeds()
        {
            var ammo = new WeaponAmmo(30, 5, true);
            ammo.RackBolt();
            Assert.AreEqual("4+1", ammo.ToString());
        }

        [Test]
        public void TagsOfParts_AreKnown()
        {
            foreach (var p in _c.Parts)
                CollectionAssert.IsEmpty(_c.Tags.FindUnknown(p), p.Id);
        }
    }
}
