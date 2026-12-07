using NUnit.Framework;
using Strefa.Debugging;

namespace Strefa.Tests
{
    /// <summary>Stanowiska zbrojowni aktywowane strefą (podejście), nie celowaniem w punkt.</summary>
    public class StationZoneTests
    {
        [Test]
        public void Pick_NearestInZone_WithoutAiming()
        {
            // Stoi przy stanowisku, patrzy w bok (facing 0): i tak je wybiera.
            Assert.AreEqual(0, StationZone.Pick(new[] { 0.5f, 3f }, new[] { 0f, 1f }, 1.3f));
        }

        [Test]
        public void Pick_NothingOutsideZone()
        {
            Assert.AreEqual(-1, StationZone.Pick(new[] { 1.5f, 3f }, new[] { 1f, 1f }, 1.3f));
        }

        [Test]
        public void Pick_TwoInZone_PrefersTheOneFaced()
        {
            // Szafa i lustro obok siebie: obie w strefie, wygrywa ta, w którą gracz jest zwrócony.
            Assert.AreEqual(1, StationZone.Pick(new[] { 0.6f, 0.8f }, new[] { 0.1f, 0.95f }, 1.3f));
        }

        [Test]
        public void Pick_IgnoresStationBehind()
        {
            Assert.AreEqual(-1, StationZone.Pick(new[] { 0.4f }, new[] { -0.9f }, 1.3f));
        }
    }
}
