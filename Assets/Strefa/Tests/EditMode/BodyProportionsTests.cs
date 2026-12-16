using System.Linq;
using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    public class BodyProportionsTests
    {
        private static Vector3 Joint(SkeletonLayout.Pose pose, HumanBodyBones b) => pose.Joint(b);

        [Test]
        public void Default_ReproducesMannequinLayout()
        {
            var pose = SkeletonLayout.Evaluate(BodyProportions.Default);
            for (int i = 0; i < SkeletonLayout.Bones.Count; i++)
            {
                Assert.That(Vector3.Distance(SkeletonLayout.Bones[i].LocalPosition, pose.Positions[i]), Is.LessThan(1e-5f), SkeletonLayout.Bones[i].Bone.ToString());
                Assert.That(Vector3.Distance(Vector3.one, pose.Scales[i]), Is.LessThan(1e-5f), SkeletonLayout.Bones[i].Bone.ToString());
            }
            Assert.AreEqual(1.85f, BodyProportions.Default.Stature, 0.005f);
        }

        [Test]
        public void LongerForearm_MovesHandOutward_FeetStay()
        {
            var p = BodyProportions.Default;
            p.ForearmLength += 0.05f;
            var a = SkeletonLayout.Evaluate(BodyProportions.Default);
            var b = SkeletonLayout.Evaluate(p);
            Assert.AreEqual(0.05f, Joint(b, HumanBodyBones.RightHand).x - Joint(a, HumanBodyBones.RightHand).x, 1e-4f);
            Assert.AreEqual(-0.05f, Joint(b, HumanBodyBones.LeftHand).x - Joint(a, HumanBodyBones.LeftHand).x, 1e-4f);
            Assert.AreEqual(Joint(a, HumanBodyBones.RightLowerArm).x, Joint(b, HumanBodyBones.RightLowerArm).x, 1e-5f, "Łokieć bez zmian");
            Assert.AreEqual(SkeletonLayout.SoleHeight(a), SkeletonLayout.SoleHeight(b), 1e-5f);
        }

        [Test]
        public void LongerLegs_RaiseHips_SoleOnFloor()
        {
            var p = BodyProportions.Default;
            p.ThighLength += 0.03f;
            p.ShinLength += 0.02f;
            var a = SkeletonLayout.Evaluate(BodyProportions.Default);
            var b = SkeletonLayout.Evaluate(p);
            Assert.AreEqual(0.05f, Joint(b, HumanBodyBones.Hips).y - Joint(a, HumanBodyBones.Hips).y, 1e-4f);
            Assert.AreEqual(SkeletonLayout.SoleHeight(a), SkeletonLayout.SoleHeight(b), 1e-5f);
            Assert.AreEqual(BodyProportions.Default.Stature + 0.05f, p.Stature, 1e-4f);
        }

        [Test]
        public void ShoulderWidth_IsDistanceBetweenShoulderJoints_EvenWithWiderChest()
        {
            var p = BodyProportions.Default;
            p.ShoulderWidth = 0.40f;
            p.ChestWidth = 0.40f;
            var pose = SkeletonLayout.Evaluate(p);
            float span = Joint(pose, HumanBodyBones.RightUpperArm).x - Joint(pose, HumanBodyBones.LeftUpperArm).x;
            Assert.AreEqual(0.40f, span, 1e-4f);
        }

        [Test]
        public void HandSize_ScalesFingers()
        {
            var p = BodyProportions.Default;
            p.HandSize = 1.2f;
            var a = SkeletonLayout.Evaluate(BodyProportions.Default);
            var b = SkeletonLayout.Evaluate(p);
            float La = Vector3.Distance(Joint(a, HumanBodyBones.RightHand), Joint(a, HumanBodyBones.RightMiddleDistal));
            float Lb = Vector3.Distance(Joint(b, HumanBodyBones.RightHand), Joint(b, HumanBodyBones.RightMiddleDistal));
            Assert.AreEqual(1.2f, Lb / La, 1e-3f);
        }

        [Test]
        public void ShapeFrame_YAlongSegment_ZForwardOrUp()
        {
            foreach (var def in SkeletonLayout.Bones)
            {
                var f = SkeletonLayout.ShapeFrame(def.Segment);
                Assert.Greater(Vector3.Dot(f * Vector3.up, def.Segment.normalized), 0.999f, def.Bone.ToString());
            }
        }

        [Test]
        public void Mannequin_HasShapeChildForEveryBone_BoxesOnShapes()
        {
            var root = MannequinBuilder.Build("ShapeTest", null);
            try
            {
                var (joints, shapes) = MannequinBuilder.ShapeBones(root);
                Assert.IsTrue(joints.All(j => j != null));
                Assert.IsTrue(shapes.All(s => s != null));
                var visual = MannequinBuilder.FindDeep(root.transform, "RightLowerArm_Visual");
                Assert.AreEqual("RightLowerArm_Shape", visual.parent.name);
                // Klocek przedramienia w tym samym miejscu co przed kośćmi kształtu: środek odcinka.
                var expected = joints[SkeletonLayout.IndexOf(HumanBodyBones.RightLowerArm)].position + new Vector3(0.14f, 0f, 0f);
                Assert.Less(Vector3.Distance(expected, visual.position), 1e-4f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Player_LiveChange_StretchesBodyMesh()
        {
            var model = BodyMeshBinder.LoadBaseBody();
            if (model == null) Assert.Ignore("Brak " + BodyMeshBinder.BaseBodyPath);
            var player = PlayerBuilder.Build(null, bodyModel: model);
            try
            {
                var shape = player.GetComponent<BodyShape>();
                Assert.IsNotNull(shape);
                var body = player.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First();
                // Kości skrętu (ArmTwist) siedzą pod kośćmi kształtu, więc rozciągają się razem z nimi; kości rękawu
                // (SleeveRoots) są dziećmi stawu obojczyka i same ustawiają się w stawie ramienia.
                Assert.IsTrue(body.bones.All(b => b.name.EndsWith(SkeletonLayout.ShapeSuffix)
                                                  || (b.name.EndsWith(ArmTwist.Suffix) && b.parent.name.EndsWith(SkeletonLayout.ShapeSuffix))
                                                  || b.name.EndsWith(SleeveRoots.Suffix)),
                    "Ciało skórowane na kościach kształtu");
                var hand = MannequinBuilder.FindBone(player, HumanBodyBones.RightHand);
                var handShape = hand.Find("RightHand_Shape");
                int handIndex = System.Array.IndexOf(body.bones, handShape);
                Assert.GreaterOrEqual(handIndex, 0);
                Assert.Greater(HandReach(body, handIndex, player), 0.2f, "Wierzchołki dłoni");

                float before = HandReach(body, handIndex, player);
                Vector3 handBefore = hand.position;
                shape.Local.ForearmLength += 0.06f;
                shape.Apply();
                float after = HandReach(body, handIndex, player);
                Assert.AreEqual(0.06f, Vector3.Distance(handBefore, hand.position), 1e-3f, "Staw dłoni");
                Assert.AreEqual(0.06f, after - before, 0.02f, "Siatka dłoni poszła za stawem");
            }
            finally
            {
                foreach (var smr in player.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(smr.sharedMesh);
                Object.DestroyImmediate(player);
            }
        }

        /// <summary>Najdalszy od barku wierzchołek związany głównie z dłonią (m).</summary>
        private static float HandReach(SkinnedMeshRenderer body, int handIndex, GameObject player)
        {
            var baked = new Mesh();
            body.BakeMesh(baked, true);
            var weights = body.sharedMesh.boneWeights;
            var shoulder = MannequinBuilder.FindBone(player, HumanBodyBones.RightUpperArm).position;
            float max = 0f;
            var v = baked.vertices;
            for (int i = 0; i < v.Length; i++)
                if (weights[i].boneIndex0 == handIndex && weights[i].weight0 > 0.5f)
                    max = Mathf.Max(max, Vector3.Distance(body.transform.TransformPoint(v[i]), shoulder));
            Object.DestroyImmediate(baked);
            return max;
        }
    }
}
