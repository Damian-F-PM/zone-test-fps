using System.Collections.Generic;
using Strefa.Devices;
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

        [Header("Podzespoły")]
        [Tooltip("Konfiguracje broni z podzespołów; pierwsza jest domyślna, F4 w grze przełącza. Pusto = broń bez podzespołów.")]
        public List<DevicePreset> Builds = new List<DevicePreset>();

        [Header("Masa (zmęczenie rąk; broń z podzespołów liczy ją z części)")]
        [Tooltip("Masa broni bez dodatków (kg).")]
        public float Mass = 3.4f;
        [Tooltip("Odległość środka masy od stopki kolby wzdłuż lufy (m).")]
        public float CenterOfMass = 0.40f;

        [Header("Pozy z kolbą w dołku (stopka kolby względem dołka strzeleckiego, w układzie celowania)")]
        public WeaponPose ForwardPose = new WeaponPose(Vector3.zero, Vector3.zero);
        public WeaponPose LowReadyPose = new WeaponPose(new Vector3(0f, -0.03f, 0.02f), new Vector3(40f, -8f, 0f));
        public WeaponPose HighReadyPose = new WeaponPose(new Vector3(0f, -0.20f, 0.10f), new Vector3(-45f, -5f, 0f));

        [Header("Broń w prawej dłoni, kolba poza ramieniem (np. przeładowanie); względem dołka, w układzie tułowia")]
        public WeaponPose HandHeldPose = new WeaponPose(new Vector3(-0.06f, -0.10f, 0.08f), new Vector3(10f, -35f, -30f));

        [Header("Przejścia")]
        [Tooltip("Szybkość zmiany wagi kolby w dołku i wagi lewej dłoni (1/s).")]
        public float AnchorBlendSpeed = 4f;
        public float PositionSmoothTime = 0.06f;
        public float RotationSharpness = 20f;

        [Header("Sway")]
        [Tooltip("Stopnie odchylenia broni na stopień obrotu myszy w klatce.")]
        public float SwayPerDegree = 0.6f;
        public float MaxSwayDegrees = 5f;
        public float SwaySmoothTime = 0.08f;

        [Header("Celowanie przez przyrządy (PPM)")]
        [Tooltip("Pole widzenia w pełnym celowaniu (stopnie, pionowo).")]
        public float AdsFov = 55f;
        [Tooltip("Szybkość wejścia i wyjścia z celowania (1/s).")]
        public float AdsSpeed = 5f;
        [Tooltip("Przesunięcie oka przy przyłożeniu policzka do kolby, w układzie celowania (prawo, góra, przód).")]
        public Vector3 AdsCheekOffset = new Vector3(0.05f, -0.06f, 0.12f);
        [Tooltip("Ile swayu zostaje w pełnym celowaniu (0..1).")]
        public float AdsSwayScale = 0.3f;

        [Header("Strzał (LPM)")]
        [Tooltip("Odległość przystrzelania: tor pocisku przecina linię celowniczą tutaj (m).")]
        public float ZeroDistance = 50f;
        public float MaxRange = 300f;
        [Tooltip("Najkrótszy odstęp między strzałami (s). Ogień pojedynczy: jeden strzał na kliknięcie.")]
        public float FireInterval = 0.1f;

        [Header("Odrzut")]
        public float RecoilPitch = 2.5f;
        public float RecoilBack = 0.025f;
        public float RecoilYawJitter = 0.6f;
        public float RecoilRecoverTime = 0.09f;

        [Header("Przeładowanie (R)")]
        public int MagazineCapacity = 30;
        [Tooltip("Mnożnik czasu wszystkich faz przeładowania (1 = ok. 2,1 s z zatrzymaniem, 2,0 s z pustego).")]
        public float ReloadTimeScale = 1f;

        public WeaponPose PoseFor(ReadyStance stance) => stance switch
        {
            ReadyStance.LowReady => LowReadyPose,
            ReadyStance.HighReady => HighReadyPose,
            _ => ForwardPose,
        };
    }
}
