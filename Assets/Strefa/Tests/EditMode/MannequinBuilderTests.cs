using NUnit.Framework;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    public class MannequinBuilderTests
    {
        private GameObject _root;

        [SetUp] public void SetUp() => _root = MannequinBuilder.Build("TestMannequin", null);
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void AllRequiredBonesExist()
        {
            foreach (var def in MannequinBuilder.Bones)
                Assert.IsNotNull(MannequinBuilder.FindBone(_root, def.Bone), $"Brak kości {def.Bone}");
        }

        [Test]
        public void HeadHeight_InHumanRange()
        {
            float y = MannequinBuilder.FindBone(_root, HumanBodyBones.Head).position.y;
            Assert.That(y, Is.InRange(1.55f, 1.75f));
        }

        [Test]
        public void CameraRoot_AtEyeHeight_NotUnderHead()
        {
            var cam = MannequinBuilder.FindDeep(_root.transform, MannequinBuilder.CameraRootName);
            Assert.IsNotNull(cam);
            Assert.AreEqual(MannequinBuilder.EyeHeight, cam.position.y, 0.001f);
            Assert.AreSame(_root.transform, cam.parent);
        }

        [Test]
        public void Arms_AreSymmetric()
        {
            var l = MannequinBuilder.FindBone(_root, HumanBodyBones.LeftHand).position;
            var r = MannequinBuilder.FindBone(_root, HumanBodyBones.RightHand).position;
            Assert.AreEqual(-l.x, r.x, 0.001f);
            Assert.AreEqual(l.y, r.y, 0.001f);
        }
    }
}
