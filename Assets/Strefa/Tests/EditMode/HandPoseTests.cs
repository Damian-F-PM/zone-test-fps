using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    public class HandPoseTests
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

        [Test]
        public void Wrap_StopsFingertipsOnGripSurface()
        {
            var rig = Rig(true);
            var grip = rig.PalmGrip(Hand(true), 0.016f);
            rig.Apply(HandPose.RightGrip(), 1f, grip);
            for (int f = 2; f < 5; f++)
            {
                Assert.Less(rig.LastWrap[f], rig.MaxWrap, $"palec {f} nie sięgnął chwytu");
                Assert.AreEqual(rig.FingerRadius, grip.DistanceToSurface(rig.Tip(f)), 0.006f, $"palec {f}");
            }
            Assert.AreEqual(1f, rig.LastWrap[1], "Wskazujący na spuście nie owija chwytu");
        }

        [Test]
        public void WrapTipsTo_ClosesEachFingertipOnSurface()
        {
            var rig = Rig(false);
            var grip = rig.PalmGrip(Hand(false), 0.025f);
            rig.WrapTipsTo(HandPose.LeftSupport(), 1f, grip, 1, 2, 3, 4);
            for (int f = 1; f < 5; f++)
                Assert.AreEqual(rig.FingerRadius, grip.DistanceToSurface(rig.Tip(f)), 0.004f, $"palec {f}");
        }

        [Test]
        public void WrapTipsTo_StraightFingerInsideSurface_CurlsOutAndBackOnto()
        {
            var rig = Rig(false);
            var hand = Hand(false);
            rig.Apply(HandPose.LeftSupport(), 0f);
            // Walec przez prosty wskazujący (opuszka w środku), oś w poprzek palca.
            Vector3 tip = rig.Tip(1), knuckle = rig.Bones[3].position;
            Vector3 along = (tip - knuckle).normalized;
            var surface = new GripCylinder(tip - along * 0.01f, Vector3.Cross(along, hand.TransformDirection(rig.PalmNormal)), 0.02f);
            Assert.Less(surface.DistanceToSurface(rig.Tip(1)), 0f, "prosty palec w walcu");
            rig.WrapTipsTo(HandPose.LeftSupport(), 1f, surface, 1);
            Assert.GreaterOrEqual(surface.DistanceToSurface(rig.Tip(1)), rig.FingerRadius - 0.004f, "opuszka nie zostaje w walcu");
        }

        [Test]
        public void WrapThumbTo_ClosesThumbOnSurface_NotAboveTop()
        {
            var rig = Rig(false);
            var hand = Hand(false);
            var grip = rig.PalmGrip(hand, 0.025f);
            rig.WrapThumbTo(HandPose.LeftSupport(), 1f, grip, Vector3.up, 1f);
            Assert.AreEqual(rig.FingerRadius, grip.DistanceToSurface(rig.Tip(0)), 0.005f, "kciuk dotyka");

            // Z ograniczeniem: opuszka schodzi z „góry” (najniżej, jak pozwala zakres ruchu kciuka).
            Vector3 top = (rig.Tip(0) - grip.Center).normalized;
            float before = Vector3.Dot(rig.Tip(0) - grip.Center, top);
            rig.WrapThumbTo(HandPose.LeftSupport(), 1f, grip, top, 0.5f * before);
            Assert.Less(Vector3.Dot(rig.Tip(0) - grip.Center, top), 0.7f * before);
        }

        [Test]
        public void ThickerGrip_LessCurl()
        {
            var rig = Rig(true);
            rig.Apply(HandPose.RightGrip(), 1f, rig.PalmGrip(Hand(true), 0.014f));
            float thin = rig.LastWrap[3];
            rig.Apply(HandPose.RightGrip(), 1f, rig.PalmGrip(Hand(true), 0.030f));
            Assert.Less(rig.LastWrap[3], thin);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void IndexSpread_MovesTowardThumb(bool right)
        {
            var rig = Rig(right);
            var pose = HandPose.Relaxed();
            pose.IndexSpread = 0f;
            rig.Apply(pose, 1f);
            float z0 = rig.Tip(1).z;
            pose.IndexSpread = 15f;
            rig.Apply(pose, 1f);
            Assert.Greater(rig.Tip(1).z, z0 + 0.005f, "Kciuk jest od strony +Z w obu dłoniach");
        }

        [Test]
        public void ThumbOpposition_RotatesThumbAroundItsAxis_KeepsKnuckle()
        {
            var rig = Rig(true);
            var pose = HandPose.Relaxed();
            pose.ThumbOpposition = 0f;
            rig.Apply(pose, 1f);
            var knuckle = rig.Bones[1].position;
            var tip0 = rig.Tip(0);
            pose.ThumbOpposition = 60f;
            rig.Apply(pose, 1f);
            Assert.Less(Vector3.Distance(knuckle, rig.Bones[1].position), 0.02f);
            Assert.Greater(Vector3.Distance(tip0, rig.Tip(0)), 0.005f);
        }

        [Test]
        public void Lerp_Midpoint()
        {
            var a = HandPose.Relaxed();
            var b = HandPose.RightGrip();
            var m = HandPose.Lerp(a, b, 0.5f);
            Assert.AreEqual((a.Middle + b.Middle) * 0.5f, m.Middle);
            Assert.AreEqual((a.ThumbOpposition + b.ThumbOpposition) * 0.5f, m.ThumbOpposition, 1e-4f);
        }
    }
}
