using NUnit.Framework;
using Strefa.Body;

namespace Strefa.Tests
{
    public class PostureMathTests
    {
        private static readonly PostureSettings S = new PostureSettings();

        [Test]
        public void ForwardLean_GrowsWhenLookingDown_OnlyWithWeaponRaised()
        {
            float level = PostureMath.ForwardLean(1f, 0f, S);
            float down = PostureMath.ForwardLean(1f, -30f, S);
            float steep = PostureMath.ForwardLean(1f, -80f, S);
            Assert.AreEqual(S.AggressiveLean, level, 1e-4f, "stałe pochylenie z bronią w górze");
            Assert.That(down, Is.GreaterThan(level));
            Assert.AreEqual(S.AggressiveLean + S.LookDownLean, steep, 1e-4f, "najwyżej pełne pochylenie z patrzenia w dół");
            Assert.AreEqual(level, PostureMath.ForwardLean(1f, 30f, S), 1e-4f, "patrzenie w górę nie odchyla do tyłu");
            Assert.AreEqual(0f, PostureMath.ForwardLean(0f, -60f, S), 1e-4f, "broń opuszczona: bez pochylenia");
        }

        [Test]
        public void EyeForward_OnlyWhenLookingSteeplyDown()
        {
            Assert.AreEqual(0f, PostureMath.EyeForward(0f, S), 1e-4f);
            Assert.AreEqual(0f, PostureMath.EyeForward(-S.LookDownStartPitch, S), 1e-4f);
            float mid = PostureMath.EyeForward(-(S.LookDownStartPitch + S.LookDownFullPitch) * 0.5f, S);
            Assert.That(mid, Is.GreaterThan(0f).And.LessThan(S.LookDownEyeForward));
            Assert.AreEqual(S.LookDownEyeForward, PostureMath.EyeForward(-85f, S), 1e-4f);
        }

        [Test]
        public void BladeShare_TorsoStraightensLookingDown_ButNotInAds()
        {
            var s = new PostureSettings();
            Assert.AreEqual(1f, PostureMath.BladeShare(0f, 0f, s), 1e-4f, "patrząc prosto skręt cały");
            Assert.AreEqual(1f, PostureMath.BladeShare(-s.StraightenStartPitch, 0f, s), 1e-4f);
            Assert.AreEqual(0f, PostureMath.BladeShare(-s.StraightenFullPitch, 0f, s), 1e-4f, "w dół tułów prosto");
            Assert.AreEqual(0f, PostureMath.BladeShare(-85f, 0f, s), 1e-4f);
            Assert.AreEqual(1f, PostureMath.BladeShare(-85f, 1f, s), 1e-4f, "w celowaniu skręt zostaje");
        }
    }
}
