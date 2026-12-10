using NUnit.Framework;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Lewa dłoń pod łożem lekko skręcona wokół osi łoża (nie prostopadle), wnętrzem w prawo.</summary>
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
        public void Cant_SameForMirroredAxis()
        {
            Quaternion grip = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            Vector3 palm = FirstPersonBodySolver.CantedSupportGrip(grip, Vector3.right, 20f) * Vector3.forward;
            Assert.Greater(palm.x, 0.3f);
        }
    }
}
