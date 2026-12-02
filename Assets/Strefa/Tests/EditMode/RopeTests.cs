using NUnit.Framework;
using Strefa.World;

namespace Strefa.Tests
{
    public class RopeTests
    {
        private static RopeModel Descent(float length = 10f, float position = 0f) =>
            new RopeModel(new RopeSettings(), length, position, RopeMode.Descending);

        private static void Run(RopeModel m, float seconds, float control, float load = 0f, bool gloves = false)
        {
            for (float t = 0f; t < seconds; t += 0.02f) m.StepDescent(0.02f, control, load, gloves);
        }

        [Test]
        public void Anchor_RollDecidesFailure_TugRevealsIt()
        {
            var solid = new AnchorModel(AnchorSpec.Of(AnchorGrade.Solid), 0f);
            Assert.IsFalse(solid.WillFail, "Pewny punkt nigdy nie puszcza");
            var weak = new AnchorModel(AnchorSpec.Of(AnchorGrade.Weak), 0.5f);
            Assert.IsTrue(weak.WillFail);
            Assert.IsFalse(weak.Tested);
            StringAssert.Contains("Rusza się", weak.Tug());
            Assert.IsTrue(weak.Tested);
            var uncertain = new AnchorModel(AnchorSpec.Of(AnchorGrade.Uncertain), 0.9f);
            StringAssert.Contains("Trzyma", uncertain.Tug());
        }

        [Test]
        public void Descent_BrakeIsSlowerThanLettingGo()
        {
            var brake = Descent(); Run(brake, 2f, -1f);
            var fast = Descent(); Run(fast, 2f, 1f);
            Assert.Less(brake.Position, 0.6f);
            Assert.Greater(fast.Position, 4f);
        }

        [Test]
        public void Descent_StopsAtRopeEnd()
        {
            var m = Descent(3f); Run(m, 5f, 1f, 0f, true);
            Assert.IsTrue(m.AtBottom);
            Assert.AreEqual(0f, m.Speed, 1e-4f);
        }

        [Test]
        public void Descent_FastBareHandsBurn_GlovesProtect()
        {
            var bare = Descent(30f); Run(bare, 5f, 1f);
            var gloved = Descent(30f); Run(gloved, 5f, 1f, 0f, true);
            Assert.Greater(bare.BurnSeconds, 0f, "Gołe dłonie parzą się przy szybkim zjeździe");
            Assert.AreEqual(0f, gloved.BurnSeconds, 1e-4f);
            Assert.Less(gloved.Heat, bare.Heat);
        }

        [Test]
        public void Descent_SlowHangingDrainsGrip_HeavierFaster()
        {
            var light = Descent(); Run(light, 5f, -1f);
            var heavy = Descent(); Run(heavy, 5f, -1f, 1f);
            Assert.Less(light.Grip, 1f);
            Assert.Less(heavy.Grip, light.Grip);
        }

        [Test]
        public void Descent_NoGrip_CannotBrake()
        {
            var m = new RopeModel(new RopeSettings(), 30f, 0f, RopeMode.Descending, grip: 0f);
            Run(m, 2f, -1f, 0f, true);
            Assert.Greater(m.Speed, 2f);
        }

        [Test]
        public void Descent_HeavyLoadLettingGo_Slips()
        {
            var m = Descent(40f);
            bool fell = false;
            for (float t = 0f; t < 6f && !fell; t += 0.02f) fell = m.StepDescent(0.02f, 1f, 1.2f, true).Fell;
            Assert.IsTrue(fell, "Pełny plecak i puszczona lina: ześlizg");
            var light = Descent(40f);
            fell = false;
            for (float t = 0f; t < 6f && !fell; t += 0.02f) fell = light.StepDescent(0.02f, 1f, 0f, true).Fell;
            Assert.IsFalse(fell);
        }

        [Test]
        public void PushOff_SpeedsUpBriefly_WithCooldown()
        {
            var m = Descent(20f);
            Run(m, 1f, -1f);
            Assert.IsTrue(m.PushOff());
            Assert.IsFalse(m.PushOff(), "Drugie odbicie dopiero po wylądowaniu na ścianie");
            m.StepDescent(0.3f, -1f, 0f, true);
            Assert.Greater(m.PushOffset, 0f);
            Run(m, 1f, -1f);
            Assert.AreEqual(0f, m.PushOffset, 1e-4f);
            Assert.IsTrue(m.PushOff());
        }

        [Test]
        public void Climb_AlternatingInRhythm_GoesUp()
        {
            var m = new RopeModel(new RopeSettings(), 10f, 5f, RopeMode.Climbing);
            bool left = true;
            for (int i = 0; i < 5; i++)
            {
                m.StepClimb(0.5f, 0f);
                Assert.IsNull(m.Pull(left, 0f).Message);
                left = !left;
            }
            Assert.AreEqual(5f - 5 * m.Settings.PullStep, m.Position, 1e-4f);
        }

        [Test]
        public void Climb_WrongHandOrTooFast_SlipsBack()
        {
            var m = new RopeModel(new RopeSettings(), 10f, 5f, RopeMode.Climbing);
            m.Pull(true, 0f);
            float after = m.Position;
            m.StepClimb(0.5f, 0f);
            StringAssert.Contains("Zła ręka", m.Pull(true, 0f).Message);
            Assert.Greater(m.Position, after);
            float p = m.Position;
            StringAssert.Contains("Za szybko", m.Pull(false, 0f).Message);
            Assert.Greater(m.Position, p);
        }

        [Test]
        public void Climb_OutOfGrip_SwitchesToDescent()
        {
            var m = new RopeModel(new RopeSettings(), 10f, 5f, RopeMode.Climbing, grip: 0.05f);
            for (float t = 0f; t < 5f && m.Mode == RopeMode.Climbing; t += 0.1f) m.StepClimb(0.1f, 1f);
            Assert.AreEqual(RopeMode.Descending, m.Mode);
        }

        [Test]
        public void Climb_ReachesTop()
        {
            var m = new RopeModel(new RopeSettings(), 10f, 0.5f, RopeMode.Climbing);
            m.Pull(true, 0f);
            m.StepClimb(0.5f, 0f);
            m.Pull(false, 0f);
            Assert.IsTrue(m.AtTop);
        }

        [Test]
        public void Climb_15m_InSlowRhythm_ReachesTopWithStrengthLeft()
        {
            // Minigra wspinania: wolny rytm (2 s na podciągnięcie) na 15 m nadal kończy się na górze.
            var m = new RopeModel(new RopeSettings(), 15f, 15f, RopeMode.Climbing);
            bool left = true;
            for (int i = 0; i < 100 && !m.AtTop; i++)
            {
                m.StepClimb(2f, 0.5f);
                Assert.IsNull(m.Pull(left, 0.5f).Message);
                left = !left;
            }
            Assert.IsTrue(m.AtTop);
            Assert.Greater(m.Grip, 0f);
        }
    }
}
