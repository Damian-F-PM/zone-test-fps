using NUnit.Framework;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Kołysanie przypiętych rzeczy zamiast mnożnika hałasu: w spoczynku nic, ruszenie buja i brzęczy, potem wygasa; troki ledwo się ruszają.</summary>
    public class AttachSwayTests
    {
        private static int Run(AttachSway s, float seconds, Vector3 accel, float dt = 0.01f)
        {
            int clinks = 0;
            for (float t = 0f; t < seconds; t += dt) if (s.Step(dt, accel)) clinks++;
            return clinks;
        }

        [Test]
        public void AtRest_NoSwayNoClink()
        {
            var s = new AttachSway();
            Assert.AreEqual(0, Run(s, 3f, Vector3.zero));
            Assert.AreEqual(Vector2.zero, s.Angle);
        }

        [Test]
        public void StartingToMove_SwingsBackwards_ClinksThenSettles()
        {
            var s = new AttachSway();
            // Ruszenie w bok: krótkie przyspieszenie +x (punkt) – rzecz zostaje w tyle (−x).
            int clinks = Run(s, 0.15f, new Vector3(8f, 0f, 0f));
            Assert.Less(s.Angle.x, 0f, "bezwładność: wychylenie przeciwne do przyspieszenia");
            clinks += Run(s, 1.5f, Vector3.zero);
            Assert.Greater(clinks, 0, "przy zawróceniu z wychylenia słychać brzęk");
            Run(s, 8f, Vector3.zero);
            Assert.Less(s.Angle.magnitude, 0.5f, "kołysanie wygasa");
        }

        [Test]
        public void HardShake_ClampedToMaxAngle()
        {
            var s = new AttachSway();
            Run(s, 0.5f, new Vector3(200f, 0f, 200f));
            Assert.LessOrEqual(s.Angle.magnitude, s.MaxAngle + 1e-3f);
        }

        [Test]
        public void StrapAndBottleHolder_BarelyMove_NoClink()
        {
            var strap = AttachSway.For(PocketSpec.Strap("s", "Troki", BodyZone.Back, Vector3.zero, Vector3.back));
            var bottle = AttachSway.For(PocketSpec.BottleHolder("b", "Butelka", BodyZone.Back, Vector3.zero, Vector3.left));
            var carabiner = AttachSway.For(PocketSpec.Carabiner("c", "Karabińczyk", BodyZone.Back, Vector3.zero, Vector3.back));
            foreach (var s in new[] { strap, bottle, carabiner }) Run(s, 0.15f, new Vector3(8f, 0f, 0f));
            Assert.Less(strap.Angle.magnitude, carabiner.Angle.magnitude * 0.3f);
            Assert.AreEqual(0, Run(strap, 2f, Vector3.zero) + Run(bottle, 2f, Vector3.zero));
            Assert.IsTrue(carabiner.Clinks);
        }

        [Test]
        public void Rotation_TiltsBottomTowardsAngle()
        {
            var s = new AttachSway();
            Run(s, 0.15f, new Vector3(8f, 0f, 0f)); // wychylenie w −x
            var bottom = s.Rotation * Vector3.down;
            Assert.Less(bottom.x, 0f, "dół wahadła po stronie wychylenia");
        }
    }
}
