using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Punkty na modelu broni. Początek układu = stopka kolby, +Z = kierunek lufy.</summary>
    public sealed class WeaponRig : MonoBehaviour
    {
        public WeaponDefinition Definition;
        [Tooltip("Cel prawego nadgarstka (chwyt pistoletowy).")]
        public Transform RightGrip;
        [Tooltip("Cel lewego nadgarstka (łoże).")]
        public Transform LeftGrip;
        public Transform Muzzle;
        [Tooltip("Punkt oka za przyrządami (etap 4, ADS).")]
        public Transform SightEye;

        [Header("Przeładowanie")]
        [Tooltip("Magazynek (obiekt przenoszony do dłoni i ładownicy). Musi być bezpośrednim dzieckiem broni.")]
        public Transform Magazine;
        [Tooltip("Cel lewego nadgarstka na magazynku w gnieździe. Bezpośrednie dziecko broni.")]
        public Transform MagazineGrip;
        [Tooltip("Broń ma gniazdo magazynka (punkt MagazineGrip z części i widoczny magazynek); ustawia ModularWeapon. Bez niego zmęczona lewa dłoń nie idzie do gniazda.")]
        public bool HasMagazineWell = true;
        [Tooltip("Cel lewego nadgarstka z magazynkiem wysuniętym pod gniazdem.")]
        public Transform MagazineOut;
        [Tooltip("Cel lewego nadgarstka przy zaczepie zamka.")]
        public Transform BoltCatch;

        [Header("Tłumik (greybox)")]
        public GameObject Suppressor;
        public float SuppressorLength = 0.15f;
        [Tooltip("Masa tłumika (kg); jego środek masy jest przy wylocie, więc mocno zwiększa moment.")]
        public float SuppressorMass = 0.5f;
        [Tooltip("Przełącz w trakcie gry, żeby sprawdzić, że dłuższa broń cofa się wcześniej.")]
        public bool SuppressorAttached;

        [Header("Broń modułowa (ustawia ModularWeapon)")]
        [Tooltip("Masa złożonej broni (kg); ujemna = z definicji.")]
        public float MassOverride = -1f;
        [Tooltip("Środek masy złożonej broni od stopki kolby (m), gdy MassOverride ≥ 0.")]
        public float CenterOfMassOverride = 0.4f;
        [Tooltip("Lewa dłoń trzyma chwyt przedni (nie łoże): w chwycie wypoczętym nie sięga dalej.")]
        public bool LeftGripIsForegrip;
        [Tooltip("Promień chwytu pistoletowego (m): do niego zginają się palce prawej dłoni.")]
        public float RightGripRadius = 0.016f;
        [Tooltip("Promień łoża w miejscu lewej dłoni (m).")]
        public float HandguardRadius = 0.021f;
        [Tooltip("Promień chwytu przedniego (m).")]
        public float ForegripRadius = 0.015f;
        /// <summary>Promień chwytu lewej dłoni: chwyt przedni albo łoże.</summary>
        public float SupportGripRadius => LeftGripIsForegrip ? ForegripRadius : HandguardRadius;
        [Tooltip("Mnożnik odrzutu z części (kolba, hamulec, tłumik...).")]
        public float RecoilScale = 1f;
        [Tooltip("Mnożnik szybkości celowania z ergonomii części.")]
        public float AdsSpeedScale = 1f;
        [Tooltip("Kaliber konfiguracji (tag amunicji, np. Ammo.545x39); pusty = dowolny.")]
        public string Caliber = "";
        [Tooltip("Kaliber do wyświetlenia, np. 5,45×39.")]
        public string CaliberName = "";
        [Tooltip("Pojemność magazynka konfiguracji; 0 = z definicji broni.")]
        public int MagazineCapacity;

        /// <summary>Pojemność magazynka: z konfiguracji, a bez niej z definicji.</summary>
        public int EffectiveMagazineCapacity => MagazineCapacity > 0 ? MagazineCapacity : Definition != null ? Definition.MagazineCapacity : 30;

        [Tooltip("Tryby ognia konfiguracji w kolejności przełącznika (X); puste = tylko pojedynczy.")]
        public System.Collections.Generic.List<FireMode> FireModes = new System.Collections.Generic.List<FireMode>();
        [Tooltip("Szybkostrzelność konfiguracji (strz./min); przy broni powtarzalnej i pompce to tempo przeładowania. 0 = odstęp z definicji.")]
        public float CyclicRate;
        [Tooltip("Strzały w serii (tryb seria).")]
        public int BurstLength = 3;

        /// <summary>Odstęp strzałów (s): z szybkostrzelności konfiguracji, a bez niej z definicji.</summary>
        public float EffectiveFireInterval => CyclicRate > 0f ? 60f / CyclicRate : Definition != null ? Definition.FireInterval : 0.1f;

        /// <summary>Pozycja przełącznika tej broni (zostaje przy broni).</summary>
        public FireSelector Selector
        {
            get
            {
                if (_selector == null) { _selector = new FireSelector(); _selector.SetModes(FireModes, BurstLength); }
                return _selector;
            }
        }
        private FireSelector _selector;

        /// <summary>Po zmianie konfiguracji: tryby z <see cref="FireModes"/>; bieżący zostaje, jeśli nowa konfiguracja go ma.</summary>
        public void RefreshFireModes() => Selector.SetModes(FireModes, BurstLength);

        [SerializeField, HideInInspector] private float baseMuzzleZ = -1f;
        private bool _applied;

        /// <summary>Odległość od stopki kolby do wylotu lufy, z dodatkami.</summary>
        public float Length => Muzzle != null ? Muzzle.localPosition.z : (Definition != null ? Definition.Length : 0.85f);

        /// <summary>Masa z dodatkami (kg).</summary>
        public float Mass => BaseMass + (SuppressorAttached ? SuppressorMass : 0f);

        private float BaseMass => MassOverride >= 0f ? MassOverride : (Definition != null ? Definition.Mass : 3.4f);

        /// <summary>Moment siły względem dołka (kg·m): masa razy ramię środka masy; tłumik działa na końcu lufy.</summary>
        public float HoldMoment
        {
            get
            {
                float m = MassOverride >= 0f ? MassOverride * CenterOfMassOverride
                    : Definition != null ? Definition.Mass * Definition.CenterOfMass : 3.4f * 0.4f;
                if (SuppressorAttached) m += SuppressorMass * Length;
                return m;
            }
        }

        private void Awake() => Apply();

        private void Update()
        {
            if (SuppressorAttached != _applied) Apply();
        }

        public void SetSuppressor(bool attached)
        {
            SuppressorAttached = attached;
            Apply();
        }

        /// <summary>Wylot lufy przestawiony z zewnątrz (broń modułowa): od teraz to położenie bez tłumika greybox.</summary>
        public void RebaseMuzzle()
        {
            if (Muzzle == null) return;
            baseMuzzleZ = Muzzle.localPosition.z - (_applied ? SuppressorLength : 0f);
        }

        private void Apply()
        {
            if (Muzzle == null) return;
            if (baseMuzzleZ < 0f) baseMuzzleZ = Muzzle.localPosition.z;
            var p = Muzzle.localPosition;
            Muzzle.localPosition = new Vector3(p.x, p.y, baseMuzzleZ + (SuppressorAttached ? SuppressorLength : 0f));
            if (Suppressor != null) Suppressor.SetActive(SuppressorAttached);
            _applied = SuppressorAttached;
        }
    }
}
