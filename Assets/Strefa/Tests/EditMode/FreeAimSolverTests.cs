using NUnit.Framework;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    public class FreeAimSolverTests
    {
        private FreeAimSettings _s;
        private FreeAimState _state;

        [SetUp]
        public void SetUp()
        {
            _s = new FreeAimSettings { ViewCatchUp = 0f, WeaponRecenter = 0f };
            _state = new FreeAimState();
        }

        private Vector2 Step(Vector2 mouse, float ads = 0f, float active = 1f, float mass = 3.5f, float dt = 0.016f) =>
            FreeAimSolver.Step(ref _state, mouse, ads, active, mass, dt, _s);

        private void Settle(float ads = 0f, float active = 1f, float mass = 3.5f, int frames = 300)
        {
            for (int i = 0; i < frames; i++) Step(Vector2.zero, ads, active, mass);
        }

        [Test]
        public void InsideDeadzone_MouseMovesWeaponOnly()
        {
            Vector2 camera = Step(new Vector2(5f, 2f));
            Assert.AreEqual(0f, camera.magnitude, 1e-4f);
            Settle();
            Assert.AreEqual(5f, _state.Offset.x, 0.01f);
            Assert.AreEqual(2f, _state.Offset.y, 0.01f);
        }

        [Test]
        public void BeyondDeadzone_OverflowTurnsCamera()
        {
            Vector2 camera = Step(new Vector2(25f, 0f));
            Assert.AreEqual(25f - _s.HipDeadzone.x, camera.x, 1e-3f);
            Settle();
            Assert.AreEqual(_s.HipDeadzone.x, _state.Offset.x, 0.01f);
        }

        [Test]
        public void TotalRotation_IsPreserved()
        {
            // Kamera + odchyłka broni (po ustaleniu) = cały ruch myszy: punkt celowania nie ginie.
            Vector2 camera = Vector2.zero;
            camera += Step(new Vector2(7f, 3f));
            camera += Step(new Vector2(9f, -1f));
            camera += Step(new Vector2(-30f, 4f));
            for (int i = 0; i < 300; i++) camera += Step(Vector2.zero);
            Vector2 total = new Vector2(-14f, 6f);
            Assert.AreEqual(total.x, camera.x + _state.Offset.x, 0.01f);
            Assert.AreEqual(total.y, camera.y + _state.Offset.y, 0.01f);
        }

        [Test]
        public void Ads_ShrinksZone_CameraGoesToWeapon()
        {
            Step(new Vector2(8f, 0f));
            Settle();
            Vector2 camera = Step(Vector2.zero, ads: 1f);
            Assert.AreEqual(8f - _s.AdsDeadzone.x, camera.x, 0.01f);
            Settle(ads: 1f);
            Assert.AreEqual(_s.AdsDeadzone.x, _state.Offset.x, 0.01f);
        }

        [Test]
        public void Inactive_WeaponBackToCenter()
        {
            Step(new Vector2(6f, 3f));
            Settle();
            Settle(active: 0f);
            Assert.AreEqual(0f, _state.Offset.magnitude, 0.01f);
        }

        [Test]
        public void FastTurn_WeaponLagsBehind_Limited()
        {
            Step(new Vector2(200f, 0f));
            Assert.Less(_state.Offset.x, 0f, "broń zostaje za kamerą");
            Assert.GreaterOrEqual(_state.Offset.x, -(_s.HipDeadzone.x + _s.MaxLag) - 1e-3f);
        }

        [Test]
        public void HeavierWeapon_FollowsSlower()
        {
            Step(new Vector2(8f, 0f), mass: 2f);
            for (int i = 0; i < 5; i++) Step(Vector2.zero, mass: 2f);
            float light = _state.Offset.x;
            _state = new FreeAimState();
            Step(new Vector2(8f, 0f), mass: 8f);
            for (int i = 0; i < 5; i++) Step(Vector2.zero, mass: 8f);
            Assert.Less(_state.Offset.x, light);
        }

        [Test]
        public void ViewCatchUp_CameraDriftsToWeapon_AimPointKept()
        {
            _s.ViewCatchUp = 1f;
            Vector2 camera = Step(new Vector2(6f, 0f));
            for (int i = 0; i < 600; i++) camera += Step(Vector2.zero);
            Assert.AreEqual(0f, _state.Offset.x, 0.05f);
            Assert.AreEqual(6f, camera.x, 0.05f);
        }

        [Test]
        public void WeaponRecenter_WeaponReturnsToScreenCenter()
        {
            _s.WeaponRecenter = 2f;
            Vector2 camera = Step(new Vector2(6f, 0f));
            for (int i = 0; i < 600; i++) camera += Step(Vector2.zero);
            Assert.AreEqual(0f, _state.Offset.x, 0.05f);
            Assert.AreEqual(0f, camera.x, 1e-3f);
        }

        [Test]
        public void ClampEllipse_KeepsInsideAndScalesOutside()
        {
            Assert.AreEqual(new Vector2(1f, 1f), FreeAimSolver.ClampEllipse(new Vector2(1f, 1f), new Vector2(10f, 6f)));
            Vector2 c = FreeAimSolver.ClampEllipse(new Vector2(20f, 0f), new Vector2(10f, 6f));
            Assert.AreEqual(10f, c.x, 1e-4f);
            Assert.AreEqual(Vector2.zero, FreeAimSolver.ClampEllipse(new Vector2(3f, 3f), Vector2.zero));
        }

        [Test]
        public void FreeAim_IsDefaultMode_OnNewPlayer()
        {
            // Swobodne celowanie jest domyślne; klawisz O przełącza na broń w środku ekranu.
            var go = new GameObject("look");
            try { Assert.IsTrue(go.AddComponent<LookController>().FreeAimEnabled); }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
