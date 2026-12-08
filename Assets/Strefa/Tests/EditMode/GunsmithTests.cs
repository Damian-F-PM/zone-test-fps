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
    /// <summary>Rusznikarz (wymiana części z podglądem), szyna Picatinny z ząbkami, szyny na odcinkach łoża i lufy, przekrój siatki.</summary>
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

        // ---------- Odcinki na szyny ----------

        private const string Hg1 = "rail_handguard_1", Hg2 = "rail_handguard_2", Hg3 = "rail_handguard_3", Barrel1 = "rail_barrel_1";
        private const string HgPath = "upper/barrel/handguard";

        [Test]
        public void Handguards_AndBarrels_HaveRailZones_ForRailsOnly()
        {
            foreach (var id in new[] { "ar_hg_a2", "ar_hg_a1", "ar_hg_m4" })
            {
                var def = _c.Get(id);
                var zone = def.FindRailZone("handguard");
                Assert.IsNotNull(zone, id);
                Assert.Greater(zone.Samples, 10, "tablica powierzchni z przekrojów");
                Assert.Greater(zone.SupportOver(0f, 0.05f, 6), 0.01f, "spód łoża daleko od osi");
                Assert.IsFalse(zone.AllowsClock(0), "góra na przyrządy");
                Assert.IsTrue(zone.AllowsFastener(FastenerKind.Screws));
                foreach (var slot in new[] { Hg1, Hg2, Hg3 })
                {
                    var s = def.FindSlot(slot);
                    Assert.IsNotNull(s, $"{id}/{slot}");
                    Assert.AreEqual("handguard", s.Zone);
                    Assert.IsTrue(s.Fits(_c.Get("rail_clamp_50"), out _));
                    Assert.IsFalse(s.Fits(_c.Get("foregrip_vertical"), out _), "chwyt tylko na szynę, nie wprost na łoże");
                }
            }
            foreach (var id in new[] { "ar_barrel_508", "ar_barrel_370" })
            {
                var zone = _c.Get(id).FindRailZone("barrel");
                Assert.IsNotNull(zone, id);
                Assert.IsFalse(zone.AllowsFastener(FastenerKind.Screws), "w lufę się nie wkręca");
                Assert.IsNotNull(_c.Get(id).FindSlot(Barrel1));
            }
        }

        [Test]
        public void EveryHandguard_InGame_TakesRails()
        {
            // Każde łoże (AR-15 i bronie arsenału): odcinek z powierzchnią z modelu, trzy sloty, szyna z chwytem siada na łożu.
            int weapons = 0;
            foreach (var preset in _c.Presets)
            {
                var a = preset.Build();
                foreach (var placed in a.Layout())
                {
                    if (!placed.Definition.Id.Contains("_hg_") && !placed.Definition.Id.EndsWith("_handguard")) continue;
                    string id = placed.Definition.Id;
                    var zone = placed.Definition.FindRailZone(WeaponPartCatalogBuilder.HandguardZone);
                    Assert.IsNotNull(zone, $"{preset.name}: {id} bez szyn");
                    Assert.GreaterOrEqual(zone.Length, 0.03f - 1e-4f, id);
                    Assert.Greater(zone.Samples, 5, id);
                    Assert.Greater(zone.SupportOver(0f, zone.Length, 6), 0.004f, $"{id}: spód łoża z modelu");
                    var hg = placed.Item;
                    Assert.IsTrue(a.TryInstall(hg, Hg1, New("rail_clamp_50"), out string reason), $"{id}: {reason}");
                    string rail = (placed.Path.Length > 0 ? placed.Path + "/" : "") + Hg1;
                    Assert.IsTrue(a.TryInstall(a.Find(rail), "rail", New("foregrip_vertical"), out reason), $"{id}: {reason}");
                    Assert.IsTrue(a.TryInstall(hg, Hg2, New("rail_clamp_50"), out reason), $"{id}: druga szyna: {reason}");
                    Assert.IsTrue(a.IsComplete, id);
                    weapons++;
                    break;
                }
            }
            int arsenalHandguards = 0;
            foreach (var w in WeaponArsenalCatalog.Load().weapons)
                if (w.parts.Exists(p => p.kind == "handguard")) arsenalHandguards++;
            Assert.Greater(arsenalHandguards, 15);
            Assert.GreaterOrEqual(weapons, arsenalHandguards + 2, "AR-15 i wszystkie bronie arsenału z łożem");
        }

        [Test]
        public void ZoneRail_SitsOnSurface_AndTurnsWithClock()
        {
            var a = M16A2();
            var hg = a.Find(HgPath);
            Assert.IsTrue(a.TryInstall(hg, Hg1, New("rail_clamp_100"), out string reason), reason);
            var pl = DeviceAssembly.Placement(hg, Hg1);
            Assert.AreEqual(6, pl.Clock, "pierwsza szyna pod spodem");
            Assert.AreEqual(FastenerKind.ScrewClamp, pl.Fastener);
            var rail = Placed(a, HgPath + "/" + Hg1);
            var hgPlaced = Placed(a, HgPath);
            Assert.Less((rail.Rotation * Vector3.up).y, -0.99f, "oś +Y szyny w dół");
            // Podstawa poniżej najniższego punktu łoża na długości szyny, ale przy nim.
            float z0 = rail.Position.z, lowest = float.MaxValue;
            foreach (var m in hgPlaced.Definition.Models)
                foreach (var v in m.Mesh.vertices)
                {
                    var w = hgPlaced.TransformPoint(m.Position + m.Rotation * v);
                    if (w.z >= z0 && w.z <= z0 + 0.1f && Mathf.Abs(w.x) < 0.005f) lowest = Mathf.Min(lowest, w.y);
                }
            Assert.LessOrEqual(rail.Position.y, lowest + 0.0005f);
            Assert.Greater(rail.Position.y, lowest - 0.006f, "szyna przylega do łoża");

            Assert.IsTrue(a.SetPlacement(hg, Hg1, new RailPlacement(0.05f, 9, FastenerKind.ZipTie), out reason), reason);
            rail = Placed(a, HgPath + "/" + Hg1);
            Assert.Less((rail.Rotation * Vector3.up).x, -0.99f, "godzina 9: szyna wystaje w lewo");
            Assert.AreEqual(z0 + 0.05f, rail.Position.z, 1e-4f, "płynnie wzdłuż");
        }

        [Test]
        public void Zone_SeveralRails_CollideWithin60Degrees()
        {
            var a = M16A2();
            var hg = a.Find(HgPath);
            Assert.IsTrue(a.TryInstall(hg, Hg1, New("rail_clamp_100"), out string reason), reason);
            Assert.IsTrue(a.TryInstall(hg, Hg2, New("rail_clamp_100"), out reason), reason);
            Assert.IsTrue(a.TryInstall(hg, Hg3, New("rail_clamp_50"), out reason), reason);
            var p1 = DeviceAssembly.Placement(hg, Hg1);
            var p2 = DeviceAssembly.Placement(hg, Hg2);
            Assert.IsFalse(RailZone.Collide(p1, 0.1f, p2, 0.1f), "druga szyna w wolnym miejscu");

            Assert.IsFalse(a.SetPlacement(hg, Hg2, new RailPlacement(p1.Along, p1.Clock + 1, FastenerKind.ScrewClamp), out reason), "30° od innej");
            StringAssert.Contains("zderza", reason);
            Assert.IsTrue(a.SetPlacement(hg, Hg2, new RailPlacement(p1.Along, p1.Clock + 3, FastenerKind.Tape), out reason), reason);
            Assert.IsFalse(a.SetPlacement(hg, Hg2, new RailPlacement(0f, 0, FastenerKind.Tape), out _), "góra zakazana");
            var barrel = a.Find("upper/barrel");
            Assert.IsTrue(a.TryInstall(barrel, Barrel1, New("rail_clamp_50"), out reason), reason);
            Assert.IsFalse(a.SetPlacement(barrel, Barrel1, new RailPlacement(0f, 6, FastenerKind.Screws), out _), "śruby w lufę");
        }

        [Test]
        public void MeshSoup_SectionCutsLongFaces_WithoutVerticesInThePlane()
        {
            // Rura 20 cm o promieniu 1,5 cm z wierzchołkami tylko na końcach: w środku nie ma żadnego wierzchołka.
            var tube = StrapMeshBuilder.Lathe(new List<Vector2> { new Vector2(0f, 0.015f), new Vector2(0.2f, 0.015f) }, 16);
            var soup = new MeshSoup();
            soup.Add(tube, Matrix4x4.identity);
            var frame = new SectionFrame(new Vector3(0f, 0f, 0.1f), Vector3.forward, Vector3.up);
            Assert.AreEqual(0, StrapSection.Hull(tube.Vertices, frame, 0.003f).Count, "z wierzchołków nic");
            var hull = soup.Hull(frame, 0.003f);
            Assert.Greater(hull.Count, 8);
            Assert.AreEqual(0.015f, Hull2D.Support(hull, Vector2.up), 0.001f);
            var loop = soup.Loop(frame, 0.003f, 0.0005f);
            Assert.IsNotNull(loop, "opaska obejmuje rurę także w środku");
        }

        [Test]
        public void Rail_NotchesMovePart_AndClampToRailLength()
        {
            var a = M16A2();
            var hg = a.Find("upper/barrel/handguard");
            Assert.IsTrue(a.TryInstall(hg, Hg1, New("rail_clamp_50"), out string reason), reason);
            var rail = a.Find(HgPath + "/" + Hg1);
            Assert.IsTrue(a.TryInstall(rail, "rail", New("foregrip_vertical"), out reason), reason);
            const string path = HgPath + "/" + Hg1 + "/rail";
            Vector3 at0 = Placed(a, path).Position;
            // 5 cm szyny, chwyt 3 cm: ząbki 0, 1, 2.
            Assert.AreEqual(2, DeviceAssembly.MaxNotch(rail, "rail"));
            Assert.IsTrue(a.SetNotch(rail, "rail", 1));
            Vector3 at1 = Placed(a, path).Position;
            Assert.AreEqual(0.01f, Vector3.Distance(at0, at1), 1e-4f);
            Assert.Greater(at1.z, at0.z, "wzdłuż szyny do przodu");
            a.SetNotch(rail, "rail", 9);
            Assert.AreEqual(2, DeviceAssembly.Notch(rail, "rail"));
            Assert.IsFalse(a.SetNotch(hg, Hg2, 1), "pusty slot");
        }

        [Test]
        public void Foregrip_TakesLeftHand_FromHandguard()
        {
            var a = M16A2();
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onHandguard, out _));
            var hg = a.Find("upper/barrel/handguard");
            a.TryInstall(hg, Hg1, New("rail_clamp_50"), out _);
            a.TryInstall(a.Find(HgPath + "/" + Hg1), "rail", New("foregrip_vertical"), out _);
            Assert.IsTrue(a.TryGetAnchor(WeaponAnchors.LeftGrip, out var onGrip, out _));
            Assert.Less(onGrip.y, onHandguard.y - 0.02f, "dłoń niżej, na chwycie");
            Assert.AreEqual(onHandguard.z, onGrip.z, 0.06f, "chwyt tuż przy dłoni, ręka sięga");
        }

        [Test]
        public void Foregrip_HeldOnlyBetween6And9_AndWithinReach()
        {
            var a = M16A2();
            var hg = a.Find(HgPath);
            Assert.IsTrue(WeaponGrips.TryGetLeftGrip(a.Layout(), out var onHandguard, out _));
            a.TryInstall(hg, Hg1, New("rail_clamp_50"), out _);
            Assert.IsTrue(a.TryInstall(a.Find(HgPath + "/" + Hg1), "rail", New("foregrip_vertical"), out string reason), reason);

            foreach (int clock in new[] { 6, 7, 8, 9 })
            {
                Assert.IsTrue(a.SetPlacement(hg, Hg1, new RailPlacement(0f, clock, FastenerKind.ScrewClamp), out reason), reason);
                Assert.IsTrue(WeaponGrips.HoldsForegrip(a.Layout()), $"godz. {clock}: dłoń na chwycie");
                WeaponGrips.TryGetLeftGrip(a.Layout(), out var grip, out _);
                Assert.Greater(Vector3.Distance(grip, onHandguard), 0.02f);
            }
            foreach (int clock in new[] { 3, 4, 5, 10 })
            {
                Assert.IsTrue(a.SetPlacement(hg, Hg1, new RailPlacement(0f, clock, FastenerKind.ScrewClamp), out reason), reason);
                Assert.IsFalse(WeaponGrips.HoldsForegrip(a.Layout()), $"godz. {clock}: chwyt pomijany");
                WeaponGrips.TryGetLeftGrip(a.Layout(), out var grip, out _);
                Assert.AreEqual(onHandguard, grip, "dłoń na łożu");
            }
            // Za daleko do przodu: też pomijany.
            Assert.IsTrue(a.SetPlacement(hg, Hg1, new RailPlacement(0.24f, 6, FastenerKind.ScrewClamp), out reason), reason);
            Assert.IsFalse(WeaponGrips.HoldsForegrip(a.Layout()));
        }

        [Test]
        public void Foregrip_OnlyOnePerWeapon()
        {
            var a = M16A2();
            var hg = a.Find(HgPath);
            a.TryInstall(hg, Hg1, New("rail_clamp_50"), out _);
            a.TryInstall(hg, Hg2, New("rail_clamp_50"), out _);
            Assert.IsTrue(a.TryInstall(a.Find(HgPath + "/" + Hg1), "rail", New("foregrip_vertical"), out string reason), reason);
            Assert.IsFalse(a.TryInstall(a.Find(HgPath + "/" + Hg2), "rail", New("foregrip_vertical"), out reason));
            StringAssert.Contains("tylko jeden", reason);

            // U rusznikarza drugi chwyt jest na liście, ale nie pasuje (z powodem); wymiana tego samego chwytu działa.
            var s = new GunsmithSession(new PartBench(a, Stash("foregrip_vertical")));
            s.Open(HgPath + "/" + Hg2 + "/rail");
            Assert.IsTrue(new List<GunsmithChoice>(s.Choices).Exists(c => c.Definition?.Id == "foregrip_vertical" && !c.Fits));
            s.Cancel();
            s.Open(HgPath + "/" + Hg1 + "/rail");
            int other = new List<GunsmithChoice>(s.Choices).FindIndex(c => c.Definition?.Id == "foregrip_vertical" && c.Item != s.Choices[0].Item);
            Assert.GreaterOrEqual(other, 0);
            Assert.IsTrue(s.Choices[other].Fits, "zamiana chwytu na inny chwyt w tym samym miejscu");
        }

        [Test]
        public void Session_RailAccessory_StepsByNotch()
        {
            var a = M16A2();
            var hg = a.Find(HgPath);
            a.TryInstall(hg, Hg1, New("rail_clamp_100"), out _);
            var rail = a.Find(HgPath + "/" + Hg1);
            a.TryInstall(rail, "rail", New("light_rail"), out _);
            var s = new GunsmithSession(new PartBench(a, new List<ItemInstance>()));
            s.Open(HgPath + "/" + Hg1 + "/rail");
            Vector3 at0 = Placed(a, HgPath + "/" + Hg1 + "/rail").Position;
            Assert.IsTrue(s.MoveOnRail(1));
            Vector3 at1 = Placed(a, HgPath + "/" + Hg1 + "/rail").Position;
            Assert.AreEqual(0.01f, Vector3.Distance(at0, at1), 1e-4f, "skok o jeden ząbek (10 mm)");
            Assert.IsTrue(s.MoveOnRail(100));
            Assert.AreEqual(8, DeviceAssembly.Notch(rail, "rail"), "latarka 2 cm na szynie 10 cm: ostatni ząbek 8");
            Assert.IsFalse(s.MoveOnRail(1), "dalej się nie da");
        }

        [Test]
        public void Weapon_WithZoneRailAndLight_BuildsFastenersAndLight()
        {
            var def = WeaponBuilder.CreateCarbineDefinition();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                var modular = rig.GetComponent<ModularWeapon>();
                var a = modular.Assembly;
                var hg = a.Find("upper/barrel/handguard");
                Assert.IsTrue(a.TryInstall(hg, Hg1, New("rail_clamp_100"), out string reason), reason);
                Assert.IsTrue(a.SetPlacement(hg, Hg1, new RailPlacement(0.02f, 9, FastenerKind.ScrewClamp), out reason), reason);
                Assert.IsTrue(a.TryInstall(a.Find(HgPath + "/" + Hg1), "rail", New("light_rail"), out reason), reason);
                Assert.IsTrue(a.TryInstall(hg, Hg2, New("rail_clamp_50"), out reason), reason);
                Assert.IsTrue(a.SetPlacement(hg, Hg2, new RailPlacement(0.02f, 3, FastenerKind.Screws), out reason), reason);
                var barrel = a.Find("upper/barrel");
                Assert.IsTrue(a.TryInstall(barrel, Barrel1, New("rail_clamp_50"), out reason), reason);
                Assert.IsTrue(a.SetPlacement(barrel, Barrel1, new RailPlacement(0f, 6, FastenerKind.ZipTie), out reason), reason);
                float mass = rig.Mass;
                modular.Rebuild();
                var parts = rig.transform.Find(ModularWeapon.PartsRootName);
                foreach (var kind in new[] { FastenerKind.ScrewClamp, FastenerKind.Screws, FastenerKind.ZipTie })
                {
                    var f = parts.Find($"{WeaponVisuals.ClampsName}_{kind}");
                    Assert.IsNotNull(f, kind.ToString());
                    Assert.Greater(f.GetComponent<MeshFilter>().sharedMesh.vertexCount, 30, kind.ToString());
                }
                Assert.AreEqual(1, modular.Lights.Count);
                Assert.IsNull(modular.Lights[0].Mount, "latarka na szynie, nie na opaskach");
                Assert.Greater(rig.Mass, mass + 0.25f);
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
            CollectionAssert.Contains(paths, HgPath + "/" + Hg1);
            CollectionAssert.DoesNotContain(paths, HgPath + "/" + Hg2, "jedno wolne miejsce na odcinku („dodaj szynę”)");
            CollectionAssert.Contains(paths, "upper/barrel/muzzle");
            bench.Assembly.TryInstall(bench.Assembly.Find(HgPath), Hg1, New("rail_clamp_50"), out _);
            paths = bench.Points().ConvertAll(p => p.Path);
            CollectionAssert.Contains(paths, HgPath + "/" + Hg2, "po założeniu szyny następne wolne miejsce");
        }

        [Test]
        public void Session_ZoneRail_SlidesTurnsAndChangesFastener()
        {
            var a = M16A2();
            var hg = a.Find(HgPath);
            var s = new GunsmithSession(new PartBench(a, Stash("rail_clamp_50", "rail_clamp_50")));
            s.Open(HgPath + "/" + Hg1);
            Assert.IsTrue(s.Cycle(1));
            Assert.IsTrue(s.HasPlacement);
            Assert.IsTrue(s.MoveAlong(0.034f));
            Assert.AreEqual(0.034f, s.Placement.Along, 1e-4f);
            Assert.IsTrue(s.TurnClock(1));
            Assert.AreEqual(7, s.Placement.Clock);
            Assert.IsTrue(s.CycleFastener(1));
            Assert.AreEqual(FastenerKind.Screws, s.Placement.Fastener);
            Assert.IsTrue(s.SetClock(6));
            s.Confirm();

            // Druga szyna: przesuwana do tyłu zatrzymuje się na pierwszej (ta sama godzina).
            s.Open(HgPath + "/" + Hg2);
            Assert.IsTrue(s.Cycle(1));
            Assert.IsTrue(s.SetClock(6) || s.Placement.Clock == 6);
            Assert.IsTrue(s.MoveAlong(0.3f));
            s.MoveAlong(-0.5f);
            Assert.GreaterOrEqual(s.Placement.Along, 0.034f + 0.05f - 0.0015f, "stoi przed pierwszą szyną");
            // Obok, na godzinie 9 (90° dalej), może zachodzić na nią wzdłuż.
            Assert.IsTrue(s.SetClock(9));
            Assert.IsTrue(s.MoveAlong(-0.04f));
            Assert.IsFalse(s.ClockFree(7, out _), "30° od zajętej");
            Assert.IsTrue(s.ClockFree(8, out _), "60° od zajętej");
            s.Confirm();
            Assert.AreEqual(FastenerKind.Screws, DeviceAssembly.Placement(hg, Hg1).Fastener);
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
            s.Open(HgPath + "/" + Hg1);
            Assert.IsTrue(s.Cycle(1));
            Assert.IsTrue(s.MoveAlong(0.02f));
            s.Confirm();
            s.Open(HgPath + "/" + Hg1 + "/rail");
            Assert.IsTrue(s.Cycle(1));
            Assert.IsTrue(s.MoveOnRail(3));
            s.Confirm();
            var rail = a.Find(HgPath + "/" + Hg1);
            Assert.AreEqual(3, DeviceAssembly.Notch(rail, "rail"));
            s.Open("upper/barrel");
            Assert.IsTrue(s.Cycle(1)); // lufa 508: łoże M4 nie pasuje
            s.Open("upper/barrel/handguard");
            int a2 = -1;
            for (int i = 0; i < s.Choices.Count; i++) if (s.Choices[i].Definition?.Id == "ar_hg_a2") a2 = i;
            Assert.GreaterOrEqual(a2, 0);
            Assert.IsTrue(s.Select(a2));
            Assert.IsNotNull(a.Find(HgPath + "/" + Hg1 + "/rail"), "szyna z chwytem przeszła na nowe łoże");
            Assert.AreEqual(3, DeviceAssembly.Notch(a.Find(HgPath + "/" + Hg1), "rail"), "chwyt na tym samym ząbku");
            Assert.AreEqual(0.02f, DeviceAssembly.Placement(a.Find(HgPath), Hg1).Along, 1e-4f, "szyna w tym samym miejscu na łożu");
        }

        [Test]
        public void Station_HasSparesForEveryPoint()
        {
            foreach (var id in GunsmithBuilder.Spares) Assert.IsNotNull(_c.Get(id), id);
        }
    }
}
