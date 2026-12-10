using NUnit.Framework;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Lewa dłoń na łożu: obrót wokół osi łoża (wnętrzem w prawo) i ukos (palce do przodu, dłoń wzdłuż broni).</summary>
    public class SupportGripCantTests
    {
        [Test]
        public void Cant_TiltsPalmTowardRight_KeepsAxis()
        {
            // Łoże wzdłuż +Z broni, oś chwytu (od wskazującego do małego) do tyłu, wnętrze dłoni od dołu w górę do osi.
            Quaternion grip = Quaternion.LookRotation(Vector3.up, Vector3.back);
            Quaternion canted = FirstPersonBodySolver.CantedSupportGrip(grip, Vector3.right, 20f);

            Vector3 axis = canted * Vector3.up, palm = canted * Vector3.forward;
            Assert.Greater(Vector3.Dot(axis, Vector3.back), 0.999f, "oś chwytu (łoża) bez zmian");
            Assert.AreEqual(20f, Vector3.Angle(palm, Vector3.up), 0.01f, "odchylenie od pionu o zadany kąt");
            Assert.Greater(palm.x, 0.3f, "wnętrze dłoni zwrócone w prawo (dłoń od lewego dołu łoża)");
        }

        [Test]
        public void Diagonal_TurnsFingersForward_KeepsPalmNormal()
        {
            // Dłoń pod łożem: oś knykci do tyłu, wnętrze dłoni w górę, palce w prawo.
            Quaternion grip = Quaternion.LookRotation(Vector3.up, Vector3.back);
            Quaternion diag = FirstPersonBodySolver.DiagonalSupportGrip(grip, Vector3.forward, 35f);

            Vector3 axis = diag * Vector3.up, palm = diag * Vector3.forward;
            Vector3 fingers = Vector3.Cross(axis, palm);
            Assert.Greater(Vector3.Dot(palm, Vector3.up), 0.999f, "kierunek wnętrza dłoni bez zmian");
            Assert.AreEqual(35f, Vector3.Angle(axis, Vector3.back), 0.01f, "oś knykci ukośnie do łoża o zadany kąt");
            Assert.Greater(Vector3.Dot(fingers, Vector3.forward), 0.5f, "palce idą do przodu (dłoń wzdłuż broni)");
        }

        [Test]
        public void SupportHandGrip_KeepsMidHandOnAxis_ForegripUnchanged()
        {
            var weapon = new GameObject("Bron").transform;
            try
            {
                Quaternion grip = Quaternion.LookRotation(Vector3.up, Vector3.back);
                Vector3 g = new Vector3(0.1f, 0.2f, 0.3f);
                var (p, r) = FirstPersonBodySolver.SupportHandGrip(g, grip, weapon, false);
                Vector3 mid = p + r * Vector3.up * 0.05f;
                Assert.Less(Vector3.Distance(mid, g + Vector3.back * 0.05f), 1e-4f, "środek dłoni zostaje na osi łoża");
                var (pf, rf) = FirstPersonBodySolver.SupportHandGrip(g, grip, weapon, true);
                Assert.AreEqual(g, pf);
                Assert.AreEqual(grip, rf);
            }
            finally { Object.DestroyImmediate(weapon.gameObject); }
        }

        [Test]
        public void Cant_SameForMirroredAxis()
        {
            Quaternion grip = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            Vector3 palm = FirstPersonBodySolver.CantedSupportGrip(grip, Vector3.right, 20f) * Vector3.forward;
            Assert.Greater(palm.x, 0.3f);
        }
    }
}
