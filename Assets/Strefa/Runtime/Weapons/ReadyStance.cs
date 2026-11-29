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
