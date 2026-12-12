using System;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Rytm ognia, przeładowanie i chybienia żołnierza.</summary>
    [Serializable]
    public sealed class FireSettings
    {
        [Tooltip("Od wypatrzenia gracza do pierwszego strzału (s).")]
        [Min(0f)] public float AimDelay = 0.7f;
        [Min(1)] public int BurstMin = 2;
        [Min(1)] public int BurstMax = 4;
        [Tooltip("Odstęp między strzałami w serii (s).")]
        [Min(0.03f)] public float RoundInterval = 0.12f;
        [Min(0f)] public float BurstPauseMin = 0.8f;
        [Min(0f)] public float BurstPauseMax = 1.8f;
        [Min(0.1f)] public float ReloadSeconds = 2.6f;
        [Min(1f)] public float Range = 80f;
        [Tooltip("Chybienie: rozrzut wokół gracza (m) i najmniejsza odległość od celu (m), żeby kula na pewno minęła.")]
        public float MissSpread = 1.0f;
        public float MissMinOffset = 0.45f;
        [Tooltip("Szansa trafienia innego przeciwnika (gracza rozstrzyga dyrektor walki), mnożona przez dyscyplinę ognia doktryny.")]
        [Range(0f, 1f)] public float NpcHitChance = 0.15f;
        [Tooltip("Strzał wroga bliżej niż tyle (m): żołnierz jest pod ostrzałem.")]
        public float UnderFireRadius = 30f;
        [Tooltip("Pod ostrzałem przez tyle sekund od ostatniego strzału lub trafienia.")]
        public float UnderFireSeconds = 3f;
    }

    /// <summary>
    /// Profil żołnierza jako asset (generator: <c>SoldierProfileBuilder</c>): percepcja, wagi mózgu, ocena osłon, ogień, ruch.
    /// W etapie 4 profil stanie się doktryną frakcji (bandyci / wojsko).
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Przeciwnicy/Profil żołnierza", fileName = "SoldierProfile")]
    public sealed class SoldierProfile : ScriptableObject
    {
        public string DisplayName = "Żołnierz";
        [Tooltip("Ile razy na sekundę myśli (percepcja i wybór akcji, rozłożone po klatkach).")]
        [Min(0.5f)] public float ThinkRate = 5f;
        public float WalkSpeed = 1.4f;
        public float RunSpeed = 3.6f;
        [Tooltip("Rozglądanie się na warcie: wychylenie (°) i okres (s).")]
        public float GuardSweepAngle = 45f;
        public float GuardSweepPeriod = 14f;
        public PerceptionSettings Perception = new PerceptionSettings();
        public SoldierWeights Weights = new SoldierWeights();
        public CoverSettings Cover = new CoverSettings();
        public FireSettings Fire = new FireSettings();
    }
}
