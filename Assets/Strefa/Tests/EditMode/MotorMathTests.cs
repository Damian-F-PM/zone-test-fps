using NUnit.Framework;
using Strefa.Player;

namespace Strefa.Tests
{
    public class MotorMathTests
    {
        private readonly MotorSettings _s = new MotorSettings();

        [Test] public void NoInput_Zero() => Assert.AreEqual(0f, MotorMath.TargetSpeed(0f, true, false, 0f, _s));
        [Test] public void Walk() => Assert.AreEqual(_s.WalkSpeed, MotorMath.TargetSpeed(1f, false, false, 1f, _s), 0.001f);
        [Test] public void Sprint_OnlyForward() => Assert.AreEqual(_s.WalkSpeed, MotorMath.TargetSpeed(1f, true, false, -1f, _s), 0.001f);
        [Test] public void Sprint_Forward() => Assert.AreEqual(_s.SprintSpeed, MotorMath.TargetSpeed(1f, true, false, 1f, _s), 0.001f);
        [Test] public void Crouch_OverridesSprint() => Assert.AreEqual(_s.CrouchSpeed, MotorMath.TargetSpeed(1f, true, true, 1f, _s), 0.001f);
    }
}
