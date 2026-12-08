namespace Strefa.Vitals
{
    /// <summary>Kanały używane przez statusy startowe i broń. Kąty w stopniach, częstotliwości jak w nazwie.</summary>
    public static class VitalChannels
    {
        // Wejścia do statusów (np. efekty czasowe przedmiotów, wstrzymanie oddechu).
        public static readonly StatChannel HeartRateOffset = new StatChannel("heart_offset", "Przesunięcie tętna (BPM)", ChannelAggregation.Sum);
        public static readonly StatChannel FatigueRateScale = new StatChannel("fatigue_rate", "Mnożnik narastania zmęczenia", ChannelAggregation.Product);

        // Wyjścia do broni.
        public static readonly StatChannel BreathRate = new StatChannel("breath_rate", "Oddech (na minutę)", ChannelAggregation.Max);
        public static readonly StatChannel BreathAmplitude = new StatChannel("breath_amp", "Amplituda oddechu (°)", ChannelAggregation.Sum);
        public static readonly StatChannel BreathSuppression = new StatChannel("breath_hold", "Wstrzymanie oddechu (0..1)", ChannelAggregation.Max);
        public static readonly StatChannel PulseRate = new StatChannel("pulse_rate", "Puls (BPM)", ChannelAggregation.Max);
        public static readonly StatChannel PulseAmplitude = new StatChannel("pulse_amp", "Amplituda pulsu (°)", ChannelAggregation.Sum);
        public static readonly StatChannel Tremor = new StatChannel("tremor", "Drżenie (°)", ChannelAggregation.Sum);
        public static readonly StatChannel Sag = new StatChannel("sag", "Opadanie lufy (°)", ChannelAggregation.Sum);
        public static readonly StatChannel Drift = new StatChannel("drift", "Dryf (°)", ChannelAggregation.Sum);
        public static readonly StatChannel GripFatigue = new StatChannel("grip_fatigue", "Chwyt zmęczony (0 = wypoczęty, daleko na łożu; 1 = przy gnieździe magazynka)", ChannelAggregation.Max);
        public static readonly StatChannel PostureError = new StatChannel("posture", "Zła pozycja strzelecka (0..1)", ChannelAggregation.Max);
        public static readonly StatChannel AdsSpeedScale = new StatChannel("ads_speed", "Mnożnik szybkości ADS", ChannelAggregation.Product);
        public static readonly StatChannel RecoilRecoveryScale = new StatChannel("recoil_recovery", "Mnożnik powrotu po odrzucie", ChannelAggregation.Product);
    }
}
