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
    /// <summary>Rusznikarz (wymiana części z podglądem), szyna Picatinny z ząbkami i szyny na zaciskach.</summary>
    public class GunsmithTests
    {
        private WeaponPartCatalog _c;

        [SetUp]
        public void SetUp() => _c = WeaponPartCatalogBuilder.Build();

        private DeviceAssembly M16A2() => _c.Presets[0].Build();
        private DeviceAssembly M4A1() => _c.Presets[1].Build();
        private ItemInstance New(string id) => _c.Get(id).CreateItem();

        private List<ItemInstance> Stash(params string[] ids)
        {
            var list = new List<ItemInstance>();
            foreach (var id in ids) list.Add(New(id));
            return list;
        }

        private static PlacedPart Placed(DeviceAssembly a, string path) => a.Layout().Find(p => p.Path == path);

        // ---------- Szyny ----------

        [Test]
        public void Handguards_AndBarrels_HaveClampSlots_ForRailsOnly()
        {
            foreach (var id in new[] { "ar_hg_a2", "ar_hg_a1", "ar_hg_m4" })
                foreach (var slot in new[] { "clamp_bottom", "clamp_left", "clamp_right" })
                {
                    var s = _c.Get(id).FindSlot(slot);
                    Assert.IsNotNull(s, $"{id}/{slot}");
                    Assert.IsTrue(s.Clamped);
                    Assert.IsTrue(s.Fits(_c.Get("rail_clamp_50"), out _));
                    Assert.IsFalse(s.Fits(_c.Get("foregrip_vertical"), out _), "chwyt tylko na szynę, nie wprost na łoże");
                }
            Assert.IsNotNull(_c.Get("ar_barrel_508").FindSlot("clamp_barrel"));
            Assert.IsNotNull(_c.Get("ar_barrel_370").FindSlot("clamp_barrel"));
        }

        [Test]
        public void ClampedRail_SitsOnSurface_OutsideTheHandguard()
        {
            var hg = _c.Get("ar_hg_a2");
            var slot = hg.FindSlot("clamp_bottom");
            // Szyna pod łożem: oś +Y szyny w dół, podstawa poniżej najniższego wierzchołka łoża na jej długości.
            Assert.Less((slot.Rotation * Vector3.up).y, -0.99f);
            float lowest = float.MaxValue;
            foreach (var m in hg.Models)
                foreach (var v in m.Mesh.vertices)
                    if (v.z >= slot.Position.z && v.z <= slot.Position.z + 0.1f) lowest = Mathf.Min(lowest, v.y);
            Assert.LessOrEqual(slot.Position.y, lowest);
            Assert.Greater(slot.Position.y, lowest - 0.003f, "szyna przylega do łoża");
            var left = hg.FindSlot("clamp_left");
            Assert.Less((left.Rotation * Vector3.up).x, -0.99f, "lewa szyna wystaje w lewo");
        }

        [Test]
        public void Rail_NotchesMovePart_AndClampToRailLength()
        {
            var a = M16A2();
            var hg = a.Find("upper/barrel/handguard");
            Assert.IsTrue(a.TryInstall(hg, "clamp_bottom", New("rail_clamp_50"), out string reason), reason);
            var rail = a.Find("upper/barrel/handguard/clamp_bottom");
            Assert.IsTrue(a.TryInstall(rail, "rail", New("foregrip_vertical"), out reason), reason);
            const string path = "upper/barrel/handguard/clamp_bottom/rail";
            Vector3 at0 = Placed(a, path).Position;
            // 5 cm szyny, chwyt 3 cm: ząbki 0, 1, 2.
            Assert.AreEqual(2, DeviceAssembly.MaxNotch(rail, "rail"));
            Assert.IsTrue(a.SetNotch(rail, "rail", 1));
            Vector3 at1 = Placed(a, path).Position;
            Assert.AreEqual(0.01f, Vector3.Distance(at0, at1), 1e-4f);
            Assert.Greater(at1.z, at0.z, "wzdłuż szyny do przodu");
            a.SetNotch(rail, "rail", 9);
            Assert.AreEqual(2, DeviceAssembly.Notch(rail, "rail"));
            Assert.IsFalse(a.SetNotch(hg, "clamp_left", 1), "pusty slot");
        }

        [Test]
        public void Foregrip_TakesLeftHand_FromHandguard()
        {
            var a = M16A2();
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onHandguard, out _));
            var hg = a.Find("upper/barrel/handguard");
            a.TryInstall(hg, "clamp_bottom", New("rail_clamp_50"), out _);
            a.TryInstall(a.Find("upper/barrel/handguard/clamp_bottom"), "rail", New("foregrip_vertical"), out _);
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onGrip, out _));
            Assert.Less(onGrip.y, onHandguard.y - 0.02f, "dłoń niżej, na chwycie");
            Assert.AreEqual(onHandguard.z, onGrip.z, 0.06f, "chwyt tuż przy dłoni, ręka sięga");
        }

        [Test]
        public void Weapon_WithClampedRailAndLight_BuildsClampsAndLight()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                var a = modular.Assembly;
                var hg = a.Find("upper/barrel/handguard");
                Assert.IsTrue(a.TryInstall(hg, "clamp_left", New("rail_clamp_100"), out string reason), reason);
                Assert.IsTrue(a.TryInstall(a.Find("upper/barrel/handguard/clamp_left"), "rail", New("light_rail"), out reason), reason);
                float mass = rig.Mass;
                modular.Rebuild();
                var parts = rig.transform.Find(ModularWeapon.PartsRootName);
                var clamps = parts.Find(WeaponVisuals.ClampsName);
                Assert.IsNotNull(clamps, "obejmy szyny");
                Assert.Greater(clamps.GetComponent<MeshFilter>().sharedMesh.vertexCount, 100);
                Assert.AreEqual(1, modular.Lights.Count);
                Assert.IsNull(modular.Lights[0].Mount, "latarka na szynie, nie na opaskach");
                Assert.Greater(rig.Mass, mass + 0.2f);
                Assert.AreEqual(0, rig.GetComponentsInChildren<Collider>().Length);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        [Test]
        public void ScrewClamp_BuildsBandAndLugs()
        {
            var pts = new List<Vector3>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                pts.Add(new Vector3(Mathf.Cos(a) * 0.015f, Mathf.Sin(a) * 0.015f, 0f));
            }
            var frame = new SectionFrame(Vector3.zero, Vector3.forward, Vector3.up);
            var loop = StrapSection.Loop(pts, frame, 0.006f, 0.0003f);
            var data = StrapMeshBuilder.Build(loop, frame, FastenerSpec.For(FastenerKind.ScrewClamp), Vector2.right, 1);
            Assert.Greater(data.Vertices.Count, 16 * 4);
            float far = 0f;
            foreach (var v in data.Vertices) far = Mathf.Max(far, v.x);
            Assert.Greater(far, 0.022f, "ucha ze śrubą wystają z boku");
        }

        // ---------- Stół rusznikarza ----------

        [Test]
        public void Bench_PointsSkipInternalMechanism()
        {
            var bench = new PartBench(M16A2(), new List<ItemInstance>());
            var paths = bench.Points().ConvertAll(p => p.Path);
            CollectionAssert.DoesNotContain(paths, "upper/bolt");
            CollectionAssert.DoesNotContain(paths, "upper/bolt/firing_pin");
            CollectionAssert.DoesNotContain(paths, "buffer/spring");
            CollectionAssert.Contains(paths, "upper/barrel/handguard/clamp_bottom");
            CollectionAssert.Contains(paths, "upper/barrel/muzzle");
        }

        [Test]
        public void Session_CyclePreviewsLive_AndBringsBackDisplacedParts()
        {
            var a = M16A2();
            var hgA2 = a.Find("upper/barrel/handguard");
            var s = new GunsmithSession(new PartBench(a, Stash("ar_barrel_370", "ar_hg_m4")));
            float longLength = GunsmithSession.Measure(a).Length;
            Assert.IsTrue(s.Open("upper/barrel"));
            Assert.AreEqual("ar_barrel_508", s.Choice.Definition.Id, "pierwszy wariant = obecny");
            Assert.IsTrue(s.Cycle(1));
            Assert.AreEqual("ar_barrel_370", DeviceAssembly.PartOf(a.Find("upper/barrel")).Id, "podgląd od razu na broni");
            Assert.Less(s.Now.Length, longLength - 0.1f);
            Assert.Less(s.Now.Length - s.Before.Length, 0f, "różnica względem stanu przed wejściem");
            // Muszka i tłumik przeszły na krótką lufę, długie łoże nie pasuje: w skrzyni.
            Assert.IsNotNull(a.Find("upper/barrel/gas_block"));
            Assert.IsNotNull(a.Find("upper/barrel/muzzle"));
            Assert.IsNull(a.Find("upper/barrel/handguard"));
            Assert.Contains(hgA2, (System.Collections.ICollection)s.Bench.Stash);
            // Z powrotem na długą: łoże A2 wraca samo.
            Assert.IsTrue(s.Cycle(-1));
            Assert.AreSame(hgA2, a.Find("upper/barrel/handguard"));
            Assert.AreEqual(longLength, s.Now.Length, 1e-4f);
        }

        [Test]
        public void Session_CancelRestores_ConfirmKeeps()
        {
            var a = M16A2();
            var original = a.Find("buffer/stock");
            var s = new GunsmithSession(new PartBench(a, Stash("ar_stock_a1", "ar_stock_m4")));
            s.Open("buffer/stock");
            s.Cycle(1);
            Assert.AreEqual("ar_stock_a1", DeviceAssembly.PartOf(a.Find("buffer/stock")).Id);
            s.Cancel();
            Assert.AreSame(original, a.Find("buffer/stock"));
            Assert.IsFalse(s.Changed);
            Assert.IsNull(s.Path);

            s.Open("buffer/stock");
            s.Cycle(1);
            s.Confirm();
            Assert.AreEqual("ar_stock_a1", DeviceAssembly.PartOf(a.Find("buffer/stock")).Id);
            Assert.IsTrue(s.Changed);
        }

        [Test]
        public void Session_WrongPartsAreShownButNotInstalled()
        {
            var a = M16A2();
            var s = new GunsmithSession(new PartBench(a, Stash("ak74_muzzle", "ar_muzzle_a1")));
            s.Open("upper/barrel/muzzle");
            // obecny, A1, nic (urządzenie wylotowe nie jest wymagane), AK-74 (zły gwint).
            Assert.AreEqual(4, s.Choices.Count);
            Assert.IsTrue(s.Choices[2].IsEmpty && s.Choices[2].Fits);
            var ak = s.Choices[3];
            Assert.IsFalse(ak.Fits);
            StringAssert.Contains("5,45", ak.Reason);
            Assert.IsFalse(s.Select(3));
            Assert.AreEqual("ar_muzzle_a2", DeviceAssembly.PartOf(a.Find("upper/barrel/muzzle")).Id);
            Assert.IsTrue(s.Select(2));
            Assert.IsNull(a.Find("upper/barrel/muzzle"), "zdjęty do skrzyni");
        }

        [Test]
        public void Session_RequiredPart_CannotBeLeftEmpty()
        {
            var s = new GunsmithSession(new PartBench(M16A2(), new List<ItemInstance>()));
            s.Open("upper/barrel/gas_block");
            Assert.AreEqual(2, s.Choices.Count);
            Assert.IsTrue(s.Choices[1].IsEmpty);
            Assert.IsFalse(s.Choices[1].Fits);
        }

        [Test]
        public void Session_RailMountedAccessory_MovesAlongRail_AndTravelsWithRail()
        {
            var a = M4A1();
            var s = new GunsmithSession(new PartBench(a, Stash("rail_clamp_100", "foregrip_vertical", "ar_hg_a2", "ar_barrel_508")));
            s.Open("upper/barrel/handguard/clamp_bottom");
            Assert.IsTrue(s.Cycle(1));
            s.Confirm();
            s.Open("upper/barrel/handguard/clamp_bottom/rail");
            Assert.IsTrue(s.Cycle(1));
            Assert.IsTrue(s.MoveOnRail(3));
            s.Confirm();
            var rail = a.Find("upper/barrel/handguard/clamp_bottom");
            Assert.AreEqual(3, DeviceAssembly.Notch(rail, "rail"));
            s.Open("upper/barrel");
            Assert.IsTrue(s.Cycle(1)); // lufa 508: łoże M4 nie pasuje
            s.Open("upper/barrel/handguard");
            int a2 = -1;
            for (int i = 0; i < s.Choices.Count; i++) if (s.Choices[i].Definition?.Id == "ar_hg_a2") a2 = i;
            Assert.GreaterOrEqual(a2, 0);
            Assert.IsTrue(s.Select(a2));
            Assert.IsNotNull(a.Find("upper/barrel/handguard/clamp_bottom/rail"), "szyna z chwytem przeszła na nowe łoże");
            Assert.AreEqual(3, DeviceAssembly.Notch(a.Find("upper/barrel/handguard/clamp_bottom"), "rail"), "chwyt na tym samym ząbku");
        }

        [Test]
        public void Station_HasSparesForEveryPoint()
        {
            foreach (var id in GunsmithBuilder.Spares) Assert.IsNotNull(_c.Get(id), id);
        }
    }
}
