using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Building;

namespace Strefa.Tests
{
    public class TestGymLayoutTests
    {
        [Test]
        public void CorridorWidths_Span08To3m()
        {
            Assert.AreEqual(0.8f, TestGymLayout.CorridorWidths.Min(), 0.0001f);
            Assert.AreEqual(3.0f, TestGymLayout.CorridorWidths.Max(), 0.0001f);
        }

        [Test]
        public void RangeTargets_Every10m()
        {
            CollectionAssert.AreEqual(new[] { 10f, 20f, 30f, 40f, 50f }, TestGymLayout.RangeTargetDistances);
        }

        [Test]
        public void CornerAngles_IncludeAcuteRightObtuse()
        {
            Assert.IsTrue(TestGymLayout.CornerAngles.Any(a => a < 90f));
            Assert.IsTrue(TestGymLayout.CornerAngles.Any(a => System.Math.Abs(a - 90f) < 0.01f));
            Assert.IsTrue(TestGymLayout.CornerAngles.Any(a => a > 90f));
        }
    }
}
