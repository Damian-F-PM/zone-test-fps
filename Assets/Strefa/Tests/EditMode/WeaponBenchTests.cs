using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Debugging;
using Strefa.Devices;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponBenchTests
    {
        private WeaponPartCatalog _c;

        [SetUp]
        public void SetUp() => _c = WeaponPartCatalogBuilder.Build();

        private DevicePreset Preset(string id) => _c.Presets.Find(p => p.name == id);
        private DeviceAssembly M4() => Preset("preset_ar15_m4a1").Build();
        private ItemInstance New(string id) => _c.Get(id).CreateItem();

        private PartBench Bench(DeviceAssembly a, params string[] spares) =>
            new PartBench(a, spares.Select(New).ToList());

        // ---------- Rodzina AR-15 ----------

        [Test]
        public void Ar15Presets_BuildComplete()
        {
            foreach (var id in new[] { "preset_ar15_car15", "preset_ar15_m16a2", "preset_ar15_m4a1" })
            {
                var errors = new List<string>();
                var a = Preset(id).Build(errors);
                CollectionAssert.IsEmpty(errors, id);
                CollectionAssert.IsEmpty(a.MissingRequired(), id);
            }
        }

        [Test]
        public void Ar15Parts_HaveBlenderModels()
        {
            var parts = WeaponPartCatalogBuilder.Ar15Parts(_c).ToList();
            Assert.GreaterOrEqual(parts.Count, 20);
            foreach (var p in parts)
            {
                var m = p.FindComponent<ItemModelComponent>();
                Assert.IsNotNull(m, p.Id);
                Assert.IsNotNull(m.Model, p.Id);
                Assert.IsFalse(string.IsNullOrEmpty(p.Description), $"{p.Id}: opis na stół");
            }
            Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(WeaponBuilder.MagazineModelPath));
        }

        [Test]
        public void Ar15Parts_SlotColorsMatchSubmeshes()
        {
            // Unity pomija nieużyte sloty materiałów: kolorów ma być tyle, ile podsiatek, w kolejności użytych slotów.
            foreach (var p in WeaponPartCatalogBuilder.Ar15Parts(_c))
            {
                var m = p.FindComponent<ItemModelComponent>();
                var mesh = m.Model.GetComponentInChildren<MeshFilter>().sharedMesh;
                Assert.AreEqual(mesh.subMeshCount, m.SlotColors.Count, p.Id);
            }
            var grip = _c.Get("ar15_grip_a2").FindComponent<ItemModelComponent>();
            Assert.AreEqual(WeaponPartCatalogBuilder.Ar15.Black, grip.SlotColor(0), "chwyt czarny, nie w kolorze metalu");
            var stock = _c.Get("ar15_stock_car15").FindComponent<ItemModelComponent>();
            Assert.AreEqual(3, stock.SlotColors.Count);
        }

        [Test]
        public void Ar15Rifles_InHands_HaveSensibleGeometry()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            def.Builds = _c.Presets.FindAll(p => p.name.StartsWith("preset_ar15_"));
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                var lengths = new Dictionary<string, float>();
                var masses = new Dictionary<string, float>();
                for (int i = 0; i < def.Builds.Count; i++)
                {
                    Assert.IsTrue(modular.BuildPreset(i), def.Builds[i].name);
                    string name = modular.PresetName;
                    lengths[name] = rig.Length;
                    masses[name] = rig.Mass;
                    Assert.Greater(rig.LeftGrip.localPosition.z, rig.RightGrip.localPosition.z + 0.15f, name);
                    Assert.That(rig.RightGrip.localPosition.z, Is.InRange(0.18f, 0.35f), name);
                    Assert.That(rig.SightEye.localPosition.y, Is.InRange(0.02f, 0.1f), name);
                    Assert.That(rig.SightEye.localPosition.z, Is.InRange(0.0f, 0.25f), name);
                    Assert.Greater(rig.Muzzle.localPosition.z, rig.LeftGrip.localPosition.z, name);
                    Assert.Less(rig.Magazine.localPosition.y, -0.05f, name);
                    Assert.AreEqual(0, rig.GetComponentsInChildren<Collider>().Length, name);
                    var parts = rig.transform.Find(ModularWeapon.PartsRootName);
                    Assert.Greater(parts.GetComponentsInChildren<MeshRenderer>().Length, 6, name);
                }
                Assert.That(lengths["CAR-15"], Is.InRange(0.70f, 0.80f));
                Assert.That(lengths["M4A1"], Is.InRange(0.74f, 0.84f));
                Assert.That(lengths["M16A2"], Is.InRange(0.93f, 1.02f));
                Assert.Greater(masses["M16A2"], masses["M4A1"]);
                Assert.Greater(masses["M4A1"], masses["CAR-15"]);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        // ---------- Stół: punkty i części ----------

        [Test]
        public void Points_SkipInternalMechanism()
        {
            var paths = Bench(M4()).Points().Select(p => p.Path).ToList();
            CollectionAssert.IsSubsetOf(new[] { "upper", "upper/charging", "buffer", "buffer/stock", "grip", "upper/barrel", "upper/barrel/gas", "upper/barrel/handguard", "upper/barrel/muzzle",
                "upper/top", "upper/barrel/handguard/rail_bottom" }, paths);
            CollectionAssert.DoesNotContain(paths, "spring");
            CollectionAssert.DoesNotContain(paths, "upper/bolt");
            CollectionAssert.DoesNotContain(paths, "upper/bolt/firing_pin");
        }

        [Test]
        public void SwapBarrel_MovesMuzzle_ShortHandguardGoesToStash()
        {
            var a = M4();
            var bench = Bench(a, "ar15_barrel_20", "ar15_hg_rifle");
            var oldBarrel = a.Find("upper/barrel");
            var flash = a.Find("upper/barrel/muzzle");
            var ris = a.Find("upper/barrel/handguard");
            var foregrip = a.Find("upper/barrel/handguard/rail_bottom");
            var gas = a.Find("upper/barrel/gas");
            var longBarrel = bench.Stash.First(i => i.Definition.Id == "ar15_barrel_20");

            Assert.IsTrue(bench.Install(bench.Point("upper/barrel"), longBarrel, out string msg), msg);
            Assert.AreSame(longBarrel, a.Find("upper/barrel"));
            Assert.AreSame(flash, a.Find("upper/barrel/muzzle"), "Tłumik płomieni przechodzi na nową lufę");
            Assert.AreSame(gas, a.Find("upper/barrel/gas"), "Blok gazowy z muszką przechodzi na nową lufę");
            Assert.IsNull(a.Find("upper/barrel/handguard"), "Krótkie łoże nie pasuje do długiej lufy");
            CollectionAssert.Contains(bench.Stash, oldBarrel);
            CollectionAssert.Contains(bench.Stash, ris);
            CollectionAssert.Contains(bench.Stash, foregrip, "Chwyt przedni leży w skrzyni osobno");
            Assert.IsNull(DeviceAssembly.InSlot(ris, "rail_bottom"));
            CollectionAssert.DoesNotContain(bench.Stash, longBarrel);
            StringAssert.Contains("przeniesione", msg);
            StringAssert.Contains("do skrzyni", msg);
            Assert.IsTrue(a.IsComplete, "Łoże nie jest wymagane");

            // Łoże: długie pasuje, krótkie pokazane jako niepasujące z powodem.
            var options = bench.Options(bench.Point("upper/barrel/handguard"));
            Assert.IsTrue(options.Any(o => o.Fits && o.Definition.Id == "ar15_hg_rifle"));
            var bad = options.First(o => o.Definition.Id == "ar15_hg_ris");
            Assert.IsFalse(bad.Fits);
            StringAssert.Contains("krótkie", bad.Reason);
            Assert.IsTrue(options.FindIndex(o => !o.Fits) > options.FindLastIndex(o => o.Fits), "Najpierw pasujące");
        }

        [Test]
        public void SwapUpper_KeepsBarrelAndBolt_SightToStash()
        {
            var a = M4();
            var bench = Bench(a, "ar15_upper_a2");
            var barrel = a.Find("upper/barrel");
            var bolt = a.Find("upper/bolt");
            var redDot = a.Find("upper/top");
            var upperA2 = bench.Stash[0];
            Assert.IsTrue(bench.Install(bench.Point("upper"), upperA2, out string msg), msg);
            Assert.AreSame(barrel, a.Find("upper/barrel"));
            Assert.AreSame(bolt, a.Find("upper/bolt"));
            Assert.IsNotNull(a.Find("upper/bolt/firing_pin"));
            CollectionAssert.Contains(bench.Stash, redDot, "Komora z rączką nie ma szyny");
            Assert.IsTrue(a.IsComplete);
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.SightEye, out var eye, out _));
            Assert.Greater(eye.y, 0.05f, "Przeziernik na rączce");
        }

        [Test]
        public void RemoveGrip_MakesWeaponIncomplete()
        {
            var a = M4();
            var bench = Bench(a);
            Assert.IsTrue(bench.Remove(bench.Point("grip"), out _));
            CollectionAssert.AreEqual(new[] { "Chwyt pistoletowy" }, bench.MissingLabels());
            Assert.AreEqual(1, bench.Stash.Count);
            Assert.IsFalse(bench.Remove(bench.Point("grip"), out _), "Pusto");
        }

        [Test]
        public void RifleStock_RefusedOnCarbineTube_WithReason()
        {
            var a = M4();
            var bench = Bench(a, "ar15_stock_a2", "ar15_stock_car15");
            var point = bench.Point("buffer/stock");
            var options = bench.Options(point);
            Assert.AreEqual("ar15_stock_car15", options[0].Definition.Id);
            Assert.IsTrue(options[0].Fits);
            var a2 = options.First(o => o.Definition.Id == "ar15_stock_a2");
            Assert.IsFalse(a2.Fits);
            StringAssert.Contains("długie", a2.Reason);
            Assert.IsFalse(bench.Install(point, a2.Item, out _));

            // Długa rura bufora: kolba A2 pasuje, teleskopowa M4 zjeżdża do skrzyni.
            var bench2 = Bench(a, "ar15_buffer_rifle", "ar15_stock_a2");
            var m4Stock = a.Find("buffer/stock");
            Assert.IsTrue(bench2.Install(bench2.Point("buffer"), bench2.Stash.First(i => i.Definition.Id == "ar15_buffer_rifle"), out _));
            CollectionAssert.Contains(bench2.Stash, m4Stock);
            Assert.IsTrue(bench2.Install(bench2.Point("buffer/stock"), bench2.Stash.First(i => i.Definition.Id == "ar15_stock_a2"), out string msg), msg);
        }

        [Test]
        public void RemoveBufferTube_MakesWeaponIncomplete_StockGoesWithIt()
        {
            var a = M4();
            var bench = Bench(a);
            var stock = a.Find("buffer/stock");
            Assert.IsTrue(bench.Remove(bench.Point("buffer"), out _));
            Assert.IsFalse(a.IsComplete);
            CollectionAssert.Contains(bench.MissingLabels(), "Rura bufora");
            CollectionAssert.Contains(bench.Stash, stock);
        }

        [Test]
        public void WrongThread_ListedWithReason_AndRefused()
        {
            var a = M4();
            var bench = Bench(a, "muzzle_brake_762", "suppressor_556", "ar15_stock_a2");
            var point = bench.Point("upper/barrel/muzzle");
            var options = bench.Options(point);
            Assert.AreEqual(2, options.Count, "Kolba nie jest urządzeniem wylotowym: nie pokazujemy");
            Assert.IsTrue(options[0].Fits);
            Assert.AreEqual("suppressor_556", options[0].Definition.Id);
            Assert.IsFalse(options[1].Fits);
            StringAssert.Contains("7,62", options[1].Reason);
            var before = a.Find("upper/barrel/muzzle");
            Assert.IsFalse(bench.Install(point, options[1].Item, out string msg));
            StringAssert.Contains("7,62", msg);
            Assert.AreSame(before, a.Find("upper/barrel/muzzle"));
        }

        [Test]
        public void Delta_ShowsMassAndLength()
        {
            string d = WeaponBench.Delta(_c.Get("ar15_barrel_145"), _c.Get("ar15_barrel_20"));
            StringAssert.StartsWith("+0", d);
            StringAssert.Contains("32 kg", d);
            StringAssert.Contains(", +1", d);
            StringAssert.EndsWith(" cm", d);
            StringAssert.Contains("−", WeaponBench.Delta(_c.Get("ar15_stock_a2"), _c.Get("ar15_stock_car15")), "Lżejsza i krótsza kolba");
            Assert.AreEqual(0.232f, WeaponBench.PartReach(_c.Get("ar15_stock_m4")), 1e-4f);
            StringAssert.DoesNotContain("cm", WeaponBench.Delta(_c.Get("ar15_grip_a1"), _c.Get("ar15_grip_a2")));
        }

        [Test]
        public void SameFamily_OnlySiblingConnectors()
        {
            Assert.IsTrue(PartBench.SameFamily(WeaponPartCatalogBuilder.Ar15HandguardRifle, WeaponPartCatalogBuilder.Ar15HandguardCarbine));
            Assert.IsTrue(PartBench.SameFamily(WeaponPartCatalogBuilder.Thread556, WeaponPartCatalogBuilder.Thread762));
            Assert.IsFalse(PartBench.SameFamily(WeaponPartCatalogBuilder.Ar15Barrel, WeaponPartCatalogBuilder.Ar15HandguardCarbine));
            Assert.IsFalse(PartBench.SameFamily("", WeaponPartCatalogBuilder.Ar15Grip));
        }

        [Test]
        public void Options_DoNotListOtherKindsOfParts()
        {
            // Lufa i chwyt mają złącza z jednej rodziny (Connector.AR15), ale lufa to nie chwyt.
            var a = M4();
            var bench = Bench(a, "ar15_barrel_20", "ar15_grip_a1", "ar15_hg_rifle");
            var grip = bench.Options(bench.Point("grip"));
            Assert.AreEqual(1, grip.Count);
            Assert.AreEqual("ar15_grip_a1", grip[0].Definition.Id);
            Assert.IsTrue(bench.Remove(bench.Point("grip"), out _));
            Assert.AreEqual(2, bench.Options(bench.Point("grip")).Count, "Pusty punkt: dwa chwyty, bez lufy");
            Assert.IsTrue(bench.Options(bench.Point("grip")).All(o => o.Fits));
        }

        [Test]
        public void ModularWeapon_IncompleteFlag()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            def.Builds = new List<DevicePreset> { Preset("preset_ar15_m4a1") };
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                Assert.IsTrue(modular.IsComplete);
                modular.Assembly.Remove(modular.Assembly.Find("upper"), "barrel");
                modular.Rebuild();
                Assert.IsFalse(modular.IsComplete);
                modular.MarkCustom();
                Assert.AreEqual("własna", modular.PresetName);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }
    }
}
