using NUnit.Framework;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    public class LookSolverTests
    {
        private LookSettings _s;
        private LookState _state;

        [SetUp]
        public void SetUp()
        {
            _s = new LookSettings();
            _state = new LookState();
        }

        private void Step(Vector2 delta, bool freelook = false, bool moving = false, float dt = 0.016f) =>
            LookSolver.Step(ref _state, delta, freelook, moving, dt, _s);

        [Test]
        public void Normal_MouseRotatesAim_CameraFollowsAim()
        {
            Step(new Vector2(20f, 10f));
            Assert.AreEqual(20f, _state.AimYaw, 0.001f);
            Assert.AreEqual(10f, _state.AimPitch, 0.001f);
            Assert.AreEqual(_state.AimYaw, _state.CameraYaw, 0.001f);
            Assert.AreEqual(_state.AimPitch, _state.CameraPitch, 0.001f);
        }

        [Test]
        public void Pitch_ClampedToMax()
        {
            Step(new Vector2(0f, 500f));
            Assert.AreEqual(85f, _state.AimPitch, 0.001f);
            Step(new Vector2(0f, -1000f));
            Assert.AreEqual(-85f, _state.AimPitch, 0.001f);
        }

        [Test]
        public void Freelook_RotatesCameraOnly_AimUnchanged()
        {
            Step(new Vector2(10f, 0f));
            Step(new Vector2(40f, 15f), freelook: true);
            Assert.AreEqual(10f, _state.AimYaw, 0.001f);
            Assert.AreEqual(0f, _state.AimPitch, 0.001f);
            Assert.AreEqual(50f, _state.CameraYaw, 0.001f);
            Assert.AreEqual(15f, _state.CameraPitch, 0.001f);
        }

        [Test]
        public void Freelook_YawClampedToLimit()
        {
            Step(new Vector2(500f, 0f), freelook: true);
            Assert.AreEqual(_s.FreelookYawLimit, _state.FreeYaw, 0.001f);
            Step(new Vector2(-1000f, 0f), freelook: true);
            Assert.AreEqual(-_s.FreelookYawLimit, _state.FreeYaw, 0.001f);
        }

        [Test]
        public void Freelook_TotalPitchNeverExceedsMax()
        {
            Step(new Vector2(0f, 60f));
            Step(new Vector2(0f, 200f), freelook: true);
            Assert.LessOrEqual(_state.CameraPitch, 85f + 0.001f);
        }

        [Test]
        public void FreelookRelease_ReturnsToAim()
        {
            Step(new Vector2(80f, 30f), freelook: true);
            for (int i = 0; i < 120; i++) Step(Vector2.zero);
            Assert.AreEqual(0f, _state.FreeYaw, 0.01f);
            Assert.AreEqual(0f, _state.FreePitch, 0.01f);
            Assert.AreEqual(_state.AimYaw, _state.CameraYaw, 0.01f);
        }

        [Test]
        public void Idle_BodyTurnsOnlyPastThreshold()
        {
            Step(new Vector2(45f, 0f));
            Assert.AreEqual(0f, _state.BodyYaw, 0.001f);
            Step(new Vector2(45f, 0f));
            Assert.AreEqual(30f, _state.BodyYaw, 0.001f); // 90 - 60
        }

        [Test]
        public void Moving_BodyAlignsWithAim()
        {
            Step(new Vector2(90f, 0f));
            for (int i = 0; i < 60; i++) Step(Vector2.zero, moving: true);
            Assert.AreEqual(90f, _state.BodyYaw, 0.01f);
        }

        [Test]
        public void Yaw_WrapsAround()
        {
            Step(new Vector2(190f, 0f));
            Assert.AreEqual(-170f, _state.AimYaw, 0.001f);
        }

        [Test]
        public void HoldBody_BodyDoesNotTurn_AimClampedAtLimit()
        {
            _s.TurnInPlaceThreshold = 60f;
            _s.HoldBodyYawLimit = 100f;
            LookSolver.Step(ref _state, new Vector2(80f, 0f), false, false, 0.016f, _s, holdBody: true);
            Assert.AreEqual(0f, _state.BodyYaw, 0.001f, "ciało stoi");
            Assert.AreEqual(80f, _state.AimYaw, 0.001f);
            LookSolver.Step(ref _state, new Vector2(40f, 0f), false, false, 0.016f, _s, holdBody: true);
            Assert.AreEqual(0f, _state.BodyYaw, 0.001f);
            Assert.AreEqual(100f, _state.AimYaw, 0.001f, "wzrok nie dalej niż limit");
        }
    }
}
