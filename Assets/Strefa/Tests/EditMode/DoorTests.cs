using NUnit.Framework;
using Strefa.World;

namespace Strefa.Tests
{
    public class DoorTests
    {
        private static DoorSpec Spec() => new DoorSpec
        {
            PickSeconds = 8f, PickTremorHalving = 0.4f, PickNoise = 3f,
            PrySeconds = 4f, PryNoise = 15f,
            KickStrength = 1f, FrameDamagePerKick = 0.34f, KickLuckChance = 0.15f, KickNoise = 35f,
        };

        private static DoorStep Run(System.Func<DoorStep> step, float seconds, float dt = 0.05f)
        {
            var last = DoorStep.None;
            for (float t = 0f; t < seconds && !last.Opened; t += dt) last = step();
            return last;
        }

        [Test]
        public void Locked_CannotOpen_Unlocked_Toggles()
        {
            var locked = new DoorModel(Spec());
            Assert.IsFalse(locked.ToggleOpen());
            Assert.IsFalse(locked.IsOpen);

            var open = new DoorModel(new DoorSpec { StartsLocked = false });
            Assert.IsTrue(open.ToggleOpen());
            Assert.IsTrue(open.IsOpen);
            Assert.IsTrue(open.ToggleOpen());
            Assert.IsFalse(open.IsOpen);
        }

        [Test]
        public void Pick_QuietUnlocksAfterPickSeconds_WithoutMarks()
        {
            var door = new DoorModel(Spec());
            var notYet = Run(() => door.Pick(0.05f, 1f, 0f), 7.5f);
            Assert.IsFalse(notYet.Opened);
            var step = Run(() => door.Pick(0.05f, 1f, 0f), 1f);
            Assert.IsTrue(step.Opened);
            Assert.AreEqual(DoorLock.Unlocked, door.Lock);
            Assert.AreEqual(3f, step.Noise);
            Assert.IsFalse(door.Marked, "Wytrych nie zostawia śladów");
            Assert.IsTrue(door.ToggleOpen());
        }

        [Test]
        public void Pick_TremorAndPoorToolSlowItDown()
        {
            var door = new DoorModel(Spec());
            float steady = door.PickRate(1f, 0f);
            Assert.AreEqual(steady / 2f, door.PickRate(1f, 0.4f), 1e-5f, "Drżenie = PickTremorHalving: dwa razy wolniej");
            Assert.AreEqual(steady / 2f, door.PickRate(0.5f, 0f), 1e-5f, "Prowizoryczny wytrych");
        }

        [Test]
        public void Pick_InterruptResetsProgress_PryKeepsIt()
        {
            var door = new DoorModel(Spec());
            Run(() => door.Pick(0.05f, 1f, 0f), 4f);
            Assert.Greater(door.PickProgress, 0.4f);
            door.InterruptPick();
            Assert.AreEqual(0f, door.PickProgress);

            Run(() => door.Pry(0.05f, 1f), 2f);
            float pry = door.PryProgress;
            Assert.Greater(pry, 0.4f);
            door.InterruptPick();
            Assert.AreEqual(pry, door.PryProgress, "Wygięta framuga zostaje");
        }

        [Test]
        public void Pry_FasterLoudBreaksLockAndLeavesMark()
        {
            var door = new DoorModel(Spec());
            var first = door.Pry(0.05f, 1f);
            Assert.AreEqual(15f, first.Noise, "Hałas przez całą czynność");
            var step = Run(() => door.Pry(0.05f, 1f), 4.1f);
            Assert.IsTrue(step.Opened);
            Assert.AreEqual(DoorLock.Broken, door.Lock);
            Assert.IsTrue(door.Marked);
            Assert.Greater(step.Noise, Spec().PickNoise);
        }

        [Test]
        public void Pry_ImpossibleOnSteelDoor()
        {
            var spec = Spec();
            spec.CanPry = false;
            var door = new DoorModel(spec);
            var step = door.Pry(1f, 1f);
            Assert.IsFalse(step.Opened);
            Assert.AreEqual(DoorLock.Locked, door.Lock);
        }

        [Test]
        public void Kick_OrdinaryDoorGivesAfterThreeKicks_EachVeryLoud()
        {
            var door = new DoorModel(Spec());
            var a = door.Kick(1f, 1f);
            var b = door.Kick(1f, 1f);
            Assert.IsFalse(a.Opened || b.Opened);
            Assert.AreEqual(35f, a.Noise);
            var c = door.Kick(1f, 1f);
            Assert.IsTrue(c.Opened);
            Assert.AreEqual(DoorLock.Broken, door.Lock);
            Assert.IsTrue(door.IsOpen);
        }

        [Test]
        public void Kick_LuckyRollOpensAtOnce_SteelDoorNever()
        {
            var lucky = new DoorModel(Spec());
            Assert.IsTrue(lucky.Kick(1f, 0.01f).Opened);

            var spec = Spec();
            spec.KickStrength = 100f;
            var steel = new DoorModel(spec);
            for (int i = 0; i < 30; i++) Assert.IsFalse(steel.Kick(1f, 0.01f).Opened);
            Assert.AreEqual(DoorLock.Locked, steel.Lock);
        }

        [Test]
        public void Kick_WeakerKickDoesLessDamage()
        {
            var strong = new DoorModel(Spec());
            var weak = new DoorModel(Spec());
            strong.Kick(1f, 1f);
            weak.Kick(0.5f, 1f);
            Assert.AreEqual(strong.FrameDamage / 2f, weak.FrameDamage, 1e-5f, "Ranna noga (później) = słabszy kopniak");
        }

        [Test]
        public void Kick_UnlockedClosedDoorJustSwingsOpen()
        {
            var door = new DoorModel(new DoorSpec { StartsLocked = false });
            var step = door.Kick(1f, 1f);
            Assert.IsTrue(step.Opened);
            Assert.IsTrue(door.IsOpen);
            Assert.AreEqual(DoorLock.Unlocked, door.Lock);
        }
    }
}
