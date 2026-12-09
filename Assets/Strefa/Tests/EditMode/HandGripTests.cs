using NUnit.Framework;
using Strefa.Body;
using Strefa.Devices;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Chwyt jako walec na broni i nadgarstek dobierany przez dłoń (HandGripMath), dane chwytów arsenału.</summary>
    public class HandGripTests
    {
        private GameObject _root;

        [SetUp] public void SetUp() => _root = MannequinBuilder.Build("Hands", null, boxes: false);
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        private FingerRig Rig(bool right)
        {
            var rig = right ? new FingerRig() : new FingerRig { CurlAxis = new Vector3(0f, 0f, 1f), SpreadAxis = new Vector3(0f, 1f, 0f) };
            rig.Bones = PlayerBuilder.FingerBones(_root, right);
            rig.CaptureRest();
            return rig;
        }

        private Transform Hand(bool right) => MannequinBuilder.FindBone(_root, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);

        private static Quaternion GripRotation(Vector3 axis, Vector3 palm) => Quaternion.LookRotation(palm, axis);

        [TestCase(true)]
        [TestCase(false)]
        public void WristPose_PutsPalmCylinderOnGrip(bool right)
        {
            var rig = Rig(right);
            var hand = Hand(right);
            var gripPos = new Vector3(0.3f, 1.2f, 0.5f);
            var gripRot = GripRotation(new Vector3(0f, -0.9f, -0.4f), right ? new Vector3(-1f, 0f, 0.3f) : new Vector3(1f, 0f, -0.2f));
            const float radius = 0.017f;
            var (pos, rot) = HandGripMath.WristPose(rig, hand, gripPos, gripRot, radius);
            hand.SetPositionAndRotation(pos, rot);

            var cyl = HandGripMath.PalmCylinder(rig, hand, radius, out _);
            Vector3 axis = gripRot * Vector3.up;
            // Środek walca dłoni na osi chwytu, oś dłoni wzdłuż osi chwytu.
            Vector3 d = cyl.Center - gripPos;
            Assert.Less((d - Vector3.Dot(d, axis) * axis).magnitude, 0.002f, "walec dłoni na osi chwytu");
            Assert.Greater(Vector3.Dot(cyl.Axis, axis), 0.97f, "knykcie wzdłuż osi chwytu");
            // Knykieć wskazującego na wysokości punktu chwytu.
            var index = rig.Bones[3].position;
            Assert.AreEqual(0f, Vector3.Dot(index - gripPos, axis), 0.003f, "knykieć wskazującego w punkcie chwytu");
            // Wnętrze dłoni zwrócone do osi.
            // (normalna rzutowana na płaszczyznę prostopadłą do osi: knykcie nie leżą w płaszczyźnie dłoni)
            Vector3 normal = Vector3.ProjectOnPlane(hand.TransformDirection(rig.PalmNormal), axis).normalized;
            Assert.Greater(Vector3.Dot(normal, gripRot * Vector3.forward), 0.97f);
        }

        [Test]
        public void WristPose_IndependentOfCurrentHandPose()
        {
            var rig = Rig(true);
            var hand = Hand(true);
            var gripPos = new Vector3(0.2f, 1.3f, 0.4f);
            var gripRot = GripRotation(Vector3.down, Vector3.left);
            var a = HandGripMath.WristPose(rig, hand, gripPos, gripRot, 0.016f);
            hand.rotation = Quaternion.Euler(30f, 70f, -40f);
            hand.position += new Vector3(0.1f, -0.2f, 0.05f);
            var b = HandGripMath.WristPose(rig, hand, gripPos, gripRot, 0.016f);
            Assert.Less(Vector3.Distance(a.position, b.position), 1e-3f);
            Assert.Less(Quaternion.Angle(a.rotation, b.rotation), 0.1f);
        }

        [Test]
        public void RightPistolGrip_WristBehindAndRight_FingersInFront()
        {
            var rig = Rig(true);
            var hand = Hand(true);
            var gripPos = new Vector3(0f, 1.2f, 0.5f);
            var gripRot = GripRotation(new Vector3(0f, -0.9f, -0.4f), new Vector3(-1f, 0f, 0.35f));
            var (pos, rot) = HandGripMath.WristPose(rig, hand, gripPos, gripRot, 0.016f);
            hand.SetPositionAndRotation(pos, rot);
            rig.Apply(HandPose.RightGrip(), 1f, rig.PalmGrip(hand, 0.016f));
            // Nadgarstek z tyłu i z prawej chwytu, środkowy palec przed osią, kciuk po lewej.
            Assert.Less(pos.z, gripPos.z, "nadgarstek za chwytem");
            Assert.Greater(pos.x, gripPos.x, "nadgarstek z prawej");
            Assert.Greater(rig.Tip(2).z, gripPos.z - 0.03f, "palec środkowy z przodu chwytu");
        }

        [Test]
        public void PartAnchorGrip_StoresAxisPalmAndRadius()
        {
            var a = PartAnchor.Grip("G", Vector3.one, new Vector3(0f, -1f, -0.3f), new Vector3(-1f, 0f, 0.35f), 0.018f);
            Assert.AreEqual(0.018f, a.Radius);
            Assert.Greater(Vector3.Dot(a.Rotation * Vector3.up, new Vector3(0f, -1f, -0.3f).normalized), 0.99f);
            Assert.Less(Vector3.Dot(a.Rotation * Vector3.forward, a.Rotation * Vector3.up), 1e-4f);
        }

        [Test]
        public void Arsenal_AllWeaponsHaveSaneGrips()
        {
            var data = WeaponArsenalCatalog.Load();
            Assert.Greater(data.weapons.Count, 30);
            foreach (var w in data.weapons)
            {
                Assert.IsNotNull(w.grips, w.key);
                foreach (var (g, side) in new[] { (w.grips.right, "prawy"), (w.grips.left, "lewy") })
                {
                    Assert.IsTrue(g != null && g.Valid, $"{w.key}: chwyt {side}");
                    Assert.That(g.radius, Is.InRange(0.010f, 0.030f), $"{w.key}: promień {side}");
                }
                var right = new Vector3(w.grips.right.pos[0], w.grips.right.pos[1], w.grips.right.pos[2]);
                var left = new Vector3(w.grips.left.pos[0], w.grips.left.pos[1], w.grips.left.pos[2]);
                Assert.Less(right.y, 0.04f, $"{w.key}: chwyt prawy pod osią lufy");
                bool pistol = w.kind == "pistolet" && w.grips.left.kind == "pistolet_oburacz";
                if (pistol) Assert.IsNotNull(w.grips.shoulder, $"{w.key}: pistolet bez punktu barku");
                else Assert.Greater(left.z, right.z + 0.10f, $"{w.key}: lewa dłoń przed prawą");
            }
        }

        [Test]
        public void Arsenal_PistolHeldInFrontOfShoulder()
        {
            var c = WeaponPartCatalogBuilder.Build();
            var preset = c.Presets.Find(p => p.name == "preset_glock17");
            Assert.IsNotNull(preset);
            var built = preset.Build(new System.Collections.Generic.List<string>());
            var layout = built.Layout();
            Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Shoulder, out var shoulder, out _));
            Assert.IsTrue(DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.RightGrip, null, out var grip, out _, out float r, out _));
            Assert.Greater(grip.z - shoulder.z, 0.35f, "chwyt daleko przed barkiem (wyciągnięte ręce)");
            Assert.Greater(r, 0.01f);
        }
    }
}
