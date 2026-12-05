using NUnit.Framework;
using Strefa.Rendering;
using UnityEngine;

namespace Strefa.Tests
{
    public class RetroTests
    {
        private RetroSettings _s;

        [SetUp] public void SetUp() => _s = ScriptableObject.CreateInstance<RetroSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(_s);

        private RetroState Eval(float pain = 0f, float loss = 0f, float pills = 0f) => RetroModel.Evaluate(_s, pain, loss, pills, 0.45f);

        [Test]
        public void Healthy_BaseResolution_NoJitter_FullPalette()
        {
            var st = Eval();
            Assert.AreEqual(_s.BaseHeight, st.Height, 1e-4f);
            Assert.AreEqual(1f, st.Block, 1e-4f);
            Assert.AreEqual(0f, st.Jitter, 1e-6f);
            Assert.AreEqual(0f, st.Smooth, 1e-6f);
            Assert.AreEqual(_s.Dither, st.Dither, 1e-6f);
            Assert.AreEqual(new Vector2(640f, 360f), st.Resolution(16f / 9f));
        }

        [Test]
        public void BloodLoss_GrowsPixels_ToBlocksAtDeath()
        {
            Assert.AreEqual(1f, Eval(loss: _s.BloodLossFrom).Block, 1e-4f, "Mała utrata krwi nic nie zmienia");
            float mid = Eval(loss: 0.3f).Block;
            Assert.Greater(mid, 1f);
            Assert.Less(mid, _s.BlockAtDeath);
            var death = Eval(loss: 0.45f);
            Assert.AreEqual(_s.BlockAtDeath, death.Block, 1e-3f);
            Assert.AreEqual(_s.BaseHeight / _s.BlockAtDeath, death.Height, 1e-3f);
        }

        [Test]
        public void Pain_MakesRowsJitter_FromThreshold()
        {
            Assert.AreEqual(0f, Eval(pain: _s.PainFrom).Jitter, 1e-6f);
            Assert.Greater(Eval(pain: 0.5f).Jitter, 0f);
            Assert.AreEqual(_s.JitterAtFullPain, Eval(pain: 1f).Jitter, 1e-5f);
        }

        [Test]
        public void Painkillers_SmoothAndSharpen_ButDoNotStopBlood()
        {
            var plain = Eval(loss: 0.3f);
            var pills = Eval(loss: 0.3f, pills: 1f);
            Assert.AreEqual(_s.PainkillerSmooth, pills.Smooth, 1e-5f);
            Assert.Less(pills.Dither, plain.Dither, "Leki: mniej ditheringu");
            Assert.Greater(pills.Height, plain.Height, "Leki: obraz podejrzanie ostry");
            Assert.AreEqual(plain.Block, pills.Block, 1e-5f, "Utrata krwi zostaje");
        }
    }
}
