using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Devices;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Inventory;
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
            var a = Standard();
            var barrel = a.Find("barrel");
            Assert.IsFalse(a.CanInstall(barrel, "muzzle", New("muzzle_brake_762"), out string reason));
            StringAssert.Contains("złącze", reason);
            Assert.IsTrue(a.CanInstall(barrel, "muzzle", New("muzzle_brake"), out reason), reason);
        }

        [Test]
        public void Install_RejectsWrongKindOnSameConnector()
        {
            // Chwyt przedni ma złącze Picatinny jak celownik, ale szyna górna przyjmuje tylko celowniki.
            var a = Standard();
            a.Remove(a.Root, "top");
            Assert.IsFalse(a.CanInstall(a.Root, "top", New("foregrip_vertical"), out _));
            Assert.IsTrue(a.CanInstall(a.Root, "top", New("sight_reddot"), out string reason), reason);
            Assert.IsTrue(a.CanInstall(a.Find("handguard"), "rail_bottom", New("foregrip_vertical"), out reason), reason);
        }

        [Test]
        public void Install_RejectsOccupiedSlotAndDuplicates()
        {
            var a = Standard();
            Assert.IsFalse(a.CanInstall(a.Root, "barrel", New("barrel_260"), out string reason));
            StringAssert.Contains("zajęty", reason);
            var grip = a.Find("handguard");
            Assert.IsFalse(a.CanInstall(a.Root, "stock", grip, out _), "Część z urządzenia nie wejdzie drugi raz");
            Assert.IsFalse(a.CanInstall(a.Root, "nope", New("stock_short"), out _));
        }

        [Test]
        public void Remove_TakesSubtreeWithIt()
        {
            var a = _c.Presets[2].Build();
            var foregrip = a.Find("handguard/rail_bottom");
            Assert.IsNotNull(foregrip);
            var handguard = a.Remove(a.Root, "handguard");
            Assert.IsFalse(a.Contains(foregrip));
            Assert.AreSame(foregrip, DeviceAssembly.InSlot(handguard, "rail_bottom"), "Chwyt zostaje na zdjętym łożu");
            Assert.IsTrue(a.TryInstall(a.Root, "handguard", handguard, out string reason), reason);
            Assert.IsTrue(a.Contains(foregrip));
        }

        [Test]
        public void MissingRequired_ListsNestedPaths()
        {
            var a = Standard();
            a.Remove(a.Find("bolt"), "firing_pin");
            a.Remove(a.Root, "barrel");
            CollectionAssert.AreEquivalent(new[] { "barrel", "bolt/firing_pin" }, a.MissingRequired());
            Assert.IsFalse(a.IsComplete);
        }

        // ---------- Parametry i punkty ----------

        [Test]
        public void Stats_CombinePerProperty()
        {
            var a = Standard();
            float mass = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Mass, 0f);
            float ergo = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Ergonomics, 0f);
            float recoil = WeaponStatIds.Get(a.Stats(), WeaponStatIds.Recoil, 1f);
            Assert.IsTrue(a.TryInstallAt("barrel/muzzle", New("suppressor_556"), out string reason), reason);
            var s = a.Stats();
            Assert.AreEqual(mass + 0.5f, WeaponStatIds.Get(s, WeaponStatIds.Mass, 0f), 1e-4f, "masa: suma");
            Assert.AreEqual(ergo - 6f, WeaponStatIds.Get(s, WeaponStatIds.Ergonomics, 0f), 1e-4f, "ergonomia: suma");
            Assert.AreEqual(recoil * 0.9f, WeaponStatIds.Get(s, WeaponStatIds.Recoil, 1f), 1e-4f, "odrzut: iloczyn");
            Assert.AreEqual(2f, WeaponStatIds.Get(s, WeaponStatIds.DirtRate, 1f), 1e-4f, "tłumik brudzi broń dwa razy szybciej");
        }

        [Test]
        public void Anchor_DeepestPartWins()
        {
            var a = Standard();
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.Muzzle, out var bare, out _));
            Assert.IsTrue(a.TryInstallAt("barrel/muzzle", New("suppressor_556"), out string reason), reason);
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.Muzzle, out var suppressed, out _));
            Assert.AreEqual(bare.z + 0.15f, suppressed.z, 1e-4f);

            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var hand, out _));
            Assert.IsTrue(a.TryInstallAt("handguard/rail_bottom", New("foregrip_vertical"), out reason), reason);
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onGrip, out _));
            Assert.Greater(onGrip.z, hand.z + 0.05f, "Chwyt przedni przesuwa lewą dłoń do przodu");
        }

        [Test]
        public void Builder_StandardMatchesOldGreybox()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                Assert.That(Vector3.Distance(new Vector3(0f, 0.03f, 0.85f), rig.Muzzle.localPosition), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(new Vector3(0f, 0.075f, 0.12f), rig.SightEye.localPosition), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(new Vector3(0.03f, -0.015f, 0.28f), rig.RightGrip.localPosition), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(new Vector3(0f, -0.07f, 0.40f), rig.Magazine.localPosition), Is.LessThan(1e-4f));
                Assert.That(rig.Mass, Is.InRange(2.8f, 3.6f));
                Assert.That(rig.CenterOfMassOverride, Is.InRange(0.3f, 0.55f));
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        [Test]
        public void Builder_ShortStockMovesWeaponBack_AndPresetsSwitch()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                Assert.IsTrue(modular.BuildPreset(1));
                // Kolba 16 cm zamiast 24 i lufa 26 cm z hamulcem 6 cm: 0,16 + 0,24 + 0,26 + 0,06.
                Assert.AreEqual(0.72f, rig.Length, 1e-4f);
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
                int boxes = parts.GetComponentsInChildren<MeshRenderer>().Length;
                Assert.Greater(boxes, 5);
                rig.GetComponent<ModularWeapon>().Rebuild();
                Assert.AreEqual(boxes, parts.GetComponentsInChildren<MeshRenderer>().Length);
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
            Assert.Greater(a.Find("bolt/firing_pin").GetState<PartConditionState>().Dirt, 0f);
            Assert.Greater(a.Find("bolt").GetState<PartConditionState>().Wear, 0f);
            a.Clean();
            Assert.AreEqual(0f, a.Find("bolt").GetState<PartConditionState>().Dirt);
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
            a.Find("bolt").GetState<PartConditionState>().Dirt = 1f;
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
