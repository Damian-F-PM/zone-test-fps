using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Inventory;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    public class MovementTests
    {
        private readonly MotorSettings _s = new MotorSettings();
        private readonly EnvelopeSettings _e = new EnvelopeSettings();
        private readonly TraversalSettings _t = new TraversalSettings();

        // Obrysy jak w katalogu (ItemCatalogBuilder): plate carrier, mały plecak, ALICE.
        private static readonly GearBulk Carrier = new GearBulk(0.06f, 0.12f, 0.03f);
        private static readonly GearBulk SmallPack = new GearBulk(0.22f, 0f);
        private static readonly GearBulk Alice = new GearBulk(0.36f, 0f, 0.10f, 0.35f);

        // --- Inercja ---

        [Test]
        public void Accelerate_ReachesTargetGradually()
        {
            var v = MotorMath.Accelerate(Vector3.zero, Vector3.forward * 5f, 10f, 14f, 0.1f);
            Assert.AreEqual(1f, v.z, 1e-4f);
            for (int i = 0; i < 10; i++) v = MotorMath.Accelerate(v, Vector3.forward * 5f, 10f, 14f, 0.1f);
            Assert.AreEqual(5f, v.z, 1e-4f);
        }

        [Test]
        public void Accelerate_StopsWithDeceleration()
        {
            var v = MotorMath.Accelerate(Vector3.forward * 5f, Vector3.zero, 10f, 14f, 0.1f);
            Assert.AreEqual(3.6f, v.magnitude, 1e-4f);
        }

        [Test]
        public void Accelerate_SharpTurnBleedsSideSpeed()
        {
            var v = MotorMath.Accelerate(Vector3.forward * 5f, Vector3.right * 5f, 10f, 14f, 0.1f);
            Assert.AreEqual(3.6f, v.z, 1e-4f, "stara prędkość spada z hamowaniem");
            Assert.AreEqual(1f, v.x, 1e-4f, "nowy kierunek rośnie z przyspieszeniem");
        }

        [Test]
        public void Load_SlowsInertiaSprintAndJump()
        {
            Assert.AreEqual(1f, MotorMath.LoadAccelerationScale(0f, _s), 1e-4f);
            Assert.Less(MotorMath.LoadAccelerationScale(1f, _s), 0.7f);
            Assert.AreEqual(1f, MotorMath.LoadSprintScale(0.4f, _s), 1e-4f, "lekki ładunek nie zmienia biegu");
            Assert.AreEqual(_s.SprintLoadMinScale, MotorMath.LoadSprintScale(2f, _s), 1e-4f);
            Assert.GreaterOrEqual(MotorMath.LoadSprintScale(5f, _s), 0.8f, "kara za ładunek jest drobna");
            Assert.Less(MotorMath.LoadJumpScale(1f, _s), 1f);
        }

        [Test]
        public void JumpVelocity_RisesToHeight()
        {
            float v = MotorMath.JumpVelocity(0.45f, -9.81f);
            Assert.AreEqual(0.45f, v * v / (2f * 9.81f), 1e-4f);
        }

        [Test]
        public void Prone_IsSlowAndNoSprint()
        {
            Assert.AreEqual(_s.ProneSpeed, MotorMath.TargetSpeed(1f, true, Stance.Prone, 1f, _s), 1e-4f);
            Assert.Less(_s.ProneSpeed, _s.CrouchSpeed);
        }

        [Test]
        public void Stance_KeysCycle()
        {
            Assert.AreEqual(Stance.Prone, MotorMath.NextStance(Stance.Stand, false, true, false));
            Assert.AreEqual(Stance.Crouch, MotorMath.NextStance(Stance.Prone, false, true, false), "Z z leżenia: kucanie");
            Assert.AreEqual(Stance.Crouch, MotorMath.NextStance(Stance.Prone, true, false, false), "C z leżenia: kucanie");
            Assert.AreEqual(Stance.Stand, MotorMath.NextStance(Stance.Crouch, true, false, false));
            Assert.AreEqual(Stance.Crouch, MotorMath.NextStance(Stance.Prone, false, false, true), "spacja z leżenia: kucanie");
            Assert.Less(MotorMath.Height(Stance.Prone, _s), MotorMath.Height(Stance.Crouch, _s));
        }

        // --- Obrys ---

        [Test]
        public void GearBulk_BackAndFrontAdd_SideAndTopMax()
        {
            var sum = GearBulk.Combine(Carrier, Alice);
            Assert.AreEqual(0.42f, sum.Back, 1e-4f);
            Assert.AreEqual(0.12f, sum.Front, 1e-4f);
            Assert.AreEqual(0.10f, sum.Side, 1e-4f);
            Assert.AreEqual(0.35f, sum.Top, 1e-4f);
        }

        [Test]
        public void Envelope_ProneHeightGrowsWithPack()
        {
            var bare = EnvelopeMath.Box(Stance.Prone, default, _e);
            Assert.AreEqual(_e.ProneHeadroom, bare.Max.y, 1e-4f, "bez sprzętu liczy się uniesiona głowa");
            var withPack = EnvelopeMath.Box(Stance.Prone, GearBulk.Combine(Carrier, SmallPack), _e);
            Assert.AreEqual(0.12f + 0.28f + 0.06f + 0.22f, withPack.Max.y, 1e-4f);
            Assert.Greater(withPack.Front, 0.3f, "głowa przed środkiem kapsuły");
            Assert.Less(withPack.Min.z, -1f, "nogi za kapsułą");
        }

        [Test]
        public void Envelope_StandingPackSticksOutBack()
        {
            var box = EnvelopeMath.Box(Stance.Stand, GearBulk.Combine(Carrier, Alice), _e);
            Assert.AreEqual(-(0.14f + 0.42f), box.Min.z, 1e-4f);
            Assert.AreEqual(0.14f + 0.12f, box.Max.z, 1e-4f);
            Assert.AreEqual(1.85f, box.Max.y, 1e-4f, "stelaż ALICE ponad głową");
        }

        [Test]
        public void TestCourse_Culvert_OnlyWithoutPack()
        {
            float culvertWidth = 1.0f;
            Assert.IsTrue(EnvelopeMath.FitsOpening(EnvelopeMath.Box(Stance.Prone, Carrier, _e), culvertWidth, TestGymLayout.CulvertHeight));
            Assert.IsFalse(EnvelopeMath.FitsOpening(EnvelopeMath.Box(Stance.Prone, GearBulk.Combine(Carrier, SmallPack), _e), culvertWidth, TestGymLayout.CulvertHeight));
            Assert.IsFalse(EnvelopeMath.FitsOpening(EnvelopeMath.Box(Stance.Crouch, Carrier, _e), culvertWidth, TestGymLayout.CulvertHeight));
        }

        [Test]
        public void TestCourse_Hole_SmallPackYes_AliceNo()
        {
            float holeWidth = 0.9f;
            Assert.IsTrue(EnvelopeMath.FitsOpening(EnvelopeMath.Box(Stance.Prone, GearBulk.Combine(Carrier, SmallPack), _e), holeWidth, TestGymLayout.FenceHoleHeight));
            Assert.IsFalse(EnvelopeMath.FitsOpening(EnvelopeMath.Box(Stance.Prone, GearBulk.Combine(Carrier, Alice), _e), holeWidth, TestGymLayout.FenceHoleHeight));
        }

        [Test]
        public void RotatedBounds_LyingPackIsFlat()
        {
            var b = new Bounds(new Vector3(0f, 0.3f, -0.1f), new Vector3(0.35f, 0.6f, 0.25f));
            var r = PackDrag.RotatedBounds(b, Quaternion.Euler(-90f, 0f, 0f));
            Assert.AreEqual(0.25f, r.size.y, 1e-3f, "leżący plecak ma wysokość równą grubości");
            Assert.AreEqual(0.6f, r.size.z, 1e-3f);
        }

        // --- Przeszkody ---

        private static ObstacleProbe Obstacle(float height, float depth) =>
            new ObstacleProbe { Found = true, Height = height, Depth = depth, Distance = 0.5f, LandHeight = 0f };

        [Test]
        public void Classify_ByHeightAndDepth()
        {
            Assert.AreEqual(TraversalKind.None, ObstacleMath.Classify(default, 0f, false, _t));
            Assert.AreEqual(TraversalKind.None, ObstacleMath.Classify(Obstacle(0.2f, 0.2f), 0f, false, _t), "krawężnik: skok");
            Assert.AreEqual(TraversalKind.Vault, ObstacleMath.Classify(Obstacle(0.6f, 0.25f), 0f, false, _t));
            Assert.AreEqual(TraversalKind.MantleLow, ObstacleMath.Classify(Obstacle(1.0f, 1.2f), 0f, false, _t));
            Assert.AreEqual(TraversalKind.ClimbOver, ObstacleMath.Classify(Obstacle(2.0f, 0.1f), 0f, false, _t));
            Assert.AreEqual(TraversalKind.MantleHigh, ObstacleMath.Classify(Obstacle(1.9f, 2f), 0f, false, _t));
            Assert.AreEqual(TraversalKind.TooHigh, ObstacleMath.Classify(Obstacle(2.4f, 0.2f), 0f, false, _t));
            var wall = Obstacle(1.0f, 0.2f); wall.WallAbove = true;
            Assert.AreEqual(TraversalKind.TooHigh, ObstacleMath.Classify(wall, 0f, false, _t));
        }

        [Test]
        public void Classify_HeavyOrLargePackOnlyBlocksHighObstacles()
        {
            Assert.AreEqual(TraversalKind.TooHeavy, ObstacleMath.Classify(Obstacle(2.0f, 0.1f), 0f, true, _t), "duży plecak przez płot");
            Assert.AreEqual(TraversalKind.TooHeavy, ObstacleMath.Classify(Obstacle(1.9f, 2f), 1.5f, false, _t), "za ciężko na mur");
            Assert.AreEqual(TraversalKind.Vault, ObstacleMath.Classify(Obstacle(0.9f, 0.1f), 1.5f, true, _t), "niską barierkę przeskoczy z każdym ładunkiem");
        }

        [Test]
        public void Duration_LongerWithLoad_HandsForHighOnly()
        {
            Assert.AreEqual(_t.VaultTime, ObstacleMath.Duration(TraversalKind.Vault, 0f, _t), 1e-4f);
            Assert.Greater(ObstacleMath.Duration(TraversalKind.ClimbOver, 1f, _t), _t.ClimbOverTime);
            Assert.IsTrue(ObstacleMath.NeedsBothHands(TraversalKind.ClimbOver));
            Assert.IsTrue(ObstacleMath.NeedsBothHands(TraversalKind.MantleHigh));
            Assert.IsFalse(ObstacleMath.NeedsBothHands(TraversalKind.Vault));
        }

        [Test]
        public void Landing_WoundsLikeRope_ThresholdDropsWithLoad()
        {
            float bare = ObstacleMath.HardLandingHeight(0f, _t);
            Assert.AreEqual(2.5f, bare, 1e-4f);
            Assert.Less(ObstacleMath.HardLandingHeight(1f, _t), bare);
            Assert.IsNull(ObstacleMath.LandingWound(2.0f, bare), "uskok 2 m bez ładunku nie boli");
            Assert.AreEqual("bruise", ObstacleMath.LandingWound(TestGymLayout.DropHeight, bare));
            Assert.AreEqual("sprain", ObstacleMath.LandingWound(5.5f, bare));
            Assert.AreEqual("fracture", ObstacleMath.LandingWound(8f, bare));
        }

        [Test]
        public void Path_RisesFirstThenGoesOver()
        {
            var start = Vector3.zero; var rise = new Vector3(0f, 1.05f, 0.3f); var end = new Vector3(0f, 0f, 1.2f);
            Assert.Less(Vector3.Distance(start, ObstacleMath.Path(start, rise, end, 0.5f, 0f)), 1e-4f);
            Assert.AreEqual(rise.y, ObstacleMath.Path(start, rise, end, 0.5f, 0.5f).y, 1e-4f);
            Assert.Less(Vector3.Distance(end, ObstacleMath.Path(start, rise, end, 0.5f, 1f)), 1e-4f);
            Assert.Greater(ObstacleMath.Path(start, rise, end, 0.5f, 0.6f).y, 0.9f, "nad krawędzią stopy zostają wysoko");
        }

        // --- Poza w leżeniu ---

        [Test]
        public void ProneArmature_LiesFaceDownWithHipsBehindCenter()
        {
            var hipsProne = new Vector3(0f, 0.16f, -0.45f);
            var (standPos, standRot) = BodyRigController.ProneArmature(Vector3.zero, Quaternion.identity, new Vector3(0f, 1f, 0f), 0f, hipsProne, 0f);
            Assert.Less(standPos.magnitude, 1e-4f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, standRot), 1e-3f);
            var (pos, rot) = BodyRigController.ProneArmature(Vector3.zero, Quaternion.identity, new Vector3(0f, 1f, 0f), 0f, hipsProne, 1f);
            var hips = pos + rot * new Vector3(0f, 1f, 0f);
            var head = pos + rot * new Vector3(0f, 1.75f, 0f);
            Assert.AreEqual(hipsProne.y, hips.y, 1e-4f);
            Assert.AreEqual(hipsProne.z, hips.z, 1e-4f);
            Assert.Greater(head.z, 0.2f, "głowa przed środkiem");
            Assert.AreEqual(hipsProne.y, head.y, 1e-3f, "leży płasko");
            Assert.Less((rot * Vector3.forward).y, -0.99f, "twarzą w dół");
        }

        // --- Przerzucanie plecaka i zahaczanie sprzętem (uwagi z testów 2026-12-07) ---

        [Test]
        public void ThrowPack_OnlyOverThinObstacleInReach()
        {
            var fence = new ObstacleProbe { Found = true, Height = 2.0f, Depth = 0.08f, Distance = 0.5f };
            Assert.IsTrue(ObstacleMath.CanThrowPackOver(fence, _t), "płot 2 m");
            var rail = fence; rail.Height = 1.0f;
            Assert.IsTrue(ObstacleMath.CanThrowPackOver(rail, _t), "barierka 1 m");
            var curb = fence; curb.Height = 0.6f;
            Assert.IsFalse(ObstacleMath.CanThrowPackOver(curb, _t), "murek: B zdejmuje plecak jak zwykle");
            var wall = fence; wall.Depth = 2f; wall.Height = 1.9f;
            Assert.IsFalse(ObstacleMath.CanThrowPackOver(wall, _t), "gruby mur");
            var tooHigh = fence; tooHigh.WallAbove = true;
            Assert.IsFalse(ObstacleMath.CanThrowPackOver(tooHigh, _t), "ściana ponad zasięgiem");
            Assert.IsFalse(ObstacleMath.CanThrowPackOver(default, _t), "nic przed sobą");
        }

        [Test]
        public void GearCatches_OffByDefault()
        {
            Assert.IsFalse(new EnvelopeSettings().GearCatches, "zahaczanie sprzętem wyłączone do czasu projektowania map");
        }
    }
}
