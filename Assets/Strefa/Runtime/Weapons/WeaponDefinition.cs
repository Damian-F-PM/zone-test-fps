using System;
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

        [Serializable]
        public sealed class HandlingOverride
        {
            [Tooltip("Nazwa konfiguracji (DevicePreset.DisplayName).")]
            public string Build;
            [Tooltip("Własne strojenie tej broni (kopia definicji); puste = wspólne.")]
            public WeaponDefinition Handling;
        }

        [Tooltip("Osobne strojenie (odrzut, kołysanie, ADS, chwyty) dla wybranych konfiguracji; reszta używa tej definicji. Ustawia strzelnica do strojenia.")]
        public List<HandlingOverride> HandlingOverrides = new List<HandlingOverride>();

        /// <summary>Definicja do użycia dla konfiguracji o tej nazwie: osobne strojenie albo ta.</summary>
        public WeaponDefinition HandlingFor(string build)
        {
            if (!string.IsNullOrEmpty(build))
                foreach (var o in HandlingOverrides)
                    if (o != null && o.Handling != null && o.Build == build) return o.Handling;
            return this;
        }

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

        [Tooltip("Narastanie impulsu odrzutu (s): 0 = natychmiastowe kopnięcie, więcej = łagodniejszy, rozciągnięty impuls.")]
        public float RecoilRiseTime = 0.015f;

        [Header("Chwyt wypoczęty (lewa dłoń daleko na łożu, pochylenie do przodu)")]
        [Tooltip("O ile lewa dłoń sięga dalej po łożu niż punkt chwytu (m). Na chwycie przednim bez zmian.")]
        public float RestedHandReach = 0.05f;
        [Tooltip("Pochylenie tułowia do przodu z bronią przed sobą (stopnie).")]
        public float RestedLean = 7f;
        public float RestedSwayScale = 0.75f;
        public float RestedRecoilScale = 0.8f;
        [Tooltip("Narastanie impulsu odrzutu (s) w chwycie wypoczętym: łagodniejszy impuls.")]
        public float RestedRecoilRiseTime = 0.035f;
        public float RestedAdsSpeedScale = 1.1f;

        [Header("Chwyt zmęczony (lewa dłoń przy gnieździe magazynka, wyprostowany)")]
        [Tooltip("Lewa dłoń przy gnieździe magazynka: przesunięcie względem punktu MagazineGrip w układzie broni (m). Bez MagazineGrip dłoń idzie w TiredHandBack drogi od chwytu łoża do chwytu pistoletowego.")]
        public Vector3 TiredHandOffset = new Vector3(0f, 0.05f, 0.03f);
        [Range(0f, 1f)] public float TiredHandBack = 0.6f;
        [Tooltip("Kolba trochę nad dołkiem i broń bliżej ciała (m, układ celowania).")]
        public Vector3 TiredStockOffset = new Vector3(0.005f, 0.025f, -0.03f);
        public float TiredSwayScale = 1.15f;
        public float TiredRecoilScale = 1.15f;
        public float TiredAdsSpeedScale = 1f;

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
