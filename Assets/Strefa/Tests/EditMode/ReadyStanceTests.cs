using NUnit.Framework;
using Strefa.Weapons;

namespace Strefa.Tests
{
    public class ReadyStanceTests
    {
        [Test] public void ScrollUp_FromLow_ToForward() => Assert.AreEqual(ReadyStance.Forward, ReadyStanceLogic.Apply(ReadyStance.LowReady, 1));
        [Test] public void ScrollUp_FromForward_ToHigh() => Assert.AreEqual(ReadyStance.HighReady, ReadyStanceLogic.Apply(ReadyStance.Forward, 1));
        [Test] public void ScrollUp_AtHigh_StaysHigh() => Assert.AreEqual(ReadyStance.HighReady, ReadyStanceLogic.Apply(ReadyStance.HighReady, 1));
        [Test] public void ScrollDown_FromHigh_ToForward() => Assert.AreEqual(ReadyStance.Forward, ReadyStanceLogic.Apply(ReadyStance.HighReady, -1));
        [Test] public void ScrollDown_AtLow_StaysLow() => Assert.AreEqual(ReadyStance.LowReady, ReadyStanceLogic.Apply(ReadyStance.LowReady, -1));
        [Test] public void NoScroll_NoChange() => Assert.AreEqual(ReadyStance.Forward, ReadyStanceLogic.Apply(ReadyStance.Forward, 0));

        [Test]
        public void Fire_OnlyFromForward()
        {
            Assert.IsTrue(ReadyStanceLogic.CanFire(ReadyStance.Forward));
            Assert.IsFalse(ReadyStanceLogic.CanFire(ReadyStance.LowReady));
            Assert.IsFalse(ReadyStanceLogic.CanFire(ReadyStance.HighReady));
        }
    
        [Test]
        public void Effective_AimBeatsImposedStanceAndSprint_ObstacleBeatsAim()
        {
            Assert.AreEqual(ReadyStance.Forward, ReadyStanceLogic.Effective(ReadyStance.LowReady, null, ReadyStance.LowReady, false, true), "PPM z narzuconego low ready");
            Assert.AreEqual(ReadyStance.Forward, ReadyStanceLogic.Effective(ReadyStance.HighReady, null, null, true, true), "PPM w sprincie taktycznym");
            Assert.AreEqual(ReadyStance.LowReady, ReadyStanceLogic.Effective(ReadyStance.Forward, ReadyStance.LowReady, null, false, true), "przeszkoda");
            Assert.AreEqual(ReadyStance.LowReady, ReadyStanceLogic.Effective(ReadyStance.Forward, null, ReadyStance.LowReady, false, false));
            Assert.AreEqual(ReadyStance.HighReady, ReadyStanceLogic.Effective(ReadyStance.Forward, null, null, true, false));
            Assert.AreEqual(ReadyStance.LowReady, ReadyStanceLogic.Effective(ReadyStance.LowReady, null, null, false, false));
        }
    }
}
