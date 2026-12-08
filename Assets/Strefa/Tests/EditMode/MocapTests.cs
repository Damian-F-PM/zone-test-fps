using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Body;
using Strefa.Body.Mocap;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    public class MocapTests
    {
        [Test]
        public void FingerRig_ReadIsInverseOfApply()
        {
            var root = MannequinBuilder.Build("Read", null, boxes: false);
            try
            {
                foreach (bool right in new[] { true, false })
                {
                    var rig = right ? new FingerRig() : new FingerRig { CurlAxis = new Vector3(0f, 0f, 1f), SpreadAxis = new Vector3(0f, 1f, 0f) };
                    rig.Bones = PlayerBuilder.FingerBones(root, right);
                    rig.CaptureRest();
                    var pose = HandPose.LeftSupport();
                    pose.IndexSpread = 8f; pose.LittleSpread = 12f; pose.ThumbOpposition = 25f; pose.ThumbSpread = 10f;
                    rig.Apply(pose, 1f);
                    var read = rig.Read();
                    Assert.AreEqual(pose.ThumbOpposition, read.ThumbOpposition, 1f, "opozycja kciuka");
                    for (int f = 0; f < 5; f++)
                    {
                        Assert.Less(Vector3.Distance(pose.For(f), read.For(f)), 0.5f, $"zgięcie palca {f} ({(right ? "P" : "L")})");
                        Assert.AreEqual(pose.SpreadFor(f), read.SpreadFor(f), 0.5f, $"rozstaw palca {f}");
                    }
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static List<HandKeyframe> Arc(int n)
        {
            var list = new List<HandKeyframe>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                var p = new Vector3(Mathf.Sin(t * Mathf.PI) * 0.2f, -0.3f * t, 0.1f * t);
                var pose = HandPose.Relaxed();
                pose.Middle = Vector3.Lerp(HandPose.Relaxed().Middle, new Vector3(70f, 70f, 40f), t);
                list.Add(new HandKeyframe(t, p, Quaternion.Euler(0f, 90f * t, 0f), pose));
            }
            return list;
        }

        [Test]
        public void Reducer_KeepsFewKeys_WithinTolerance()
        {
            var dense = Arc(90);
            var tol = KeyframeReducer.Tolerance.Default;
            var keys = KeyframeReducer.Reduce(dense, tol);
            Assert.Less(keys.Count, 30, "Za mało zredukowane");
            Assert.AreEqual(dense[0].Time, keys[0].Time);
            Assert.AreEqual(dense[dense.Count - 1].Time, keys[keys.Count - 1].Time);
            var track = new HandTrack { Keys = keys };
            foreach (var k in dense)
            {
                var s = track.Sample(k.Time);
                Assert.Less(Vector3.Distance(s.Position, k.Position), tol.Position * 2f);
                Assert.Less(Quaternion.Angle(s.Rotation, k.Rotation), tol.Rotation * 2f);
            }
        }

        [Test]
        public void StraightLine_ReducesToEnds()
        {
            var dense = new List<HandKeyframe>();
            for (int i = 0; i <= 30; i++) dense.Add(new HandKeyframe(i / 30f, new Vector3(0f, 0f, i / 30f), Quaternion.identity, HandPose.Relaxed()));
            Assert.AreEqual(2, KeyframeReducer.Reduce(dense, KeyframeReducer.Tolerance.Default).Count);
        }

        [Test]
        public void Recorder_StoresHandRelativeToTarget_PlayerFollowsMovedTarget()
        {
            var hand = new GameObject("Hand").transform;
            var pouch = new GameObject("Pouch").transform;
            try
            {
                pouch.SetPositionAndRotation(new Vector3(0.1f, 1.0f, 0.2f), Quaternion.Euler(0f, 30f, 0f));
                var recorder = new PoseRecorder(new RigHandSource(hand, null, null, null));
                hand.position = pouch.position + new Vector3(0f, 0.3f, 0f);
                recorder.Start(pouch, "pouch", null, null);
                for (int i = 1; i <= 30; i++)
                {
                    hand.position = pouch.position + new Vector3(0f, 0.3f * (1f - i / 30f), 0f);
                    recorder.Sample(1f / 30f);
                }
                var clip = ScriptableObject.CreateInstance<PoseClip>();
                recorder.Stop(clip, KeyframeReducer.Tolerance.Default, "test");
                Assert.AreEqual("pouch", clip.Left.Target);
                Assert.IsTrue(clip.Right.IsEmpty);
                Assert.Less(Vector3.Distance(clip.Left.Keys[clip.Left.Keys.Count - 1].Position, Vector3.zero), 1e-4f, "Koniec ruchu w ładownicy");

                // Ładownica przesunięta (inna kamizelka): odtworzenie kończy się w nowym miejscu.
                pouch.SetPositionAndRotation(new Vector3(-0.2f, 0.9f, 0.25f), Quaternion.Euler(0f, -40f, 0f));
                var player = new PoseClipPlayer();
                player.Play(clip, pouch, null);
                player.Advance(clip.Duration);
                Assert.IsTrue(player.TryGetLeftHandGoal(out var p, out _));
                Assert.Less(Vector3.Distance(p, pouch.position), 1e-3f);
                Assert.IsFalse(player.TryGetRightHandGoal(out _, out _));
                Object.DestroyImmediate(clip);
            }
            finally
            {
                Object.DestroyImmediate(hand.gameObject);
                Object.DestroyImmediate(pouch.gameObject);
            }
        }
    }
}
