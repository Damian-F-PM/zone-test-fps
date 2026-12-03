using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Wskazania urządzeń naręcznych (czysty C#): kąty wskazówek zegarka i igły kompasu. Kąty w stopniach, zgodnie z ruchem wskazówek, 0 = godzina 12.</summary>
    public static class WristInstruments
    {
        /// <summary>Północ świata: +Z.</summary>
        public static readonly Vector3 North = Vector3.forward;

        /// <summary>Wskazówka godzinowa i minutowa dla godziny doby (np. 13,5 = 13:30).</summary>
        public static (float hour, float minute) WatchHands(float hours)
        {
            float h = Mathf.Repeat(hours, 12f);
            float minutes = Mathf.Repeat(hours * 60f, 60f);
            return (h * 30f, minutes * 6f);
        }

        /// <summary>Kurs (azymut) kierunku w poziomie: 0 = północ, 90 = wschód (+X).</summary>
        public static float Heading(Vector3 direction)
        {
            var flat = new Vector2(direction.x, direction.z);
            if (flat.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Repeat(Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg, 360f);
        }

        /// <summary>
        /// Igła kompasu na tarczy: kąt od godziny 12 tarczy do północy. Tarcza poziomo (normalna w górę): kierunek odczytu to godzina 12
        /// rzutowana na poziom; tarcza pionowo przed oczami: kierunek patrzenia przez tarczę (przeciwny do normalnej).
        /// </summary>
        public static float NeedleAngle(Vector3 dialTwelve, Vector3 dialNormal)
        {
            var reference = Mathf.Abs(dialNormal.normalized.y) >= 0.5f ? dialTwelve : -dialNormal;
            return Mathf.Repeat(-Heading(reference), 360f);
        }
    }
}
