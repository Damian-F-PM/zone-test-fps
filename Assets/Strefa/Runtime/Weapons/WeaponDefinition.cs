using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Dane broni: długość i pozy. Nowa broń = nowy asset + prefab z WeaponRig, bez nowego kodu.</summary>
    [CreateAssetMenu(menuName = "Strefa/Weapon Definition", fileName = "WeaponDefinition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string DisplayName = "Karabinek (greybox)";
        [Tooltip("Odległość od stopki kolby do wylotu lufy bez dodatków (m).")]
        public float Length = 0.85f;

        [Header("Pozy (stopka kolby względem oka, w układzie celowania)")]
        public WeaponPose ForwardPose = new WeaponPose(new Vector3(0.08f, -0.17f, 0.00f), Vector3.zero);
        public WeaponPose LowReadyPose = new WeaponPose(new Vector3(0.08f, -0.20f, 0.02f), new Vector3(40f, -8f, 0f));
        public WeaponPose HighReadyPose = new WeaponPose(new Vector3(0.10f, -0.36f, 0.10f), new Vector3(-45f, -5f, 0f));

        [Header("Przejścia")]
        public float PositionSmoothTime = 0.06f;
        public float RotationSharpness = 20f;

        [Header("Sway i bujanie")]
        [Tooltip("Stopnie odchylenia broni na stopień obrotu myszy w klatce.")]
        public float SwayPerDegree = 0.6f;
        public float MaxSwayDegrees = 5f;
        public float SwaySmoothTime = 0.08f;
        public float BobLateral = 0.008f;
        public float BobVertical = 0.006f;

        public WeaponPose PoseFor(ReadyStance stance) => stance switch
        {
            ReadyStance.LowReady => LowReadyPose,
            ReadyStance.HighReady => HighReadyPose,
            _ => ForwardPose,
        };
    }
}
