using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Klucze korekcyjne rąk długich okryć (generator: korekty, interpolacja Sheparda po kierunku ramienia).</summary>
    public class ArmCorrectivesTests
    {
        // Punkty jak w opisie szynela: poza A i ręka w dół bez klucza, bok/przód/góra z kluczem.
        private static List<CorrectivePoint> Points() => new List<CorrectivePoint>
        {
            new CorrectivePoint { Shape = "", Direction = new Vector3(0.6428f, 0f, -0.766f) },
            new CorrectivePoint { Shape = "", Direction = new Vector3(0f, 0f, -1f) },
            new CorrectivePoint { Shape = "korekta_reka_L_bok", Direction = new Vector3(1f, 0f, 0f) },
            new CorrectivePoint { Shape = "korekta_reka_L_przod", Direction = new Vector3(0f, 1f, 0f) },
            new CorrectivePoint { Shape = "korekta_reka_L_gora", Direction = new Vector3(0.5f, 0f, 0.866f) },
        };

        [Test]
        public void ExactPointGetsOne_OthersZero()
        {
            var w = new float[5];
            ArmCorrectives.Weights(new Vector3(0.5f, 0f, 0.866f), Points(), 2f, w);
            Assert.AreEqual(1f, w[4], 1e-5f);
            Assert.AreEqual(0f, w[0] + w[1] + w[2] + w[3], 1e-5f);
        }

        [Test]
        public void WeightsSumToOne_NearestDominates()
        {
            var w = new float[5];
            ArmCorrectives.Weights(new Vector3(0.95f, 0.1f, 0.1f), Points(), 2f, w);
            float sum = 0f; foreach (var x in w) sum += x;
            Assert.AreEqual(1f, sum, 1e-5f);
            Assert.Greater(w[2], 0.5f, "ręka prawie w bok: klucz bok");
            // Ręka w dół: klucze prawie wyłączone (masa na punktach bez klucza).
            ArmCorrectives.Weights(new Vector3(0.05f, 0f, -1f), Points(), 2f, w);
            Assert.Less(w[2] + w[3] + w[4], 0.1f);
        }

        [Test]
        public void ToLimb_LeftOutwardIsMinusX_UpIsY_ForwardIsZ()
        {
            Assert.AreEqual(new Vector3(1f, 0f, 0f), ArmCorrectives.ToLimb(new Vector3(-1f, 0f, 0f), left: true));
            Assert.AreEqual(new Vector3(1f, 0f, 0f), ArmCorrectives.ToLimb(new Vector3(1f, 0f, 0f), left: false));
            Assert.AreEqual(new Vector3(0f, 1f, 0f), ArmCorrectives.ToLimb(new Vector3(0f, 0f, 1f), left: true), "przód postaci +Z");
            Assert.AreEqual(new Vector3(0f, 0f, 1f), ArmCorrectives.ToLimb(new Vector3(0f, 1f, 0f), left: false), "góra +Y");
            Assert.IsTrue(ArmCorrectives.IsCorrective("korekta_reka_P_gora"));
            Assert.IsFalse(ArmCorrectives.IsCorrective("rozwarcie"));
        }
    }
}
