using NUnit.Framework;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponPoseTests
    {
        [Test]
        public void Compose_IdentityAim_AddsOffset()
        {
            var (pos, rot) = WeaponPoseMath.Compose(new Vector3(0f, 1.7f, 0f), Quaternion.identity, new Vector3(0.1f, -0.2f, 0.05f), Quaternion.identity);
            Assert.That(Vector3.Distance(new Vector3(0.1f, 1.5f, 0.05f), pos), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(Quaternion.identity, rot), Is.LessThan(0.01f));
        }

        [Test]
        public void Compose_AimYaw90_RotatesOffset()
        {
            var (pos, _) = WeaponPoseMath.Compose(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), new Vector3(0f, 0f, 1f), Quaternion.identity);
            Assert.That(Vector3.Distance(new Vector3(1f, 0f, 0f), pos), Is.LessThan(0.0001f));
        }

        [Test]
        public void Transition_ReachesTargetWithin03s()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            var smoother = new WeaponPoseSmoother();
            smoother.Snap(def.LowReadyPose);
            const float dt = 1f / 60f;
            for (int i = 0; i < 18; i++) // 0,3 s
                smoother.Step(def.HighReadyPose, dt, def.PositionSmoothTime, def.RotationSharpness);
            Assert.That(Vector3.Distance(smoother.Position, def.HighReadyPose.Position), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(smoother.Rotation, def.HighReadyPose.Rotation), Is.LessThan(3f));
            Object.DestroyImmediate(def);
        }

        [Test]
        public void Poses_PointMuzzleDownLowAndUpHigh()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            Assert.Less((def.LowReadyPose.Rotation * Vector3.forward).y, -0.3f);
            Assert.Greater((def.HighReadyPose.Rotation * Vector3.forward).y, 0.3f);
            Assert.AreEqual(0f, (def.ForwardPose.Rotation * Vector3.forward).y, 0.001f);
            Object.DestroyImmediate(def);
        }
    }
}
