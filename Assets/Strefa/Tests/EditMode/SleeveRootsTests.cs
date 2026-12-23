using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Kości rękawu: kontrakt z generatorem ubrań (generator-ubran, docs/moduly/kosc_rekawu.md).</summary>
    public class SleeveRootsTests
    {
        private static void AssertQuaternion(Quaternion expected, Quaternion actual, string message)
        {
            // q i −q to ten sam obrót: porównanie po znaku w.
            if (actual.w < 0f) actual = new Quaternion(-actual.x, -actual.y, -actual.z, -actual.w);
            Assert.AreEqual(expected.x, actual.x, 1e-4f, message + " x");
            Assert.AreEqual(expected.y, actual.y, 1e-4f, message + " y");
            Assert.AreEqual(expected.z, actual.z, 1e-4f, message + " z");
            Assert.AreEqual(expected.w, actual.w, 1e-4f, message + " w");
        }

        // Tabela kontrolna z kontraktu: a0, a1 w układzie obojczyka, kwaternion (x, y, z, w) dla Slerp(identity, swing, 0.5).
        [TestCase(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0.38268f, 0.92388f)]
        [TestCase(1f, 0f, 0f, 0.5f, 0.866025f, 0f, 0f, 0f, 0.25882f, 0.96593f)]
        [TestCase(1f, 0f, 0f, 0.6427876f, -0.7660444f, 0f, 0f, 0f, -0.21644f, 0.97630f)]
        [TestCase(1f, 0f, 0f, 0f, 0f, 1f, 0f, -0.38268f, 0f, 0.92388f)]
        [TestCase(1f, 0f, 0f, -0.2f, 0.3f, 0.9327f, 0f, -0.40810f, 0.13126f, 0.90345f)]
        [TestCase(1f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f, 1f)]
        public void SwingShare_MatchesContractTable(float ax, float ay, float az, float bx, float by, float bz,
            float qx, float qy, float qz, float qw)
        {
            var q = SleeveRoots.SwingShare(new Vector3(ax, ay, az), new Vector3(bx, by, bz));
            AssertQuaternion(new Quaternion(qx, qy, qz, qw), q, $"({bx}, {by}, {bz})");
        }

        [Test]
        public void Mannequin_HasSleeveRootsAtShoulderJoint()
        {
            var root = MannequinBuilder.Build("Sleeve", null, boxes: false);
            try
            {
                foreach (var def in SleeveRoots.Bones)
                {
                    var sleeve = MannequinBuilder.FindDeep(root.transform, def.Name);
                    Assert.IsNotNull(sleeve, def.Name);
                    Assert.AreSame(MannequinBuilder.FindBone(root, def.Shoulder), sleeve.parent, def.Name + ": rodzic = obojczyk");
                    var upper = MannequinBuilder.FindBone(root, def.UpperArm);
                    Assert.Less(Vector3.Distance(upper.position, sleeve.position), 1e-5f, def.Name + ": głowa w stawie ramienia");
                    Assert.Less(Quaternion.Angle(upper.rotation, sleeve.rotation), 0.01f, def.Name + ": obrót jak ramię");
                }
                Assert.AreEqual("LeftSleeveRoot", SleeveRoots.Bones[0].Name);
                Assert.AreEqual("RightSleeveRoot", SleeveRoots.Bones[1].Name);
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Ręka uniesiona o 60° nad T (odwiedzenie) → kość 30° w tej samej płaszczyźnie; poza A (50° pod T) → 25° w dół.</summary>
        [TestCase(60f)]
        [TestCase(-50f)]
        public void ArmSwing_RotatesSleeveByHalf_AboutShoulderJoint(float elevation)
        {
            var root = MannequinBuilder.Build("Sleeve", null, boxes: false);
            try
            {
                var sleeves = MannequinBuilder.AddSleeveRoots(root);
                foreach (var def in SleeveRoots.Bones)
                {
                    var upper = MannequinBuilder.FindBone(root, def.UpperArm);
                    var lower = MannequinBuilder.FindBone(root, def.LowerArm);
                    var sleeve = MannequinBuilder.FindDeep(root.transform, def.Name);
                    Vector3 restDir = (lower.position - upper.position).normalized;
                    // Uniesienie w płaszczyźnie czołowej: obrót wokół osi przód (Z) w stronę góry.
                    var axis = Vector3.Cross(restDir, Vector3.up).normalized;
                    upper.localRotation = Quaternion.AngleAxis(elevation, axis);
                    sleeves.Apply();

                    Vector3 armDir = (lower.position - upper.position).normalized;
                    Assert.AreEqual(elevation, 90f - Vector3.Angle(armDir, Vector3.up), 0.1f, def.Name + ": ramię");
                    Vector3 sleeveDir = sleeve.rotation * Quaternion.Inverse(upper.parent.rotation) * restDir;
                    Assert.AreEqual(elevation * 0.5f, 90f - Vector3.Angle(sleeveDir, Vector3.up), 0.1f, def.Name + ": kość rękawu o połowę");
                    Assert.AreEqual(0f, Vector3.Dot(sleeveDir, Vector3.forward), 1e-4f, def.Name + ": w płaszczyźnie czołowej");
                    Assert.Less(Vector3.Distance(upper.position, sleeve.position), 1e-5f, def.Name + ": głowa w stawie");
                    upper.localRotation = Quaternion.identity;
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ArmRoll_DoesNotRotateSleeve()
        {
            var root = MannequinBuilder.Build("Sleeve", null, boxes: false);
            try
            {
                var sleeves = MannequinBuilder.AddSleeveRoots(root);
                var upper = MannequinBuilder.FindBone(root, HumanBodyBones.RightUpperArm);
                upper.localRotation = Quaternion.AngleAxis(50f, ArmTwist.SegmentAxis(HumanBodyBones.RightUpperArm));
                sleeves.Apply();
                var sleeve = MannequinBuilder.FindDeep(root.transform, SleeveRoots.Bones[1].Name);
                Assert.Less(Quaternion.Angle(Quaternion.identity, sleeve.localRotation), 0.05f, "Skręt ramienia zostaje w ArmTwist");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ShoulderMove_IsInheritedFromParent()
        {
            var root = MannequinBuilder.Build("Sleeve", null, boxes: false);
            try
            {
                var sleeves = MannequinBuilder.AddSleeveRoots(root);
                var shoulder = MannequinBuilder.FindBone(root, HumanBodyBones.LeftShoulder);
                var upper = MannequinBuilder.FindBone(root, HumanBodyBones.LeftUpperArm);
                // Uniesienie obojczyka: ramię jedzie razem z nim, więc wychylenie względem obojczyka = 0.
                shoulder.localRotation = Quaternion.AngleAxis(20f, Vector3.forward);
                sleeves.Apply();
                var sleeve = MannequinBuilder.FindDeep(root.transform, SleeveRoots.Bones[0].Name);
                Assert.Less(Quaternion.Angle(Quaternion.identity, sleeve.localRotation), 0.05f);
                Assert.Less(Vector3.Distance(upper.position, sleeve.position), 1e-5f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void BaseBodyModel_HasSleeveBones()
        {
            var model = BodyMeshBinder.LoadBaseBody();
            if (model == null) Assert.Ignore("Brak " + BodyMeshBinder.BaseBodyPath);
            foreach (var def in SleeveRoots.Bones)
            {
                var bone = MannequinBuilder.FindDeep(model.transform, def.Name);
                Assert.IsNotNull(bone, $"BaseBody.fbx bez kości {def.Name}");
                Assert.AreEqual(def.Shoulder.ToString(), bone.parent.name, def.Name + ": rodzic");
            }
        }
    }
}
