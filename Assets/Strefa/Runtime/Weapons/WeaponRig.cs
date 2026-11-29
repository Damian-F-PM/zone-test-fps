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
    }
}
