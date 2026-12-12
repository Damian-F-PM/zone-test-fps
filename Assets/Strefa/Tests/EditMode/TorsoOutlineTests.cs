using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Tests
{
    public class TorsoOutlineTests
    {
        /// <summary>Tułów jako prostopadłościan: x ±0,18, y −0,4..0,2, z −0,12..0,14 (z kamizelką), punkty co 1 cm na powierzchni.</summary>
        private static TorsoOutline Box()
        {
            var o = new TorsoOutline(0.04f);
            for (float x = -0.18f; x <= 0.18f; x += 0.01f)
                for (float y = -0.4f; y <= 0.2f; y += 0.01f) { o.Add(new Vector3(x, y, 0.14f)); o.Add(new Vector3(x, y, -0.12f)); }
            return o;
        }

        [Test]
        public void PointsInFront_NeedNoPush()
        {
            var o = Box();
            Assert.AreEqual(0f, o.Penetration(new List<Vector3> { new Vector3(0f, 0f, 0.25f), new Vector3(0.1f, -0.2f, 0.2f) }, 0.02f));
            Assert.AreEqual(0f, o.Penetration(new List<Vector3> { new Vector3(0.5f, 0f, 0f) }, 0.02f), "obok tułowia");
        }

        [Test]
        public void PointInside_PushedToFrontPlusClearance()
        {
            var o = Box();
            float push = o.Penetration(new List<Vector3> { new Vector3(0.05f, -0.1f, 0.05f), new Vector3(0f, 0f, 0.3f) }, 0.02f);
            Assert.AreEqual(0.14f + 0.02f - 0.05f, push, 1e-4f);
            Assert.AreEqual(0.14f, o.FrontAt(0.05f, -0.1f).Value, 1e-4f);
            Assert.IsNull(o.FrontAt(1f, 0f));
        }

        [Test]
        public void PointsBehindBack_Ignored()
        {
            var o = Box();
            Assert.AreEqual(0f, o.Penetration(new List<Vector3> { new Vector3(0f, 0f, -0.3f) }, 0.02f));
        }

        [Test]
        public void ContainsAndSideEdge()
        {
            var o = Box();
            Assert.IsTrue(o.Contains(new Vector3(0f, 0f, 0f)));
            Assert.IsFalse(o.Contains(new Vector3(0f, 0f, 0.3f)));
            Assert.IsFalse(o.Contains(new Vector3(0.4f, 0f, 0f)));
            Assert.AreEqual(0.2f, o.EdgeX(0f, 1f), 0.041f, "prawa krawędź ok. 0,18–0,2");
            Assert.AreEqual(-0.2f, o.EdgeX(0f, -1f), 0.041f);
            Assert.IsNaN(o.EdgeX(1.5f, 1f));
        }
    }
}
