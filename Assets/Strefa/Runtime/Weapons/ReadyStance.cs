using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Pozycje broni od najniższej do najwyższej. Kółko w górę podnosi, w dół opuszcza.</summary>
    public enum ReadyStance
    {
        LowReady = 0,
        Forward = 1,
        HighReady = 2,
    }

    public static class ReadyStanceLogic
    {
        public static ReadyStance Apply(ReadyStance current, int steps) =>
            (ReadyStance)Mathf.Clamp((int)current + steps, (int)ReadyStance.LowReady, (int)ReadyStance.HighReady);

        /// <summary>
        /// Pozycja faktyczna: przeszkoda ma pierwszeństwo; potem celowanie (PPM od razu wyprowadza broń przed siebie, także z postawy
        /// narzuconej przez inny system albo sprintu taktycznego); potem postawa narzucona, sprint taktyczny (high ready), wybór gracza.
        /// </summary>
        public static ReadyStance Effective(ReadyStance chosen, ReadyStance? forced, ReadyStance? imposed, bool tacticalSprint, bool aiming) =>
            forced ?? (aiming ? ReadyStance.Forward : imposed ?? (tacticalSprint ? ReadyStance.HighReady : chosen));

        /// <summary>Strzał tylko z pozycji „przed siebie”.</summary>
        public static bool CanFire(ReadyStance stance) => stance == ReadyStance.Forward;

        public static string DisplayName(ReadyStance stance) => stance switch
        {
            ReadyStance.LowReady => "low ready",
            ReadyStance.HighReady => "high ready",
            _ => "przed siebie",
        };
    }
}
