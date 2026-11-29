using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Czysta matematyka celowania przez przyrządy i strzału (testowalna bez sceny).</summary>
    public static class AdsMath
    {
        /// <summary>
        /// Poza uchwytu broni, przy której punkt oka przyrządów (sightLocal, względem uchwytu) leży dokładnie w oku kamery,
        /// a linia celownicza (+Z punktu oka) pokrywa się z kierunkiem patrzenia.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) HolderPoseForSight(Vector3 eye, Quaternion view, Vector3 sightLocal, Quaternion sightLocalRotation)
        {
            Quaternion rotation = view * Quaternion.Inverse(sightLocalRotation);
            return (eye - rotation * sightLocal, rotation);
        }

        public static float Fov(float hipFov, float adsFov, float weight) => Mathf.Lerp(hipFov, adsFov, Mathf.Clamp01(weight));

        /// <summary>Mnożnik czułości myszy, żeby obraz przesuwał się tak samo przy węższym polu widzenia.</summary>
        public static float SensitivityScale(float hipFov, float currentFov) =>
            Mathf.Tan(currentFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(hipFov * 0.5f * Mathf.Deg2Rad);

        /// <summary>
        /// Kierunek pocisku z wylotu lufy: lufa jest „przystrzelana”, czyli tor przecina linię celowniczą
        /// w odległości zeroDistance przed punktem oka przyrządów.
        /// </summary>
        public static Vector3 ZeroedShotDirection(Vector3 muzzle, Vector3 sightEye, Vector3 sightForward, float zeroDistance) =>
            (sightEye + sightForward.normalized * zeroDistance - muzzle).normalized;

        /// <summary>Czy wolno wejść w celowanie: broń przed siebie, nic jej nie wypycha, kolba w dołku, lewa dłoń na łożu, bez biegu.</summary>
        public static bool CanAim(ReadyStance effective, bool forced, float retract, float shoulderTarget, float leftHandWeight, bool sprinting) =>
            effective == ReadyStance.Forward && !forced && retract < 0.01f && shoulderTarget > 0.99f && leftHandWeight > 0.9f && !sprinting;
    }
}
