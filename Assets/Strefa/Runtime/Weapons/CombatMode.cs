using System;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Tryb postaw: walka (dzisiejsze postawy gotowości) albo patrol (postawy luźniejsze, szybkie przejście do celowania).</summary>
    public enum CombatMode
    {
        Engagement,
        Patrol,
    }

    /// <summary>Jak broń jest noszona: postawa gotowości w trybie walki albo jej odpowiednik w patrolu.</summary>
    public enum WeaponCarry
    {
        LowReady,
        Forward,
        HighReady,
        /// <summary>Patrol, low ready: broń blisko ciała obiema rękami, lufą w dół (compressed low ready).</summary>
        CompressedLowReady,
        /// <summary>Patrol, przed siebie: broń przy biodrze (strzał z biodra, mocne kołysanie, najszybsze celowanie).</summary>
        Hip,
        /// <summary>Patrol, high ready: karabin na prawym ramieniu, ręce wolne.</summary>
        Slung,
    }

    [Serializable]
    public sealed class CombatModeSettings
    {
        [Tooltip("Po tylu sekundach bez strzału i bez celowania tryb walki przechodzi w patrol.")]
        public float PatrolAfter = 30f;
        [Tooltip("Mnożnik szybkości wejścia w celowanie z compressed low ready (patrol).")]
        public float CompressedAdsSpeed = 1.4f;
        [Tooltip("Mnożnik szybkości wejścia w celowanie z broni przy biodrze (patrol): najszybciej.")]
        public float HipAdsSpeed = 1.8f;
        [Tooltip("Mnożnik kołysania lufy z broni przy biodrze.")]
        public float HipSwayScale = 2.5f;
    }

    /// <summary>
    /// Model trybu postaw bez MonoBehaviour: celowanie (PPM) przełącza w walkę; po <see cref="CombatModeSettings.PatrolAfter"/> s
    /// od ostatniego strzału lub celowania tryb przechodzi w patrol. Strzał z biodra w patrolu nie zmienia trybu. Start w patrolu.
    /// </summary>
    public sealed class CombatModeModel
    {
        public CombatMode Mode { get; private set; } = CombatMode.Patrol;
        /// <summary>Czas ostatniego strzału albo celowania (s); ujemna nieskończoność = jeszcze nie było.</summary>
        public float LastActivity { get; private set; } = float.NegativeInfinity;

        /// <summary>Krok: <paramref name="aiming"/> = gracz celuje (PPM), <paramref name="lastShot"/> = czas ostatniego strzału.</summary>
        public CombatMode Tick(float now, bool aiming, float lastShot, CombatModeSettings s)
        {
            if (aiming) { LastActivity = now; Mode = CombatMode.Engagement; }
            if (lastShot > LastActivity) LastActivity = lastShot; // strzał (także z biodra w patrolu) odsuwa przejście w patrol
            if (Mode == CombatMode.Engagement && !aiming && now - LastActivity >= s.PatrolAfter) Mode = CombatMode.Patrol;
            return Mode;
        }

        /// <summary>Sekundy do przejścia w patrol (0 w patrolu).</summary>
        public float TimeToPatrol(float now, CombatModeSettings s) => Mode == CombatMode.Patrol ? 0f : Mathf.Max(0f, s.PatrolAfter - (now - LastActivity));

        /// <summary>Wymusza tryb (debug, testy, zrzuty).</summary>
        public void Force(CombatMode mode, float now, CombatModeSettings s)
        {
            Mode = mode;
            LastActivity = mode == CombatMode.Engagement ? now : now - s.PatrolAfter - 1f;
        }

        /// <summary>Noszenie broni w danym trybie i postawie.</summary>
        public static WeaponCarry CarryFor(CombatMode mode, ReadyStance stance) => mode == CombatMode.Engagement
            ? stance switch { ReadyStance.LowReady => WeaponCarry.LowReady, ReadyStance.HighReady => WeaponCarry.HighReady, _ => WeaponCarry.Forward }
            : stance switch { ReadyStance.LowReady => WeaponCarry.CompressedLowReady, ReadyStance.HighReady => WeaponCarry.Slung, _ => WeaponCarry.Hip };

        /// <summary>Mnożnik szybkości wejścia w celowanie z danego noszenia.</summary>
        public static float AdsSpeedFrom(WeaponCarry carry, CombatModeSettings s) => carry switch
        {
            WeaponCarry.CompressedLowReady => s.CompressedAdsSpeed,
            WeaponCarry.Hip => s.HipAdsSpeed,
            _ => 1f,
        };

        public static string DisplayName(WeaponCarry carry) => carry switch
        {
            WeaponCarry.LowReady => "low ready",
            WeaponCarry.HighReady => "high ready",
            WeaponCarry.CompressedLowReady => "compressed low ready",
            WeaponCarry.Hip => "przy biodrze",
            WeaponCarry.Slung => "na ramieniu",
            _ => "przed siebie",
        };
    }
}
