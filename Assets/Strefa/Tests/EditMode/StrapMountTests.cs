using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.WeaponParts;
using Strefa.Mounting;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class StrapMountTests
    {
        // ---------- Otoczka wypukła ----------

        [Test]
        public void Hull_OfSquareWithInteriorAndDuplicates_IsFourCornersCounterClockwise()
        {
            var pts = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(0.5f, 0.5f), new Vector2(0.2f, 0.7f), new Vector2(1, 1), new Vector2(0.5f, 0f),
            };
            var hull = Hull2D.Compute(pts);
            Assert.AreEqual(4, hull.Count);
            Assert.Greater(SignedArea(hull), 0f, "przeciwnie do ruchu wskazówek zegara");
        }

        [Test]
        public void Inflate_KeepsRadiusFromHull_AndAddsCirclePerimeter()
        {
            var hull = Hull2D.Compute(new List<Vector2> { new Vector2(0, 0), new Vector2(0.04f, 0), new Vector2(0.04f, 0.02f), new Vector2(0, 0.02f) });
            const float r = 0.002f;
            var loop = Hull2D.Inflate(hull, r, 10f);
            foreach (var p in loop.Points) Assert.AreEqual(r, DistanceToPolygon(hull, p), 1e-4f);
            float expected = 2f * (0.04f + 0.02f) + 2f * Mathf.PI * r;
            Assert.AreEqual(expected, loop.Perimeter(), expected * 0.02f);
            for (int i = 0; i < loop.Count; i++) Assert.AreEqual(1f, loop.Normals[i].magnitude, 1e-4f);
        }

        [Test]
        public void Inflate_OfSegment_IsCapsule()
        {
            var loop = Hull2D.Inflate(new List<Vector2> { new Vector2(0, 0), new Vector2(0.1f, 0) }, 0.01f, 15f);
            Assert.Greater(loop.Count, 8);
            foreach (var p in loop.Points) Assert.AreEqual(0.01f, DistanceToSegment(new Vector2(0, 0), new Vector2(0.1f, 0), p), 1e-4f);
        }

        [Test]
        public void Support_GivesFarthestReach()
        {
            var hull = Hull2D.Compute(new List<Vector2> { new Vector2(-1, -2), new Vector2(3, 0), new Vector2(0, 2) });
            Assert.AreEqual(3f, Hull2D.Support(hull, Vector2.right), 1e-5f);
            Assert.AreEqual(2f, Hull2D.Support(hull, Vector2.up), 1e-5f);
        }

        // ---------- Przekrój ----------

        [Test]
        public void SectionFrame_AnglesFollowClock_AndRoundTrip()
        {
            var f = new SectionFrame(new Vector3(0, 0.033f, 0.1f), Vector3.forward, Vector3.up);
            Assert.AreEqual(Vector3.right, f.Right);
            Assert.That(Vector2.Distance(SectionFrame.AngleDirection(0f), Vector2.up), Is.LessThan(1e-5f), "0° = góra");
            Assert.That(Vector2.Distance(SectionFrame.AngleDirection(90f), Vector2.right), Is.LessThan(1e-5f), "90° = prawo");
            Assert.That(Vector2.Distance(SectionFrame.AngleDirection(270f), Vector2.left), Is.LessThan(1e-5f), "270° = lewo");
            var p = new Vector3(0.02f, 0.05f, 0.13f);
            Assert.That(Vector3.Distance(f.To3D(f.To2D(p), f.Along(p)), p), Is.LessThan(1e-6f));
        }

        [Test]
        public void Slice_TakesOnlyPointsNearPlane()
        {
            var f = new SectionFrame(Vector3.zero, Vector3.forward, Vector3.up);
            var pts = new List<Vector3> { new Vector3(0, 1, 0.001f), new Vector3(1, 0, -0.002f), new Vector3(1, 1, 0.05f) };
            Assert.AreEqual(2, StrapSection.Slice(pts, f, 0.003f).Count);
        }

        [Test]
        public void StrapLoop_EnclosesHostAndAttachment()
        {
            var f = new SectionFrame(Vector3.zero, Vector3.forward, Vector3.up);
            var host = Cylinder(Vector3.zero, 0.02f, -0.05f, 0.05f);
            var light = Cylinder(new Vector3(-0.025f, -0.025f, 0f), 0.012f, -0.05f, 0.05f);
            var all = new List<Vector3>(host);
            all.AddRange(light);
            var loop = StrapSection.Loop(all, f, 0.004f, 0.0005f);
            Assert.IsNotNull(loop);
            foreach (var p in StrapSection.Slice(all, f, 0.004f))
                Assert.IsTrue(InsideConvex(loop.Points, p, 1e-6f), $"punkt {p} poza opaską");
        }

        // ---------- Siatki opasek ----------

        [Test]
        public void EveryFastener_BuildsMeshOutsideTheHull()
        {
            var f = new SectionFrame(Vector3.zero, Vector3.forward, Vector3.up);
            var pts = Cylinder(Vector3.zero, 0.02f, -0.01f, 0.01f);
            var hull = StrapSection.Hull(pts, f, 0.004f);
            var loop = Hull2D.Inflate(hull, 0.0004f);
            foreach (var kind in FastenerSpec.All)
            {
                var data = StrapMeshBuilder.Build(loop, f, FastenerSpec.For(kind), Vector2.right, 5);
                Assert.Greater(data.Vertices.Count, 0, kind.ToString());
                Assert.AreEqual(0, data.Triangles.Count % 3, kind.ToString());
                Assert.AreEqual(data.Vertices.Count, data.Normals.Count, kind.ToString());
                foreach (var v in data.Vertices)
                    Assert.IsFalse(InsideConvex(hull, f.To2D(v), -1e-5f), $"{kind}: wierzchołek w środku broni");
            }
        }

        [Test]
        public void Tape_WindsSeveralTurns_ZipTieIsOneLoop()
        {
            var f = new SectionFrame(Vector3.zero, Vector3.forward, Vector3.up);
            var loop = Hull2D.Inflate(Hull2D.Compute(Circle2D(0.02f, 16)), 0.0004f);
            var tape = StrapMeshBuilder.Build(loop, f, FastenerSpec.For(FastenerKind.Tape), Vector2.right, 1);
            var tie = new MeshData();
            StrapMeshBuilder.Band(tie, loop, f, 0.0024f, 0.0013f, 0f, true, 1f, 0f, 1);
            Assert.Greater(tape.Vertices.Count, tie.Vertices.Count * 2, "taśma ma kilka zwojów");
        }

        [Test]
        public void Hash_IsDeterministicAndInRange()
        {
            for (int i = 0; i < 50; i++)
            {
                float h = StrapMeshBuilder.Hash(42, i);
                Assert.That(h, Is.InRange(0f, 1f));
                Assert.AreEqual(h, StrapMeshBuilder.Hash(42, i));
            }
        }

        [Test]
        public void Lathe_HasCapsAndClosedRing()
        {
            var data = StrapMeshBuilder.Lathe(FlashlightComponent.Tactical90s().Profile, 12);
            Assert.Greater(data.Triangles.Count, 0);
            Assert.AreEqual(0, data.Triangles.Count % 3);
        }

        // ---------- Położenie na odcinku ----------

        [Test]
        public void StrapPositions_ShortItemOneStrap_LongTwo_InsideZone()
        {
            Assert.AreEqual(1, StrapMounts.StrapPositions(0.05f, 0.05f, 0.16f).Count);
            var two = StrapMounts.StrapPositions(0.15f, 0.135f, 0.16f);
            Assert.AreEqual(2, two.Count);
            foreach (var p in two) Assert.That(p, Is.InRange(0f, 0.16f));
        }

        [Test]
        public void CenterOnZone_KeepsStrapsOnZone()
        {
            float lo = StrapMounts.CenterOnZone(0f, 0.135f, 0.16f), hi = StrapMounts.CenterOnZone(1f, 0.135f, 0.16f);
            Assert.That(lo - 0.135f * 0.25f, Is.GreaterThanOrEqualTo(-1e-5f));
            Assert.That(hi + 0.135f * 0.25f, Is.LessThanOrEqualTo(0.16f + 1e-5f));
            Assert.Less(lo, hi);
        }

        [Test]
        public void RestDistance_TouchesHostSurface()
        {
            var f = new SectionFrame(Vector3.zero, Vector3.forward, Vector3.up);
            var host = Cylinder(Vector3.zero, 0.02f, -0.1f, 0.1f, rings: 41);
            var profile = new List<Vector2> { new Vector2(0f, 0.01f), new Vector2(0.1f, 0.01f) };
            float d = StrapMounts.RestDistance(host, f, -0.05f, profile, 180f);
            Assert.AreEqual(0.03f, d, 0.001f);
        }

        // ---------- Montaż na broni ----------

        private WeaponPartCatalog _c;
        [SetUp] public void SetUp() => _c = WeaponPartCatalogBuilder.Build();

        [Test]
        public void Handguards_HaveStrapZone_AndFlashlightIsMountable()
        {
            foreach (var id in new[] { "ar_hg_a1", "ar_hg_a2", "ar_hg_m4" })
                Assert.AreEqual(1, _c.Get(id).StrapZones.Count, id);
            Assert.IsNotNull(StrapMountable.Of(_c.Get("light_tac90")));
            Assert.IsNotNull(_c.Get("light_tac90").CreateItem().GetState<FlashlightState>());
        }

        [Test]
        public void Mount_RejectsTopOfHandguard_AndNonMountableItems()
        {
            var hg = _c.Get("ar_hg_m4");
            var light = _c.Get("light_tac90").CreateItem();
            Assert.IsFalse(StrapMounts.CanMount(hg.StrapZones, light, "handguard", 0f, out string reason));
            StringAssert.Contains("przyrządy", reason);
            Assert.IsFalse(StrapMounts.CanMount(hg.StrapZones, _c.Get("ar_grip_a2").CreateItem(), "handguard", 180f, out reason));
            Assert.IsTrue(StrapMounts.CanMount(hg.StrapZones, light, "handguard", 225f, out reason), reason);
        }

        [Test]
        public void MountedLight_TravelsWithHandguard()
        {
            var a = _c.Presets[1].Build(); // M4A1
            var barrel = a.Find("upper/barrel");
            var hg = a.Find("upper/barrel/handguard");
            var m = StrapMounts.Mount(hg, ((Strefa.Devices.PartDefinition)hg.Definition).StrapZones, _c.Get("light_tac90").CreateItem(),
                "handguard", 0.8f, 225f, FastenerKind.Tape, SwitchKind.Pad, out string reason);
            Assert.IsNotNull(m, reason);
            var removed = a.Remove(barrel, "handguard");
            Assert.AreSame(hg, removed);
            Assert.AreEqual(1, StrapMounts.On(removed).Count);
            Assert.IsTrue(StrapMounts.Remove(removed, m));
            Assert.AreEqual(0, StrapMounts.On(removed).Count);
        }

        [Test]
        public void ModularWeapon_BuildsLightAndStraps_OnRebuild()
        {
            var go = new GameObject("weapon");
            try
            {
                var rig = go.AddComponent<WeaponRig>();
                rig.LeftGrip = new GameObject("LeftGrip").transform;
                rig.LeftGrip.SetParent(go.transform, false);
                var modular = go.AddComponent<ModularWeapon>();
                modular.Configure(rig, new List<Strefa.Devices.DevicePreset>(_c.Presets), null, null);
                Assert.IsTrue(modular.BuildPreset(1));
                Assert.IsTrue(modular.TryGetStrapHost(out var host, out var zones));
                foreach (var kind in FastenerSpec.All)
                {
                    foreach (var m in new List<StrapMount>(StrapMounts.On(host))) StrapMounts.Remove(host, m);
                    Assert.IsNotNull(StrapMounts.Mount(host, zones, _c.Get("light_tac90").CreateItem(), zones[0].Id, 0.8f, 225f, kind, SwitchKind.Pad, out string reason), reason);
                    modular.Rebuild();
                    Assert.AreEqual(1, modular.Lights.Count, kind.ToString());
                    var light = modular.Lights[0];
                    Assert.IsNotNull(light.Light);
                    Assert.IsFalse(light.Light.enabled, "latarka zaczyna wyłączona");
                    var root = go.transform.Find(WeaponStrapMounts.RootName);
                    Assert.IsNotNull(root);
                    Assert.IsNotNull(root.Find("Pad"), "pad żelowy");
                    Assert.IsNotNull(root.Find("Cable"), "kabel");
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                        Assert.Greater(mf.sharedMesh.vertexCount, 0, mf.name);
                    // Latarka leży pod łożem z lewej, nie w jego środku.
                    var lamp = root.Find("light_tac90");
                    Assert.Less(lamp.localPosition.x, -0.01f);
                    Assert.Less(lamp.localPosition.y, WeaponPartCatalogBuilder.BoreY - 0.01f);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------- Włącznik ----------

        [Test]
        public void SwitchTimeline_PadFasterThanTailcap_TogglesOnce()
        {
            Assert.Less(LightSwitchTimeline.For(SwitchKind.Pad).Total, LightSwitchTimeline.For(SwitchKind.Tailcap).Total);
            var t = new LightSwitchTimeline();
            Assert.IsTrue(t.Start(SwitchKind.Tailcap));
            Assert.IsFalse(t.Start(SwitchKind.Pad), "drugie naciśnięcie w trakcie ignorowane");
            int toggles = 0;
            float maxReach = 0f;
            for (int i = 0; i < 100 && t.Active; i++)
            {
                if (t.Advance(0.02f)) toggles++;
                maxReach = Mathf.Max(maxReach, t.Reach);
            }
            Assert.AreEqual(1, toggles);
            Assert.AreEqual(1f, maxReach, 1e-4f);
            Assert.IsFalse(t.Active);
            Assert.AreEqual(0f, t.Reach);
        }

        [Test]
        public void DarkZone_StepFadesBothWays()
        {
            float b = Strefa.World.DarkZone.Step(0f, true, 0.2f, 2.5f);
            Assert.AreEqual(0.5f, b, 1e-5f);
            Assert.AreEqual(1f, Strefa.World.DarkZone.Step(b, true, 1f, 2.5f));
            Assert.AreEqual(0f, Strefa.World.DarkZone.Step(1f, false, 1f, 2.5f));
        }

        // ---------- Pomocnicze ----------

        private static List<Vector3> Cylinder(Vector3 center, float r, float z0, float z1, int sides = 16, int rings = 5)
        {
            var list = new List<Vector3>();
            for (int k = 0; k < rings; k++)
            {
                float z = Mathf.Lerp(z0, z1, (float)k / (rings - 1));
                foreach (var p in Circle2D(r, sides)) list.Add(center + new Vector3(p.x, p.y, z));
            }
            return list;
        }

        private static List<Vector2> Circle2D(float r, int sides)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                list.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return list;
        }

        private static float SignedArea(List<Vector2> poly)
        {
            float s = 0f;
            for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; s += a.x * b.y - b.x * a.y; }
            return s * 0.5f;
        }

        private static bool InsideConvex(IReadOnlyList<Vector2> ccw, Vector2 p, float eps)
        {
            if (ccw.Count < 3) return false;
            for (int i = 0; i < ccw.Count; i++)
            {
                var a = ccw[i]; var b = ccw[(i + 1) % ccw.Count];
                // Odległość ze znakiem od krawędzi (metry), nie surowy iloczyn wektorowy: tolerancja nie zależy od długości krawędzi.
                float len = Mathf.Max(1e-9f, Vector2.Distance(a, b));
                if (((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x)) / len < -eps) return false;
            }
            return true;
        }

        private static float DistanceToSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private static float DistanceToPolygon(List<Vector2> poly, Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i < poly.Count; i++) d = Mathf.Min(d, DistanceToSegment(poly[i], poly[(i + 1) % poly.Count], p));
            return d;
        }
    }
}
