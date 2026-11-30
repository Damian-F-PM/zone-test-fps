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
        [Tooltip("Cel lewego nadgarstka z magazynkiem wysuniętym pod gniazdem.")]
        public Transform MagazineOut;
        [Tooltip("Cel lewego nadgarstka przy zaczepie zamka.")]
        public Transform BoltCatch;

        [Header("Tłumik (greybox)")]
        public GameObject Suppressor;
        public float SuppressorLength = 0.15f;
        [Tooltip("Przełącz w trakcie gry, żeby sprawdzić, że dłuższa broń cofa się wcześniej.")]
        public bool SuppressorAttached;

        [SerializeField, HideInInspector] private float baseMuzzleZ = -1f;
        private bool _applied;

        /// <summary>Odległość od stopki kolby do wylotu lufy, z dodatkami.</summary>
        public float Length => Muzzle != null ? Muzzle.localPosition.z : (Definition != null ? Definition.Length : 0.85f);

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
