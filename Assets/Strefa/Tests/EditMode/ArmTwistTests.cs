using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    public class ArmTwistTests
    {
        [Test]
        public void TwistAngle_PureTwist_IsFullAngle()
        {
            Assert.AreEqual(30f, ArmTwist.TwistAngle(Quaternion.AngleAxis(30f, Vector3.right), Vector3.right), 0.01f);
            Assert.AreEqual(-70f, ArmTwist.TwistAngle(Quaternion.AngleAxis(-70f, Vector3.right), Vector3.right), 0.01f);
        }

        [Test]
        public void TwistAngle_PureSwing_IsZero()
        {
            Assert.AreEqual(0f, ArmTwist.TwistAngle(Quaternion.AngleAxis(50f, Vector3.up), Vector3.right), 0.01f);
            Assert.AreEqual(0f, ArmTwist.TwistAngle(Quaternion.AngleAxis(40f, Vector3.forward), Vector3.right), 0.01f);
        }

        [Test]
        public void TwistAngle_SwingThenTwist_KeepsTwist()
        {
            // Skręt wokół osi kości, potem wychylenie (zgięcie nadgarstka): skręt zostaje.
            var q = Quaternion.AngleAxis(35f, Vector3.up) * Quaternion.AngleAxis(60f, Vector3.right);
            Assert.AreEqual(60f, ArmTwist.TwistAngle(q, Vector3.right), 1f);
        }

        [Test]
        public void Mannequin_HasTwistBonesUnderShapes()
        {
            var root = MannequinBuilder.Build("Twist", null, boxes: false);
            try
            {
                foreach (var def in ArmTwist.Bones)
                {
                    var t = MannequinBuilder.FindDeep(root.transform, def.Name);
                    Assert.IsNotNull(t, def.Name);
                    Assert.AreEqual(SkeletonLayout.ShapeName(def.Bone), t.parent.name);
                    Assert.AreEqual(Vector3.zero, t.localPosition);
                }
                Assert.AreEqual(52, MannequinBuilder.Bones.Count, "Kości skrętu są poza szkieletem Humanoid");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void HandTwist_RotatesForearmTwistBone_AboutSegment()
        {
            var root = MannequinBuilder.Build("Twist", null, boxes: false);
            try
            {
                var twist = MannequinBuilder.AddArmTwist(root);
                var hand = MannequinBuilder.FindBone(root, HumanBodyBones.LeftHand);
                var axis = ArmTwist.SegmentAxis(HumanBodyBones.LeftLowerArm);
                hand.localRotation = Quaternion.AngleAxis(80f, axis) * Quaternion.AngleAxis(20f, Vector3.forward);
                twist.Apply();
                var t = MannequinBuilder.FindDeep(root.transform, ArmTwist.Bones[0].Name);
                Assert.AreEqual(HumanBodyBones.LeftLowerArm, ArmTwist.Bones[0].Bone);
                // Obrót wokół osi Y kształtu (= oś odcinka) o 60% skrętu dłoni.
                t.localRotation.ToAngleAxis(out float angle, out var localAxis);
                Assert.AreEqual(80f * ArmTwist.Bones[0].Share, angle, 2f);
                Assert.AreEqual(1f, Mathf.Abs(Vector3.Dot(localAxis, Vector3.up)), 0.01f);
                // W świecie ta oś to oś przedramienia.
                Assert.AreEqual(1f, Mathf.Abs(Vector3.Dot(t.up, hand.parent.TransformDirection(axis))), 0.01f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void HalfTurn_GoesTowardSupination_OnBothSides()
        {
            // Dłoń obrócona o 180° względem przedramienia: kierunek skrętu niejednoznaczny, wybierz supinację (jak staw).
            var root = MannequinBuilder.Build("Twist", null, boxes: false);
            try
            {
                var twist = MannequinBuilder.AddArmTwist(root);
                foreach (var (handBone, index, sign) in new[] { (HumanBodyBones.LeftHand, 0, 1f), (HumanBodyBones.RightHand, 1, -1f) })
                {
                    var def = ArmTwist.Bones[index];
                    var hand = MannequinBuilder.FindBone(root, handBone);
                    hand.localRotation = Quaternion.AngleAxis(179.9f * sign, ArmTwist.SegmentAxis(def.Bone));
                    twist.Apply();
                    var t = MannequinBuilder.FindDeep(root.transform, def.Name);
                    Assert.AreEqual(180f * def.Share * sign, ArmTwist.TwistAngle(t.localRotation, Vector3.up), 1f, def.Name);
                    hand.localRotation = Quaternion.AngleAxis(-179.9f * sign, ArmTwist.SegmentAxis(def.Bone));
                    twist.Apply();
                    Assert.AreEqual(180f * def.Share * sign, ArmTwist.TwistAngle(t.localRotation, Vector3.up), 1f, def.Name + " (z drugiej strony)");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void UpperArmTwist_CountersArmRoll()
        {
            var root = MannequinBuilder.Build("Twist", null, boxes: false);
            try
            {
                var twist = MannequinBuilder.AddArmTwist(root);
                var upper = MannequinBuilder.FindBone(root, HumanBodyBones.RightUpperArm);
                upper.localRotation = Quaternion.AngleAxis(40f, ArmTwist.SegmentAxis(HumanBodyBones.RightUpperArm));
                twist.Apply();
                var t = MannequinBuilder.FindDeep(root.transform, HumanBodyBones.RightUpperArm + ArmTwist.Suffix);
                // Kontra: w świecie kość skrętu obraca się mniej niż ramię (o połowę mniej).
                float armRoll = ArmTwist.TwistAngle(upper.localRotation, ArmTwist.SegmentAxis(HumanBodyBones.RightUpperArm));
                float twistRoll = ArmTwist.TwistAngle(Quaternion.Inverse(upper.parent.rotation) * t.rotation * Quaternion.Inverse(t.parent.localRotation),
                    ArmTwist.SegmentAxis(HumanBodyBones.RightUpperArm));
                Assert.AreEqual(40f, armRoll, 0.5f);
                Assert.AreEqual(20f, twistRoll, 1f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void BaseBody_IsSkinnedOnTwistBones()
        {
            var model = BodyMeshBinder.LoadBaseBody();
            if (model == null) Assert.Ignore("Brak " + BodyMeshBinder.BaseBodyPath);
            var root = MannequinBuilder.Build("Fit", null, boxes: false);
            try
            {
                var result = BodyMeshBinder.Attach(root, model, null, saveAssets: false);
                var body = result.Renderers.Find(r => !r.name.EndsWith(BodyMeshBinder.HeadSuffix));
                foreach (var def in ArmTwist.Bones)
                    Assert.IsTrue(System.Array.Exists(body.bones, b => b.name == def.Name), $"Ciało bez wag na {def.Name}");
                foreach (var smr in result.Renderers) Object.DestroyImmediate(smr.sharedMesh);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
