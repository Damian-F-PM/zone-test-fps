using NUnit.Framework;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Tests
{
    public class SpineSolverTests
    {
        private readonly BodyLimits _limits = new BodyLimits();

        [Test]
        public void Torso_YawClampedTo60()
        {
            var (yaw, _) = SpineSolver.ToYawPitch(SpineSolver.TorsoRotation(90f, 0f, _limits));
            Assert.AreEqual(60f, yaw, 0.01f);
        }

        [Test]
        public void Torso_PitchLimits_Up50_Down40()
        {
            Assert.AreEqual(50f, SpineSolver.ToYawPitch(SpineSolver.TorsoRotation(0f, 80f, _limits)).pitchUp, 0.01f);
            Assert.AreEqual(-40f, SpineSolver.ToYawPitch(SpineSolver.TorsoRotation(0f, -80f, _limits)).pitchUp, 0.01f);
        }

        [Test]
        public void Neck_ClampedTo75And60()
        {
            var (yaw, pitch) = SpineSolver.ToYawPitch(SpineSolver.NeckRotation(SpineSolver.YawPitch(120f, 0f), _limits));
            Assert.AreEqual(75f, yaw, 0.01f);
            (yaw, pitch) = SpineSolver.ToYawPitch(SpineSolver.NeckRotation(SpineSolver.YawPitch(0f, -80f), _limits));
            Assert.AreEqual(-60f, pitch, 0.01f);
        }

        [Test]
        public void Chain_TopBoneReachesTotalRotation()
        {
            var root = new GameObject("Chain").transform;
            root.rotation = Quaternion.Euler(0f, 30f, 0f);
            var bones = new Transform[3];
            Transform parent = root;
            for (int i = 0; i < 3; i++)
            {
                bones[i] = new GameObject("B" + i).transform;
                bones[i].SetParent(parent, false);
                bones[i].localPosition = new Vector3(0f, 0.15f, 0f);
                parent = bones[i];
            }
            var total = SpineSolver.YawPitch(40f, 20f);
            SpineSolver.ApplyChain(bones, _limits.SpineWeights, root.rotation, total);
            var expected = root.rotation * total;
            Assert.Less(Quaternion.Angle(expected, bones[2].rotation), 0.5f);
            Object.DestroyImmediate(root.gameObject);
        }
    }
}
