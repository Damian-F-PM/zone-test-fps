using NUnit.Framework;
using Strefa.Inventory;

namespace Strefa.Tests
{
    public class GazePickTests
    {
        private const float Select = 8f, Release = 14f, None = float.MaxValue;

        [Test]
        public void NothingWithinSelect_NoCurrent_ReturnsNone()
        {
            Assert.AreEqual(-1, GazePick.Choose(new[] { 10f, 20f, None }, -1, Select, Release));
        }

        [Test]
        public void ClosestWithinSelect_Wins()
        {
            Assert.AreEqual(1, GazePick.Choose(new[] { 7f, 3f, 5f }, -1, Select, Release));
        }

        [Test]
        public void CurrentDriftsOutsideSelect_StaysUntilRelease()
        {
            Assert.AreEqual(0, GazePick.Choose(new[] { 12f, 20f }, 0, Select, Release));
            Assert.AreEqual(-1, GazePick.Choose(new[] { 15f, 20f }, 0, Select, Release));
        }

        [Test]
        public void OtherPointAimedAt_TakesOverFromSticky()
        {
            Assert.AreEqual(1, GazePick.Choose(new[] { 12f, 4f }, 0, Select, Release));
        }
    }
}
